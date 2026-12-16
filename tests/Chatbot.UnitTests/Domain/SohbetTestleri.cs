using Chatbot.Domain.Ortak;
using Chatbot.Domain.Roller;
using Chatbot.Domain.Sohbetler;

namespace Chatbot.UnitTests.Domain;

[TestClass]
public sealed class SohbetTestleri
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 16, 10, 0, 0, TimeSpan.FromHours(3));

    [TestMethod]
    public void Yeni_VarsayilanBaslik_BosGecmis_TalimatVeModelKirpilir()
    {
        var s = Sohbet.Yeni("  Kısa cevap ver.  ", " gemini-b ", T0);

        Assert.AreNotEqual(Guid.Empty, s.Id);
        Assert.AreEqual(SohbetKurallari.VarsayilanBaslik, s.Baslik);
        Assert.IsTrue(s.BaslikOtomatik);
        Assert.AreEqual("Kısa cevap ver.", s.SistemTalimati);
        Assert.AreEqual("gemini-b", s.Model);
        Assert.IsEmpty(s.Mesajlar);
    }

    [TestMethod]
    public void SoruCevapEkle_IkisiBirlikteEklenir_IlkSorudanBaslikUretilir_ZamanGuncellenir()
    {
        var s = Sohbet.Yeni("", "m", T0);

        s.SoruCevapEkle("  C# interface nedir?\nDetaylı anlat ", " Arayüz bir sözleşmedir. ", T0.AddSeconds(1), T0.AddSeconds(5));
        s.SoruCevapEkle("Örnek ver", "Tabii", T0.AddMinutes(1), T0.AddMinutes(2));

        Assert.HasCount(4, s.Mesajlar);
        Assert.AreEqual(new Mesaj(MesajRolu.Kullanici, "C# interface nedir?\nDetaylı anlat", T0.AddSeconds(1)), s.Mesajlar[0]);
        Assert.AreEqual(new Mesaj(MesajRolu.Bot, "Arayüz bir sözleşmedir.", T0.AddSeconds(5)), s.Mesajlar[1]);
        Assert.AreEqual("C# interface nedir?", s.Baslik);   // ikinci soru basligi degistirmez
        Assert.AreEqual(T0.AddMinutes(2), s.GuncellemeZamani);
    }

    [TestMethod]
    public void OtomatikBaslik_UzunsaKelimeOrtasindanKesilmez()
    {
        string baslik = Sohbet.BaslikUret("Nesne tabanlı programlamada kalıtım ve çok biçimlilik arasındaki fark nedir");

        Assert.AreEqual("Nesne tabanlı programlamada kalıtım ve…", baslik);
        Assert.IsLessThanOrEqualTo(SohbetKurallari.OtomatikBaslikUzunlugu + 1, baslik.Length);
    }

    [TestMethod]
    public void ElleVerilenBaslik_IlkMesajlaDegismez()
    {
        var s = Sohbet.Yeni("", "m", T0);
        s.YenidenAdlandir(" Ödev soruları ", T0);

        s.SoruCevapEkle("Merhaba", "Selam", T0, T0);

        Assert.AreEqual("Ödev soruları", s.Baslik);
    }

    [TestMethod]
    public void GecmisiTemizle_MesajlarGider_RolModelBaslikKalir()
    {
        var s = Sohbet.Yeni("Rol", "m", T0);
        s.SoruCevapEkle("Soru", "Cevap", T0, T0);

        s.GecmisiTemizle(T0.AddHours(1));

        Assert.IsEmpty(s.Mesajlar);
        Assert.AreEqual("Soru", s.Baslik);
        Assert.AreEqual("Rol", s.SistemTalimati);
        Assert.AreEqual(T0.AddHours(1), s.GuncellemeZamani);
    }

    [TestMethod]
    public void AyarlariDegistir_RolVeModelDegisir()
    {
        var s = Sohbet.Yeni("", "m1", T0);

        s.AyarlariDegistir(HazirRoller.Cevirmen.Talimat, "m2", T0.AddMinutes(3));

        Assert.AreEqual(HazirRoller.Cevirmen.Talimat, s.SistemTalimati);
        Assert.AreEqual("m2", s.Model);
        Assert.AreEqual(T0.AddMinutes(3), s.GuncellemeZamani);
    }

    [TestMethod]
    public void KuralIhlali_DomainHatasi()
    {
        var s = Sohbet.Yeni("", "m", T0);

        Assert.ThrowsExactly<DomainHatasi>(() => s.SoruCevapEkle("   ", "cevap", T0, T0));
        Assert.ThrowsExactly<DomainHatasi>(() => s.SoruCevapEkle(new string('a', SohbetKurallari.AzamiMesajUzunlugu + 1), "c", T0, T0));
        Assert.ThrowsExactly<DomainHatasi>(() => s.SoruCevapEkle("soru", " ", T0, T0));
        Assert.ThrowsExactly<DomainHatasi>(() => s.YenidenAdlandir(new string('b', SohbetKurallari.AzamiBaslikUzunlugu + 1), T0));
        Assert.ThrowsExactly<DomainHatasi>(() => Sohbet.Yeni(new string('c', SohbetKurallari.AzamiTalimatUzunlugu + 1), "m", T0));
        Assert.ThrowsExactly<DomainHatasi>(() => Sohbet.Yeni("", "  ", T0));
        Assert.IsEmpty(s.Mesajlar);
    }

    [TestMethod]
    public void Yukle_BozukMesajVeKimlikReddedilir()
    {
        Mesaj[] gecerli = [new(MesajRolu.Kullanici, "a", T0), new(MesajRolu.Bot, "b", T0)];

        Sohbet s = Sohbet.Yukle(Guid.NewGuid(), "Başlık", "", "m", T0, T0.AddDays(1), gecerli);

        Assert.HasCount(2, s.Mesajlar);
        Assert.AreEqual(T0.AddDays(1), s.GuncellemeZamani);
        Assert.ThrowsExactly<DomainHatasi>(() => Sohbet.Yukle(Guid.Empty, "B", "", "m", T0, T0, gecerli));
        Assert.ThrowsExactly<DomainHatasi>(() => Sohbet.Yukle(Guid.NewGuid(), "B", "", "m", T0, T0, [new(MesajRolu.Bot, "", T0)]));
        Assert.ThrowsExactly<DomainHatasi>(() => Sohbet.Yukle(Guid.NewGuid(), "B", "", "m", T0, T0, [new((MesajRolu)7, "x", T0)]));
    }

    [TestMethod]
    public void HazirRoller_DortRol_AdlarVeTalimatlarDolu()
    {
        Assert.HasCount(4, HazirRoller.Tumu);
        Assert.IsTrue(HazirRoller.Tumu.All(r => r.Ad.Length > 0 && r.Talimat.Length is > 0 and <= SohbetKurallari.AzamiTalimatUzunlugu));
        Assert.HasCount(4, HazirRoller.Tumu.Select(r => r.Ad).Distinct());
    }
}
