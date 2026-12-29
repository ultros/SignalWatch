; Build through Publish.ps1 so setup only contains the fresh win-x64 payload.
[Setup]
AppId={{AF477911-22BC-46F4-BFA9-91A29A08A2F8}
AppName={#ProductName}
AppVersion={#ProductVersion}
AppPublisher={#Publisher}
AppMutex=Local\SignalWatch.Desktop
VersionInfoCompany={#Publisher}
VersionInfoProductName={#ProductName}
VersionInfoVersion={#ProductVersion}.0
VersionInfoDescription={#ProductName} installer
DefaultDirName={localappdata}\Programs\{#ProductName}
DefaultGroupName={#ProductName}
UninstallDisplayIcon={app}\SignalWatch.exe
PrivilegesRequired=lowest
MinVersion=10.0.17763
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
SetupIconFile=..\SignalWatch.ico
LicenseFile=..\artifacts\publish\LICENSE
WizardStyle=modern dynamic
WizardImageFile=..\artifacts\wizard.bmp
WizardSmallImageFile=..\artifacts\wizard-small.png
DisableWelcomePage=no
DisableProgramGroupPage=yes
AllowNoIcons=yes
Compression=lzma2/ultra64
SolidCompression=yes
RestartApplications=no
CloseApplications=no
OutputDir=..\artifacts\installer

[Messages]
WelcomeLabel2=This installs [name/ver] for your Windows account. Setup includes .NET and uses the Microsoft Edge WebView2 Runtime.%n%nNews and settings stay in a separate local database. New libraries are encrypted. For an older library, enable encryption in Settings. Weekly online registration is optional. Uninstalling leaves your data in place. Stop registration in Settings before uninstalling to request deletion.
SetupAppRunningError=Please exit %1 from the Windows notification area before installing this update.%n%nClick OK to try again or Cancel to leave Setup.
UninstallAppRunningError=Please exit %1 from the Windows notification area before uninstalling.%n%nClick OK to try again or Cancel to leave Uninstall.

[Tasks]
Name: "desktopicon"; Description: "Create a desktop shortcut"; Flags: unchecked
Name: "dothost"; Description: "Use the installed Microsoft .NET host for shortcuts (recommended)"; Check: HasDotNet

[InstallDelete]
; Retire only known binaries from the previous SQLite provider.
Type: files; Name: "{app}\e_sqlite3.dll"; Check: LegacyProvider('e_sqlite3.dll', 'B7385D722C83FB52142A00477A726723745916D22A555711EE89834C1111FB2E')
Type: files; Name: "{app}\SQLitePCLRaw.provider.e_sqlite3.dll"; Check: LegacyProvider('SQLitePCLRaw.provider.e_sqlite3.dll', '369EA2A63067CA06328774191E0E6DC604AEC8621D09B7F7C283FBBCAF533265')

[Files]
Source: "..\artifacts\publish\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs

[Icons]
Name: "{group}\{#ProductName}"; Filename: "{app}\SignalWatch.exe"; WorkingDir: "{app}"; Tasks: not dothost
Name: "{userdesktop}\{#ProductName}"; Filename: "{app}\SignalWatch.exe"; WorkingDir: "{app}"; Tasks: desktopicon and not dothost
Name: "{group}\{#ProductName}"; Filename: "{commonpf64}\dotnet\dotnet.exe"; Parameters: """{app}\SignalWatch.dll"" --desktop"; WorkingDir: "{app}"; IconFilename: "{app}\SignalWatch.exe"; Flags: runminimized; Tasks: dothost
Name: "{userdesktop}\{#ProductName}"; Filename: "{commonpf64}\dotnet\dotnet.exe"; Parameters: """{app}\SignalWatch.dll"" --desktop"; WorkingDir: "{app}"; IconFilename: "{app}\SignalWatch.exe"; Flags: runminimized; Tasks: desktopicon and dothost

[Run]
Filename: "{app}\SignalWatch.exe"; Description: "Launch {#ProductName}"; WorkingDir: "{app}"; Flags: postinstall skipifsilent nowait unchecked; Tasks: not dothost
Filename: "{commonpf64}\dotnet\dotnet.exe"; Parameters: """{app}\SignalWatch.dll"" --desktop"; Description: "Launch {#ProductName}"; WorkingDir: "{app}"; Flags: postinstall skipifsilent nowait runminimized unchecked; Tasks: dothost

[Code]
const
  WebViewKey = 'Software\Microsoft\EdgeUpdate\Clients\{F3017226-FE2A-4295-8BDF-00C3A9A7E4C5}';

function LegacyProvider(FileName, Digest: String): Boolean;
var
  Path: String;
begin
  Result := False;
  Path := ExpandConstant('{app}\') + FileName;
  if FileExists(ExpandConstant('{app}\SignalWatch.dll')) and FileExists(Path) then
    Result := CompareText(GetSHA256OfFile(Path), Digest) = 0;
end;

function HasDotNet: Boolean;
begin
  Result := FileExists(ExpandConstant('{commonpf64}\dotnet\dotnet.exe'));
end;

function HasWebView(Root: Integer): Boolean;
var
  Version: String;
begin
  Result := RegQueryStringValue(Root, WebViewKey, 'pv', Version) and
            (Version <> '') and (Version <> '0.0.0.0');
end;

function InitializeSetup: Boolean;
begin
  Result := HasWebView(HKLM32) or HasWebView(HKCU32);
  if not Result then
    SuppressibleMsgBox('Install the Microsoft Edge WebView2 Evergreen Runtime and run Setup again.' + #13#10#13#10 +
      'https://developer.microsoft.com/microsoft-edge/webview2/',
      mbError, MB_OK, IDOK);
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  RunKey, Value: String;
begin
  if CurUninstallStep = usUninstall then
  begin
    RunKey := 'Software\Microsoft\Windows\CurrentVersion\Run';
    if RegQueryStringValue(HKCU, RunKey, 'SignalWatch', Value) then
    begin
      Value := Lowercase(Value);
      if (Pos(Lowercase(ExpandConstant('"{app}\SignalWatch.exe"')), Value) > 0) or
         (Pos(Lowercase(ExpandConstant('"{app}\SignalWatch.dll"')), Value) > 0) then
        RegDeleteValue(HKCU, RunKey, 'SignalWatch');
    end;
  end;
end;
