; How to Vibe Coder (Unity Windows x64 Standalone) — Inno Setup 6 Script
; Compile via Development/Release/build_installer.py after exporting the Windows player.

#define MyAppName "How to Vibe Coder"
#define MyAppVersion "1.0.0"
#define MyAppPublisher "EntropicStudio"
#define MyAppExeName "HowToVibeCoder.exe"
#define MyBuildSource "..\Builds\SteamStaging\Current\content"
#if FileExists(MyBuildSource + "\steam_appid.txt")
  #error Do not distribute a development Steam AppID
#endif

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
OutputDir=..\Builds\Installer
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

[InstallDelete]
; Pre-staging installers copied the development override next to the executable.
Type: files; Name: "{app}\steam_appid.txt"; Check: IsLegacyTestAppId

[Files]
Source: "{#MyBuildSource}\{#MyAppExeName}"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#MyBuildSource}\*"; DestDir: "{app}"; Excludes: "{#MyAppExeName},steam_appid.txt,*_BurstDebugInformation_DoNotShip,*_BackUpThisFolder_ButDontShipItWithYourGame,*.pdb"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "HowToVibeCoder.ico"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\{#MyAppName}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; WorkingDir: "{app}"; IconFilename: "{app}\HowToVibeCoder.ico"
Name: "{autoprograms}\{#MyAppName}\{cm:UninstallProgram}"; Filename: "{uninstallexe}"; IconFilename: "{app}\HowToVibeCoder.ico"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; WorkingDir: "{app}"; IconFilename: "{app}\HowToVibeCoder.ico"; Tasks: desktopicon

[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "{cm:LaunchProgram,{#StringChange(MyAppName, '&', '&&')}}"; WorkingDir: "{app}"; Flags: nowait postinstall skipifsilent

[Code]
function IsLegacyTestAppId: Boolean;
var
  Value: AnsiString;
  AppIdFile: String;
begin
  Result := False;
  if not FileExists(ExpandConstant('{app}\{#MyAppExeName}')) then Exit;
  if not FileExists(ExpandConstant('{app}\HowToVibeCoder_Data\app.info')) then Exit;
  AppIdFile := ExpandConstant('{app}\steam_appid.txt');
  if LoadStringFromFile(AppIdFile, Value) then
    Result := Trim(String(Value)) = '480';
end;
