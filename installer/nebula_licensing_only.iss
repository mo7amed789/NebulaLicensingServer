; Nebula Licensing Server - standalone installer (licensing only)
;
; Use this on a machine that only runs licence issuance/validation; the combined
; Nebula-Suite-Setup also carries the media platform.
;
; Build:
;   dotnet publish NebulaLicensingServer.csproj -c Release -r win-x64 ^
;     --self-contained true -p:PublishSingleFile=true -p:PublishReadyToRun=false ^
;     -o ..\publish\licensing
;   "C:\Program Files (x86)\Inno Setup 6\ISCC.exe" packaging\nebula_licensing_only.iss

#define AppName "Nebula Licensing Server"
#define AppVersion "1.0.0"
#define LicDir "..\publish\licensing"

[Setup]
AppId={{D9A5E4C2-71B8-4E33-8F0A-2C6B3E9D5147}
AppName={#AppName}
AppVersion={#AppVersion}
AppVerName={#AppName} {#AppVersion}
AppPublisher=Mohamed
AppPublisherURL=https://github.com/mo7amed789/NebulaLicensingServer
AppSupportURL=https://github.com/mo7amed789/NebulaLicensingServer
DefaultDirName={localappdata}\Nebula Licensing
DefaultGroupName={#AppName}
DisableProgramGroupPage=yes
; Per-user install: licensing.db, Keys\private.pem and the logs live next to the
; exe and must be writable without elevation.
PrivilegesRequired=lowest
ArchitecturesInstallIn64BitMode=x64compatible
ArchitecturesAllowed=x64compatible
WizardStyle=modern
Compression=lzma2/max
SolidCompression=yes
OutputDir=..\installers
OutputBaseFilename=Nebula-Licensing-Setup-{#AppVersion}
SetupIconFile=..\NepulaServer\app.ico
UninstallDisplayIcon={app}\NebulaLicensingServer.exe
UninstallDisplayName={#AppName}
AllowNoIcons=yes

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"
Name: "arabic"; MessagesFile: "compiler:Languages\Arabic.isl"

[Tasks]
Name: "desktopicon"; Description: "Create a desktop shortcut for the dashboard"; GroupDescription: "{cm:AdditionalIcons}"; Flags: checkedonce
Name: "autostart"; Description: "Start the licensing server with Windows (hidden window)"; Flags: checkedonce

[Files]
Source: "{#LicDir}\NebulaLicensingServer.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#LicDir}\*.dll"; DestDir: "{app}"; Flags: ignoreversion skipifsourcedoesntexist
Source: "{#LicDir}\*.json"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#LicDir}\wwwroot\*"; DestDir: "{app}\wwwroot"; Flags: ignoreversion recursesubdirs createallsubdirs skipifsourcedoesntexist
Source: "start-licensing-hidden.vbs"; DestDir: "{app}"; Flags: ignoreversion
Source: "nebula_licensing_bootstrap.ps1"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{group}\Nebula Dashboard"; Filename: "http://localhost:5244/"; IconFilename: "{app}\NebulaLicensingServer.exe"
Name: "{group}\Start licensing server"; Filename: "wscript.exe"; Parameters: """{app}\start-licensing-hidden.vbs"""; WorkingDir: "{app}"
Name: "{group}\FIRST-RUN (admin password)"; Filename: "{app}\FIRST-RUN.txt"
Name: "{group}\{cm:UninstallProgram,{#AppName}}"; Filename: "{uninstallexe}"
Name: "{autodesktop}\Nebula Dashboard"; Filename: "http://localhost:5244/"; IconFilename: "{app}\NebulaLicensingServer.exe"; Tasks: desktopicon

[Registry]
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "NebulaLicensing"; ValueData: """wscript.exe"" ""{app}\start-licensing-hidden.vbs"""; Flags: uninsdeletevalue; Tasks: autostart

[Run]
Filename: "powershell.exe"; Parameters: "-NoProfile -ExecutionPolicy Bypass -File ""{app}\nebula_licensing_bootstrap.ps1"" -TargetDir ""{app}"""; StatusMsg: "Generating the JWT secret and the first admin password..."; Flags: runhidden waituntilterminated
Filename: "wscript.exe"; Parameters: """{app}\start-licensing-hidden.vbs"""; Description: "Start the licensing server now"; Flags: nowait postinstall skipifsilent
Filename: "{app}\FIRST-RUN.txt"; Description: "Open the admin password sheet"; Flags: shellexec nowait postinstall skipifsilent

[UninstallDelete]
; licensing.db and Keys\private.pem are kept on purpose: deleting the key would
; invalidate every licence this server has issued.
Type: filesandordirs; Name: "{app}\logs"
