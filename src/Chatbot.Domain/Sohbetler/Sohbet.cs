using Chatbot.Domain.Ortak;

namespace Chatbot.Domain.Sohbetler;

// Bir sohbet: baslik, botun rolu (sistem talimati), kullanilan model ve mesaj gecmisi.
// Gecmis bu sinifin icindeki listede tutulur; disariya sadece okunur liste verilir (degisiklik sadece metotlarla).
// Her degisiklikte GuncellemeZamani yenilenir (sohbet listesi en son kullanilan uste gelecek sekilde siralanir).
public sealed class Sohbet
{
    private readonly List<Mesaj> mesajlar;

    private Sohbet(Guid id, string baslik, string sistemTalimati, string model, DateTimeOffset olusturmaZamani,
        DateTimeOffset guncellemeZamani, List<Mesaj> mesajlar)
    {
        Id = id;
        Baslik = baslik;
        SistemTalimati = sistemTalimati;
        Model = model;
        OlusturmaZamani = olusturmaZamani;
        GuncellemeZamani = guncellemeZamani;
        this.mesajlar = mesajlar;
    }

    public Guid Id { get; }
    public string Baslik { get; private set; }
    public string SistemTalimati { get; private set; }   // bos olabilir: rol verilmemis
    public string Model { get; private set; }
    public DateTimeOffset OlusturmaZamani { get; }
    public DateTimeOffset GuncellemeZamani { get; private set; }
    public IReadOnlyList<Mesaj> Mesajlar => mesajlar;

    // Basligi kullanici degistirdi mi? Degistirmediyse ilk mesajdan otomatik baslik uretilir.
    public bool BaslikOtomatik => Baslik == SohbetKurallari.VarsayilanBaslik;

    public static Sohbet Yeni(string sistemTalimati, string model, DateTimeOffset zaman) =>
        new(Guid.NewGuid(), SohbetKurallari.VarsayilanBaslik, TalimatKontrol(sistemTalimati), ModelKontrol(model),
            zaman, zaman, []);

    // Dosyadan geri yukleme (depo kullanir). Kurallar yine kontrol edilir: elle bozulmus dosya DomainHatasi verir.
    public static Sohbet Yukle(Guid id, string baslik, string sistemTalimati, string model,
        DateTimeOffset olusturmaZamani, DateTimeOffset guncellemeZamani, IEnumerable<Mesaj> mesajlar)
    {
        if (id == Guid.Empty)
        {
            throw new DomainHatasi("Sohbet kimliği boş olamaz.");
        }
        List<Mesaj> liste = mesajlar.ToList();
        if (liste.Any(m => !Enum.IsDefined(m.Rol) || string.IsNullOrWhiteSpace(m.Metin)))
        {
            throw new DomainHatasi("Sohbette geçersiz mesaj var.");
        }
        return new Sohbet(id, BaslikKontrol(baslik), TalimatKontrol(sistemTalimati), ModelKontrol(model),
            olusturmaZamani, guncellemeZamani, liste);
    }

    // Kullanicinin mesaji ve botun cevabi BIRLIKTE eklenir (cevap gelmeden gecmise bir sey yazilmaz; hata olursa
    // gecmis degismez, kullanici ayni mesaji tekrar gonderebilir). Ilk mesajda baslik otomatikse mesajdan uretilir.
    public void SoruCevapEkle(string soru, string cevap, DateTimeOffset soruZamani, DateTimeOffset cevapZamani)
    {
        string temizSoru = MesajKontrol(soru);
        if (string.IsNullOrWhiteSpace(cevap))
        {
            throw new DomainHatasi("Botun cevabı boş olamaz.");
        }
        mesajlar.Add(new Mesaj(MesajRolu.Kullanici, temizSoru, soruZamani));
        mesajlar.Add(new Mesaj(MesajRolu.Bot, cevap.Trim(), cevapZamani));
        if (BaslikOtomatik && mesajlar.Count == 2)
        {
            Baslik = BaslikUret(temizSoru);
        }
        GuncellemeZamani = cevapZamani;
    }

    public void YenidenAdlandir(string baslik, DateTimeOffset zaman)
    {
        Baslik = BaslikKontrol(baslik);
        GuncellemeZamani = zaman;
    }

    public void AyarlariDegistir(string sistemTalimati, string model, DateTimeOffset zaman)
    {
        SistemTalimati = TalimatKontrol(sistemTalimati);
        Model = ModelKontrol(model);
        GuncellemeZamani = zaman;
    }

    // Gecmisi temizler (rol, model ve baslik kalir): bot onceki mesajlari artik hatirlamaz.
    public void GecmisiTemizle(DateTimeOffset zaman)
    {
        mesajlar.Clear();
        GuncellemeZamani = zaman;
    }

    // Ilk mesajin ilk satirindan, kelime ortasindan kesmeden kisa baslik.
    internal static string BaslikUret(string mesaj)
    {
        string satir = mesaj.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .FirstOrDefault() ?? SohbetKurallari.VarsayilanBaslik;
        if (satir.Length <= SohbetKurallari.OtomatikBaslikUzunlugu)
        {
            return satir;
        }
        string kesik = satir[..SohbetKurallari.OtomatikBaslikUzunlugu];
        int bosluk = kesik.LastIndexOf(' ');
        return (bosluk > SohbetKurallari.OtomatikBaslikUzunlugu / 2 ? kesik[..bosluk] : kesik).TrimEnd() + "…";
    }

    private static string MesajKontrol(string mesaj)
    {
        string temiz = mesaj?.Trim() ?? "";
        if (temiz.Length == 0)
        {
            throw new DomainHatasi("Mesaj boş olamaz.");
        }
        if (temiz.Length > SohbetKurallari.AzamiMesajUzunlugu)
        {
            throw new DomainHatasi($"Mesaj en fazla {SohbetKurallari.AzamiMesajUzunlugu} karakter olabilir.");
        }
        return temiz;
    }

    private static string BaslikKontrol(string baslik)
    {
        string temiz = baslik?.Trim() ?? "";
        if (temiz.Length == 0 || temiz.Length > SohbetKurallari.AzamiBaslikUzunlugu)
        {
            throw new DomainHatasi($"Başlık 1-{SohbetKurallari.AzamiBaslikUzunlugu} karakter olmalı.");
        }
        return temiz;
    }

    private static string TalimatKontrol(string talimat)
    {
        string temiz = talimat?.Trim() ?? "";
        if (temiz.Length > SohbetKurallari.AzamiTalimatUzunlugu)
        {
            throw new DomainHatasi($"Rol talimatı en fazla {SohbetKurallari.AzamiTalimatUzunlugu} karakter olabilir.");
        }
        return temiz;
    }

    private static string ModelKontrol(string model)
    {
        string temiz = model?.Trim() ?? "";
        if (temiz.Length == 0 || temiz.Length > SohbetKurallari.AzamiModelAdiUzunlugu)
        {
            throw new DomainHatasi("Model adı geçersiz.");
        }
        return temiz;
    }
}
