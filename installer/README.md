# Building the Nebula Suite installer

The suite ships **two** self-contained single-file apps (the .NET 10 runtime is
inside each exe, so the target machine needs nothing installed):

| Component | Source | URL after install |
| --- | --- | --- |
| Licensing server (licences, activation, DRM, admin dashboard) | this repo | https://localhost:7087/ → redirected from http://localhost:5244/ |
| Media platform (downloads, queue, images, dashboard, LAN clients) | `mo7amed789/NepulaServer` | http://localhost:5000/ |

## 1. Publish both apps

```powershell
dotnet publish NebulaLicensingServer.csproj -c Release -r win-x64 `
  --self-contained true -p:PublishSingleFile=true -p:PublishReadyToRun=false `
  -o ..\publish\licensing

# media platform
git clone https://github.com/mo7amed789/NepulaServer ..\NepulaServer
dotnet publish ..\NepulaServer\NebulaServer.csproj -c Release -r win-x64 `
  --self-contained true -p:PublishSingleFile=true -o ..\publish\nepula
```

`PublishReadyToRun=false` is deliberate: Crossgen2 fails on some assemblies and
the startup win is small for a locally hosted service.

## 2. Compile the installer

```powershell
& "C:\Program Files (x86)\Inno Setup 6\ISCC.exe" installer\nebula_suite.iss
```

Output: `installers\Nebula-Suite-Setup-<version>.exe` (per-user install in
`%LOCALAPPDATA%\Nebula`, no elevation).

## 3. What the installer does

1. Copies both payloads (`licensing\`, `media\`).
2. Runs `nebula_licensing_bootstrap.ps1`, which writes
   `licensing\appsettings.Production.json` with **SQLite** (`Data Source=licensing.db`),
   a fresh **Base64 64-byte** `Jwt:SecretKey` and a random 24-character
   `Admin:InitialPassword`, then puts the password in `FIRST-RUN.txt`.
   Re-running it never overwrites an existing secret or key.
3. The licensing server creates `Keys\private.pem` (RSA-3072) on its first start;
   an existing key is never replaced, so issued licences stay valid.
4. Optional start-with-Windows for either service.
5. **Uninstall keeps** `licensing.db`, `Keys\private.pem` and the media library.

## Production checklist after installing

- Open `licensing\FIRST-RUN.txt`, log in as `admin`, change the password, delete the file.
- Back up `licensing\Keys\private.pem`: lose it and every issued licence becomes
  unverifiable; leak it and anyone can mint licences.
- The licensing API listens on localhost only (5244 http, 7087 https) — it is an
  admin surface, not a public endpoint. Publish it through a reverse proxy if
  clients must activate over the internet.
- The media server binds `0.0.0.0:5000`; allow it through the firewall only on the
  networks you trust, and install FFmpeg if media conversion is needed.
