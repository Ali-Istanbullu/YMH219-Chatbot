using System.Diagnostics;
using Chatbot.Application.Anahtar;
using Chatbot.Application.Llm;
using Chatbot.Application.Ortak;
using Chatbot.Domain.Sohbetler;
using Chatbot.Infrastructure.Ayarlar;
using Chatbot.Presentation;
using Chatbot.WinForms.Formlar;
using Microsoft.Extensions.DependencyInjection;
using Serilog.Core;
using ChatbotProgram = Chatbot.WinForms.Program;

namespace Chatbot.SmokeTests;

[TestClass]
[TestCategory("Smoke")]
public sealed class UygulamaSmokeTestleri
{
    private const string AnahtarDegiskeni = "GEMINI_TEST_ANAHTARI";

    private string klasor = null!;

    [TestInitialize]
    public void Hazirla()
    {
        klasor = Path.Combine(Path.GetTempPath(), "chatbot-smoke-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(klasor);
    }

    // Exe kapandiktan sonra WebView2'nin tarayici surecleri birkac saniye daha WebView2 klasorundeki dosyalari tutabilir:
    // 10 sn boyunca tekrar denenir; yine silinemezse gecici klasor birakilir (Windows temizler), test bozulmaz.
    [TestCleanup]
    public void Temizle()
    {
        for (int deneme = 0; Directory.Exists(klasor); deneme++)
        {
            try
            {
                Directory.Delete(klasor, recursive: true);
            }
            catch (Exception hata) when (hata is IOException or UnauthorizedAccessException)
            {
                if (deneme == 20)
                {
                    TestContext.WriteLine($"Gecici klasor silinemedi, birakildi: {klasor} ({hata.Message})");
                    return;
                }
                Thread.Sleep(500);
            }
        }
    }

    public TestContext TestContext { get; set; } = null!;

    private ServiceProvider Servisler() => ChatbotProgram.ServisleriKur(new UygulamaYollari(klasor), Logger.None);

    // Chatbot.exe'deki GERCEK DI kayitlari eksiksiz mi (ValidateOnBuild), pencere ve sunucu olusuyor mu?
    [TestMethod]
    public void DI_GercekKayitlarlaKurulur()
    {
        using ServiceProvider servisler = Servisler();

        Assert.IsNotNull(servisler.GetRequiredService<AnaSunucu>());
        Assert.AreSame(servisler.GetRequiredService<AnaForm>(), servisler.GetRequiredService<IAnaGorunum>());
    }

    // Gercek DPAPI: anahtar sifreli yazilir, yeni container'da (yeni acilis) cozulur.
    [TestMethod]
    public async Task GercekDpapi_AnahtarSifreliSaklanir()
    {
        using (ServiceProvider ilk = Servisler())
        {
            await ilk.GetRequiredService<IAnahtarKasasi>().KaydetAsync("AIza-smoke-test", default);
        }
        using ServiceProvider ikinci = Servisler();

        Assert.AreEqual("AIza-smoke-test", await ikinci.GetRequiredService<IAnahtarKasasi>().OkuAsync(default));
    }

    // Exe acilir (WebView2 dahil), pencere gelir, kapat denince duzgun (0 koduyla) kapanir; log yazilir.
    // Acilista anahtar penceresi cikmasin diye gecici klasore sahte bir anahtar konur (servis reddeder, uygulama
    // yine acilir: bilinen modeller gosterilir).
    [TestMethod]
    public async Task Exe_AcilirVeDuzgunKapanir()
    {
        string exe = Path.Combine(AppContext.BaseDirectory, "Chatbot.exe");
        if (!File.Exists(exe))
        {
            Assert.Inconclusive($"Exe bulunamadi: {exe}");
        }
        using (ServiceProvider servisler = Servisler())
        {
            await servisler.GetRequiredService<IAnahtarKasasi>().KaydetAsync("AIza-smoke-sahte", default);
        }

        var bilgi = new ProcessStartInfo(exe) { UseShellExecute = false };
        bilgi.Environment[ChatbotProgram.VeriKlasoruDegiskeni] = klasor;
        using Process surec = Process.Start(bilgi)!;
        try
        {
            var sayac = Stopwatch.StartNew();
            while (surec.MainWindowHandle == IntPtr.Zero && !surec.HasExited && sayac.ElapsedMilliseconds < 20000)
            {
                Thread.Sleep(100);
                surec.Refresh();
            }
            Assert.IsFalse(surec.HasExited, $"Chatbot acilir acilmaz kapandi. Log: {klasor}\\logs");
            Assert.AreNotEqual(IntPtr.Zero, surec.MainWindowHandle, "20 sn icinde pencere acilmadi.");
            Thread.Sleep(3000);   // WebView2 ve ilk yukleme bitsin

            surec.CloseMainWindow();
            Assert.IsTrue(surec.WaitForExit(15000), "Kapat denince 15 sn icinde kapanmadi.");
            Assert.AreEqual(0, surec.ExitCode);
        }
        finally
        {
            if (!surec.HasExited)
            {
                surec.Kill();
            }
        }
        string log = File.ReadAllText(Directory.GetFiles(Path.Combine(klasor, "logs")).Single());
        StringAssert.Contains(log, "acildi");
        StringAssert.Contains(log, "kapandi");
        Assert.DoesNotContain("Yakalanmamis hata", log);
        Assert.DoesNotContain("AIza-smoke-sahte", log);   // anahtar loga yazilmaz
    }

    // Gercek Gemini: model listesi ve kisa bir cevap akisi. Anahtar sadece ortam degiskeninden.
    [TestMethod]
    public async Task GercekGemini_ModellerVeAkisliCevap()
    {
        string? anahtar = Environment.GetEnvironmentVariable(AnahtarDegiskeni);
        if (string.IsNullOrWhiteSpace(anahtar))
        {
            Assert.Inconclusive($"{AnahtarDegiskeni} ortam degiskeni yok; gercek Gemini denenmedi.");
            return;
        }
        using ServiceProvider servisler = Servisler();
        await servisler.GetRequiredService<IAnahtarKasasi>().KaydetAsync(anahtar, default);
        var llm = servisler.GetRequiredService<ILlmIstemcisi>();

        try
        {
            IReadOnlyList<string> modeller = await llm.ModelleriGetirAsync(default);
            Assert.IsNotEmpty(modeller);

            var istek = new LlmIstegi(llm.VarsayilanModel, "Sadece tek kelimeyle cevap ver.",
                [new Mesaj(MesajRolu.Kullanici, "Türkiye'nin başkenti neresi?", DateTimeOffset.Now)]);
            var cevap = new System.Text.StringBuilder();
            await foreach (string parca in llm.CevapAkisiAsync(istek, default))
            {
                cevap.Append(parca);
            }
            StringAssert.Contains(cevap.ToString(), "Ankara");
        }
        catch (SohbetHatasi hata) when (hata.Tur is SohbetHataTuru.KotaDoldu or SohbetHataTuru.SunucuMesgul
                                            or SohbetHataTuru.Cevrimdisi)
        {
            Assert.Inconclusive($"Gemini su an kullanilamiyor: {hata.Tur}");
        }
    }
}
