using Chatbot.Domain.Sohbetler;
using FluentValidation;

namespace Chatbot.Application.Ortak;

// Birden fazla dogrulayicida tekrar eden kurallar (ayni mesaj her yerde ayni olsun).
internal static class DogrulamaKurallari
{
    public static IRuleBuilderOptions<T, Guid> SohbetKimligi<T>(this IRuleBuilder<T, Guid> kural) =>
        kural.NotEmpty().WithMessage("Bir sohbet seçin.");

    public static IRuleBuilderOptions<T, string> Talimat<T>(this IRuleBuilder<T, string> kural) =>
        kural.NotNull().WithMessage("Rol talimatı boş bırakılabilir ama eksik olamaz.")
            .Must(t => t is null || t.Trim().Length <= SohbetKurallari.AzamiTalimatUzunlugu)
            .WithMessage($"Rol talimatı en fazla {SohbetKurallari.AzamiTalimatUzunlugu} karakter olabilir.");

    public static IRuleBuilderOptions<T, string> ModelAdi<T>(this IRuleBuilder<T, string> kural) =>
        kural.Must(m => !string.IsNullOrWhiteSpace(m) && m.Trim().Length <= SohbetKurallari.AzamiModelAdiUzunlugu)
            .WithMessage("Bir model seçin.");
}
