using Chatbot.Application.Anahtar;
using Chatbot.Application.Modeller;
using Chatbot.Application.Ortak;
using Chatbot.Application.Roller;
using Chatbot.UnitTests.Sahteler;

namespace Chatbot.UnitTests.Application;

[TestClass]
public sealed class AnahtarModelRolTestleri
{
    [TestMethod]
    public async Task Anahtar_GecerliyseDenetlenipKaydedilir()
    {
        using var k = new UygulamaKurulumu();
        Assert.IsFalse(await k.Arabulucu.Send(new AnahtarDurumuSorgusu()));

        await k.Arabulucu.Send(new AnahtarKaydetKomutu("  AIza-gecerli  "));

        Assert.AreEqual("AIza-gecerli", k.Kasa.Anahtar);
        CollectionAssert.AreEqual(new[] { "AIza-gecerli" }, k.Llm.DenetlenenAnahtarlar);
        Assert.IsTrue(await k.Arabulucu.Send(new AnahtarDurumuSorgusu()));
    }

    [TestMethod]
    public async Task Anahtar_ServisReddederse_KaydedilmezEskisiKalir()
    {
        using var k = new UygulamaKurulumu();
        k.Kasa.Anahtar = "eski";

        var hata = await Assert.ThrowsExactlyAsync<SohbetHatasi>(() => k.Arabulucu.Send(new AnahtarKaydetKomutu("AIza-yanlis")));

        Assert.IsTrue(hata.AnahtarGerekli);
        Assert.AreEqual("eski", k.Kasa.Anahtar);
    }

    [TestMethod]
    [DataRow("")]
    [DataRow("AIza ile boşluk")]
    public async Task Anahtar_BosYaDaBosluklu_DogrulamaHatasi_ServiseGitmez(string anahtar)
    {
        using var k = new UygulamaKurulumu();

        await Assert.ThrowsExactlyAsync<DogrulamaHatasi>(() => k.Arabulucu.Send(new AnahtarKaydetKomutu(anahtar)));

        Assert.IsEmpty(k.Llm.DenetlenenAnahtarlar);
        Assert.IsNull(k.Kasa.Anahtar);
    }

    [TestMethod]
    public async Task Modeller_ServistenGelir_VarsayilanListedeyseO()
    {
        using var k = new UygulamaKurulumu();

        ModelListesiDto liste = await k.Arabulucu.Send(new ModellerSorgusu());

        CollectionAssert.AreEqual(new[] { "gemini-a", "gemini-b" }, liste.Modeller.ToArray());
        Assert.AreEqual("gemini-b", liste.Varsayilan);
        Assert.IsNull(liste.Uyari);
    }

    [TestMethod]
    public async Task Modeller_VarsayilanListedeYoksaIlki()
    {
        using var k = new UygulamaKurulumu();
        k.Llm.Modeller = ["gemini-x", "gemini-y"];

        Assert.AreEqual("gemini-x", (await k.Arabulucu.Send(new ModellerSorgusu())).Varsayilan);
    }

    [TestMethod]
    public async Task Modeller_AlinamazsaYedekListe_SebepUyaridir()
    {
        using var k = new UygulamaKurulumu();
        k.Llm.ModelHatasi = SohbetHataTuru.Cevrimdisi;

        ModelListesiDto liste = await k.Arabulucu.Send(new ModellerSorgusu());

        CollectionAssert.AreEqual(new[] { "gemini-yedek", "gemini-b" }, liste.Modeller.ToArray());
        Assert.AreEqual("gemini-b", liste.Varsayilan);
        StringAssert.Contains(liste.Uyari, "İnternet");
    }

    [TestMethod]
    public async Task HazirRoller_Dort()
    {
        using var k = new UygulamaKurulumu();

        IReadOnlyList<HazirRolDto> roller = await k.Arabulucu.Send(new HazirRollerSorgusu());

        Assert.HasCount(4, roller);
        Assert.AreEqual("Genel asistan", roller[0].Ad);
    }
}
