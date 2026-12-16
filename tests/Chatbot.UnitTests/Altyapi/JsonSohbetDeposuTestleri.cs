using Chatbot.Application.Ortak;
using Chatbot.Domain.Sohbetler;
using Chatbot.Infrastructure.Ayarlar;
using Chatbot.Infrastructure.Sohbetler;
using Chatbot.UnitTests.Sahteler;
using Microsoft.Extensions.Logging.Abstractions;

namespace Chatbot.UnitTests.Altyapi;

[TestClass]
public sealed class JsonSohbetDeposuTestleri
{
    private static readonly DateTimeOffset T = new(2026, 12, 16, 10, 0, 0, TimeSpan.FromHours(3));

    private static JsonSohbetDeposu Depo(GeciciKlasor k) =>
        new(new UygulamaYollari(k.Yol), NullLogger<JsonSohbetDeposu>.Instance);

    private static Sohbet OrnekSohbet()
    {
        var s = Sohbet.Yeni("Türkçe cevap ver.", "gemini-3.5-flash-lite", T);
        s.SoruCevapEkle("Şişli'de çay nerede içilir?", "**Çay** için…", T.AddSeconds(1), T.AddSeconds(4));
        return s;
    }

    [TestMethod]
    public async Task Kaydet_YeniDepodanAynenOkunur_TurkceHarflerDosyadaOkunur()
    {
        using var k = new GeciciKlasor();
        Sohbet s = OrnekSohbet();
        using (JsonSohbetDeposu ilk = Depo(k))
        {
            await ilk.KaydetAsync(s, default);
        }

        using JsonSohbetDeposu ikinci = Depo(k);
        Sohbet okunan = (await ikinci.GetirAsync(s.Id, default))!;

        Assert.AreEqual(s.Baslik, okunan.Baslik);
        Assert.AreEqual(s.SistemTalimati, okunan.SistemTalimati);
        Assert.AreEqual(s.Model, okunan.Model);
        Assert.AreEqual(s.GuncellemeZamani, okunan.GuncellemeZamani);
        CollectionAssert.AreEqual(s.Mesajlar.ToArray(), okunan.Mesajlar.ToArray());
        string dosya = await File.ReadAllTextAsync(Path.Combine(k.Yol, "sohbetler", $"{s.Id:N}.json"));
        StringAssert.Contains(dosya, "Şişli");
        StringAssert.Contains(dosya, "\"Kullanici\"");
    }

    [TestMethod]
    public async Task KlasorYoksaBosListe_SilinirseYenidenOlusur()
    {
        using var k = new GeciciKlasor();
        using JsonSohbetDeposu depo = Depo(k);
        Assert.IsEmpty(await depo.TumunuGetirAsync(default));

        Sohbet s = OrnekSohbet();
        await depo.KaydetAsync(s, default);
        Directory.Delete(Path.Combine(k.Yol, "sohbetler"), recursive: true);   // kullanici klasoru sildi
        s.YenidenAdlandir("Yeni ad", T);
        await depo.KaydetAsync(s, default);

        Assert.IsTrue(File.Exists(Path.Combine(k.Yol, "sohbetler", $"{s.Id:N}.json")));
    }

    [TestMethod]
    public async Task Sil_DosyaGider_OlmayaniSilmekHataVermez()
    {
        using var k = new GeciciKlasor();
        using JsonSohbetDeposu depo = Depo(k);
        Sohbet s = OrnekSohbet();
        await depo.KaydetAsync(s, default);

        await depo.SilAsync(s.Id, default);
        await depo.SilAsync(Guid.NewGuid(), default);

        Assert.IsNull(await depo.GetirAsync(s.Id, default));
        Assert.IsEmpty(Directory.GetFiles(Path.Combine(k.Yol, "sohbetler")));
    }

    [TestMethod]
    [DataRow("{ bozuk json")]
    [DataRow("""{"surum":1,"id":"00000000-0000-0000-0000-000000000000","baslik":"x","sistemTalimati":"","model":"m","mesajlar":[]}""")]
    [DataRow("""{"surum":1,"baslik":"eksik alanlar"}""")]
    public async Task BozukDosya_YedeklenirDigerleriAcilir(string bozukIcerik)
    {
        using var k = new GeciciKlasor();
        Sohbet saglam = OrnekSohbet();
        using (JsonSohbetDeposu ilk = Depo(k))
        {
            await ilk.KaydetAsync(saglam, default);
        }
        string bozuk = Path.Combine(k.Yol, "sohbetler", $"{Guid.NewGuid():N}.json");
        await File.WriteAllTextAsync(bozuk, bozukIcerik);

        using JsonSohbetDeposu depo = Depo(k);
        IReadOnlyList<Sohbet> hepsi = await depo.TumunuGetirAsync(default);

        Assert.AreEqual(saglam.Id, hepsi.Single().Id);
        Assert.IsFalse(File.Exists(bozuk));
        Assert.HasCount(1, Directory.GetFiles(Path.Combine(k.Yol, "sohbetler"), "*.bozuk-*.json"));
    }

    [TestMethod]
    public async Task DosyaAdiIcerikleUyusmazsa_Atlanir()
    {
        using var k = new GeciciKlasor();
        Sohbet s = OrnekSohbet();
        using (JsonSohbetDeposu ilk = Depo(k))
        {
            await ilk.KaydetAsync(s, default);
        }
        string klasor = Path.Combine(k.Yol, "sohbetler");
        File.Copy(Path.Combine(klasor, $"{s.Id:N}.json"), Path.Combine(klasor, $"{Guid.NewGuid():N}.json"));   // elle kopya

        using JsonSohbetDeposu depo = Depo(k);

        Assert.HasCount(1, await depo.TumunuGetirAsync(default));
    }

    [TestMethod]
    public async Task YazilamazsaDepoHatasi_BellekDiskleAyniKalir()
    {
        using var k = new GeciciKlasor();
        using JsonSohbetDeposu depo = Depo(k);
        Sohbet s = OrnekSohbet();
        await depo.KaydetAsync(s, default);
        string yol = Path.Combine(k.Yol, "sohbetler", $"{s.Id:N}.json");
        Directory.CreateDirectory(yol + ".tmp");   // gecici dosyanin yerinde klasor var: yazma basarisiz

        s.YenidenAdlandir("Kaydedilemeyen ad", T);
        var hata = await Assert.ThrowsExactlyAsync<DepoHatasi>(() => depo.KaydetAsync(s, default));

        StringAssert.StartsWith(hata.Message, "Sohbet kaydedilemedi:");
        Assert.AreEqual("Şişli'de çay nerede içilir?", (await depo.GetirAsync(s.Id, default))!.Baslik);   // diskten yeniden okundu
    }
}
