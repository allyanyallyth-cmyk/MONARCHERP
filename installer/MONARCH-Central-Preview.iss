# MONARCH ERP central desktop preview installer (NET 8)
#define AppName "MONARCH ERP Central Preview"
#define AppVersion "0.1.0-preview"
#define AppExe "Monarch.Desktop.Central.exe"

[Setup]
AppId={{A2B78104-7E92-4C5B-8B28-9C8F6C9A0F51}}
AppName={#AppName}
AppVersion={#AppVersion}
DefaultDirName={autopf}\MONARCH ERP Central Preview
DefaultGroupName={#AppName}
OutputDir=..\InstallerOutput
OutputBaseFilename=MONARCH-ERP-Central-Preview-Setup
ArchitecturesInstallIn64BitMode=x64
ArchitecturesAllowed=x64
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
PrivilegesRequired=admin
Uninstallable=yes

[Files]
Source: "..\Release\*"; DestDir: "{app}"; Flags: recursesubdirs createallsubdirs

[Icons]
Name: "{group}\MONARCH ERP Central Preview"; Filename: "{app}\{#AppExe}"
Name: "{autodesktop}\MONARCH ERP Central Preview"; Filename: "{app}\{#AppExe}"; Tasks: desktopicon

[Tasks]
Name: "desktopicon"; Description: "Create a desktop shortcut"; GroupDescription: "Additional icons:"; Flags: unchecked

[Run]
Filename: "{app}\{#AppExe}"; Description: "Launch MONARCH ERP"; Flags: postinstall skipifsilent

