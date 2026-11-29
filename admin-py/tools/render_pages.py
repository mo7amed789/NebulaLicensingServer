# -*- coding: utf-8 -*-
"""Render every admin page to PNG for visual review.

Run: python admin-py/tools/render_pages.py <output-dir>

Runs on the real Windows Qt platform (the `offscreen` plugin has no font
database here). Licence fixtures are injected so nothing is issued or revoked.
"""
from __future__ import annotations

import os
import sys
from datetime import datetime, timedelta, timezone

sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))

from PySide6.QtWidgets import QApplication

import api
import theme
import main as app_main

NOW = datetime.now(timezone.utc).replace(tzinfo=None)

AUDIT_FIXTURES = [
    {"createdAt": (NOW - timedelta(minutes=2)).isoformat(), "action": "Administrator Login",
     "administrator": "admin", "result": "Success", "licenseKey": None, "ipAddress": "::1"},
    {"createdAt": (NOW - timedelta(minutes=8)).isoformat(), "action": "License Activated",
     "administrator": None, "result": "Success", "licenseKey": "NBL-D14R-AH6V-V2MC-SDVO", "ipAddress": "192.168.1.24"},
    {"createdAt": (NOW - timedelta(hours=3)).isoformat(), "action": "License Generated",
     "administrator": "admin", "result": "Success", "licenseKey": "NBL-Q9KJ-8FQM-BAIQ-69WX", "ipAddress": "::1"},
    {"createdAt": (NOW - timedelta(days=1)).isoformat(), "action": "License Validation Failed",
     "administrator": None, "result": "Failure", "licenseKey": "NBL-7T2M-KK4P-ZX91-A1BC", "ipAddress": "10.0.0.7"},
    {"createdAt": (NOW - timedelta(days=2)).isoformat(), "action": "License Revoked",
     "administrator": "admin", "result": "Success", "licenseKey": "NBL-3K8P-QW2E-RT55-HH77", "ipAddress": "::1"},
]

FIXTURES = [
    {"licenseKey": "NBL-D14R-AH6V-V2MC-SDVO", "status": 1, "machineHash": "5858E08D25E0F82E1B1F225B",
     "expiresAt": (NOW + timedelta(days=365)).isoformat(), "notes": "Local Nebula desktop"},
    {"licenseKey": "NBL-Q9KJ-8FQM-BAIQ-69WX", "status": 0, "machineHash": None,
     "expiresAt": (NOW + timedelta(days=14)).isoformat(), "notes": "Sales batch 12"},
    {"licenseKey": "NBL-7T2M-KK4P-ZX91-A1BC", "status": 3, "machineHash": "9A11F00251E0F82E1C1F225C",
     "expiresAt": (NOW - timedelta(days=3)).isoformat(), "notes": "Chargeback"},
    {"licenseKey": "NBL-3K8P-QW2E-RT55-HH77", "status": 2, "machineHash": "1F22B00351E0F82E1D1F225D",
     "expiresAt": (NOW - timedelta(days=40)).isoformat(), "notes": "Trial"},
]


def patch(monkey: bool = True) -> None:
    api.LicensingApi.health = lambda self: True
    api.LicensingApi.login = lambda self, user, password: (setattr(self, "access_token", "fixture") or
                                                           setattr(self, "username", user) or {"accessToken": "fixture"})

    def licenses(self, key: str = "", status=None, page: int = 1, page_size: int = 100):
        items = [row for row in FIXTURES
                 if (not key or key.lower() in row["licenseKey"].lower())
                 and (status is None or row["status"] == status)]
        return {"items": items, "page": 1, "pageSize": page_size, "totalCount": len(items)}

    def generate(self, months=0, days=0, hours=0, minutes=0, notes=""):
        return {"licenseKey": "NBL-TEST-GEN0-0000-ABCD", "status": 0, "machineHash": None,
                "expiresAt": (NOW + timedelta(days=days or months * 30)).isoformat(), "notes": notes}

    api.LicensingApi.licenses = licenses
    api.LicensingApi.generate = generate
    api.LicensingApi.extend = lambda self, key, when: {"licenseKey": key, "expiresAt": when}
    api.LicensingApi.revoke = lambda self, key: {"licenseKey": key, "status": 3}

    def audit(self, user: str = "", action: str = "", page: int = 1, page_size: int = 100):
        items = [row for row in AUDIT_FIXTURES
                 if (not user or user.lower() in str(row.get("administrator", "")).lower())
                 and (not action or action.lower() in str(row.get("action", "")).lower())]
        return {"items": items, "page": 1, "pageSize": page_size, "totalCount": len(items)}

    api.LicensingApi.audit = audit


def main() -> int:
    output = os.path.abspath(sys.argv[1] if len(sys.argv) > 1 else "renders")
    os.makedirs(output, exist_ok=True)
    patch()

    application = QApplication(sys.argv[:1])
    family = theme.resolve_family()
    font = application.font()
    font.setFamilies([family, "Segoe UI", "Tahoma"])
    application.setFont(font)
    application.setStyleSheet(theme.qss(theme.palette("light")))

    window = app_main.MainWindow()
    window.resize(1180, 730)
    window.show()
    application.processEvents()
    window.grab().save(os.path.join(output, "login-1180.png"))

    window.api.base_url = "http://localhost:5244"
    window.api.login("admin", "fixture")
    window._signed_in("admin")
    application.processEvents()

    for index, name in enumerate(["dashboard", "licenses", "generate", "audit", "settings"]):
        window._navigate(index)
        application.processEvents()
        window._refresh()
        application.processEvents()
        window.grab().save(os.path.join(output, f"{name}-1180.png"))

    window._set_dark(True)
    window._navigate(1)
    window._refresh()
    application.processEvents()
    window.grab().save(os.path.join(output, "licenses-dark-1180.png"))

    window.resize(960, 640)
    window._set_dark(False)
    application.processEvents()
    window.grab().save(os.path.join(output, "licenses-960.png"))

    print("Renders: " + output)
    window.close()
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
