using Chatbot.Application.Ortak;
using Chatbot.Domain.Roller;
using Chatbot.Domain.Sohbetler;
using Chatbot.Presentation;
using Chatbot.UnitTests.Sahteler;

namespace Chatbot.UnitTests.Sunum;

[TestClass]
public sealed class AnaSunucuTestleri
{
    // Anahtari olan, sohbeti olmayan kullanici: ilk acilis.
    private static async Task<UygulamaKurulumu> AcilmisAsync(Action<UygulamaKurulumu>? hazirla = null)
    {
        var k = new UygulamaKurulumu();
        k.Kasa.Anahtar = "AIza-gecerli";
        hazirla?.Invoke(k);
        await k.Sunucu.BaslatAsync();
        return k;
    }

    [TestMethod]
    public async Task IlkAcilis_RollerModellerYeniSohbet_GenelAsistanSecili()
    {
        using var k = await AcilmisAsync();
        var g = k.Gorunum;

        Assert.HasCount(5, g.Roller);
        Assert.AreEqual(AnaSunucu.OzelRolAdi, g.Roller[^1]);
        CollectionAssert.AreEqual(new[] { "gemini-a", "gemini-b" }, g.Modeller.ToArray());
        Assert.AreEqual("gemini-b", g.SeciliModel);
        Assert.HasCount(1, g.Sohbetler);
        Assert.AreEqual(g.Sohbetler[0].Id, g.SeciliSohbet);
        Assert.AreEqual(HazirRoller.Genel.Talimat, g.SistemTalimati);
        Assert.AreEqual(0, g.SeciliRol);
        Assert.AreEqual(DurumTuru.Bilgi, g.Durum.Tur);
        Assert.IsEmpty(g.AnahtarSorulari);
    }

    [TestMethod]
    public async Task AnahtarYoksa_AcilistaSorulur_GecersizseSebeplerleTekrar()
    {
        using var k = new UygulamaKurulumu();
        k.Gorunum.AnahtarCevaplari.Enqueue("AIza-yanlis");
        k.Gorunum.AnahtarCevaplari.Enqueue("AIza-gecerli");

        await k.Sunucu.BaslatAsync();

        Assert.HasCount(2, k.Gorunum.AnahtarSorulari);
        Assert.IsNull(k.Gorunum.AnahtarSorulari[0]);
        StringAssert.Contains(k.Gorunum.AnahtarSorulari[1], "geçersiz");
        Assert.AreEqual("AIza-gecerli", k.Kasa.Anahtar);
        Assert.HasCount(1, k.Gorunum.Sohbetler);   // uygulama yine acildi
    }

    [TestMethod]
    public async Task AnahtarVerilmezse_UygulamaAcilir_Uyari()
    {
        using var k = new UygulamaKurulumu();
        k.Llm.ModelHatasi = SohbetHataTuru.AnahtarYok;

        await k.Sunucu.BaslatAsync();

        Assert.HasCount(1, k.Gorunum.AnahtarSorulari);
        Assert.HasCount(1, k.Gorunum.Sohbetler);
        Assert.AreEqual(DurumTuru.Bilgi, k.Gorunum.Durum.Tur);
        CollectionAssert.AreEqual(new[] { "gemini-yedek", "gemini-b" }, k.Gorunum.Modeller.ToArray());
    }

    [TestMethod]
    public async Task Gonder_KullaniciVeBotBalonu_AkisGuncellenir_ListeBaslikAlir()
    {
        using var k = await AcilmisAsync();
        var g = k.Gorunum;
        g.MesajMetni = "Merhaba **bot**";

        await k.Sunucu.GonderAsync();

        Assert.AreEqual("", g.MesajMetni);
        Assert.IsTrue(g.Ekrandakiler[0].KullaniciMi);
        StringAssert.Contains(g.Ekrandakiler[0].Html, "**bot**");   // kullanici mesaji Markdown'a cevrilmez
        Assert.AreEqual(3, g.GuncellemeSayisi);
        Assert.AreEqual("<p>Merhaba, nasıl yardımcı olabilirim?</p>\n", g.BotCevabi);
        Assert.IsFalse(g.Gonderiyor);
        Assert.AreEqual(("Cevap geldi.", DurumTuru.Basari), g.Durum);
        Assert.AreEqual("Merhaba **bot**", g.Sohbetler[0].Baslik);
        Assert.AreEqual(HazirRoller.Genel.Talimat, k.Llm.Istekler.Single().SistemTalimati);
    }

    [TestMethod]
    public async Task BosMesaj_Gonderilmez()
    {
        using var k = await AcilmisAsync();
        k.Gorunum.MesajMetni = "   ";

        await k.Sunucu.GonderAsync();

        Assert.IsEmpty(k.Llm.Istekler);
        Assert.AreEqual(("Bir mesaj yazın.", DurumTuru.Uyari), k.Gorunum.Durum);
    }

    [TestMethod]
    public async Task ServisHatasi_BalonlarKalkar_MesajKutuyaGeriGelir_PencereAcilir()
    {
        using var k = await AcilmisAsync();
        k.Llm.Hata = SohbetHataTuru.KotaDoldu;
        k.Llm.HataSiraIndeksi = 1;
        k.Gorunum.MesajMetni = "Soru";

        await k.Sunucu.GonderAsync();

        Assert.AreEqual("Soru", k.Gorunum.MesajMetni);
        Assert.IsEmpty(k.Gorunum.Ekrandakiler);
        Assert.IsNull(k.Gorunum.BotCevabi);
        Assert.AreEqual("Cevap alınamadı", k.Gorunum.Hatalar.Single().Baslik);
        Assert.AreEqual(DurumTuru.Hata, k.Gorunum.Durum.Tur);
    }

    [TestMethod]
    public async Task AnahtarGecersizseGonderirken_AnahtarPenceresiAcilir()
    {
        using var k = await AcilmisAsync();
        k.Llm.Hata = SohbetHataTuru.AnahtarGecersiz;
        k.Gorunum.MesajMetni = "Soru";
        k.Gorunum.AnahtarCevaplari.Enqueue("AIza-gecerli");

        await k.Sunucu.GonderAsync();

        StringAssert.Contains(k.Gorunum.AnahtarSorulari.Single(), "geçersiz");
        Assert.IsEmpty(k.Gorunum.Hatalar);   // ayrica hata penceresi yok
        Assert.AreEqual("Soru", k.Gorunum.MesajMetni);
        StringAssert.Contains(k.Gorunum.Durum.Mesaj, "tekrar gönderebilirsiniz");
    }

    [TestMethod]
    public async Task Durdur_GelenKisimKalir_Kaydedilir()
    {
        using var k = await AcilmisAsync();
        k.Llm.BekleSiraIndeksi = 1;
        k.Gorunum.GuncellemedeYap = k.Gorunum.Durdur;
        k.Gorunum.MesajMetni = "Uzun anlat";

        await k.Sunucu.GonderAsync();

        Assert.AreEqual("<p>Merhaba</p>\n", k.Gorunum.BotCevabi);
        Assert.AreEqual(("Durduruldu; gelen kısım kaydedildi.", DurumTuru.Bilgi), k.Gorunum.Durum);
        Assert.HasCount(2, k.Depo.Sohbetler.Values.Single().Mesajlar);
    }

    [TestMethod]
    public async Task RolSec_TalimatKutuyaGelir_SohbeteKaydedilir_OzelYazincaOzelSecilir()
    {
        using var k = await AcilmisAsync();
        Sohbet s = k.Depo.Sohbetler.Values.Single();

        await k.Sunucu.RolSecAsync(2);   // Cevirmen
        Assert.AreEqual(HazirRoller.Cevirmen.Talimat, k.Gorunum.SistemTalimati);
        Assert.AreEqual(HazirRoller.Cevirmen.Talimat, s.SistemTalimati);

        k.Gorunum.SistemTalimati = "Korsan gibi konuş.";
        await k.Sunucu.TalimatDegistiAsync();
        Assert.AreEqual(4, k.Gorunum.SeciliRol);   // ozel
        Assert.AreEqual("Korsan gibi konuş.", s.SistemTalimati);
    }

    [TestMethod]
    public async Task ModelDegisir_SohbeteKaydedilir_SonrakiIstekYeniModelle()
    {
        using var k = await AcilmisAsync();
        k.Gorunum.SeciliModel = "gemini-a";

        await k.Sunucu.AyarlariKaydetAsync();
        k.Gorunum.MesajMetni = "Soru";
        await k.Sunucu.GonderAsync();

        Assert.AreEqual("gemini-a", k.Llm.Istekler.Single().Model);
    }

    [TestMethod]
    public async Task CokUzunTalimat_KaydedilmezUyari()
    {
        using var k = await AcilmisAsync();
        k.Gorunum.SistemTalimati = new string('a', SohbetKurallari.AzamiTalimatUzunlugu + 1);

        Assert.IsFalse(await k.Sunucu.AyarlariKaydetAsync());
        Assert.AreEqual(DurumTuru.Uyari, k.Gorunum.Durum.Tur);
    }

    [TestMethod]
    public async Task YeniSohbet_BosSohbetVarkenAcilmaz_DoluykenAcilir()
    {
        using var k = await AcilmisAsync();
        await k.Sunucu.YeniSohbetAsync();
        Assert.HasCount(1, k.Depo.Sohbetler);

        k.Gorunum.MesajMetni = "Soru";
        await k.Sunucu.GonderAsync();
        await k.Sunucu.YeniSohbetAsync();

        Assert.HasCount(2, k.Depo.Sohbetler);
        Assert.HasCount(2, k.Gorunum.Sohbetler);
        Assert.IsEmpty(k.Gorunum.Ekrandakiler);
    }

    [TestMethod]
    public async Task SohbetSec_MesajlarRolModelGelir()
    {
        using var k = await AcilmisAsync(h =>
        {
            Sohbet eski = h.SohbetEkle(talimat: HazirRoller.KodYardimcisi.Talimat, model: "gemini-a", soruCevapSayisi: 2);
            eski.YenidenAdlandir("Eski", h.Saat.Simdi);
        });
        k.Saat.Ilerlet(TimeSpan.FromMinutes(1));
        var eskiId = k.Gorunum.Sohbetler.Single().Id;

        Assert.HasCount(4, k.Gorunum.Ekrandakiler);   // acilista en son sohbet acildi
        Assert.AreEqual(3, k.Gorunum.SeciliRol);
        Assert.AreEqual("gemini-a", k.Gorunum.SeciliModel);
        StringAssert.Contains(k.Gorunum.Ekrandakiler[1].Html, "cevap 1");
        Assert.AreEqual(eskiId, k.Gorunum.SeciliSohbet);
    }

    [TestMethod]
    public async Task Sil_OnaylanincaSilinir_SonSohbetseYenisiAcilir_VazgecinceKalir()
    {
        using var k = await AcilmisAsync();
        Guid ilk = k.Gorunum.SeciliSohbet!.Value;

        k.Gorunum.OnayCevabi = false;
        await k.Sunucu.SohbetSilAsync();
        Assert.IsTrue(k.Depo.Sohbetler.ContainsKey(ilk));

        k.Gorunum.OnayCevabi = true;
        await k.Sunucu.SohbetSilAsync();
        Assert.IsFalse(k.Depo.Sohbetler.ContainsKey(ilk));
        Assert.HasCount(1, k.Depo.Sohbetler);
        Assert.AreNotEqual(ilk, k.Gorunum.SeciliSohbet);
        StringAssert.Contains(k.Gorunum.Onaylar[0], "geri alınamaz");
    }

    [TestMethod]
    public async Task YenidenAdlandir_VeGecmisiTemizle()
    {
        using var k = await AcilmisAsync();
        k.Gorunum.MesajMetni = "Soru";
        await k.Sunucu.GonderAsync();

        k.Gorunum.YeniAdCevabi = "Ödevim";
        await k.Sunucu.YenidenAdlandirAsync();
        await k.Sunucu.GecmisiTemizleAsync();

        Sohbet s = k.Depo.Sohbetler.Values.Single();
        Assert.AreEqual("Ödevim", s.Baslik);
        Assert.AreEqual("Ödevim", k.Gorunum.Sohbetler.Single().Baslik);
        Assert.IsEmpty(s.Mesajlar);
        Assert.IsEmpty(k.Gorunum.Ekrandakiler);
        StringAssert.Contains(k.Gorunum.Onaylar.Single(), "hatırlamaz");
    }

    [TestMethod]
    public async Task DepoBozuk_AcilistaHataGosterilir_Cokmez()
    {
        using var k = new UygulamaKurulumu();
        k.Kasa.Anahtar = "AIza-gecerli";
        k.Depo.Bozuk = true;

        await k.Sunucu.BaslatAsync();

        Assert.AreEqual("Sohbetler", k.Gorunum.Hatalar.Single().Baslik);
        Assert.AreEqual(DurumTuru.Hata, k.Gorunum.Durum.Tur);
    }

    [TestMethod]
    public async Task Sayac_MesajUzunlugu()
    {
        using var k = await AcilmisAsync();
        k.Gorunum.MesajMetni = "  merhaba  ";

        k.Sunucu.SayaciGuncelle();

        Assert.AreEqual((7, SohbetKurallari.AzamiMesajUzunlugu), k.Gorunum.Sayac);
    }
}
