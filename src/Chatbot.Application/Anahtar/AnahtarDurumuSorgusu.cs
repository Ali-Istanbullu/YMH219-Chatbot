using MediatR;

namespace Chatbot.Application.Anahtar;

// Kayitli bir API anahtari var mi? (Acilista yoksa arayuz anahtari ister.)
public sealed record AnahtarDurumuSorgusu : IRequest<bool>;

internal sealed class AnahtarDurumuIsleyici(IAnahtarKasasi kasa) : IRequestHandler<AnahtarDurumuSorgusu, bool>
{
    public async Task<bool> Handle(AnahtarDurumuSorgusu sorgu, CancellationToken iptal) =>
        !string.IsNullOrEmpty(await kasa.OkuAsync(iptal));
}
