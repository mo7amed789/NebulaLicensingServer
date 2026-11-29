# -*- coding: utf-8 -*-
"""Admin pages for NebulaLicensingServer."""
from __future__ import annotations

from datetime import datetime, timedelta, timezone

from PySide6.QtCore import Qt, Signal
from PySide6.QtWidgets import (
    QComboBox, QFrame, QHBoxLayout, QHeaderView, QLabel, QLineEdit, QMessageBox,
    QPushButton, QScrollArea, QSpinBox, QTableWidget, QTableWidgetItem, QVBoxLayout, QWidget,
)

import api
import theme
from widgets import Badge, Card, LicensePillDelegate, StatCard, Switch, row

STATUS_FILTERS = [("All statuses", None), ("Generated", 0), ("Activated", 1),
                  ("Expired", 2), ("Revoked", 3)]


class Page(QScrollArea):
    def __init__(self, title: str, subtitle: str, parent: QWidget | None = None):
        super().__init__(parent)
        self.setWidgetResizable(True)
        self.setFrameShape(QFrame.NoFrame)
        holder = QWidget()
        self.setWidget(holder)
        self.layout_ = QVBoxLayout(holder)
        self.layout_.setContentsMargins(32, 24, 32, 24)
        self.layout_.setSpacing(14)
        breadcrumb = QLabel("Licensing / " + title)
        breadcrumb.setObjectName("Breadcrumb")
        heading = QLabel(title)
        heading.setObjectName("PageTitle")
        sub = QLabel(subtitle)
        sub.setObjectName("PageSubtitle")
        sub.setWordWrap(True)
        self.layout_.addWidget(breadcrumb)
        self.layout_.addWidget(heading)
        self.layout_.addWidget(sub)
        self.layout_.addSpacing(6)

    def add(self, widget: QWidget) -> QWidget:
        self.layout_.addWidget(widget)
        return widget

    def add_layout(self, layout) -> None:
        self.layout_.addLayout(layout)

    def finish(self) -> None:
        self.layout_.addStretch(1)


class LoginPage(QWidget):
    signed_in = Signal(str)

    def __init__(self, api_client, parent: QWidget | None = None):
        super().__init__(parent)
        self.api = api_client
        outer = QVBoxLayout(self)
        outer.setContentsMargins(0, 0, 0, 0)
        outer.addStretch(1)

        column = QHBoxLayout()
        column.addStretch(1)
        card = Card("Sign in to Nebula Licensing")
        card.setFixedWidth(420)
        brand = QLabel("Nebula Licensing")
        brand.setObjectName("PageTitle")
        card.add(brand)
        hint = QLabel("Manage licence keys, activations and expiry.")
        hint.setObjectName("Muted")
        hint.setWordWrap(True)
        card.add(hint)

        self.server = QLineEdit(api.DEFAULT_BASE)
        self.server.setPlaceholderText("http://localhost:5244")
        self.username = QLineEdit("admin")
        self.password = QLineEdit()
        self.password.setEchoMode(QLineEdit.Password)
        self.password.returnPressed.connect(self._sign_in)
        for label, widget in (("Server", self.server), ("Username", self.username),
                              ("Password", self.password)):
            caption = QLabel(label)
            caption.setObjectName("CardTitle")
            card.add(caption)
            card.add(widget)

        self.error = QLabel("")
        self.error.setWordWrap(True)
        self.error.setStyleSheet("color: #DC2626;")
        card.add(self.error)

        self.button = QPushButton("Sign in")
        self.button.setObjectName("Primary")
        self.button.clicked.connect(self._sign_in)
        card.add(self.button)
        column.addWidget(card)
        column.addStretch(1)
        outer.addLayout(column)
        outer.addStretch(1)

    def _sign_in(self) -> None:
        self.api.base_url = self.server.text().strip() or api.DEFAULT_BASE
        self.button.setEnabled(False)
        self.error.setText("")
        try:
            self.api.login(self.username.text().strip(), self.password.text())
        except api.ApiError as error:
            self.error.setText(str(error))
            self.button.setEnabled(True)
            return
        self.password.clear()
        self.button.setEnabled(True)
        self.signed_in.emit(self.api.username)


class DashboardPage(Page):
    def __init__(self, api_client, parent: QWidget | None = None):
        super().__init__("Dashboard", "Issued keys, activations and expiry at a glance.", parent)
        self.api = api_client
        self.total = StatCard("Total licences")
        self.activated = StatCard("Activated")
        self.generated = StatCard("Not activated")
        self.revoked = StatCard("Revoked / expired")
        # Equal stretch per card so the row fills the page instead of clustering
        # to the left at their minimum width.
        stats = QHBoxLayout()
        stats.setSpacing(10)
        for card in (self.total, self.activated, self.generated, self.revoked):
            stats.addWidget(card, 1)
        self.add_layout(stats)

        expiring = Card("Expiring soon")
        self.expiring_label = QLabel("—")
        self.expiring_label.setObjectName("Muted")
        self.expiring_label.setWordWrap(True)
        expiring.add(self.expiring_label)
        self.add(expiring)

        recent = Card("Latest licences")
        self.table = QTableWidget(0, 4)
        self.table.setHorizontalHeaderLabels(["KEY", "STATUS", "EXPIRES", "NOTES"])
        self.table.verticalHeader().setVisible(False)
        self.table.setShowGrid(False)
        self.table.setAlternatingRowColors(True)
        self.table.setEditTriggers(QTableWidget.NoEditTriggers)
        self.table.setSelectionBehavior(QTableWidget.SelectRows)
        self.table.setItemDelegateForColumn(1, LicensePillDelegate(self.table))
        header = self.table.horizontalHeader()
        header.setSectionResizeMode(0, QHeaderView.Stretch)
        header.setSectionResizeMode(1, QHeaderView.ResizeToContents)
        header.setSectionResizeMode(2, QHeaderView.ResizeToContents)
        header.setSectionResizeMode(3, QHeaderView.Stretch)
        self.table.verticalHeader().setDefaultSectionSize(42)
        self.table.setFixedHeight(42 + 42 * 5)
        recent.add(self.table)
        self.add(recent)
        self.finish()

    def set_palette_tokens(self, palette: dict) -> None:
        self.table.itemDelegateForColumn(1).palette_tokens = palette

    def refresh(self) -> None:
        try:
            data = self.api.licenses(page_size=200)
        except api.ApiError as error:
            self.expiring_label.setText(str(error))
            return
        items = data.get("items") or []
        counts = {"activated": 0, "generated": 0, "other": 0}
        for item in items:
            status = item.get("status")
            if status == 1:
                counts["activated"] += 1
            elif status == 0:
                counts["generated"] += 1
            else:
                counts["other"] += 1
        self.total.set_value(str(len(items)))
        self.activated.set_value(str(counts["activated"]))
        self.generated.set_value(str(counts["generated"]))
        self.revoked.set_value(str(counts["other"]))

        now = datetime.now(timezone.utc).replace(tzinfo=None)
        soon = []
        for item in items:
            expires = _parse(item.get("expiresAt"))
            if expires and item.get("status") in (0, 1) and now <= expires <= now + timedelta(days=30):
                soon.append(f"{item.get('licenseKey')} — {expires.date().isoformat()}")
        self.expiring_label.setText("\n".join(soon[:6]) if soon
                                    else "No licence expires within 30 days.")

        self.table.setRowCount(min(5, len(items)))
        for index, item in enumerate(items[:5]):
            label, kind = theme.license_status(item.get("status"))
            key_item = QTableWidgetItem(item.get("licenseKey") or "")
            status_item = QTableWidgetItem(label)
            status_item.setData(Qt.UserRole, kind)
            expires = _parse(item.get("expiresAt"))
            self.table.setItem(index, 0, key_item)
            self.table.setItem(index, 1, status_item)
            self.table.setItem(index, 2, QTableWidgetItem(expires.date().isoformat() if expires else "—"))
            self.table.setItem(index, 3, QTableWidgetItem((item.get("notes") or "")[:60]))


class LicensesPage(Page):
    notify = Signal(str, str)

    def __init__(self, api_client, parent: QWidget | None = None):
        super().__init__("Licences", "Search keys, extend expiry or revoke a licence.", parent)
        self.api = api_client
        self._rows: list[dict] = []

        toolbar = Card()
        self.search = QLineEdit()
        self.search.setPlaceholderText("Licence key…")
        self.search.setClearButtonEnabled(True)
        self.search.textChanged.connect(lambda: self.refresh())
        self.status = QComboBox()
        for label, _value in STATUS_FILTERS:
            self.status.addItem(label)
        self.status.currentIndexChanged.connect(lambda: self.refresh())
        refresh = QPushButton("Refresh")
        refresh.clicked.connect(lambda: self.refresh())
        toolbar.add_layout(row(self.search, self.status, refresh, 1))
        self.add(toolbar)

        self.summary = QLabel("—")
        self.summary.setObjectName("CardTitle")
        self.add(self.summary)

        self.table = QTableWidget(0, 5)
        self.table.setHorizontalHeaderLabels(["KEY", "STATUS", "MACHINE", "EXPIRES", "NOTES"])
        self.table.verticalHeader().setVisible(False)
        self.table.setShowGrid(False)
        self.table.setAlternatingRowColors(True)
        self.table.setSelectionBehavior(QTableWidget.SelectRows)
        self.table.setSelectionMode(QTableWidget.SingleSelection)
        self.table.setEditTriggers(QTableWidget.NoEditTriggers)
        self.table.setItemDelegateForColumn(1, LicensePillDelegate(self.table))
        header = self.table.horizontalHeader()
        header.setSectionResizeMode(0, QHeaderView.Stretch)
        header.setSectionResizeMode(1, QHeaderView.ResizeToContents)
        header.setSectionResizeMode(2, QHeaderView.ResizeToContents)
        header.setSectionResizeMode(3, QHeaderView.ResizeToContents)
        header.setSectionResizeMode(4, QHeaderView.Stretch)
        self.table.verticalHeader().setDefaultSectionSize(44)
        self.table.setFixedHeight(44 + 44 * 8)
        self.add(self.table)

        actions = Card("Selected licence")
        self.detail = QLabel("Select a licence to act on it.")
        self.detail.setObjectName("Muted")
        self.detail.setWordWrap(True)
        actions.add(self.detail)
        self.extend_days = QComboBox()
        for days in (30, 90, 180, 365):
            self.extend_days.addItem(f"Extend by {days} days", days)
        extend = QPushButton("Extend")
        extend.clicked.connect(self._extend)
        revoke = QPushButton("Revoke")
        revoke.setObjectName("Danger")
        revoke.clicked.connect(self._revoke)
        copy_key = QPushButton("Copy key")
        copy_key.clicked.connect(self._copy_key)
        actions.add_layout(row(self.extend_days, extend, revoke, copy_key, 1))
        self.add(actions)
        self.finish()

    def set_palette_tokens(self, palette: dict) -> None:
        self.table.itemDelegateForColumn(1).palette_tokens = palette

    def selected(self) -> dict | None:
        index = self.table.currentRow()
        return self._rows[index] if 0 <= index < len(self._rows) else None

    def refresh(self) -> None:
        wanted = STATUS_FILTERS[self.status.currentIndex()][1]
        try:
            data = self.api.licenses(self.search.text().strip(), wanted)
        except api.ApiError as error:
            self.summary.setText(str(error))
            return
        self._rows = data.get("items") or []
        self.summary.setText(f"{data.get('totalCount', len(self._rows))} licences")
        self.table.setRowCount(len(self._rows))
        for index, item in enumerate(self._rows):
            label, kind = theme.license_status(item.get("status"))
            self.table.setItem(index, 0, QTableWidgetItem(item.get("licenseKey") or ""))
            status_item = QTableWidgetItem(label)
            status_item.setData(Qt.UserRole, kind)
            self.table.setItem(index, 1, status_item)
            self.table.setItem(index, 2, QTableWidgetItem((item.get("machineHash") or "—")[:16]))
            expires = _parse(item.get("expiresAt"))
            self.table.setItem(index, 3, QTableWidgetItem(expires.date().isoformat() if expires else "—"))
            self.table.setItem(index, 4, QTableWidgetItem((item.get("notes") or "")[:60]))

    # -- actions --------------------------------------------------------------
    def _extend(self) -> None:
        item = self.selected()
        if not item:
            return
        days = int(self.extend_days.currentData())
        # Extend from the current expiry when it is still in the future,
        # otherwise from now: computing from "now" alone could shorten a licence.
        now = datetime.now(timezone.utc).replace(tzinfo=None)
        current = _parse(item.get("expiresAt")) or now
        target = max(current, now) + timedelta(days=days)
        try:
            self.api.extend(item.get("licenseKey"), target.isoformat())
            self.notify.emit(f"Extended {item.get('licenseKey')} to {target.date()}.", "success")
        except api.ApiError as error:
            self.notify.emit(str(error), "danger")
        self.refresh()

    def _revoke(self) -> None:
        item = self.selected()
        if not item:
            return
        if QMessageBox.question(self, "Revoke licence",
                                f"Revoke {item.get('licenseKey')}? Activated clients will fail on their next heartbeat."
                                ) != QMessageBox.Yes:
            return
        try:
            self.api.revoke(item.get("licenseKey"))
            self.notify.emit(f"Revoked {item.get('licenseKey')}.", "warning")
        except api.ApiError as error:
            self.notify.emit(str(error), "danger")
        self.refresh()

    def _copy_key(self) -> None:
        item = self.selected()
        if item:
            from PySide6.QtWidgets import QApplication
            QApplication.clipboard().setText(item.get("licenseKey") or "")
            self.notify.emit("Licence key copied.", "info")

class GeneratePage(Page):
    generated = Signal(dict)

    def __init__(self, api_client, parent: QWidget | None = None):
        super().__init__("Generate", "Issue a new licence key.", parent)
        self.api = api_client

        form = Card("Validity")
        self.months = QSpinBox()
        self.months.setRange(0, 120)
        self.months.setValue(12)
        self.days = QSpinBox()
        self.days.setRange(0, 365)
        self.hours = QSpinBox()
        self.hours.setRange(0, 24)
        self.minutes = QSpinBox()
        self.minutes.setRange(0, 60)
        self.notes = QLineEdit()
        self.notes.setPlaceholderText("Who is this key for?")
        for label, widget in (("Months", self.months), ("Days", self.days),
                              ("Hours", self.hours), ("Minutes", self.minutes)):
            caption = QLabel(label)
            caption.setFixedWidth(80)
            form.add_layout(row(caption, widget, 1))
        caption = QLabel("Notes")
        caption.setFixedWidth(80)
        form.add_layout(row(caption, self.notes, 1))
        create = QPushButton("Generate key")
        create.setObjectName("Primary")
        create.clicked.connect(self._generate)
        form.add_layout(row(create, 1))
        self.add(form)

        result = Card("New licence")
        self.badge = Badge("No key generated yet", "info")
        result.add(self.badge)
        self.key_label = QLabel("—")
        self.key_label.setObjectName("PageTitle")
        self.key_label.setTextInteractionFlags(Qt.TextSelectableByMouse)
        result.add(self.key_label)
        self.detail = QLabel("")
        self.detail.setObjectName("Muted")
        self.detail.setWordWrap(True)
        result.add(self.detail)
        copy = QPushButton("Copy key")
        copy.clicked.connect(self._copy)
        result.add_layout(row(copy, 1))
        self.add(result)
        self._last_key = ""
        self.finish()

    def _generate(self) -> None:
        if not any((self.months.value(), self.days.value(),
                    self.hours.value(), self.minutes.value())):
            self.badge.set_status("Choose a validity above zero", "warning")
            return
        try:
            data = self.api.generate(self.months.value(), self.days.value(),
                                     self.hours.value(), self.minutes.value(),
                                     self.notes.text().strip())
        except api.ApiError as error:
            self.badge.set_status(str(error)[:60], "danger")
            return
        self._last_key = data.get("licenseKey") or ""
        self.key_label.setText(self._last_key or "—")
        expires = _parse(data.get("expiresAt"))
        self.badge.set_status("Generated", "success")
        self.detail.setText(
            f"Expires {expires.date().isoformat() if expires else '—'}. "
            "Activate it on the client with POST /api/setup/license or in the desktop Settings page."
        )
        self.generated.emit(data)

    def _copy(self) -> None:
        if self._last_key:
            from PySide6.QtWidgets import QApplication
            QApplication.clipboard().setText(self._last_key)


class SettingsPage(Page):
    theme_changed = Signal(bool)
    font_changed = Signal(str)
    sign_out = Signal()

    def __init__(self, api_client, parent: QWidget | None = None):
        super().__init__("Settings", "Connection and appearance for this console.", parent)
        self.api = api_client

        connection = Card("Licensing server")
        self.server = QLineEdit(api_client.base_url)
        connection.add(self.server)
        test = QPushButton("Test connection")
        test.clicked.connect(self._test)
        self.status = QLabel("—")
        self.status.setObjectName("Muted")
        self.status.setWordWrap(True)
        connection.add_layout(row(test, 1))
        connection.add(self.status)
        self.add(connection)

        appearance = Card("Appearance")
        self.dark = Switch("Use dark mode")
        self.dark.checkedChanged = self.theme_changed.emit
        appearance.add(self.dark)
        font_row = QHBoxLayout()
        caption = QLabel("Font size")
        caption.setFixedWidth(120)
        self.font_size = QComboBox()
        for key, label in theme.FONT_SCALE_LABELS.items():
            self.font_size.addItem(label, key)
        self.font_size.currentIndexChanged.connect(
            lambda _: self.font_changed.emit(self.font_size.currentData()))
        font_row.addWidget(caption)
        font_row.addWidget(self.font_size)
        font_row.addStretch(1)
        appearance.add_layout(font_row)
        self.add(appearance)

        session = Card("Session")
        self.session_label = QLabel("—")
        self.session_label.setObjectName("Muted")
        session.add(self.session_label)
        sign_out = QPushButton("Sign out")
        sign_out.setObjectName("Danger")
        sign_out.clicked.connect(self.sign_out.emit)
        session.add_layout(row(sign_out, 1))
        self.add(session)
        self.finish()

    def set_palette_tokens(self, palette: dict) -> None:
        self.dark.set_palette_tokens(palette)

    def _test(self) -> None:
        self.api.base_url = self.server.text().strip() or api.DEFAULT_BASE
        self.status.setText("Connected." if self.api.health() else "Server did not answer.")

    def refresh(self) -> None:
        self.session_label.setText(f"Signed in as {self.api.username or '—'} · {self.api.base_url}")

class AuditPage(Page):
    """Read-only view of the audit trail (GET /api/audit)."""

    def __init__(self, api_client, parent: QWidget | None = None):
        super().__init__("Audit", "Every administrative action, newest first.", parent)
        self.api = api_client
        self._rows: list[dict] = []

        toolbar = Card()
        self.user = QLineEdit()
        self.user.setPlaceholderText("Administrator…")
        self.user.setClearButtonEnabled(True)
        self.user.textChanged.connect(lambda: self.refresh())
        self.action = QLineEdit()
        self.action.setPlaceholderText("Action, e.g. License Revoked…")
        self.action.setClearButtonEnabled(True)
        self.action.textChanged.connect(lambda: self.refresh())
        refresh = QPushButton("Refresh")
        refresh.clicked.connect(lambda: self.refresh())
        toolbar.add_layout(row(self.user, self.action, refresh, 1))
        self.add(toolbar)

        self.summary = QLabel("—")
        self.summary.setObjectName("CardTitle")
        self.add(self.summary)

        self.table = QTableWidget(0, 6)
        self.table.setHorizontalHeaderLabels(["WHEN", "ADMIN", "ACTION", "RESULT", "LICENCE", "IP"])
        self.table.verticalHeader().setVisible(False)
        self.table.setShowGrid(False)
        self.table.setAlternatingRowColors(True)
        self.table.setSelectionBehavior(QTableWidget.SelectRows)
        self.table.setEditTriggers(QTableWidget.NoEditTriggers)
        self.table.setItemDelegateForColumn(3, LicensePillDelegate(self.table))
        header = self.table.horizontalHeader()
        header.setSectionResizeMode(0, QHeaderView.ResizeToContents)
        header.setSectionResizeMode(1, QHeaderView.ResizeToContents)
        header.setSectionResizeMode(2, QHeaderView.Stretch)
        header.setSectionResizeMode(3, QHeaderView.ResizeToContents)
        header.setSectionResizeMode(4, QHeaderView.ResizeToContents)
        header.setSectionResizeMode(5, QHeaderView.ResizeToContents)
        self.table.verticalHeader().setDefaultSectionSize(42)
        self.table.setFixedHeight(42 + 42 * 10)
        self.add(self.table)
        self.finish()

    def set_palette_tokens(self, palette: dict) -> None:
        self.table.itemDelegateForColumn(3).palette_tokens = palette

    def refresh(self) -> None:
        try:
            data = self.api.audit(self.user.text().strip(), self.action.text().strip())
        except api.ApiError as error:
            self.summary.setText(str(error))
            return
        self._rows = data.get("items") or []
        self.summary.setText(f"{data.get('totalCount', len(self._rows))} audit entries")
        self.table.setRowCount(len(self._rows))
        for index, row_data in enumerate(self._rows):
            created = str(row_data.get("createdAt") or "").replace("T", " ")[:19]
            result = str(row_data.get("result") or "")
            kind = "success" if result.lower().startswith("success") else "danger"
            self.table.setItem(index, 0, QTableWidgetItem(created))
            self.table.setItem(index, 1, QTableWidgetItem(str(row_data.get("administrator") or "—")))
            self.table.setItem(index, 2, QTableWidgetItem(str(row_data.get("action") or "")))
            result_item = QTableWidgetItem(result or "—")
            result_item.setData(Qt.UserRole, kind)
            self.table.setItem(index, 3, result_item)
            self.table.setItem(index, 4, QTableWidgetItem(str(row_data.get("licenseKey") or "—")))
            self.table.setItem(index, 5, QTableWidgetItem(str(row_data.get("ipAddress") or "—")))

def _parse(value) -> datetime | None:
    if not value:
        return None
    try:
        text = str(value).replace("Z", "+00:00")
        parsed = datetime.fromisoformat(text)
        return parsed.replace(tzinfo=None)
    except ValueError:
        return None
