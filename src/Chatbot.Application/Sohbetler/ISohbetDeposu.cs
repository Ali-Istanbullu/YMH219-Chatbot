using Chatbot.Domain.Sohbetler;

namespace Chatbot.Application.Sohbetler;

// Sohbetlerin saklandigi yer (uygulamada her sohbet ayri JSON dosyasi). Okunamazsa/yazilamazsa DepoHatasi.
public interface ISohbetDeposu
{
    Task<IReadOnlyList<Sohbet>> TumunuGetirAsync(CancellationToken iptal);
    Task<Sohbet?> GetirAsync(Guid id, CancellationToken iptal);
    Task KaydetAsync(Sohbet sohbet, CancellationToken iptal);
    Task SilAsync(Guid id, CancellationToken iptal);
}
