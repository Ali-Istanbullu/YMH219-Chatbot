using System.Net;
using System.Text.Json;
using Chatbot.Application.Llm;
using Chatbot.Application.Ortak;
using Chatbot.Domain.Sohbetler;
using Chatbot.UnitTests.Sahteler;

namespace Chatbot.UnitTests.Altyapi;

[TestClass]
public sealed class GeminiIstemcisiTestleri
{
    private static readonly DateTimeOffset T = DateTimeOffset.UnixEpoch;

    private static readonly LlmIstegi Istek = new("gemini-3.5-flash-lite", "Kısa cevap ver.",
    [
        new Mesaj(MesajRolu.Kullanici, "Merhaba", T),
        new Mesaj(MesajRolu.Bot, "Selam!", T),
        new Mesaj(MesajRolu.Kullanici, "C# nedir?", T),
    ]);

    private static string Parca(string metin, string? bitis = null) => JsonSerializer.Serialize(new
    {
        candidates = new[] { new { content = new { parts = new[] { new { text = metin } }, role = "model" }, finishReason = bitis } },
    });

    private static async Task<List<string>> TopluAl(IAsyncEnumerable<string> akis, CancellationToken iptal = default)
    {
        var parcalar = new List<string>();
        await foreach (string p in akis.WithCancellation(iptal))
        {
            parcalar.Add(p);
        }
        return parcalar;
    }

    [TestMethod]
    public async Task Akis_ParcalarSirayla_IstekDogruBicimde_AnahtarBaslikta()
    {
        using var k = new AltyapiKurulumu();
        k.Http.Akis([Parca("C# "), Parca("bir dildir."), Parca("", "STOP")]);

        List<string> parcalar = await TopluAl(k.Llm.CevapAkisiAsync(Istek, default));

        CollectionAssert.AreEqual(new[] { "C# ", "bir dildir." }, parcalar);
        var istek = k.Http.Istekler.Single();
        Assert.AreEqual(HttpMethod.Post, istek.Yontem);
        Assert.AreEqual("https://generativelanguage.googleapis.com/v1beta/models/gemini-3.5-flash-lite:streamGenerateContent?alt=sse",
            istek.Adres.ToString());
        Assert.AreEqual("AIza-test", istek.Anahtar);
        Assert.DoesNotContain("AIza", istek.Adres.ToString());   // anahtar adreste degil
        using JsonDocument govde = JsonDocument.Parse(istek.Govde!);
        Assert.AreEqual("Kısa cevap ver.", govde.RootElement.GetProperty("systemInstruction").GetProperty("parts")[0].GetProperty("text").GetString());
        JsonElement icerikler = govde.RootElement.GetProperty("contents");
        CollectionAssert.AreEqual(new[] { "user", "model", "user" }, icerikler.EnumerateArray().Select(i => i.GetProperty("role").GetString()).ToArray());
        Assert.AreEqual("C# nedir?", icerikler[2].GetProperty("parts")[0].GetProperty("text").GetString());
    }

    [TestMethod]
    public async Task RolYoksa_SystemInstructionGonderilmez()
    {
        using var k = new AltyapiKurulumu();
        k.Http.Akis([Parca("ok")]);

        await TopluAl(k.Llm.CevapAkisiAsync(Istek with { SistemTalimati = "  " }, default));

        Assert.DoesNotContain("systemInstruction", k.Http.Istekler.Single().Govde!);
    }

    [TestMethod]
    public async Task DusunceParcalariGosterilmez()
    {
        using var k = new AltyapiKurulumu();
        string olay = """{"candidates":[{"content":{"parts":[{"text":"düşünüyorum...","thought":true},{"text":"Cevap"}]}}]}""";
        k.Http.Akis([olay]);

        CollectionAssert.AreEqual(new[] { "Cevap" }, await TopluAl(k.Llm.CevapAkisiAsync(Istek, default)));
    }

    [TestMethod]
    public async Task IstemEngellenirse_IcerikEngellendi()
    {
        using var k = new AltyapiKurulumu();
        k.Http.Akis(["""{"promptFeedback":{"blockReason":"SAFETY"}}"""]);

        var hata = await Assert.ThrowsExactlyAsync<SohbetHatasi>(() => TopluAl(k.Llm.CevapAkisiAsync(Istek, default)));

        Assert.AreEqual(SohbetHataTuru.IcerikEngellendi, hata.Tur);
    }

    [TestMethod]
    public async Task CevapYaridaEngellenirse_GelenKadarVerilir()
    {
        using var k = new AltyapiKurulumu();
        k.Http.Akis([Parca("Birinci kısım. "), Parca("", "SAFETY"), Parca("gelmemeli")]);

        CollectionAssert.AreEqual(new[] { "Birinci kısım. " }, await TopluAl(k.Llm.CevapAkisiAsync(Istek, default)));
    }

    [TestMethod]
    [DataRow(HttpStatusCode.BadRequest, """{"error":{"code":400,"message":"API key not valid. Please pass a valid API key.","status":"INVALID_ARGUMENT","details":[{"reason":"API_KEY_INVALID"}]}}""", SohbetHataTuru.AnahtarGecersiz)]
    [DataRow(HttpStatusCode.Forbidden, """{"error":{"code":403,"message":"Permission denied","status":"PERMISSION_DENIED"}}""", SohbetHataTuru.AnahtarGecersiz)]
    [DataRow(HttpStatusCode.NotFound, """{"error":{"code":404,"message":"models/x is not found","status":"NOT_FOUND"}}""", SohbetHataTuru.ModelBulunamadi)]
    [DataRow(HttpStatusCode.TooManyRequests, """{"error":{"code":429,"message":"Quota exceeded","status":"RESOURCE_EXHAUSTED"}}""", SohbetHataTuru.KotaDoldu)]
    [DataRow(HttpStatusCode.BadRequest, """{"error":{"code":400,"message":"Request contains an invalid argument.","status":"INVALID_ARGUMENT"}}""", SohbetHataTuru.SunucuHatasi)]
    [DataRow(HttpStatusCode.BadGateway, "<html>proxy</html>", SohbetHataTuru.SunucuHatasi)]
    public async Task HataKodlari_DogruTur_YenidenDenenmezseTekIstek(HttpStatusCode kod, string govde, SohbetHataTuru beklenen)
    {
        using var k = new AltyapiKurulumu();
        k.Http.Json(govde, kod);

        var hata = await Assert.ThrowsExactlyAsync<SohbetHatasi>(() => TopluAl(k.Llm.CevapAkisiAsync(Istek, default)));

        Assert.AreEqual(beklenen, hata.Tur);
        Assert.IsNotNull(hata.InnerException);   // Ingilizce ayrinti loga
        Assert.HasCount(kod == HttpStatusCode.BadGateway ? 3 : 1, k.Http.Istekler);   // 502 gecici: 2 kez yeniden
    }

    [TestMethod]
    public async Task Mesgul503_IkiKezYenidenDenenir_SonraBasarili()
    {
        using var k = new AltyapiKurulumu();
        k.Http.Durum(HttpStatusCode.ServiceUnavailable).Durum(HttpStatusCode.ServiceUnavailable).Akis([Parca("Tamam")]);

        CollectionAssert.AreEqual(new[] { "Tamam" }, await TopluAl(k.Llm.CevapAkisiAsync(Istek, default)));
        Assert.HasCount(3, k.Http.Istekler);
    }

    [TestMethod]
    public async Task Mesgul503_HepDevamEderse_SunucuMesgul()
    {
        using var k = new AltyapiKurulumu();
        k.Http.Durum(HttpStatusCode.ServiceUnavailable);

        var hata = await Assert.ThrowsExactlyAsync<SohbetHatasi>(() => TopluAl(k.Llm.CevapAkisiAsync(Istek, default)));

        Assert.AreEqual(SohbetHataTuru.SunucuMesgul, hata.Tur);
        Assert.HasCount(3, k.Http.Istekler);
    }

    [TestMethod]
    public async Task AgYok_Cevrimdisi()
    {
        using var k = new AltyapiKurulumu();
        k.Http.Hata(new HttpRequestException("No such host is known."));

        var hata = await Assert.ThrowsExactlyAsync<SohbetHatasi>(() => TopluAl(k.Llm.CevapAkisiAsync(Istek, default)));

        Assert.AreEqual(SohbetHataTuru.Cevrimdisi, hata.Tur);
    }

    [TestMethod]
    public async Task IlkCevapGelmezse_ZamanAsimi()
    {
        using var k = new AltyapiKurulumu();
        k.Http.Bekle(TimeSpan.FromSeconds(30));

        var hata = await Assert.ThrowsExactlyAsync<SohbetHatasi>(() => TopluAl(k.Llm.CevapAkisiAsync(Istek, default)));

        Assert.AreEqual(SohbetHataTuru.ZamanAsimi, hata.Tur);
    }

    [TestMethod]
    public async Task AkisTakilirsa_ZamanAsimi()
    {
        using var k = new AltyapiKurulumu();
        k.Http.Akis([Parca("Başladı "), Parca("takıldı")], gecikme: TimeSpan.FromSeconds(10));

        var parcalar = new List<string>();
        var hata = await Assert.ThrowsExactlyAsync<SohbetHatasi>(async () =>
        {
            await foreach (string p in k.Llm.CevapAkisiAsync(Istek, default))
            {
                parcalar.Add(p);
            }
        });

        Assert.AreEqual(SohbetHataTuru.ZamanAsimi, hata.Tur);
        CollectionAssert.AreEqual(new[] { "Başladı " }, parcalar);
    }

    [TestMethod]
    public async Task KullaniciDurdurursa_IptalOlduguGibiGecer()
    {
        using var k = new AltyapiKurulumu();
        k.Http.Akis([Parca("Bir "), Parca("iki")], gecikme: TimeSpan.FromSeconds(10));
        using var iptal = new CancellationTokenSource();

        await Assert.ThrowsAsync<OperationCanceledException>(async () =>
        {
            await foreach (string _ in k.Llm.CevapAkisiAsync(Istek, iptal.Token))
            {
                iptal.Cancel();
            }
        });
    }

    [TestMethod]
    public async Task BozukJson_GecersizCevap()
    {
        using var k = new AltyapiKurulumu();
        k.Http.Akis(["{bozuk"]);

        var hata = await Assert.ThrowsExactlyAsync<SohbetHatasi>(() => TopluAl(k.Llm.CevapAkisiAsync(Istek, default)));

        Assert.AreEqual(SohbetHataTuru.GecersizCevap, hata.Tur);
    }

    [TestMethod]
    public async Task AnahtarYoksa_IstekGitmez_AnahtarYok()
    {
        using var k = new AltyapiKurulumu();
        k.Kasa.Anahtar = null;

        var hata = await Assert.ThrowsExactlyAsync<SohbetHatasi>(() => TopluAl(k.Llm.CevapAkisiAsync(Istek, default)));

        Assert.AreEqual(SohbetHataTuru.AnahtarYok, hata.Tur);
        Assert.IsTrue(hata.AnahtarGerekli);
        Assert.IsEmpty(k.Http.Istekler);
    }

    [TestMethod]
    public async Task Modeller_SadeceSohbetModelleri_Sirali()
    {
        using var k = new AltyapiKurulumu();
        k.Http.Json("""
            {"models":[
              {"name":"models/gemini-3.8-flash","supportedGenerationMethods":["generateContent","countTokens"]},
              {"name":"models/gemini-embedding-001","supportedGenerationMethods":["embedContent"]},
              {"name":"models/gemini-3.5-flash-lite","supportedGenerationMethods":["generateContent"]},
              {"name":"models/gemini-3.8-flash-preview-tts","supportedGenerationMethods":["generateContent"]},
              {"name":"models/gemini-3.8-flash-image","supportedGenerationMethods":["generateContent"]},
              {"name":"models/gemma-4-27b-it","supportedGenerationMethods":["generateContent"]}
            ]}
            """);

        IReadOnlyList<string> modeller = await k.Llm.ModelleriGetirAsync(default);

        CollectionAssert.AreEqual(new[] { "gemini-3.5-flash-lite", "gemini-3.8-flash" }, modeller.ToArray());
        Assert.AreEqual("https://generativelanguage.googleapis.com/v1beta/models?pageSize=1000", k.Http.Istekler.Single().Adres.ToString());
    }

    [TestMethod]
    public async Task AnahtarDenetle_VerilenAnahtarlaTekModellikListe_GecersizseHata()
    {
        using var k = new AltyapiKurulumu();
        k.Http.Json("""{"models":[]}""")
              .Json("""{"error":{"code":400,"message":"API key not valid.","status":"INVALID_ARGUMENT"}}""", HttpStatusCode.BadRequest);

        await k.Llm.AnahtariDenetleAsync("AIza-yeni", default);
        var hata = await Assert.ThrowsExactlyAsync<SohbetHatasi>(() => k.Llm.AnahtariDenetleAsync("AIza-yanlis", default));

        Assert.AreEqual(SohbetHataTuru.AnahtarGecersiz, hata.Tur);
        CollectionAssert.AreEqual(new[] { "AIza-yeni", "AIza-yanlis" }, k.Http.Istekler.Select(i => i.Anahtar).ToArray());
        Assert.EndsWith("models?pageSize=1", k.Http.Istekler[0].Adres.ToString());
    }

    [TestMethod]
    public async Task SseOkuyucu_CokSatirliVeYorumluOlaylar()
    {
        using var okuyucu = new StringReader(": yorum\n\ndata: {\"a\":\ndata: 1}\n\nevent: x\ndata: son\n");

        Assert.AreEqual("{\"a\":\n1}", await Chatbot.Infrastructure.Gemini.GeminiIstemcisi.SonrakiVeriAsync(okuyucu, default));
        Assert.AreEqual("son", await Chatbot.Infrastructure.Gemini.GeminiIstemcisi.SonrakiVeriAsync(okuyucu, default));
        Assert.IsNull(await Chatbot.Infrastructure.Gemini.GeminiIstemcisi.SonrakiVeriAsync(okuyucu, default));
    }
}
