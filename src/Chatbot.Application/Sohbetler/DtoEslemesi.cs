using Chatbot.Application.Ortak;
using Chatbot.Domain.Sohbetler;

namespace Chatbot.Application.Sohbetler;

internal static class DtoEslemesi
{
    public static SohbetDto Dto(this Sohbet s) => new(s.Id, s.Baslik, s.SistemTalimati, s.Model,
        s.Mesajlar.Select(m => new MesajDto(m.Rol == MesajRolu.Kullanici, m.Metin, m.Zaman)).ToList());

    public static SohbetOzetiDto Ozet(this Sohbet s) => new(s.Id, s.Baslik, s.GuncellemeZamani);

    // Komut gelen sohbet yoksa (baska pencerede/elle silinmis) kullaniciya anlasilir hata.
    public static async Task<Sohbet> GerekliGetirAsync(this ISohbetDeposu depo, Guid id, CancellationToken iptal) =>
        await depo.GetirAsync(id, iptal) ?? throw new DepoHatasi("Sohbet bulunamadı; silinmiş olabilir. Listeyi yenileyin.");
}
