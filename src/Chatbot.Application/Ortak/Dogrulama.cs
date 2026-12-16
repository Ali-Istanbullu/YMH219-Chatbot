using FluentValidation;

namespace Chatbot.Application.Ortak;

// Iki MediatR davranisinin (normal ve akis) ortak dogrulama adimi.
internal static class Dogrulama
{
    public static async Task DogrulaAsync<TIstek>(IEnumerable<IValidator<TIstek>> dogrulayicilar, TIstek istek,
        CancellationToken iptal)
    {
        if (!dogrulayicilar.Any())
        {
            return;
        }
        var baglam = new ValidationContext<TIstek>(istek);
        FluentValidation.Results.ValidationResult[] sonuclar =
            await Task.WhenAll(dogrulayicilar.Select(d => d.ValidateAsync(baglam, iptal)));
        List<string> mesajlar = sonuclar
            .SelectMany(s => s.Errors)
            .Select(h => h.ErrorMessage)
            .Distinct()
            .ToList();
        if (mesajlar.Count > 0)
        {
            throw new DogrulamaHatasi(mesajlar);
        }
    }
}
