; How to Vibe Coder (Unity Windows x64 Standalone) — Inno Setup 6 Script
; Run right after WindowsBuildPipeline.BuildWindowsStandalone() exports ..\Builds\Win64\HowToVibeCoder.exe
; Build command:
;   "C:\Users\se-20\AppData\Local\Programs\Inno Setup 6\ISCC.exe" "C:\Users\se-20\.gemini\antigravity\scratch\HowToVibeCoder_Unity\BuildTools\HowToVibeCoder_Unity.iss"

#define MyAppName "How to Vibe Coder"
#define MyAppVersion "1.0.0"
#define MyAppPublisher "EntropicStudio"
#define MyAppExeName "HowToVibeCoder.exe"
#define MyBuildSource "..\Builds\Win64"

[Setup]
AppId={{7B4E2D91-98C4-4F19-A6E2-1998C0DE0001}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppVerName={#MyAppName} {#MyAppVersion}
AppPublisher={#MyAppPublisher}
DefaultDirName={autopf}\{#MyAppName}
DefaultGroupName={#MyAppName}
DisableProgramGroupPage=yes
AllowNoIcons=yes
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
OutputDir=C:\Users\se-20\OneDrive\Рабочий стол
OutputBaseFilename=HowToVibeCoder_Setup
SetupIconFile=HowToVibeCoder.ico
UninstallDisplayIcon={app}\HowToVibeCoder.ico
UninstallDisplayName={#MyAppName}
Compression=lzma2/max
SolidCompression=yes
LZMAUseSeparateProcess=yes
WizardStyle=modern
ShowLanguageDialog=auto
UsePreviousLanguage=no

[Languages]
Name: "russian"; MessagesFile: "compiler:Languages\Russian.isl"
Name: "english"; MessagesFile: "compiler:Default.isl"

[CustomMessages]
russian.UninstallProgram=Удалить {#MyAppName}
english.UninstallProgram=Uninstall {#MyAppName}

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"

[Files]
Source: "{#MyBuildSource}\{#MyAppExeName}"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#MyBuildSource}\*"; DestDir: "{app}"; Excludes: "{#MyAppExeName},*_BurstDebugInformation_DoNotShip,*_BackUpThisFolder_ButDontShipItWithYourGame,*.pdb"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "HowToVibeCoder.ico"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\{#MyAppName}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; WorkingDir: "{app}"; IconFilename: "{app}\HowToVibeCoder.ico"
Name: "{autoprograms}\{#MyAppName}\{cm:UninstallProgram}"; Filename: "{uninstallexe}"; IconFilename: "{app}\HowToVibeCoder.ico"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; WorkingDir: "{app}"; IconFilename: "{app}\HowToVibeCoder.ico"; Tasks: desktopicon

[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "{cm:LaunchProgram,{#StringChange(MyAppName, '&', '&&')}}"; WorkingDir: "{app}"; Flags: nowait postinstall skipifsilent
