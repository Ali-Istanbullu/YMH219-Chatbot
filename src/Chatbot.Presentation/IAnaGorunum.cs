using Chatbot.Application.Sohbetler;

namespace Chatbot.Presentation;

// Ana pencerenin sunucuya gosterdigi yuz (pasif gorunum): sadece gosterir ve kullanicinin ne yaptigini olayla bildirir.
// Hicbir karar vermez; ne gosterilecegine AnaSunucu karar verir. Testlerde SahteGorunum bunu uygular.
public interface IAnaGorunum
{
    // ---- Kullanici bir sey yapti ----
    event EventHandler? Yuklendi;
    event EventHandler? GonderIstendi;          // Gonder dugmesi / Enter
    event EventHandler? DurdurIstendi;          // cevap gelirken Durdur
    event EventHandler? MesajMetniDegisti;
    event EventHandler? YeniSohbetIstendi;
    event EventHandler<Guid>? SohbetSecildi;
    event EventHandler? YenidenAdlandirIstendi;
    event EventHandler? SohbetSilIstendi;
    event EventHandler? GecmisiTemizleIstendi;
    event EventHandler? ModelDegisti;
    event EventHandler<int>? RolSecildi;        // hazir rol listesindeki sira (son sira: ozel talimat)
    event EventHandler? TalimatDegisti;         // talimat kutusundan cikildi (elle yazildi)
    event EventHandler? AnahtarIstendi;         // "API anahtari" dugmesi
    event EventHandler? Kapaniyor;

    // ---- Kullanicinin girdigi/sectigi ----
    string MesajMetni { get; set; }
    string SistemTalimati { get; set; }
    string? SeciliModel { get; }

    // ---- Gosterilecekler ----
    void RolleriGoster(IReadOnlyList<string> adlar);
    void RolSec(int sira);
    void ModelleriGoster(IReadOnlyList<string> modeller, string secili);
    void SohbetleriGoster(IReadOnlyList<SohbetOzetiDto> sohbetler, Guid? secili);
    void SohbetiGoster(IReadOnlyList<MesajGorunumu> mesajlar);
    void MesajEkle(MesajGorunumu mesaj);
    void BotCevabiBaslat();                      // "yaziyor..." balonu
    void BotCevabiniGuncelle(string html);       // akista gelen kadar cevap
    void GonderiyorGoster(bool gonderiyor);      // Gonder <-> Durdur, liste/ayarlar kilitlenir
    void SayaciGoster(int karakter, int azami);
    void DurumGoster(string mesaj, DurumTuru tur);

    // ---- Kullaniciya sorulacaklar (pencere acar) ----
    void HataGoster(string baslik, string mesaj);
    bool OnayIste(string soru);
    string? AnahtarIste(string? hataMesaji);     // null: vazgecti
    string? YeniAdIste(string mevcutAd);         // null: vazgecti
}
