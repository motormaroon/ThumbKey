#define AppExe "..\ThumbKey.exe"
#define AppVersion GetStringFileInfo(AppExe, "ProductVersion")
[Setup]
AppId={{91E3F702-82D8-4C4D-AB12-736A9E042DC7}
AppName=ThumbKey
AppVersion={#AppVersion}
VersionInfoVersion={#AppVersion}
DefaultDirName={localappdata}\Programs\ThumbKey
DisableDirPage=auto
DisableProgramGroupPage=yes
DisableReadyPage=yes
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.15063
OutputDir=..\dist
OutputBaseFilename=ThumbKey-Setup-{#AppVersion}
SetupIconFile=..\ThumbKey.ico
UninstallDisplayIcon={app}\ThumbKey.exe
WizardStyle=modern
Compression=lzma2
SolidCompression=yes
LicenseFile=..\LICENSE
UsePreviousTasks=no
CloseApplications=no
[Tasks]
Name: startup; Description: "Start ThumbKey when I sign in"; Flags: unchecked
[Files]
Source: "..\ThumbKey.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\README.md"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\LICENSE"; DestDir: "{app}"; Flags: ignoreversion
[Icons]
Name: "{userprograms}\ThumbKey"; Filename: "{app}\ThumbKey.exe"
[Registry]
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "ThumbKey"; ValueData: """{app}\ThumbKey.exe"" --startup"; Tasks: startup
[Run]
Filename: "{app}\ThumbKey.exe"; Description: "Start ThumbKey"; Flags: nowait postinstall skipifsilent
Filename: "{app}\ThumbKey.exe"; Flags: nowait runhidden; Check: IsUpdateLaunch
[Code]
function IsUpdateLaunch(): Boolean;
var I: Integer;
begin
  Result := False;
  for I := 1 to ParamCount do
    if CompareText(ParamStr(I), '/THUMBKEYUPDATE') = 0 then Result := True;
end;
procedure CloseRunningCopy();
var
  ResultCode: Integer;
begin
  if FileExists(ExpandConstant('{app}\ThumbKey.exe')) then
    Exec(ExpandConstant('{app}\ThumbKey.exe'), '--exit', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
end;
function PrepareToInstall(var NeedsRestart: Boolean): String;
begin
  CloseRunningCopy();
  Result := '';
end;
function InitializeUninstall(): Boolean;
begin
  CloseRunningCopy();
  Result := True;
end;
procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  Value: String;
begin
  if CurUninstallStep = usPostUninstall then
    if RegQueryStringValue(HKCU, 'Software\Microsoft\Windows\CurrentVersion\Run', 'ThumbKey', Value) then
      if Lowercase(Value) = Lowercase('"' + ExpandConstant('{app}\ThumbKey.exe') + '" --startup') then
        RegDeleteValue(HKCU, 'Software\Microsoft\Windows\CurrentVersion\Run', 'ThumbKey');
end;
