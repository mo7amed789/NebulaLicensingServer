# -*- coding: utf-8 -*-
"""JWT client for NebulaLicensingServer."""
from __future__ import annotations

import json
import urllib.error
import urllib.parse
import urllib.request

DEFAULT_BASE = "http://localhost:5244"


class ApiError(RuntimeError):
    def __init__(self, message: str, status: int = 0):
        super().__init__(message)
        self.status = status


class LicensingApi:
    def __init__(self, base_url: str = DEFAULT_BASE):
        self.base_url = (base_url or DEFAULT_BASE).rstrip("/")
        self.access_token = ""
        self.refresh_token = ""
        self.username = ""

    # -- plumbing -------------------------------------------------------------
    def _request(self, path: str, method: str = "GET", payload: dict | None = None,
                 timeout: float = 20.0, auth: bool = True):
        headers = {"Accept": "application/json"}
        if payload is not None:
            headers["Content-Type"] = "application/json"
        if auth and self.access_token:
            headers["Authorization"] = f"Bearer {self.access_token}"
        request = urllib.request.Request(self.base_url + path, method=method, headers=headers,
                                         data=json.dumps(payload).encode("utf-8") if payload is not None else None)
        try:
            with urllib.request.urlopen(request, timeout=timeout) as response:
                body = response.read()
        except urllib.error.HTTPError as error:
            body = error.read()
            message = body.decode("utf-8", "replace")[:300]
            try:
                parsed = json.loads(body)
                message = parsed.get("message") or parsed.get("error") or message
            except ValueError:
                pass
            raise ApiError(message, error.code) from None
        except urllib.error.URLError as error:
            raise ApiError(f"Licensing server unreachable: {error.reason}") from None
        if not body:
            return None
        parsed = json.loads(body.decode("utf-8"))
        if isinstance(parsed, dict) and parsed.get("success") is False:
            raise ApiError(parsed.get("message") or "Request rejected.")
        return parsed.get("data", parsed) if isinstance(parsed, dict) else parsed

    # -- auth -----------------------------------------------------------------
    def login(self, username: str, password: str) -> dict:
        data = self._request("/api/auth/login", "POST",
                             {"username": username, "password": password}, auth=False) or {}
        self.access_token = data.get("accessToken") or data.get("token") or ""
        self.refresh_token = data.get("refreshToken") or ""
        self.username = username
        if not self.access_token:
            raise ApiError("The server did not return an access token.")
        return data

    def health(self) -> bool:
        try:
            self._request("/api/version", auth=False, timeout=3.0)
            return True
        except ApiError:
            return False

    # -- licences -------------------------------------------------------------
    def licenses(self, key: str = "", status: int | None = None,
                 page: int = 1, page_size: int = 100) -> dict:
        query = {"Page": page, "PageSize": page_size}
        if key:
            query["LicenseKey"] = key
        if status is not None:
            query["Status"] = status
        return self._request("/api/licenses?" + urllib.parse.urlencode(query)) or {}

    def license(self, key: str) -> dict:
        return self._request("/api/licenses/" + urllib.parse.quote(key)) or {}

    def generate(self, months: int = 0, days: int = 0, hours: int = 0,
                 minutes: int = 0, notes: str = "") -> dict:
        return self._request("/api/licenses", "POST", {
            "ValidMonths": months, "ValidDays": days,
            "ValidHours": hours, "ValidMinutes": minutes, "Notes": notes,
        }) or {}

    def extend(self, key: str, new_expiration: str) -> dict:
        return self._request("/api/licenses/extend", "POST",
                             {"LicenseKey": key, "NewExpirationDate": new_expiration}) or {}

    def revoke(self, key: str) -> dict:
        return self._request("/api/licenses/revoke", "POST", {"LicenseKey": key}) or {}

    # -- audit ----------------------------------------------------------------
    def audit(self, user: str = "", action: str = "", page: int = 1, page_size: int = 100) -> dict:
        query = {"Page": page, "PageSize": page_size}
        if user:
            query["User"] = user
        if action:
            query["Action"] = action
        return self._request("/api/audit?" + urllib.parse.urlencode(query)) or {}
