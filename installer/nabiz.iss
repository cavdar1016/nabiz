; NabizSetup.exe üretir. build.ps1 çağırır; tek başına: ISCC.exe installer\nabiz.iss
; Kullanıcı hesabına kurar, yönetici izni istemez. Taşınabilir sürümle aynı exe'yi kurar.

#define Exe "..\Nabiz_portable.exe"
#define FullVersion GetVersionNumbersString(Exe)
#define Version Copy(FullVersion, 1, RPos(".", FullVersion) - 1)
#define Guid "8E0B6C1D-5C0F-4B57-9B0E-3F2A7D6C41A9"

[Setup]
AppId={{{#Guid}}
AppName=Nabız
AppVersion={#Version}
AppVerName=Nabız {#Version}
AppPublisher=cavdar1016
AppPublisherURL=https://github.com/cavdar1016/nabiz
VersionInfoVersion={#FullVersion}
MinVersion=10.0.14393
PrivilegesRequired=lowest
DefaultDirName={autopf}\Nabiz
DisableProgramGroupPage=yes
UninstallDisplayIcon={app}\Nabiz.exe
SetupIconFile=..\src\nabiz.ico
WizardStyle=modern
Compression=lzma2/max
SolidCompression=yes
OutputDir=..
OutputBaseFilename=NabizSetup
; Çalışan kopyayı aşağıda kendimiz kapatıyoruz: taşınabilir kopya başka klasörde olabilir.
CloseApplications=no

[Languages]
; Adlar settings.json'daki Language değeriyle aynı olmalı.
Name: "tr"; MessagesFile: "compiler:Languages\Turkish.isl"
Name: "en"; MessagesFile: "compiler:Default.isl"

[CustomMessages]
tr.Startup=Windows ile başlat
en.Startup=Start with Windows
tr.DeleteSettings=Nabız ayarların da silinsin mi?
en.DeleteSettings=Delete your Nabız settings as well?

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; Flags: unchecked
; Güncellemede sorulmaz; o seçim artık uygulamanın ayarlarındadır. Zaten açıksa işaretli gelir.
Name: "startup"; Description: "{cm:Startup}"; Check: FirstInstall and HadAutostart
Name: "startupnew"; Description: "{cm:Startup}"; Flags: unchecked; Check: FirstInstall and not HadAutostart

[Files]
Source: "{#Exe}"; DestDir: "{app}"; DestName: "Nabiz.exe"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\Nabız"; Filename: "{app}\Nabiz.exe"
Name: "{autodesktop}\Nabız"; Filename: "{app}\Nabiz.exe"; Tasks: desktopicon

[Registry]
; src\Autostart.cs ile aynı kayıt.
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "Nabiz"; ValueData: """{app}\Nabiz.exe"""; Tasks: startup startupnew

[Run]
Filename: "{app}\Nabiz.exe"; Description: "{cm:LaunchProgram,Nabız}"; Flags: nowait postinstall skipifsilent

[Code]
const
  RunKey = 'Software\Microsoft\Windows\CurrentVersion\Run';
  UninstallKey = 'Software\Microsoft\Windows\CurrentVersion\Uninstall\{{#Guid}}_is1';

var
  IsFirstInstall: Boolean;
  AutostartExe: String; { kurulumdan önce Windows ile başlayan kopya }

function ReadAutostart: String;
begin
  if not RegQueryStringValue(HKCU, RunKey, 'Nabiz', Result) then Result := '';
  Result := RemoveQuotes(Result);
end;

function InitializeSetup: Boolean;
begin
  IsFirstInstall := not RegKeyExists(HKCU, UninstallKey);
  AutostartExe := ReadAutostart;
  Result := True;
end;

function FirstInstall: Boolean;
begin
  Result := IsFirstInstall;
end;

function HadAutostart: Boolean;
begin
  Result := AutostartExe <> '';
end;

{ Tek kopya kuralı yüzünden eski kopya açık kalırsa yenisi başlamaz. Ayarlar değiştikçe kaydedildiği için kayıp olmaz. }
procedure CloseNabiz;
var
  Taskkill: String;
  Code: Integer;
begin
  Taskkill := ExpandConstant('{sys}\taskkill.exe');
  Exec(Taskkill, '/f /im Nabiz.exe', '', SW_HIDE, ewWaitUntilTerminated, Code);
  { Yıldız: "Nabiz_portable (1).exe" gibi indirilmiş kopyalar }
  Exec(Taskkill, '/f /fi "IMAGENAME eq Nabiz_portable*"', '', SW_HIDE, ewWaitUntilTerminated, Code);
  Sleep(500);
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
begin
  CloseNabiz;
  Result := '';
end;

{ İlk kurulumda taşınabilir kopyanın ayarlarını devral; yoksa kurulumda seçilen dille başlat. }
procedure CurStepChanged(CurStep: TSetupStep);
var
  Target, Old: String;
begin
  if CurStep <> ssPostInstall then Exit;
  Target := ExpandConstant('{app}\settings.json');
  if FileExists(Target) then Exit;
  Old := '';
  if AutostartExe <> '' then Old := ExtractFilePath(AutostartExe) + 'settings.json';
  if (Old <> '') and FileExists(Old) then
    CopyFile(Old, Target, True)
  else
    SaveStringToFile(Target, '{"Language":"' + ActiveLanguage + '"}', False);
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
begin
  if CurUninstallStep = usUninstall then
  begin
    CloseNabiz;
    { Kayıt taşınabilir bir kopyayı gösteriyorsa ona dokunma. }
    if CompareText(ReadAutostart, ExpandConstant('{app}\Nabiz.exe')) = 0 then
      RegDeleteValue(HKCU, RunKey, 'Nabiz');
    if SuppressibleMsgBox(CustomMessage('DeleteSettings'), mbConfirmation, MB_YESNO or MB_DEFBUTTON2, IDNO) = IDYES then
    begin
      DeleteFile(ExpandConstant('{app}\settings.json'));
      DeleteFile(ExpandConstant('{app}\settings.json.bozuk'));
    end;
  end;
end;
