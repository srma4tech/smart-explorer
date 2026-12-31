[Setup]
AppId={{8F4E2D1A-9B3C-4E7A-A123-5C6D7E8F9012}
AppName=Smart Explorer
AppVersion=1.0.0
AppPublisher=Sachin Sharma
DefaultDirName={autopf}\Smart Explorer
DefaultGroupName=Smart Explorer
DisableProgramGroupPage=yes
OutputDir=E:\Projects\SmartExplorer\installer
OutputBaseFilename=SmartExplorer-Setup
SetupIconFile=E:\Projects\SmartExplorer\SmartExplorer.App\Assets\app.ico
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
UninstallDisplayIcon={app}\SmartExplorer.App.exe

[Tasks]
Name: "desktopicon"; Description: "Create a desktop shortcut"; GroupDescription: "Additional icons:"

[Files]
Source: "E:\Projects\SmartExplorer\publish\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autoprograms}\Smart Explorer"; Filename: "{app}\SmartExplorer.App.exe"
Name: "{autodesktop}\Smart Explorer"; Filename: "{app}\SmartExplorer.App.exe"; Tasks: desktopicon

[Run]
Filename: "{app}\SmartExplorer.App.exe"; Description: "Launch Smart Explorer"; Flags: nowait postinstall skipifsilent