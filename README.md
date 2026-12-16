# Chatbot: Gemini ile Sohbet Botu

[![CI](https://github.com/Ali-Istanbullu/YMH219-Chatbot/actions/workflows/ci.yml/badge.svg)](https://github.com/Ali-Istanbullu/YMH219-Chatbot/actions/workflows/ci.yml)

<p align="center"><img src="assets/chatbot.png" width="96" alt="Chatbot ikonu"></p>

Google **Gemini** büyük dil modeliyle sohbet eden Windows Forms uygulaması. Mesaj, `HttpClient` ile **asenkron** bir
POST isteğiyle gönderilir. Cevap `System.Text.Json` ile çözülür ve **kelime kelime** (akışla) ekrana gelir.
Konuşma geçmişi bir koleksiyonda tutulur ve her istekte bağlam olarak gönderilir; bot önceki mesajları hatırlar.
Sohbet mantığı `ChatServisi` sınıfındadır. **YMH219 Nesne Tabanlı Programlama**, Ek Ödev 9.

**Ali İstanbullu, 250542019**

## Ekran Görüntüleri

| Sohbet (rol: Ders asistanı) | Servise ulaşılamadığında |
|---|---|
| ![Sohbet](docs/screenshots/sohbet.png) | ![İnternet yokken hata mesajı](docs/screenshots/hata.png) |

## Özellikler

- **Sohbet:** mesaj yazılır, **Enter** ile gönderilir (alt satır: Shift+Enter).
  - Botun cevabı yazılırken parça parça görünür.
  - Cevap Markdown olarak biçimlenir: kalın yazı, liste, tablo, kod bloğu.
  - Cevap gelirken düğme **■ Durdur** olur (Esc de durdurur). O ana kadar gelen kısım kaydedilir.
- **Bağlam (hafıza):** her istekte rol talimatı, o sohbetin geçmişi ve yeni soru birlikte gönderilir.
  - Bot önceki mesajları hatırlar ("Benim adım Ali" → "Adım ne?" → "Ali").
  - Geçmiş dosyaya yazılır; uygulama kapatılıp açılınca sohbet kaldığı yerden devam eder.
  - Çok uzun sohbetlerde (60.000 karakteri geçince) en eski mesajlar modele gönderilmez ama ekranda kalır.
- **Birden fazla sohbet:** soldaki listede.
  - **Yeni sohbet** (Ctrl+N), **Yeniden adlandır** (F2), **Sil** (Delete, onay sorar).
  - Başlık, ilk sorudan otomatik oluşur.
  - En son kullanılan sohbet en üsttedir.
- **Rol / sistem talimatı:** hazır roller ya da **özel talimat**.
  - Hazır roller: Genel asistan, Ders asistanı (Nesne Tabanlı Programlama), Çevirmen, Kod yardımcısı (C#).
  - Rol her sohbete ayrı kaydedilir.
- **Model seçme:** liste, API anahtarıyla kullanılabilen Gemini modellerinden gelir (varsayılan
  `gemini-3.5-flash-lite`). Liste alınamazsa bilinen modeller gösterilir.
- **Geçmişi temizle:** sohbetin mesajları silinir, bot önceki mesajları artık hatırlamaz (onay sorar).
- **Görünüm:** sohbet alanı Windows'un açık/koyu temasına uyar. Durum çubuğunda karakter sayacı var
  (mesaj en fazla 8.000 karakter).
- **Hatalar uygulamayı kapatmaz.** Her biri ne olduğunu ve ne yapılacağını Türkçe söyler:

| Durum | Uygulama ne yapıyor |
|---|---|
| Boş ya da 8.000 karakterden uzun mesaj | Durum çubuğunda uyarı; istek gönderilmez |
| İnternet yok / sunucuya bağlanılamadı | "Yapay zekâ servisine bağlanılamadı. İnternet bağlantınızı kontrol edin". Mesaj kutuda kalır, tekrar gönderilebilir |
| API anahtarı yok ya da geçersiz | Anahtar penceresi sebebiyle açılır |
| Ücretsiz kota doldu (429) | Tekrar denemez; bir dakika sonra (sürerse yarın) denemeyi söyler |
| Model çok yoğun (503) / 5xx | 2 kez daha dener (1 sn, 2 sn bekleyerek); sürerse başka model seçmeyi önerir |
| Cevap gelmiyor | İlk cevap için 30 sn, cevap akarken iki parça arasında 60 sn beklenir; sonra zaman aşımı mesajı |
| Seçilen model yok (404) | Listeden başka model seçmeyi söyler |
| Güvenlik filtresi engelledi | Mesajı farklı yazmayı söyler |
| Sohbet dosyası bozuk | Yedeğini alır (`<id>.bozuk-<zaman>.json`), diğer sohbetlerle devam eder |

Bir hata olursa o mesaj geçmişe yazılmaz: ekrandaki balonlar kalkar, yazdığınız mesaj kutuya geri gelir.

## Model Seçimi: Google Gemini (bulut API)

Föy, yerel model (Ollama) ya da bulut API kullanmaya izin veriyor. **Gemini API** seçildi:

- Ücretsiz kotası var.
- Kurulum ve büyük model indirmesi gerektirmez; cevap hızı bilgisayara bağlı değildir.

Kullanılan uçlar:

| İş | İstek |
|---|---|
| Sohbet (akış) | `POST https://generativelanguage.googleapis.com/v1beta/models/{model}:streamGenerateContent?alt=sse` |
| Model listesi | `GET .../v1beta/models` |
| Anahtar denetimi | `GET .../v1beta/models?pageSize=1` (kota harcamaz) |

İstek gövdesi: `systemInstruction` (rol) ve `contents` (geçmiş: `user` / `model` sırasıyla). Cevap SSE
(`data: {...}`) olaylarıyla parça parça gelir.

**API anahtarı:**

- [Google AI Studio](https://aistudio.google.com/apikey)'da Google hesabıyla ücretsiz alınır. İlk açılışta uygulama
  anahtarı ister, Google'a denetletir; geçersizse kaydetmez.
- Anahtar **koda ve repoya yazılmaz.** `%LocalAppData%\Chatbot\anahtar.dat` dosyasında, Windows **DPAPI** ile o
  Windows kullanıcısına özel şifreli saklanır. Dosya başka bilgisayara kopyalansa da çözülemez.
- İstek adresinde değil, `x-goog-api-key` başlığında gider. Loga yazılmaz.
- Dosya silinirse uygulama anahtarı yeniden ister. Değiştirmek için **🔑 API anahtarı** düğmesi.

## Kurulum

[Releases](https://github.com/Ali-Istanbullu/YMH219-Chatbot/releases) sayfasından `Chatbot-Kurulum-1.0.0.exe`
indirilip çalıştırılır. Eksik bileşen varsa kurulum onu indirip sessizce kurar; inmez ya da kurulamazsa kurulum hata
verip durur.

| Gereksinim | Kurulum ne yapıyor |
|---|---|
| Windows 10 (2004 ve sonrası) / 11, x64 | Daha eski Windows ve Arm64'te kurulum başlamaz |
| .NET 10 Desktop Runtime (x64) | Yoksa indirip kurar |
| Microsoft Edge WebView2 Runtime (sohbet alanı) | Yoksa indirip kurar (Windows 11'de ve güncel Windows 10'da zaten var) |
| İnternet ve Gemini API anahtarı | Sohbet için gerekir; anahtar ilk açılışta istenir |

Kaldırınca program klasörü silinir. `%LocalAppData%\Chatbot` (sohbetler, şifreli anahtar, loglar) kalır; yeniden
kurulunca sohbetler geri gelir. Tamamen silmek için o klasör elle silinebilir.

### Kaynak koddan

Windows x64, .NET SDK 10.0.401:

```powershell
dotnet test Chatbot.slnx
dotnet run --project src/Chatbot.WinForms -c Release
```

Kurulum dosyası için: `installer\kurulum-olustur.ps1` (Inno Setup gerekir).

## Mimari

Clean Architecture; bağımlılık hep içe doğru (WinForms → Presentation/Infrastructure → Application → Domain).

```
src/Chatbot.Domain          Paketsiz çekirdek: Sohbet (geçmiş listesi, otomatik başlık), Mesaj, sınırlar, hazır roller
src/Chatbot.Application     ChatServisi (bağlam + akış + kayıt); CQRS + MediatR: MesajGonderKomutu (akışlı),
                            YeniSohbetKomutu, SohbetlerSorgusu...; FluentValidation hattı; dış dünya arayüzleri
                            (ILlmIstemcisi, ISohbetDeposu, IAnahtarKasasi, ISaat)
src/Chatbot.Infrastructure  Gemini (HttpClient + SSE akış + yeniden deneme), JSON sohbet dosyaları, DPAPI anahtar kasası,
                            Serilog
src/Chatbot.Presentation    MVP: AnaSunucu ekranın davranışını yönetir, formu sadece IAnaGorunum olarak bilir;
                            MesajBicimleyici (Markdown → güvenli HTML)
src/Chatbot.WinForms        Chatbot.exe: pasif görünüm (AnaForm + WebView2 sohbet sayfası), anahtar penceresi,
                            genel hata yakalayıcı, DI (sadece Program.cs)
tests/...                   Birim, smoke, performans testleri
installer/                  Inno Setup betiği ve kurulum oluşturma betiği
.github/workflows           CI (her push'ta derle + test), Release (v* etiketiyle kurulum dosyası)
```

**Hata yaklaşımı:**

- Beklenen hatalar (ağ, zaman aşımı, kota, anahtar, dosya) oluştukları yerde **türleriyle** yakalanır ve adlandırılmış
  hatalara çevrilir (`SohbetHatasi`, `DepoHatasi`, `DogrulamaHatasi`). Ekranda Türkçe gösterilir ve loglanır.
- Kodda `catch (Exception)` yoktur.
- Beklenmeyen hata (bug) yakalanmaz: Debug'da debugger hatanın satırında durur, Release'te genel yakalayıcı loglar ve
  tek bir genel mesaj gösterir.

**Güvenlik:** modelin cevabı dışarıdan gelen içerik sayılır.

- Markdown'daki ham HTML işlenmez (`<script>` metin olarak görünür).
- Bağlantılar sadece `http`/`https`/`mailto` olabilir; resim yüklenmez.
- Sohbet sayfasında Content-Security-Policy var; sayfa içinde hiçbir yere gidilmez, bağlantılar varsayılan tarayıcıda
  açılır.
- WebView2 geliştirici araçları ve F5 sadece Debug derlemesinde açık.

## Testler

| Proje | Ne test ediliyor | Sayı |
|---|---|---|
| `Chatbot.UnitTests` | Domain kuralları; `ChatServisi` (bağlam, akış, durdurma, hatada geçmişin değişmemesi); doğrulama ve işleyiciler (gerçek MediatR hattı, sahte servisler); Gemini istek biçimi, akış, hata kodları, yeniden deneme ve zaman aşımları (sahte HTTP sunucusu); sohbet dosyaları (geçici klasörde); DPAPI kasası (Windows); `AnaSunucu` (sahte görünümle); Markdown'da HTML/script/bağlantı engeli | 93 |
| `Chatbot.SmokeTests` | Gerçek DI kayıtları, gerçek DPAPI, exe açılıp kapanıyor mu (WebView2 dahil; anahtar loga yazılmıyor mu), gerçek Gemini cevabı | 4 |
| `Chatbot.PerformanceTests` | 100 sohbet × 40 mesajı açılışta okuma, kaydetme, uzun Markdown'ı HTML'e çevirme, 1000 mesajdan bağlam, akış olayı çözme | 4 |

Gerçek Gemini testi sadece `GEMINI_TEST_ANAHTARI` ortam değişkeni (CI'da GitHub sırrı) varsa çalışır, yoksa atlanır.

Ölçümler (16.12.2026, Linux geliştirme kapsayıcısı, 2 çekirdek; iki çalıştırma):

| Ölçüm | Sonuç | Eşik |
|---|---|---|
| Açılışta 100 sohbet × 40 mesajı okuma | 59-116 ms | 600 ms |
| 42 mesajlık sohbeti kaydetme | 1,1-6,2 ms | 50 ms |
| 4,4 KB Markdown → HTML (akışta her parçada) | 0,8-1,4 ms | 7 ms |
| 1000 mesajlık geçmişten bağlam | 0,011 ms | 0,1 ms |
| Tek akış olayını çözme | 17-27 µs | 150 µs |

## Teknolojiler

C# / .NET 10, Windows Forms, Microsoft Edge WebView2. NuGet paketleri:

- MediatR 15.0.0, FluentValidation 12.2.0
- Microsoft.Extensions.Http 10.0.15 ve Microsoft.Extensions.Http.Resilience 10.11.1 (yeniden deneme, zaman aşımı)
- Microsoft.Extensions.DependencyInjection / Logging 10.0.15
- System.Security.Cryptography.ProtectedData 10.0.15 (DPAPI)
- Markdig 1.6.0 (Markdown → HTML), Microsoft.Web.WebView2 1.0.4402.50
- Serilog 4.4.2, Serilog.Extensions.Logging 10.0.0, Serilog.Sinks.File 7.0.0
- MSTest 4.0.2

`HttpClient`, `async/await`, `IAsyncEnumerable`, `System.Text.Json` .NET'in kendisinden. Kurulum Inno Setup, CI/CD
GitHub Actions.

## Kod Sözlüğü

| Kod | Anlamı |
|---|---|
| `Sohbet`, `Mesaj`, `MesajRolu` | Bir sohbet (başlık, rol talimatı, model, mesaj geçmişi listesi); tek mesaj; kim yazdı (Kullanici/Bot) |
| `SohbetKurallari` | Sınırlar: mesaj 8.000, başlık 80, talimat 4.000 karakter |
| `HazirRol`, `HazirRoller` | Listeden seçilen bot rolleri |
| `ChatServisi` | Sohbet mantığı: bağlamı kurar, cevabı akışla verir, bitince soru + cevabı kaydeder |
| `MesajGonderKomutu` | Akışlı MediatR isteği (`IStreamRequest<string>`): cevap parça parça döner |
| `DogrulamaDavranisi`, `AkisDogrulamaDavranisi` | MediatR hattı: geçersiz istek işleyiciye (servise) hiç gitmez |
| `ILlmIstemcisi` / `GeminiIstemcisi` | Modelle konuşur (akış, model listesi, anahtar denetimi); hataları `SohbetHatasi` türlerine çevirir |
| `GeminiCevapCozucu` | Akış olaylarını, model listesini ve hata gövdelerini çözer |
| `GeciciHata` | Hangi hatada yeniden denenir (ağ, zaman aşımı, 408, 5xx; 429 ve 4xx değil) |
| `ISohbetDeposu` / `JsonSohbetDeposu` | Sohbet dosyaları: güvenli yazma, bozuk dosya yedeği |
| `IAnahtarKasasi` / `DpapiAnahtarKasasi` | API anahtarı: Windows DPAPI ile şifreli dosya |
| `AnaSunucu`, `IAnaGorunum`, `AnaForm` | MVP: davranış, görünüm arayüzü, pencere |
| `MesajBicimleyici` | Bot cevabı Markdown → güvenli HTML; kullanıcı mesajı düz metin |
| `SohbetHatasi`, `DepoHatasi`, `DogrulamaHatasi` | Beklenen hatalar; mesajları kullanıcıya aynen gösterilir |
| `GenelHataYakalayici` | Beklenmeyen hatalar (bug): Debug'da debugger durur, Release'te log + tek mesaj |

## Sınırlamalar

- **İnternet ve Gemini API anahtarı gerekir.** Ücretsiz kotanın dakika ve gün sınırları modele göre değişir; dolunca
  uygulama bunu söyler.
- Google'ın şartlarına göre ücretsiz kullanımda gönderilen içerik ürün geliştirmede kullanılabilir. Kişisel ya da
  gizli bilgi yazmayın.
- Model yanlış ya da uydurma cevap verebilir; önemli bilgileri doğrulayın.
- Çok uzun sohbetlerde en eski mesajlar bağlama girmez (60.000 karakter sınırı); bot onları hatırlamaz.
- Sadece metin; dosya/resim gönderme yok.
- Sadece Windows 10 (2004+) / 11 x64. Kurulum dosyası imzasız: SmartScreen uyarısında "Ek bilgi → Yine de çalıştır".
- Mesajlar ve cevaplar loga yazılmaz (sadece model, parça sayısı, süre, hata türü). Loglar
  `%LocalAppData%\Chatbot\logs` altında, 1 MB × 5 dosya.

## Lisans

[MIT](LICENSE) © 2026 Ali İstanbullu. Cevaplar Google Gemini API'sinden gelir.
