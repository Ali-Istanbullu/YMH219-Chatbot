using Chatbot.Application.Llm;
using FluentValidation;
using MediatR;

namespace Chatbot.Application.Anahtar;

// Kullanicinin girdigi API anahtari once servise denetletilir, gecerliyse sifreli kaydedilir. Gecersiz anahtar
// KAYDEDILMEZ (onceki anahtar varsa o kalir).
public sealed record AnahtarKaydetKomutu(string Anahtar) : IRequest;

internal sealed class AnahtarKaydetDogrulayici : AbstractValidator<AnahtarKaydetKomutu>
{
    public const int AzamiUzunluk = 200;

    public AnahtarKaydetDogrulayici()
    {
        RuleFor(k => k.Anahtar)
            .NotEmpty().WithMessage("API anahtarını girin.")
            .Must(a => a.Trim().Length <= AzamiUzunluk && !a.Trim().Any(char.IsWhiteSpace))
            .WithMessage("API anahtarı boşluk içeremez; Google AI Studio'dan kopyaladığınız anahtarı yapıştırın.");
    }
}

internal sealed class AnahtarKaydetIsleyici(ILlmIstemcisi llm, IAnahtarKasasi kasa) : IRequestHandler<AnahtarKaydetKomutu>
{
    public async Task Handle(AnahtarKaydetKomutu komut, CancellationToken iptal)
    {
        string anahtar = komut.Anahtar.Trim();
        await llm.AnahtariDenetleAsync(anahtar, iptal);
        await kasa.KaydetAsync(anahtar, iptal);
    }
}
