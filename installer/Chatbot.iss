; ================================================================================
;  Chatbot kurulum betigi (Inno Setup)
;
;  En kolayi: repo kokunden  powershell -ExecutionPolicy Bypass -File installer\kurulum-olustur.ps1
;  Elle:
;    dotnet publish src/Chatbot.WinForms -c Release -r win-x64 --self-contained false -o publish/Chatbot
;    ISCC.exe installer\Chatbot.iss
;  Cikti: installer\Output\Chatbot-Kurulum-1.0.0.exe
;
;  Gereksinim (yoksa indirilip sessizce kurulur; olmazsa kurulum hata verip durur):
;    - .NET 10 Desktop Runtime (x64)
;    - Microsoft Edge WebView2 Runtime (sohbet alani; Windows 11'de ve guncel Windows 10'da zaten kurulu)
;  Kaldirinca: program klasoru silinir; %LocalAppData%\Chatbot (sohbetler, sifreli API anahtari, loglar) KALIR,
;  yeniden kurulunca sohbetler geri gelir.
; ================================================================================

#define UygulamaAdi "Chatbot"
#define GorunenAd "Chatbot"
#define UygulamaSurumu "1.0.0"
#define Yayinci "Ali İstanbullu"
#define ExeAdi "Chatbot.exe"
#define YayinKlasoru "..\publish\Chatbot"

#define RuntimeUrl "https://aka.ms/dotnet/10.0/windowsdesktop-runtime-win-x64.exe"
#define RuntimeDosyasi "windowsdesktop-runtime-win-x64.exe"
; Microsoft'un "Evergreen Bootstrapper"i: guncel WebView2 Runtime'i indirip kurar.
#define WebView2Url "https://go.microsoft.com/fwlink/p/?LinkId=2124703"
#define WebView2Dosyasi "MicrosoftEdgeWebview2Setup.exe"
#define WebView2Kimligi "{F3017226-FE2A-4295-8BDF-00C3A9A7E4C5}"

[Setup]
AppId={{B9AF2363-1456-423C-85D7-EE31D00161D0}
AppName={#GorunenAd}
AppVersion={#UygulamaSurumu}
AppPublisher={#Yayinci}
DefaultDirName={autopf}\{#UygulamaAdi}
DefaultGroupName={#GorunenAd}
PrivilegesRequired=admin
; x64 Windows 10/11. Arm64 Windows reddedilir: orada x64 .NET "dotnet\x64" klasorune kurulur, test edilmedi.
ArchitecturesAllowed=x64compatible and not arm64
; .NET 10 Windows 7/8.1'i desteklemez; diger projelerle ayni alt sinir (Windows 10 2004).
MinVersion=10.0.19041
ArchitecturesInstallIn64BitMode=x64compatible
OutputDir=Output
OutputBaseFilename={#UygulamaAdi}-Kurulum-{#UygulamaSurumu}
SetupIconFile=..\assets\chatbot.ico
UninstallDisplayIcon={app}\{#ExeAdi}
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
CloseApplications=yes

[Languages]
Name: "turkish"; MessagesFile: "compiler:Languages\Turkish.isl"

[Tasks]
Name: "masaustu"; Description: "Masaüstüne kısayol oluştur"; GroupDescription: "Kısayollar:"
Name: "baslatmenusu"; Description: "Başlat menüsüne kısayol oluştur"; GroupDescription: "Kısayollar:"

[Files]
Source: "{#YayinKlasoru}\*"; DestDir: "{app}"; Excludes: "*.pdb"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autodesktop}\{#GorunenAd}"; Filename: "{app}\{#ExeAdi}"; Tasks: masaustu
Name: "{group}\{#GorunenAd}"; Filename: "{app}\{#ExeAdi}"; Tasks: baslatmenusu
Name: "{group}\{#GorunenAd} Kaldır"; Filename: "{uninstallexe}"; Tasks: baslatmenusu

[UninstallDelete]
; Program klasoru TAMAMEN silinir. %LocalAppData%\Chatbot (sohbetler, anahtar, loglar) bilerek SILINMEZ.
Type: filesandordirs; Name: "{app}"

[Run]
Filename: "{app}\{#ExeAdi}"; Description: "Chatbot'u başlat"; Flags: nowait postinstall skipifsilent

[Code]
var
  IndirmeSayfasi: TDownloadWizardPage;   // indirilen dosya {tmp}'ye gelir, kurulum bitince silinir

procedure InitializeWizard;
begin
  IndirmeSayfasi := CreateDownloadPage('Gerekli dosyalar indiriliyor',
    'Chatbot için gerekli bileşenler (.NET 10 Desktop Runtime / WebView2) indiriliyor, lütfen bekleyin.', nil);
end;

// .NET 10 Desktop Runtime (x64) kurulu mu? Microsoft'un kurdugu klasorde 10.x surumu aranir.
function RuntimeKuruluMu: Boolean;
var
  Bulunan: TFindRec;
begin
  Result := FindFirst(ExpandConstant('{commonpf64}\dotnet\shared\Microsoft.WindowsDesktop.App\10.*'), Bulunan);
  if Result then
    FindClose(Bulunan);
end;

// WebView2 Runtime kurulu mu? Microsoft'un belgeledigi kayit defteri anahtarlari: makine geneli (64 bit Windows'ta
// WOW6432Node) ya da kullanici bazli; "pv" (surum) dolu ve 0.0.0.0 degilse kurulu.
function WebView2KuruluMu: Boolean;
var
  Surum: String;
begin
  Result :=
    (RegQueryStringValue(HKLM32, 'SOFTWARE\Microsoft\EdgeUpdate\Clients\{#WebView2Kimligi}', 'pv', Surum)
      and (Surum <> '') and (Surum <> '0.0.0.0'))
    or (RegQueryStringValue(HKCU, 'Software\Microsoft\EdgeUpdate\Clients\{#WebView2Kimligi}', 'pv', Surum)
      and (Surum <> '') and (Surum <> '0.0.0.0'));
end;

// Indirilen kurulum programini sessizce calistirir. Basarisizsa False ve hata mesaji.
// 0 = basarili, 3010/1641 = basarili ama yeniden baslatma gerekli, 1638 = daha yeni surumu zaten kurulu.
function SessizKur(Dosya, Ad, Parametreler: String; var Hata: String): Boolean;
var
  Sayfa: TOutputMarqueeProgressWizardPage;
  CikisKodu: Integer;
begin
  Result := False;
  Sayfa := CreateOutputMarqueeProgressPage(Ad + ' kuruluyor', 'Bu birkaç dakika sürebilir, lütfen bekleyin.');
  Sayfa.Show;
  try
    Sayfa.Animate;
    if not Exec(ExpandConstant('{tmp}\') + Dosya, Parametreler, '', SW_HIDE, ewWaitUntilTerminated, CikisKodu) then
    begin
      Hata := Ad + ' kurulum programı çalıştırılamadı: ' + SysErrorMessage(CikisKodu);
      Exit;
    end;
    if (CikisKodu <> 0) and (CikisKodu <> 3010) and (CikisKodu <> 1641) and (CikisKodu <> 1638) then
    begin
      Hata := Ad + ' kurulumu başarısız oldu (çıkış kodu ' + IntToStr(CikisKodu) + ').';
      Exit;
    end;
    Result := True;
  finally
    Sayfa.Hide;
  end;
end;

// "Kur" dugmesine basilinca: eksik bilesenler indirilir ve sessizce kurulur. Hata olursa kurulum ilerlemez.
function NextButtonClick(CurPageID: Integer): Boolean;
var
  Hata: String;
  RuntimeGerekli, WebView2Gerekli: Boolean;
begin
  Result := True;
  if CurPageID <> wpReady then
    Exit;
  RuntimeGerekli := not RuntimeKuruluMu;
  WebView2Gerekli := not WebView2KuruluMu;
  if not RuntimeGerekli and not WebView2Gerekli then
    Exit;

  IndirmeSayfasi.Clear;
  if RuntimeGerekli then
    IndirmeSayfasi.Add('{#RuntimeUrl}', '{#RuntimeDosyasi}', '');
  if WebView2Gerekli then
    IndirmeSayfasi.Add('{#WebView2Url}', '{#WebView2Dosyasi}', '');
  IndirmeSayfasi.Show;
  try
    try
      IndirmeSayfasi.Download;
    except
      if not IndirmeSayfasi.AbortedByUser then
        SuppressibleMsgBox('Gerekli bileşenler indirilemedi. İnternet bağlantınızı kontrol edip tekrar deneyin.' + #13#10#13#10 +
          AddPeriod(GetExceptionMessage), mbCriticalError, MB_OK, IDOK);
      Result := False;
      Exit;
    end;
  finally
    IndirmeSayfasi.Hide;
  end;

  if RuntimeGerekli and (not SessizKur('{#RuntimeDosyasi}', '.NET 10 Desktop Runtime', '/install /quiet /norestart', Hata)
                         or not RuntimeKuruluMu) then
  begin
    if Hata = '' then Hata := '.NET 10 Desktop Runtime kuruldu görünüyor ama bulunamadı.';
    SuppressibleMsgBox(Hata + #13#10#13#10 + 'Chatbot kurulamadı.', mbCriticalError, MB_OK, IDOK);
    Result := False;
    Exit;
  end;

  if WebView2Gerekli and (not SessizKur('{#WebView2Dosyasi}', 'WebView2 Runtime', '/silent /install', Hata)
                          or not WebView2KuruluMu) then
  begin
    if Hata = '' then Hata := 'WebView2 Runtime kuruldu görünüyor ama bulunamadı.';
    SuppressibleMsgBox(Hata + #13#10#13#10 + 'Chatbot kurulamadı.', mbCriticalError, MB_OK, IDOK);
    Result := False;
  end;
end;
