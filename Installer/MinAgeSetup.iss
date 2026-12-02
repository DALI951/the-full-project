; =============================================================================
; MinAge — Age of Empires Cinema Edition — FitGirl-Style Repack Setup Script
; Features:
;   * LZMA2 Ultra64 Solid Compression (tiny single-file Windows installer)
;   * Custom Medieval Castle Artwork & Town Center App Icon
;   * Signature Looped Orchestral Installer Music + Live Mute/Unmute Toggle
;   * Desktop & Start Menu Shortcuts + Clean Windows Uninstaller
; =============================================================================

#define MyAppName "MinAge"
#define MyAppTitle "MinAge — Age of Empires Cinema Edition"
#define MyAppVersion "1.0.0"
#define MyAppPublisher "MinAge Studios"
#define MyAppURL "https://github.com/DALI951/the-full-project"
#define MyAppExeName "MinAge.exe"

[Setup]
AppId={{8E4C7A92-4F61-4B8E-9D1C-5E7B2A901F4A}
AppName={#MyAppTitle}
AppVersion={#MyAppVersion}
AppVerName={#MyAppTitle} v{#MyAppVersion}
AppPublisher={#MyAppPublisher}
AppPublisherURL={#MyAppURL}
AppSupportURL={#MyAppURL}
AppUpdatesURL={#MyAppURL}/releases
DefaultDirName={autopf}\{#MyAppName}
DefaultGroupName={#MyAppTitle}
AllowNoIcons=yes
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog
OutputDir=..\Builds\Installer
OutputBaseFilename=MinAge_Setup
SetupIconFile=assets\minage_icon.ico
WizardStyle=modern
WizardImageFile=assets\wizard_side.bmp
WizardSmallImageFile=assets\wizard_small.bmp
WizardImageStretch=yes
Compression=lzma2/ultra64
SolidCompression=yes
LZMANumFastBytes=273
LZMADictionarySize=65536
UninstallDisplayIcon={app}\{#MyAppExeName}
UninstallDisplayName={#MyAppTitle}
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
DisableProgramGroupPage=yes

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"

[Files]
; Installer background orchestral music (extracted only to temp during setup!)
Source: "assets\setup_music.wav"; Flags: dontcopy
; Complete Windows x64 Game Build (excluding debug symbols & temp test folder)
Source: "..\Builds\Win64\*"; DestDir: "{app}"; Excludes: "*_BurstDebugInformation_DoNotShip\*,*_BackUpThisFolder_ButDontShipItWithYourGame\*,Tools\*"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{group}\{#MyAppTitle}"; Filename: "{app}\{#MyAppExeName}"; IconFilename: "{app}\{#MyAppExeName}"
Name: "{group}\Uninstall {#MyAppName}"; Filename: "{uninstallexe}"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "Launch {#MyAppTitle}"; Flags: nowait postinstall skipifsilent

[Code]
const
  SND_ASYNC    = $0001;
  SND_NODEFAULT= $0002;
  SND_LOOP     = $0008;
  SND_FILENAME = $00020000;

function PlaySoundW(pszSound: string; hmod: THandle; fdwSound: DWORD): Boolean;
  external 'PlaySoundW@winmm.dll stdcall';

var
  MusicButton: TNewButton;
  MusicPlaying: Boolean;
  MusicFilePath: string;

procedure ToggleMusicClick(Sender: TObject);
begin
  if MusicPlaying then
  begin
    PlaySoundW('', 0, 0);
    MusicPlaying := False;
    MusicButton.Caption := 'Music: OFF';
  end
  else
  begin
    if FileExists(MusicFilePath) then
    begin
      PlaySoundW(MusicFilePath, 0, SND_ASYNC or SND_LOOP or SND_FILENAME or SND_NODEFAULT);
      MusicPlaying := True;
      MusicButton.Caption := 'Music: ON';
    end;
  end;
end;

procedure InitializeWizard();
begin
  WizardForm.WelcomeLabel1.Caption := 'Welcome to MinAge Setup';
  WizardForm.WelcomeLabel2.Caption :=
    'Age of Empires Cinema Edition v{#MyAppVersion}' + #13#10 + #13#10 +
    'Includes:' + #13#10 +
    '  * 60 FPS Optimized Golden-Valley Medieval World & Water' + #13#10 +
    '  * Direct Resource Gathering + Buildable Houses (+10 Pop)' + #13#10 +
    '  * Rigged Animated Wildlife, Building Collapse & Combat FX' + #13#10 +
    '  * Full Orchestral Soundtrack & Mirror LAN/Online Multiplayer' + #13#10 + #13#10 +
    'Click Next to choose your install folder and begin unpacking.';

  ExtractTemporaryFile('setup_music.wav');
  MusicFilePath := ExpandConstant('{tmp}\setup_music.wav');
  MusicPlaying := False;

  MusicButton := TNewButton.Create(WizardForm);
  MusicButton.Parent := WizardForm;
  MusicButton.Left := ScaleX(16);
  MusicButton.Top := WizardForm.CancelButton.Top;
  MusicButton.Width := ScaleX(96);
  MusicButton.Height := WizardForm.CancelButton.Height;
  MusicButton.Caption := 'Music: ON';
  MusicButton.OnClick := @ToggleMusicClick;

  if FileExists(MusicFilePath) then
  begin
    PlaySoundW(MusicFilePath, 0, SND_ASYNC or SND_LOOP or SND_FILENAME or SND_NODEFAULT);
    MusicPlaying := True;
  end;
end;

procedure DeinitializeSetup();
begin
  if MusicPlaying then
    PlaySoundW('', 0, 0);
end;
