using Chatbot.Domain.Roller;
using MediatR;

namespace Chatbot.Application.Roller;

public sealed record HazirRollerSorgusu : IRequest<IReadOnlyList<HazirRolDto>>;

internal sealed class HazirRollerIsleyici : IRequestHandler<HazirRollerSorgusu, IReadOnlyList<HazirRolDto>>
{
    public Task<IReadOnlyList<HazirRolDto>> Handle(HazirRollerSorgusu sorgu, CancellationToken iptal) =>
        Task.FromResult<IReadOnlyList<HazirRolDto>>(HazirRoller.Tumu.Select(r => new HazirRolDto(r.Ad, r.Talimat)).ToList());
}
