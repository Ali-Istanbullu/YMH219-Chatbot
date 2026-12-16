using Chatbot.Domain.Sohbetler;
using MediatR;

namespace Chatbot.Application.Sohbetler;

// Sol listedeki sohbetler: en son kullanilan en ustte.
public sealed record SohbetlerSorgusu : IRequest<IReadOnlyList<SohbetOzetiDto>>;

internal sealed class SohbetlerIsleyici(ISohbetDeposu depo) : IRequestHandler<SohbetlerSorgusu, IReadOnlyList<SohbetOzetiDto>>
{
    public async Task<IReadOnlyList<SohbetOzetiDto>> Handle(SohbetlerSorgusu sorgu, CancellationToken iptal) =>
        (await depo.TumunuGetirAsync(iptal)).OrderByDescending(s => s.GuncellemeZamani).Select(s => s.Ozet()).ToList();
}

// Secilen sohbetin tamami (mesajlar, rol, model).
public sealed record SohbetSorgusu(Guid Id) : IRequest<SohbetDto>;

internal sealed class SohbetIsleyici(ISohbetDeposu depo) : IRequestHandler<SohbetSorgusu, SohbetDto>
{
    public async Task<SohbetDto> Handle(SohbetSorgusu sorgu, CancellationToken iptal)
    {
        Sohbet sohbet = await depo.GerekliGetirAsync(sorgu.Id, iptal);
        return sohbet.Dto();
    }
}
