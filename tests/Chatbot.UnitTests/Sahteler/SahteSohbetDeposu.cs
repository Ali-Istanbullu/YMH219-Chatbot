using Chatbot.Application.Ortak;
using Chatbot.Application.Sohbetler;
using Chatbot.Domain.Sohbetler;

namespace Chatbot.UnitTests.Sahteler;

// Bellekte sohbetler. KayitSayisi: kac kez kaydedildi. Bozuk = true: her islem DepoHatasi.
internal sealed class SahteSohbetDeposu : ISohbetDeposu
{
    public Dictionary<Guid, Sohbet> Sohbetler { get; } = [];
    public int KayitSayisi { get; private set; }
    public bool Bozuk { get; set; }

    public Task<IReadOnlyList<Sohbet>> TumunuGetirAsync(CancellationToken iptal)
    {
        Kontrol();
        return Task.FromResult<IReadOnlyList<Sohbet>>(Sohbetler.Values.ToList());
    }

    public Task<Sohbet?> GetirAsync(Guid id, CancellationToken iptal)
    {
        Kontrol();
        return Task.FromResult(Sohbetler.GetValueOrDefault(id));
    }

    public Task KaydetAsync(Sohbet sohbet, CancellationToken iptal)
    {
        Kontrol();
        Sohbetler[sohbet.Id] = sohbet;
        KayitSayisi++;
        return Task.CompletedTask;
    }

    public Task SilAsync(Guid id, CancellationToken iptal)
    {
        Kontrol();
        Sohbetler.Remove(id);
        return Task.CompletedTask;
    }

    private void Kontrol()
    {
        if (Bozuk)
        {
            throw new DepoHatasi("Sohbetler okunamadı: disk dolu.");
        }
    }
}
