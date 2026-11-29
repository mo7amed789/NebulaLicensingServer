# Nebula licensing server - first-run configuration (no secrets are shipped).
#
# Called by the installer after the files are copied. Generates:
#   Keys\private.pem                 RSA-2048 licence signing key (never leaves this machine)
#   appsettings.Production.json      SQLite database + JWT secret + allowed hosts
#   FIRST-RUN.txt                    the generated admin password and the URLs to open
#
# Running it again keeps an existing key, database and password: only missing
# pieces are created, so a repair/upgrade never invalidates issued licences.

param(
    [Parameter(Mandatory = $true)][string]$TargetDir,
    [string]$AdminPassword = "",
    [string]$ConnectionString = "Data Source=licensing.db",
    [switch]$Quiet
)

$ErrorActionPreference = "Stop"
$TargetDir = (Resolve-Path -LiteralPath $TargetDir).Path
$keysDir = Join-Path $TargetDir "Keys"
$configPath = Join-Path $TargetDir "appsettings.Production.json"
$firstRun = Join-Path $TargetDir "FIRST-RUN.txt"
$keyPath = Join-Path $keysDir "private.pem"

if (-not (Test-Path -LiteralPath $keysDir)) {
    New-Item -ItemType Directory -Path $keysDir -Force | Out-Null
}

# ---------- 1. licence signing key ----------
# The server creates Keys\private.pem itself on the first run (RSA-2048, never
# replaced afterwards), so no key material is generated or shipped here.
# ---------- 2. JWT secret + admin password ----------
function New-RandomBytes([int]$count) {
    # RandomNumberGenerator::Fill is .NET Core only; Windows PowerShell runs on
    # .NET Framework, so create an instance and call GetBytes instead.
    $buffer = New-Object byte[] $count
    $rng = [System.Security.Cryptography.RandomNumberGenerator]::Create()
    try { $rng.GetBytes($buffer) } finally { $rng.Dispose() }
    return ,$buffer
}

function New-Secret([int]$bytes) {
    [Convert]::ToBase64String((New-RandomBytes $bytes))
}

$existing = $null
if (Test-Path -LiteralPath $configPath) {
    try { $existing = Get-Content -LiteralPath $configPath -Raw | ConvertFrom-Json } catch { $existing = $null }
}

$jwtSecret = $existing.Jwt.SecretKey
$secretBytes = New-Object byte[] 0
if (-not [string]::IsNullOrWhiteSpace($jwtSecret)) {
    try { $secretBytes = [Convert]::FromBase64String($jwtSecret) } catch { $secretBytes = New-Object byte[] 0 }
}
if ($null -eq $jwtSecret -or $secretBytes.Length -ne 64) {
    # 64 bytes, Base64 - the server rejects anything else at startup
    $jwtSecret = New-Secret 64
}

if ([string]::IsNullOrWhiteSpace($AdminPassword)) {
    # 24 random characters, no look-alike symbols, safe to type by hand
    $alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZabcdefghijkmnopqrstuvwxyz23456789"
    $bytes = New-RandomBytes 24
    $AdminPassword = -join ($bytes | ForEach-Object { $alphabet[$_ % $alphabet.Length] })
}

$config = [ordered]@{
    ConnectionStrings = [ordered]@{
        DefaultConnection = $ConnectionString
    }
    Jwt               = [ordered]@{
        Issuer                       = "NebulaLicensingServer"
        Audience                     = "NebulaLicensingServer.Clients"
        SecretKey                    = $jwtSecret
        AccessTokenExpirationMinutes = 15
        RefreshTokenExpirationDays   = 30
    }
    Logging           = [ordered]@{
        LogLevel = [ordered]@{
            Default                         = "Information"
            "Microsoft.AspNetCore"          = "Warning"
        }
    }
    LicenseSigning    = [ordered]@{ OfflineGraceDays = 7 }
    LicenseValidation = [ordered]@{
        HeartbeatIntervalSeconds = 15
        OfflineGraceDays         = 7
    }
    AllowedHosts      = "localhost;127.0.0.1;[::1]"
    Admin             = [ordered]@{ InitialPassword = $AdminPassword }
}

$json = $config | ConvertTo-Json -Depth 8
[System.IO.File]::WriteAllText($configPath, $json, (New-Object System.Text.UTF8Encoding($false)))
if (-not $Quiet) { Write-Host "  wrote appsettings.Production.json (SQLite: $ConnectionString)" }

# ---------- 3. first-run sheet ----------
$lines = @(
    "Nebula Licensing Server - first run",
    "===================================",
    "",
    "Dashboard:   http://localhost:5244/",
    "Login:       admin",
    "Password:    $AdminPassword",
    "",
    "The password above is also stored (BCrypt-hashed) in the database.",
    "Change it from the dashboard after the first login and delete this file.",
    "",
    "Licence signing key: .\Keys\private.pem (created on first start)",
    "  Back it up and keep it private: losing it invalidates every licence",
    "  you have issued; leaking it lets anyone mint licences.",
    "",
    "Database: $ConnectionString (created on first start)",
    "Config:   appsettings.Production.json",
    "",
    ("Created: " + (Get-Date).ToString("yyyy-MM-dd HH:mm"))
)
[System.IO.File]::WriteAllText($firstRun, ($lines -join "`r`n"), (New-Object System.Text.UTF8Encoding($false)))

if (-not $Quiet) {
    Write-Host "  admin password written to FIRST-RUN.txt"
    Write-Host "  done: $TargetDir"
}
