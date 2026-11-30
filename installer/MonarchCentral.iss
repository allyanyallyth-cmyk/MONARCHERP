#ifndef SourceDir
  #define SourceDir "Release\\Payload"
#endif
#ifndef OutputDir
  #define OutputDir "Release\\Installer"
#endif

[Setup]
AppId={{A70A6F8B-0A5B-45A5-9DBA-9C07F23A09D4}
AppName=MONARCH ERP Central Desktop Preview
AppVersion=0.1.0-preview
AppPublisher=MONARCH ERP
DefaultDirName={autopf}\\MONARCH ERP Central Desktop Preview
DefaultGroupName=MONARCH ERP Central Desktop Preview
OutputDir={#OutputDir}
OutputBaseFilename=MONARCH-Central-Desktop-Setup
ArchitecturesInstallIn64BitMode=x64
ArchitecturesAllowed=x64
PrivilegesRequired=admin
Compression=lzma2
SolidCompression=yes
WizardStyle=modern

[Files]
Source: "{#SourceDir}\\*"; DestDir: "{app}"; Flags: recursesubdirs ignoreversion

[Icons]
Name: "{group}\\MONARCH ERP Central Desktop Preview"; Filename: "{app}\\Monarch.Desktop.Central.exe"
Name: "{autodesktop}\\MONARCH ERP Central Desktop Preview"; Filename: "{app}\\Monarch.Desktop.Central.exe"; Tasks: desktopicon

[Tasks]
Name: "desktopicon"; Description: "Create a desktop shortcut"; GroupDescription: "Additional shortcuts:"

[Run]
Filename: "{app}\\Monarch.Desktop.Central.exe"; Description: "Launch MONARCH ERP Central Desktop Preview"; Flags: postinstall nowait skipifsilent
