using System.Runtime.CompilerServices;
using Chatbot.Application.Ortak;
using Chatbot.Domain.Sohbetler;
using FluentValidation;
using MediatR;

namespace Chatbot.Application.Sohbetler;

// Kullanicinin mesajini gonderir; botun cevabi parca parca (akis) doner. Sohbet ChatServisi'ne verilir.
public sealed record MesajGonderKomutu(Guid SohbetId, string Metin) : IStreamRequest<string>;

internal sealed class MesajGonderDogrulayici : AbstractValidator<MesajGonderKomutu>
{
    public MesajGonderDogrulayici()
    {
        RuleFor(k => k.SohbetId).SohbetKimligi();
        RuleFor(k => k.Metin)
            .Must(m => !string.IsNullOrWhiteSpace(m)).WithMessage("Bir mesaj yazın.")
            .Must(m => m is null || m.Trim().Length <= SohbetKurallari.AzamiMesajUzunlugu)
            .WithMessage($"Mesaj en fazla {SohbetKurallari.AzamiMesajUzunlugu} karakter olabilir.");
    }
}

internal sealed class MesajGonderIsleyici(ISohbetDeposu depo, ChatServisi chat)
    : IStreamRequestHandler<MesajGonderKomutu, string>
{
    public async IAsyncEnumerable<string> Handle(MesajGonderKomutu komut, [EnumeratorCancellation] CancellationToken iptal)
    {
        Sohbet sohbet = await depo.GerekliGetirAsync(komut.SohbetId, iptal);
        await foreach (string parca in chat.CevapAlAsync(sohbet, komut.Metin, iptal))
        {
            yield return parca;
        }
    }
}
