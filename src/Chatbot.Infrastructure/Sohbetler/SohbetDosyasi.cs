using Chatbot.Domain.Sohbetler;

namespace Chatbot.Infrastructure.Sohbetler;

// Bir sohbetin dosyadaki hali (sohbetler\<id>.json). Surum: ileride bicim degisirse eski dosyalar taninsin.
internal sealed record SohbetDosyasi(
    int Surum,
    Guid Id,
    string Baslik,
    string SistemTalimati,
    string Model,
    DateTimeOffset OlusturmaZamani,
    DateTimeOffset GuncellemeZamani,
    List<MesajKaydi> Mesajlar)
{
    public const int GuncelSurum = 1;

    public static SohbetDosyasi Olustur(Sohbet s) => new(GuncelSurum, s.Id, s.Baslik, s.SistemTalimati, s.Model,
        s.OlusturmaZamani, s.GuncellemeZamani, s.Mesajlar.Select(m => new MesajKaydi(m.Rol, m.Metin, m.Zaman)).ToList());

    // Eksik alan varsa (elle bozulmus dosya) DomainHatasi/NullReference yerine net bir sebep: null doner.
    public Sohbet? SohbeteCevir() =>
        Baslik is null || SistemTalimati is null || Model is null || Mesajlar is null || Mesajlar.Any(m => m is null)
            ? null
            : Sohbet.Yukle(Id, Baslik, SistemTalimati, Model, OlusturmaZamani, GuncellemeZamani,
                Mesajlar.Select(m => new Mesaj(m.Rol, m.Metin ?? "", m.Zaman)));
}

internal sealed record MesajKaydi(MesajRolu Rol, string? Metin, DateTimeOffset Zaman);
