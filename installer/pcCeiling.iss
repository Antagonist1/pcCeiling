; pcCeiling kurulum dosyasi (Inno Setup 6). Elle derlenmez; tools\paketle.ps1 ISCC'yi bu dosyayla cagirir:
;   ISCC /DAppVer=0.12.1 /DSrc=<exe'nin klasoru> /O<cikti klasoru> installer\pcCeiling.iss
; AppId bir kez uretildi ve DEGISMEZ: degisirse Windows eski kurulumu ayri program sanir, guncelleme kaldirmadan ust uste kurar.
#ifndef AppVer
  #error AppVer verilmedi (/DAppVer=0.12.1)
#endif
#ifndef Src
  #define Src ".."
#endif

[Setup]
AppId={{61F9FDCE-735E-479D-8503-FE59329FCDC7}
AppName=pcCeiling
AppVersion={#AppVer}
AppVerName=pcCeiling {#AppVer}
AppPublisher=antagonist.g
AppPublisherURL=https://github.com/Antagonist1/pcCeiling
AppSupportURL=https://github.com/Antagonist1/pcCeiling/issues
AppUpdatesURL=https://github.com/Antagonist1/pcCeiling/releases
AppCopyright=(c) 2026 antagonist.g
VersionInfoVersion={#AppVer}.0
VersionInfoCompany=antagonist.g
VersionInfoDescription=pcCeiling kurulumu
DefaultDirName={autopf}\pcCeiling
DefaultGroupName=pcCeiling
DisableProgramGroupPage=yes
PrivilegesRequired=admin
ArchitecturesInstallIn64BitMode=x64compatible
SetupIconFile={#Src}\app.ico
UninstallDisplayIcon={app}\pcCeiling.exe
LicenseFile={#Src}\LICENSE
OutputBaseFilename=pcCeiling-{#AppVer}-setup
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
; Program acikken kurma ve kaldirma uyari verir (programin tek ornek kilidi)
AppMutex=Local\pcCeiling.SingleInstance

[Languages]
Name: "turkish"; MessagesFile: "compiler:Languages\Turkish.isl"
Name: "english"; MessagesFile: "compiler:Default.isl"

[CustomMessages]
turkish.DesktopIcon=Masaüstü kısayolu oluştur
english.DesktopIcon=Create a desktop shortcut
turkish.LaunchApp=pcCeiling'i başlat
english.LaunchApp=Start pcCeiling
turkish.KeepSettings=Ayarların ve profillerin silinsin mi?%n%nHayır dersen saklanır; pcCeiling'i yeniden kurunca yerinde bulursun.
english.KeepSettings=Delete your settings and profiles too?%n%nChoose No to keep them; they will be there if you install pcCeiling again.

[Tasks]
Name: "desktopicon"; Description: "{cm:DesktopIcon}"; Flags: unchecked

[Files]
Source: "{#Src}\pcCeiling.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#Src}\pcCeiling.exe.config"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#Src}\LICENSE"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{group}\pcCeiling"; Filename: "{app}\pcCeiling.exe"
Name: "{autodesktop}\pcCeiling"; Filename: "{app}\pcCeiling.exe"; Tasks: desktopicon

[Run]
; Kurucu yonetici; program yetkisiz acilsin (yonetici modu aciksa kendi gorevini kullanir)
Filename: "{app}\pcCeiling.exe"; Description: "{cm:LaunchApp}"; Flags: nowait postinstall skipifsilent runasoriginaluser

[UninstallRun]
; Programin koydugu her seyi geri alir: islemci tavani, ekran karti kilidi, Windows ile baslat kaydi, yonetici gorevi
Filename: "{app}\pcCeiling.exe"; Parameters: "--reset"; Flags: runhidden waituntilterminated; RunOnceId: "ResetLimits"

[Code]
// Ayar klasorunu silmek sorulur; varsayilan cevap Hayir. Sessiz kaldirmada hic sorulmaz, ayarlar kalir.
procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
begin
  if (CurUninstallStep = usPostUninstall) and not UninstallSilent then
    if MsgBox(ExpandConstant('{cm:KeepSettings}'), mbConfirmation, MB_YESNO or MB_DEFBUTTON2) = IDYES then
      DelTree(ExpandConstant('{userappdata}\pcCeiling'), True, True, True);
end;
