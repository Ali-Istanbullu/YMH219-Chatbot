using FluentValidation;
using MediatR;

namespace Chatbot.Application.Ortak;

// MediatR hatti: her komut/sorgu isleyiciye gitmeden once o istek turunun FluentValidation dogrulayicilarindan gecer.
// Hata varsa isleyici hic calismaz, Turkce mesajlarla DogrulamaHatasi firlatilir.
internal sealed class DogrulamaDavranisi<TIstek, TCevap>(IEnumerable<IValidator<TIstek>> dogrulayicilar)
    : IPipelineBehavior<TIstek, TCevap> where TIstek : notnull
{
    public async Task<TCevap> Handle(TIstek istek, RequestHandlerDelegate<TCevap> sonraki, CancellationToken iptal)
    {
        await Dogrulama.DogrulaAsync(dogrulayicilar, istek, iptal);
        return await sonraki(iptal);
    }
}
