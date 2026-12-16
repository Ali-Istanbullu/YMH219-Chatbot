using Chatbot.Application.Ortak;
using Chatbot.Application.Sohbetler;
using Chatbot.Domain.Sohbetler;
using Chatbot.UnitTests.Sahteler;

namespace Chatbot.UnitTests.Application;

[TestClass]
public sealed class SohbetKomutlariTestleri
{
    [TestMethod]
    public async Task YeniSohbet_KaydedilirVeDoner()
    {
        using var k = new UygulamaKurulumu();

        SohbetDto dto = await k.Arabulucu.Send(new YeniSohbetKomutu("Rol", "gemini-a"));

        Assert.AreEqual(SohbetKurallari.VarsayilanBaslik, dto.Baslik);
        Assert.AreEqual("Rol", dto.SistemTalimati);
        Assert.AreEqual("gemini-a", dto.Model);
        Assert.IsEmpty(dto.Mesajlar);
        Assert.IsTrue(k.Depo.Sohbetler.ContainsKey(dto.Id));
    }

    [TestMethod]
    public async Task YeniSohbet_GecersizTalimatVeModel_DogrulamaHatasi_Kaydedilmez()
    {
        using var k = new UygulamaKurulumu();

        var hata = await Assert.ThrowsExactlyAsync<DogrulamaHatasi>(() =>
            k.Arabulucu.Send(new YeniSohbetKomutu(new string('a', SohbetKurallari.AzamiTalimatUzunlugu + 1), " ")));

        Assert.HasCount(2, hata.Mesajlar);
        Assert.IsEmpty(k.Depo.Sohbetler);
    }

    [TestMethod]
    public async Task Liste_EnSonKullanilanUstte()
    {
        using var k = new UygulamaKurulumu();
        Sohbet eski = k.SohbetEkle();
        k.Saat.Ilerlet(TimeSpan.FromHours(1));
        Sohbet yeni = k.SohbetEkle();
        k.Saat.Ilerlet(TimeSpan.FromHours(1));
        await k.GonderAsync(eski.Id, "Merhaba");   // eski sohbet yeniden kullanildi

        IReadOnlyList<SohbetOzetiDto> liste = await k.Arabulucu.Send(new SohbetlerSorgusu());

        CollectionAssert.AreEqual(new[] { eski.Id, yeni.Id }, liste.Select(o => o.Id).ToArray());
        Assert.AreEqual("Merhaba", liste[0].Baslik);
    }

    [TestMethod]
    public async Task SohbetGetir_MesajlarKimYazdigiylaDoner()
    {
        using var k = new UygulamaKurulumu();
        Sohbet s = k.SohbetEkle(soruCevapSayisi: 1);

        SohbetDto dto = await k.Arabulucu.Send(new SohbetSorgusu(s.Id));

        Assert.HasCount(2, dto.Mesajlar);
        Assert.IsTrue(dto.Mesajlar[0].KullaniciMi);
        Assert.IsFalse(dto.Mesajlar[1].KullaniciMi);
        Assert.AreEqual("cevap 1", dto.Mesajlar[1].Metin);
    }

    [TestMethod]
    public async Task Ayarlar_YenidenAdlandir_Temizle_Sil()
    {
        using var k = new UygulamaKurulumu();
        Sohbet s = k.SohbetEkle(soruCevapSayisi: 2);

        await k.Arabulucu.Send(new SohbetAyarlariniDegistirKomutu(s.Id, "Yeni rol", "gemini-a"));
        await k.Arabulucu.Send(new SohbetAdiniDegistirKomutu(s.Id, "  Ödev  "));
        await k.Arabulucu.Send(new GecmisiTemizleKomutu(s.Id));

        Assert.AreEqual("Yeni rol", s.SistemTalimati);
        Assert.AreEqual("gemini-a", s.Model);
        Assert.AreEqual("Ödev", s.Baslik);
        Assert.IsEmpty(s.Mesajlar);
        Assert.AreEqual(3, k.Depo.KayitSayisi);

        await k.Arabulucu.Send(new SohbetSilKomutu(s.Id));
        Assert.IsEmpty(k.Depo.Sohbetler);
    }

    [TestMethod]
    public async Task GecersizBaslikVeBosKimlik_DogrulamaHatasi()
    {
        using var k = new UygulamaKurulumu();

        var hata = await Assert.ThrowsExactlyAsync<DogrulamaHatasi>(() =>
            k.Arabulucu.Send(new SohbetAdiniDegistirKomutu(Guid.Empty, "  ")));

        CollectionAssert.AreEquivalent(new[] { "Bir sohbet seçin.", "Başlık 1-80 karakter olmalı." }, hata.Mesajlar.ToArray());
    }

    [TestMethod]
    public async Task DepoHatasi_AynenYukariCikar()
    {
        using var k = new UygulamaKurulumu();
        k.Depo.Bozuk = true;

        var hata = await Assert.ThrowsExactlyAsync<DepoHatasi>(() => k.Arabulucu.Send(new SohbetlerSorgusu()));

        StringAssert.Contains(hata.Message, "disk dolu");
    }
}
