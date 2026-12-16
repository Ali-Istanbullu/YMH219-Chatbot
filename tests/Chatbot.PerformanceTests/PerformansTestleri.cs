using System.Diagnostics;
using System.Text;
using System.Text.Json;
using Chatbot.Application.Sohbetler;
using Chatbot.Domain.Sohbetler;
using Chatbot.Infrastructure.Ayarlar;
using Chatbot.Infrastructure.Gemini;
using Chatbot.Infrastructure.Sohbetler;
using Chatbot.Presentation.Bicim;
using Microsoft.Extensions.Logging.Abstractions;

namespace Chatbot.PerformanceTests;

[TestClass]
[TestCategory("Performance")]
public sealed class PerformansTestleri
{
    // Esikler: 16.12.2026 olcumu (Linux kapsayici, 2 cekirdek, iki calistirma) en kotu degerinin ~5-10 kati
    // (Windows/CI farki icin pay). Olculen: ilk okuma 59-116 ms, kaydetme 1,1-6,2 ms, Markdown 0,8-1,4 ms,
    // baglam 0,008-0,011 ms, akis olayi 17-27 µs.
    private const double EsikIlkOkumaMs = 600;
    private const double EsikKaydetMs = 50;
    private const double EsikMarkdownMs = 7;
    private const double EsikBaglamMs = 0.1;
    private const double EsikOlayMikrosaniye = 150;

    private static readonly DateTimeOffset T = new(2026, 12, 16, 10, 0, 0, TimeSpan.FromHours(3));

    public TestContext TestContext { get; set; } = null!;

    private static string Paragraf(int i) =>
        $"Mesaj {i}: " + string.Concat(Enumerable.Repeat("Nesne tabanlı programlamada sınıf ve nesne kavramları. ", 9));

    // Uzun ve bicimli bir bot cevabi (~4,4 KB): baslik, liste, kod blogu, tablo.
    private static string UzunCevap()
    {
        var md = new StringBuilder("## Kalıtım\n\n");
        for (int i = 0; i < 15; i++)
        {
            md.Append($"- **Madde {i}**: `Sinif{i}` sınıfı `TemelSinif`'tan türer.\n");
        }
        md.Append("\n```csharp\n");
        for (int i = 0; i < 40; i++)
        {
            md.Append($"public class Sinif{i} : TemelSinif {{ public override string Ad => \"{i}\"; }}\n");
        }
        md.Append("```\n\n| Kavram | Açıklama |\n|---|---|\n");
        for (int i = 0; i < 20; i++)
        {
            md.Append($"| Kavram {i} | Açıklama metni {i} |\n");
        }
        return md.ToString();
    }

    [TestMethod]
    public async Task Sohbet100x40_IlkOkumaVeKaydetme()
    {
        string klasor = Path.Combine(Path.GetTempPath(), "chatbot-perf-" + Guid.NewGuid().ToString("N"));
        var yollar = new UygulamaYollari(klasor);
        try
        {
            Sohbet? son = null;
            using (var depo = new JsonSohbetDeposu(yollar, NullLogger<JsonSohbetDeposu>.Instance))
            {
                for (int s = 0; s < 100; s++)
                {
                    son = Sohbet.Yeni("Rol", "gemini-3.5-flash-lite", T);
                    for (int i = 0; i < 20; i++)
                    {
                        son.SoruCevapEkle(Paragraf(i), Paragraf(i + 1), T, T);
                    }
                    await depo.KaydetAsync(son, default);
                }
            }

            using var yeni = new JsonSohbetDeposu(yollar, NullLogger<JsonSohbetDeposu>.Instance);
            var olcum = Stopwatch.StartNew();
            IReadOnlyList<Sohbet> hepsi = await yeni.TumunuGetirAsync(default);
            olcum.Stop();
            Assert.HasCount(100, hepsi);

            son!.SoruCevapEkle("yeni soru", "yeni cevap", T, T);
            var kayit = Stopwatch.StartNew();
            await yeni.KaydetAsync(son, default);
            kayit.Stop();

            TestContext.WriteLine($"100 sohbet x 40 mesaj ilk okuma: {olcum.Elapsed.TotalMilliseconds:F1} ms; " +
                                  $"42 mesajlik sohbeti kaydetme: {kayit.Elapsed.TotalMilliseconds:F1} ms");
            Assert.IsLessThan(EsikIlkOkumaMs, olcum.Elapsed.TotalMilliseconds);
            Assert.IsLessThan(EsikKaydetMs, kayit.Elapsed.TotalMilliseconds);
        }
        finally
        {
            if (Directory.Exists(klasor))
            {
                Directory.Delete(klasor, recursive: true);
            }
        }
    }

    // Akista her parcada butun cevap yeniden cevrilir: uzun bir cevabin tek cevirme suresi.
    [TestMethod]
    public void UzunMarkdown_HtmlCevirme()
    {
        string md = UzunCevap();
        MesajBicimleyici.BotHtml(md);   // isinma

        var olcum = Stopwatch.StartNew();
        for (int i = 0; i < 200; i++)
        {
            MesajBicimleyici.BotHtml(md);
        }
        olcum.Stop();

        double tekMs = olcum.Elapsed.TotalMilliseconds / 200;
        TestContext.WriteLine($"{md.Length / 1024.0:F1} KB Markdown -> HTML: {tekMs:F3} ms");
        Assert.IsLessThan(EsikMarkdownMs, tekMs);
    }

    [TestMethod]
    public void Baglam1000Mesaj_Olusturma()
    {
        Mesaj[] gecmis = Enumerable.Range(0, 1000)
            .Select(i => new Mesaj(i % 2 == 0 ? MesajRolu.Kullanici : MesajRolu.Bot, Paragraf(i), T)).ToArray();
        ChatServisi.BaglamOlustur(gecmis, "soru", T);   // isinma

        var olcum = Stopwatch.StartNew();
        for (int i = 0; i < 1000; i++)
        {
            ChatServisi.BaglamOlustur(gecmis, "soru", T);
        }
        olcum.Stop();

        double tekMs = olcum.Elapsed.TotalMilliseconds / 1000;
        TestContext.WriteLine($"1000 mesajlik gecmisten baglam: {tekMs:F4} ms");
        Assert.IsLessThan(EsikBaglamMs, tekMs);
    }

    [TestMethod]
    public void GeminiAkisOlayi_10000Kez()
    {
        string olay = JsonSerializer.Serialize(new
        {
            candidates = new[] { new { content = new { parts = new[] { new { text = Paragraf(1) } }, role = "model" } } },
            usageMetadata = new { promptTokenCount = 120, candidatesTokenCount = 80 },
        });
        GeminiCevapCozucu.OlayCoz(olay);

        var olcum = Stopwatch.StartNew();
        for (int i = 0; i < 10_000; i++)
        {
            GeminiCevapCozucu.OlayCoz(olay);
        }
        olcum.Stop();

        double tekMikro = olcum.Elapsed.TotalMicroseconds / 10_000;
        TestContext.WriteLine($"Tek akis olayi cozme: {tekMikro:F2} µs");
        Assert.IsLessThan(EsikOlayMikrosaniye, tekMikro);
    }
}
