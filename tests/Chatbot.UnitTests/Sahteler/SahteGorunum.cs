using Chatbot.Application.Sohbetler;
using Chatbot.Presentation;

namespace Chatbot.UnitTests.Sahteler;

// Formun yerine: sunucunun gosterdiklerini kaydeder, sorulara hazir cevap verir.
internal sealed class SahteGorunum : IAnaGorunum
{
    public event EventHandler? Yuklendi;
#pragma warning disable CS0067 // olaylar testte tetiklenmiyor: testler sunucunun gorevlerini dogrudan cagirir
    public event EventHandler? GonderIstendi;
    public event EventHandler? DurdurIstendi;
    public event EventHandler? MesajMetniDegisti;
    public event EventHandler? YeniSohbetIstendi;
    public event EventHandler<Guid>? SohbetSecildi;
    public event EventHandler? YenidenAdlandirIstendi;
    public event EventHandler? SohbetSilIstendi;
    public event EventHandler? GecmisiTemizleIstendi;
    public event EventHandler? ModelDegisti;
    public event EventHandler<int>? RolSecildi;
    public event EventHandler? TalimatDegisti;
    public event EventHandler? AnahtarIstendi;
    public event EventHandler? Kapaniyor;
#pragma warning restore CS0067

    public string MesajMetni { get; set; } = "";
    public string SistemTalimati { get; set; } = "";
    public string? SeciliModel { get; set; }

    public IReadOnlyList<string> Roller { get; private set; } = [];
    public int SeciliRol { get; private set; } = -1;
    public IReadOnlyList<string> Modeller { get; private set; } = [];
    public IReadOnlyList<SohbetOzetiDto> Sohbetler { get; private set; } = [];
    public Guid? SeciliSohbet { get; private set; }
    public List<MesajGorunumu> Ekrandakiler { get; } = [];
    public string? BotCevabi { get; private set; }       // akista son gosterilen (null: balon yok)
    public int GuncellemeSayisi { get; private set; }
    public bool Gonderiyor { get; private set; }
    public (int Karakter, int Azami) Sayac { get; private set; }
    public (string Mesaj, DurumTuru Tur) Durum { get; private set; }
    public List<(string Baslik, string Mesaj)> Hatalar { get; } = [];
    public List<string> Onaylar { get; } = [];
    public List<string?> AnahtarSorulari { get; } = [];

    // Sorulara verilecek cevaplar.
    public bool OnayCevabi { get; set; } = true;
    public Queue<string?> AnahtarCevaplari { get; } = new();
    public string? YeniAdCevabi { get; set; }

    // Akis sirasinda (her guncellemede) calisir: "Durdur"a basmak gibi.
    public Action? GuncellemedeYap { get; set; }

    public void Yukle() => Yuklendi?.Invoke(this, EventArgs.Empty);

    public void RolleriGoster(IReadOnlyList<string> adlar) => Roller = adlar;
    public void RolSec(int sira) => SeciliRol = sira;

    public void ModelleriGoster(IReadOnlyList<string> modeller, string secili)
    {
        Modeller = modeller.ToList();
        SeciliModel = secili;
    }

    public void SohbetleriGoster(IReadOnlyList<SohbetOzetiDto> sohbetler, Guid? secili)
    {
        Sohbetler = sohbetler;
        SeciliSohbet = secili;
    }

    public void SohbetiGoster(IReadOnlyList<MesajGorunumu> mesajlar)
    {
        Ekrandakiler.Clear();
        Ekrandakiler.AddRange(mesajlar);
        BotCevabi = null;
    }

    public void MesajEkle(MesajGorunumu mesaj) => Ekrandakiler.Add(mesaj);

    public void BotCevabiBaslat() => BotCevabi = "";

    public void BotCevabiniGuncelle(string html)
    {
        BotCevabi = html;
        GuncellemeSayisi++;
        GuncellemedeYap?.Invoke();
    }

    public void GonderiyorGoster(bool gonderiyor) => Gonderiyor = gonderiyor;
    public void SayaciGoster(int karakter, int azami) => Sayac = (karakter, azami);
    public void DurumGoster(string mesaj, DurumTuru tur) => Durum = (mesaj, tur);
    public void HataGoster(string baslik, string mesaj) => Hatalar.Add((baslik, mesaj));

    public bool OnayIste(string soru)
    {
        Onaylar.Add(soru);
        return OnayCevabi;
    }

    public string? AnahtarIste(string? hataMesaji)
    {
        AnahtarSorulari.Add(hataMesaji);
        return AnahtarCevaplari.Count > 0 ? AnahtarCevaplari.Dequeue() : null;
    }

    public string? YeniAdIste(string mevcutAd) => YeniAdCevabi;

    public void Durdur() => DurdurIstendi?.Invoke(this, EventArgs.Empty);
}
