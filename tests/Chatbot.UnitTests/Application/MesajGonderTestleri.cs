using Chatbot.Application.Ortak;
using Chatbot.Application.Sohbetler;
using Chatbot.Domain.Sohbetler;
using Chatbot.UnitTests.Sahteler;

namespace Chatbot.UnitTests.Application;

// ChatServisi gercek MediatR hattindan (dogrulama dahil): baglam, akis, kayit, durdurma, hatalar.
[TestClass]
public sealed class MesajGonderTestleri
{
    [TestMethod]
    public async Task Cevap_ParcaParcaGelir_SoruVeCevapGecmiseYazilir_Kaydedilir()
    {
        using var k = new UygulamaKurulumu();
        Sohbet s = k.SohbetEkle();

        List<string> parcalar = await k.GonderAsync(s.Id, "  Merhaba  ");

        CollectionAssert.AreEqual(new[] { "Merhaba", ", ", "nasıl yardımcı olabilirim?" }, parcalar);
        Assert.HasCount(2, s.Mesajlar);
        Assert.AreEqual("Merhaba", s.Mesajlar[0].Metin);
        Assert.AreEqual("Merhaba, nasıl yardımcı olabilirim?", s.Mesajlar[1].Metin);
        Assert.AreEqual("Merhaba", s.Baslik);
        Assert.AreEqual(1, k.Depo.KayitSayisi);
    }

    [TestMethod]
    public async Task Baglam_RolModelVeOncekiMesajlarModeleGider()
    {
        using var k = new UygulamaKurulumu();
        Sohbet s = k.SohbetEkle(talimat: "Sen bir ders asistanısın.", model: "gemini-a", soruCevapSayisi: 2);

        await k.GonderAsync(s.Id, "üçüncü soru");

        var istek = k.Llm.Istekler.Single();
        Assert.AreEqual("gemini-a", istek.Model);
        Assert.AreEqual("Sen bir ders asistanısın.", istek.SistemTalimati);
        CollectionAssert.AreEqual(new[] { "soru 1", "cevap 1", "soru 2", "cevap 2", "üçüncü soru" },
            istek.Mesajlar.Select(m => m.Metin).ToArray());
        Assert.AreEqual(MesajRolu.Kullanici, istek.Mesajlar[^1].Rol);
    }

    [TestMethod]
    public void Baglam_CokUzunsaEskiMesajlarCikar_KullaniciMesajiylaBaslar()
    {
        var t = DateTimeOffset.UnixEpoch;
        string uzun = new('x', ChatServisi.BaglamAzamiKarakter / 3);
        Mesaj[] gecmis =
        [
            new(MesajRolu.Kullanici, "eski soru", t), new(MesajRolu.Bot, uzun, t),
            new(MesajRolu.Kullanici, uzun, t), new(MesajRolu.Bot, uzun, t),
            new(MesajRolu.Kullanici, "son soru", t), new(MesajRolu.Bot, "son cevap", t),
        ];

        IReadOnlyList<Mesaj> baglam = ChatServisi.BaglamOlustur(gecmis, "yeni", t);

        // Sinira sigan: son 4 mesaj + yeni soru degil; ilk sigan bot mesaji atlanir, kullaniciyla baslar.
        Assert.AreEqual(MesajRolu.Kullanici, baglam[0].Rol);
        Assert.IsLessThanOrEqualTo(ChatServisi.BaglamAzamiKarakter, baglam.Sum(m => m.Metin.Length));
        CollectionAssert.AreEqual(new[] { "son soru", "son cevap", "yeni" }, baglam.TakeLast(3).Select(m => m.Metin).ToArray());
        Assert.IsFalse(baglam.Any(m => m.Metin == "eski soru"));
    }

    [TestMethod]
    public async Task Durdurulursa_GelenKadarCevapKaydedilir()
    {
        using var k = new UygulamaKurulumu();
        Sohbet s = k.SohbetEkle();
        k.Llm.BekleSiraIndeksi = 1;   // ilk parcadan sonra bekler
        using var iptal = new CancellationTokenSource();

        var parcalar = new List<string>();
        await foreach (string parca in k.Arabulucu.CreateStream(new MesajGonderKomutu(s.Id, "Soru"), iptal.Token))
        {
            parcalar.Add(parca);
            iptal.Cancel();   // kullanici "Durdur" dedi
        }

        CollectionAssert.AreEqual(new[] { "Merhaba" }, parcalar);
        Assert.AreEqual("Merhaba", s.Mesajlar[1].Metin);
        Assert.AreEqual(1, k.Depo.KayitSayisi);
    }

    [TestMethod]
    public async Task CevapGelmedenDurdurulursa_GecmiseBirSeyYazilmaz_HataYok()
    {
        using var k = new UygulamaKurulumu();
        Sohbet s = k.SohbetEkle();
        k.Llm.BekleSiraIndeksi = 0;
        using var iptal = new CancellationTokenSource(TimeSpan.FromMilliseconds(50));

        List<string> parcalar = await k.GonderAsync(s.Id, "Soru", iptal.Token);

        Assert.IsEmpty(parcalar);
        Assert.IsEmpty(s.Mesajlar);
        Assert.AreEqual(0, k.Depo.KayitSayisi);
    }

    [TestMethod]
    public async Task ServisHatasi_YarimCevapOlsaBile_GecmisDegismez()
    {
        using var k = new UygulamaKurulumu();
        Sohbet s = k.SohbetEkle(soruCevapSayisi: 1);
        k.Llm.Hata = SohbetHataTuru.Cevrimdisi;
        k.Llm.HataSiraIndeksi = 2;

        var hata = await Assert.ThrowsExactlyAsync<SohbetHatasi>(() => k.GonderAsync(s.Id, "Soru"));

        Assert.AreEqual(SohbetHataTuru.Cevrimdisi, hata.Tur);
        StringAssert.Contains(hata.Message, "İnternet bağlantınızı");
        Assert.HasCount(2, s.Mesajlar);
        Assert.AreEqual(0, k.Depo.KayitSayisi);
    }

    [TestMethod]
    public async Task BosCevap_BosCevapHatasi()
    {
        using var k = new UygulamaKurulumu();
        Sohbet s = k.SohbetEkle();
        k.Llm.Parcalar = ["", "  "];

        var hata = await Assert.ThrowsExactlyAsync<SohbetHatasi>(() => k.GonderAsync(s.Id, "Soru"));

        Assert.AreEqual(SohbetHataTuru.BosCevap, hata.Tur);
        Assert.IsEmpty(s.Mesajlar);
    }

    [TestMethod]
    [DataRow("")]
    [DataRow("   ")]
    public async Task BosMesaj_DogrulamaHatasi_ServiseGitmez(string metin)
    {
        using var k = new UygulamaKurulumu();
        Sohbet s = k.SohbetEkle();

        var hata = await Assert.ThrowsExactlyAsync<DogrulamaHatasi>(() => k.GonderAsync(s.Id, metin));

        CollectionAssert.Contains(hata.Mesajlar.ToArray(), "Bir mesaj yazın.");
        Assert.IsEmpty(k.Llm.Istekler);
    }

    [TestMethod]
    public async Task CokUzunMesaj_DogrulamaHatasi()
    {
        using var k = new UygulamaKurulumu();
        Sohbet s = k.SohbetEkle();

        var hata = await Assert.ThrowsExactlyAsync<DogrulamaHatasi>(
            () => k.GonderAsync(s.Id, new string('a', SohbetKurallari.AzamiMesajUzunlugu + 1)));

        StringAssert.Contains(hata.Message, "en fazla 8000 karakter");
        Assert.IsEmpty(k.Llm.Istekler);
    }

    [TestMethod]
    public async Task OlmayanSohbet_DepoHatasi()
    {
        using var k = new UygulamaKurulumu();

        var hata = await Assert.ThrowsExactlyAsync<DepoHatasi>(() => k.GonderAsync(Guid.NewGuid(), "Soru"));

        StringAssert.Contains(hata.Message, "silinmiş olabilir");
    }
}
