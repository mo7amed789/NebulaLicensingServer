; Nebula Suite - self-contained installer for both servers
;   NebulaLicensingServer  licence issuance / activation / DRM dashboard (localhost only)
;   NebulaServer           media platform backend + desktop dashboard (LAN)
;
; Build:
;   "C:\Program Files (x86)\Inno Setup 6\ISCC.exe" packaging\nebula_suite.iss
;
; Both payloads are dotnet publish -c Release -r win-x64 --self-contained
; -p:PublishSingleFile=true output: the .NET 10 runtime is inside the exe, so the
; target machine needs nothing installed.

#define AppName "Nebula Suite"
#define AppVersion "1.0.0"
#define LicDir "..\publish\licensing"
#define MediaDir "..\publish\nepula"

[Setup]
AppId={{C41B77A0-2E8D-4F0B-9A63-5B7E1D9C4A22}
AppName={#AppName}
AppVersion={#AppVersion}
AppVerName={#AppName} {#AppVersion}
AppPublisher=Mohamed
AppPublisherURL=https://github.com/mo7amed789/NepulaServer
AppSupportURL=https://github.com/mo7amed789/NebulaLicensingServer
DefaultDirName={localappdata}\Nebula
DefaultGroupName={#AppName}
DisableProgramGroupPage=yes
; Per-user install: the licensing database, the signing key and the media library
; live beside the exes and must be writable without elevation.
PrivilegesRequired=lowest
ArchitecturesInstallIn64BitMode=x64compatible
ArchitecturesAllowed=x64compatible
WizardStyle=modern
Compression=lzma2/max
SolidCompression=yes
OutputDir=..\installers
OutputBaseFilename=Nebula-Suite-Setup-{#AppVersion}
SetupIconFile=..\NepulaServer\app.ico
UninstallDisplayIcon={app}\media\NebulaServer.exe
UninstallDisplayName={#AppName}
AllowNoIcons=yes
ExtraDiskSpaceRequired=0

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"
Name: "arabic"; MessagesFile: "compiler:Languages\Arabic.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: checkedonce
Name: "autostartmedia"; Description: "Start the media server with Windows"; GroupDescription: "Startup:"; Flags: checkedonce
Name: "autostartlic"; Description: "Start the licensing server with Windows (hidden window)"; GroupDescription: "Startup:"; Flags: unchecked

[Files]
; ---- licensing server ----
Source: "{#LicDir}\NebulaLicensingServer.exe"; DestDir: "{app}\licensing"; Flags: ignoreversion
Source: "{#LicDir}\*.dll"; DestDir: "{app}\licensing"; Flags: ignoreversion skipifsourcedoesntexist
Source: "{#LicDir}\*.json"; DestDir: "{app}\licensing"; Flags: ignoreversion
Source: "{#LicDir}\wwwroot\*"; DestDir: "{app}\licensing\wwwroot"; Flags: ignoreversion recursesubdirs createallsubdirs skipifsourcedoesntexist
Source: "start-licensing-hidden.vbs"; DestDir: "{app}\licensing"; Flags: ignoreversion
Source: "nebula_licensing_bootstrap.ps1"; DestDir: "{app}\licensing"; Flags: ignoreversion
; ---- media server ----
Source: "{#MediaDir}\*"; DestDir: "{app}\media"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{group}\Nebula Dashboard (licensing)"; Filename: "http://localhost:5244/"; IconFilename: "{app}\media\NebulaServer.exe"
Name: "{group}\Nebula Media Server"; Filename: "{app}\media\NebulaServer.exe"; WorkingDir: "{app}\media"
Name: "{group}\Licensing FIRST-RUN (admin password)"; Filename: "{app}\licensing\FIRST-RUN.txt"
Name: "{group}\{cm:UninstallProgram,{#AppName}}"; Filename: "{uninstallexe}"
Name: "{autodesktop}\Nebula Media Server"; Filename: "{app}\media\NebulaServer.exe"; WorkingDir: "{app}\media"; IconFilename: "{app}\media\NebulaServer.exe"; Tasks: desktopicon

[Registry]
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "NebulaMedia"; ValueData: """{app}\media\NebulaServer.exe"""; Flags: uninsdeletevalue; Tasks: autostartmedia
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "NebulaLicensing"; ValueData: """wscript.exe"" ""{app}\licensing\start-licensing-hidden.vbs"""; Flags: uninsdeletevalue; Tasks: autostartlic

[Run]
; Generate the JWT secret and the first admin password. Never overwrites an
; existing configuration, so a repair/upgrade keeps issued licences valid.
Filename: "powershell.exe"; Parameters: "-NoProfile -ExecutionPolicy Bypass -File ""{app}\licensing\nebula_licensing_bootstrap.ps1"" -TargetDir ""{app}\licensing"""; StatusMsg: "Configuring the licensing server..."; Flags: runhidden waituntilterminated
Filename: "wscript.exe"; Parameters: """{app}\licensing\start-licensing-hidden.vbs"""; Description: "Start the licensing server now"; Flags: nowait postinstall skipifsilent
Filename: "{app}\licensing\FIRST-RUN.txt"; Description: "Open the admin password sheet"; Flags: shellexec nowait postinstall skipifsilent unchecked
Filename: "{app}\media\NebulaServer.exe"; Description: "Start the media server now"; Flags: nowait postinstall skipifsilent

[UninstallDelete]
; Never delete licensing.db, Keys\private.pem, the media library or its logs:
; an uninstall must not destroy issued licences or downloaded media.
Type: filesandordirs; Name: "{app}\media\Python"
