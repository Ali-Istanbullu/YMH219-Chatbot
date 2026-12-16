using System.Runtime.CompilerServices;
using FluentValidation;
using MediatR;

namespace Chatbot.Application.Ortak;

// Akisli istekler (mesaj gonder: cevap parca parca gelir) icin ayni dogrulama. Ilk parca istenmeden once dogrular;
// gecersizse isleyici hic calismaz (Gemini'ye istek gitmez).
internal sealed class AkisDogrulamaDavranisi<TIstek, TCevap>(IEnumerable<IValidator<TIstek>> dogrulayicilar)
    : IStreamPipelineBehavior<TIstek, TCevap> where TIstek : IStreamRequest<TCevap>
{
    public async IAsyncEnumerable<TCevap> Handle(TIstek istek, StreamHandlerDelegate<TCevap> sonraki,
        [EnumeratorCancellation] CancellationToken iptal)
    {
        await Dogrulama.DogrulaAsync(dogrulayicilar, istek, iptal);
        await foreach (TCevap parca in sonraki().WithCancellation(iptal))
        {
            yield return parca;
        }
    }
}
