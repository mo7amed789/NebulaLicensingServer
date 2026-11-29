# -*- coding: utf-8 -*-
"""Nebula Licensing admin console — PySide6, pharmacy/white-black theme.

Run with:  python admin-py/main.py
Signs in against NebulaLicensingServer over HTTP (JWT) and manages licence keys.
"""
from __future__ import annotations

import json
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))

from PySide6.QtCore import QTimer, Qt
from PySide6.QtGui import QColor, QIcon, QPainter, QPixmap
from PySide6.QtWidgets import (
    QApplication, QFrame, QHBoxLayout, QMainWindow, QStackedWidget, QVBoxLayout, QWidget,
)

import api
import components
import theme
from components import SidebarNav, Toast, fade_in
from pages_admin import (AuditPage, DashboardPage, GeneratePage, LicensesPage, LoginPage,
                         SettingsPage)

NAV_ITEMS = ["◫   Dashboard", "▤   Licences", "＋   Generate", "☰   Audit"]
SETTINGS_ITEM = ["⚙   Settings"]


class MainWindow(QMainWindow):
    def __init__(self):
        super().__init__()
        self.setWindowTitle("Nebula Licensing — Admin Console")
        self.resize(1180, 730)
        self.setMinimumSize(900, 620)
        self.api = api.LicensingApi()
        self._dark = False
        self._font_scale = "normal"
        self._palette = theme.palette("light")

        self.root = QWidget()
        self.setCentralWidget(self.root)
        root_layout = QVBoxLayout(self.root)
        root_layout.setContentsMargins(0, 0, 0, 0)

        self.stack = QStackedWidget()
        self.login = LoginPage(self.api)
        self.login.signed_in.connect(self._signed_in)
        self.stack.addWidget(self.login)
        self.shell = self._build_shell()
        self.stack.addWidget(self.shell)
        root_layout.addWidget(self.stack)

        self.statusBar().showMessage("Connecting to the licensing server…")
        self._timer = QTimer(self)
        self._timer.setInterval(10000)
        self._timer.timeout.connect(self._refresh)
        self.setWindowIcon(self._icon())
        self._apply_theme()
        QTimer.singleShot(300, self._probe)

    # -- construction ---------------------------------------------------------
    def _build_shell(self) -> QWidget:
        shell = QWidget()
        layout = QHBoxLayout(shell)
        layout.setContentsMargins(0, 0, 0, 0)
        layout.setSpacing(0)

        self.nav = SidebarNav(NAV_ITEMS, SETTINGS_ITEM)
        self.nav.setFixedWidth(components.NAV_FULL_WIDTH)
        self.nav.changed.connect(self._navigate)
        layout.addWidget(self.nav)

        self.content = QFrame()
        self.content.setObjectName("Content")
        content_layout = QVBoxLayout(self.content)
        content_layout.setContentsMargins(0, 0, 0, 0)

        self.pages = QStackedWidget()
        self.dashboard = DashboardPage(self.api)
        self.licenses = LicensesPage(self.api)
        self.licenses.notify.connect(self._toast)
        self.generate = GeneratePage(self.api)
        self.generate.generated.connect(
            lambda data: self._toast(f"Issued {data.get('licenseKey')}", "success"))
        self.audit = AuditPage(self.api)
        self.settings = SettingsPage(self.api)
        self.settings.theme_changed.connect(self._set_dark)
        self.settings.font_changed.connect(self._set_font_scale)
        self.settings.sign_out.connect(self._sign_out)
        for page in (self.dashboard, self.licenses, self.generate, self.audit, self.settings):
            self.pages.addWidget(page)
        content_layout.addWidget(self.pages)
        self.toast = Toast(self.content)
        layout.addWidget(self.content, 1)
        return shell

    @staticmethod
    def _icon() -> QIcon:
        pixmap = QPixmap(64, 64)
        pixmap.fill(Qt.transparent)
        painter = QPainter(pixmap)
        painter.setRenderHint(QPainter.Antialiasing)
        painter.setBrush(QColor(theme.palette("light")["accent"]))
        painter.setPen(Qt.NoPen)
        painter.drawRoundedRect(4, 4, 56, 56, 14, 14)
        painter.setPen(QColor("#FFFFFF"))
        font = painter.font()
        font.setPointSize(24)
        font.setBold(True)
        painter.setFont(font)
        painter.drawText(pixmap.rect(), Qt.AlignCenter, "⚿")
        painter.end()
        return QIcon(pixmap)

    # -- session --------------------------------------------------------------
    def _probe(self) -> None:
        self.statusBar().showMessage(
            "Licensing server reachable — sign in." if self.api.health()
            else "Licensing server not reachable; start it first.")

    def _signed_in(self, username: str) -> None:
        self.stack.setCurrentWidget(self.shell)
        self.nav.set_status(f"●  {username}")
        self.statusBar().showMessage(f"Signed in as {username} · {self.api.base_url}")
        self._navigate(0)
        self._refresh()
        self._timer.start()

    def _sign_out(self) -> None:
        self._timer.stop()
        self.api.access_token = ""
        self.stack.setCurrentWidget(self.login)
        self.statusBar().showMessage("Signed out.")

    # -- behaviour ------------------------------------------------------------
    def _navigate(self, index: int) -> None:
        changed = self.pages.currentIndex() != index
        self.pages.setCurrentIndex(index)
        self.nav.set_index(index, animate=self.isVisible())
        if changed:
            fade_in(self.pages.currentWidget())
        if index in (0, 1, 3):
            self._refresh()

    def _toast(self, message: str, kind: str = "info") -> None:
        self.toast.show_message(message, kind)
        self.statusBar().showMessage(message, 4000)

    def _refresh(self) -> None:
        if self.stack.currentWidget() is not self.shell:
            return
        try:
            self.dashboard.refresh()
            self.licenses.refresh()
            self.audit.refresh()
            self.settings.refresh()
        except api.ApiError as error:
            self.statusBar().showMessage(str(error))

    def _set_dark(self, dark: bool) -> None:
        self._dark = dark
        self._apply_theme()

    def _set_font_scale(self, scale: str) -> None:
        self._font_scale = scale if scale in theme.FONT_SCALES else "normal"
        self._apply_theme()

    def _apply_theme(self) -> None:
        self._palette = theme.palette("dark" if self._dark else "light")
        application = QApplication.instance()
        font = application.font()
        family = theme.resolve_family()
        font.setFamilies([family, "Segoe UI", "Tahoma"])
        font.setPointSizeF(10 + theme.FONT_SCALES.get(self._font_scale, 0))
        application.setFont(font)
        application.setStyleSheet(theme.qss(self._palette))
        if hasattr(self, "nav"):
            self.nav.set_palette_tokens(self._palette)
            self.toast.set_palette_tokens(self._palette)
            self.dashboard.set_palette_tokens(self._palette)
            self.licenses.set_palette_tokens(self._palette)
            self.audit.set_palette_tokens(self._palette)
            self.settings.set_palette_tokens(self._palette)

    # -- window ---------------------------------------------------------------
    def resizeEvent(self, event):  # noqa: N802
        super().resizeEvent(event)
        if not hasattr(self, "nav"):
            return
        collapsed = self.width() < components.NAV_COLLAPSE_WIDTH
        self.nav.set_collapsed(collapsed)
        self.nav.setFixedWidth(components.NAV_RAIL_WIDTH if collapsed else components.NAV_FULL_WIDTH)
        if self.toast.isVisible():
            self.toast.move(max(12, (self.content.width() - self.toast.width()) // 2), 16)

    def keyPressEvent(self, event) -> None:  # noqa: N802
        if event.modifiers() & Qt.ControlModifier and Qt.Key_1 <= event.key() <= Qt.Key_4:
            self._navigate(event.key() - Qt.Key_1)
            return
        super().keyPressEvent(event)


def main() -> int:
    QApplication.setApplicationName("Nebula Licensing Admin")
    application = QApplication(sys.argv)
    family = theme.resolve_family()
    font = application.font()
    font.setFamilies([family, "Segoe UI", "Tahoma"])
    font.setPointSizeF(10)
    application.setFont(font)
    application.setStyleSheet(theme.qss(theme.palette("light")))

    window = MainWindow()
    window.show()
    return application.exec()


if __name__ == "__main__":
    raise SystemExit(main())
