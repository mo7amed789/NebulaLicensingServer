# Nebula Licensing — admin console (PySide6)

Desktop admin console for NebulaLicensingServer, styled with the same theme as
the Nebula client (`desktop-py`): white + black in the light theme, black + blue
in the dark one.

## Requirements

- Python 3.10+ with `PySide6` (`pip install PySide6-Essentials`)
- A running NebulaLicensingServer (see `docs/LOCAL_SETUP.md` for the SQLite setup)

## Run

```bat
python admin-py\main.py
```

Sign in with the seeded administrator. The console remembers nothing between
runs except the server URL field default; the JWT lives in memory only.

## What it does

| Page | Actions | Endpoint |
|---|---|---|
| Dashboard | Total / activated / not-activated / revoked counts, expiry within 30 days, five latest keys | `GET /api/licenses` |
| Licences | Search by key, filter by status, extend by 30/90/180/365 days, revoke, copy key | `GET /api/licenses`, `POST /api/licenses/extend`, `POST /api/licenses/revoke` |
| Generate | Validity in months/days/hours/minutes plus notes, shows and copies the new key | `POST /api/licenses` |
| Audit | Read-only audit trail with administrator/action filters | `GET /api/audit` |
| Settings | Server URL + connection test, dark mode, font size, sign out | `GET /api/version` |

`Ctrl+1` … `Ctrl+4` switch pages. The audit page reads the new JWT endpoint
`GET /api/audit` (added alongside the Razor dashboard view, which still works).

## Render check

```bat
python admin-py\tools\render_pages.py renders
```

Writes the login page plus dashboard, licences, generate and settings at 1180px,
a dark licences page and a 960px window. Licence fixtures are injected, so
nothing is issued or revoked. Do not use `QT_QPA_PLATFORM=offscreen` here: that
plugin reports no fonts on Windows and every glyph renders as a box.
