using Chatbot.Application.Ortak;
using Chatbot.Domain.Sohbetler;
using FluentValidation;
using MediatR;

namespace Chatbot.Application.Sohbetler;

// ---- Yeni sohbet ----
public sealed record YeniSohbetKomutu(string SistemTalimati, string Model) : IRequest<SohbetDto>;

internal sealed class YeniSohbetDogrulayici : AbstractValidator<YeniSohbetKomutu>
{
    public YeniSohbetDogrulayici()
    {
        RuleFor(k => k.SistemTalimati).Talimat();
        RuleFor(k => k.Model).ModelAdi();
    }
}

internal sealed class YeniSohbetIsleyici(ISohbetDeposu depo, ISaat saat) : IRequestHandler<YeniSohbetKomutu, SohbetDto>
{
    public async Task<SohbetDto> Handle(YeniSohbetKomutu komut, CancellationToken iptal)
    {
        Sohbet sohbet = Sohbet.Yeni(komut.SistemTalimati, komut.Model, saat.Simdi);
        await depo.KaydetAsync(sohbet, iptal);
        return sohbet.Dto();
    }
}

// ---- Rol ve model degistir (sohbete kaydedilir; sonraki mesajlardan itibaren gecerli) ----
public sealed record SohbetAyarlariniDegistirKomutu(Guid Id, string SistemTalimati, string Model) : IRequest;

internal sealed class SohbetAyarlariniDegistirDogrulayici : AbstractValidator<SohbetAyarlariniDegistirKomutu>
{
    public SohbetAyarlariniDegistirDogrulayici()
    {
        RuleFor(k => k.Id).SohbetKimligi();
        RuleFor(k => k.SistemTalimati).Talimat();
        RuleFor(k => k.Model).ModelAdi();
    }
}

internal sealed class SohbetAyarlariniDegistirIsleyici(ISohbetDeposu depo, ISaat saat)
    : IRequestHandler<SohbetAyarlariniDegistirKomutu>
{
    public async Task Handle(SohbetAyarlariniDegistirKomutu komut, CancellationToken iptal)
    {
        Sohbet sohbet = await depo.GerekliGetirAsync(komut.Id, iptal);
        sohbet.AyarlariDegistir(komut.SistemTalimati, komut.Model, saat.Simdi);
        await depo.KaydetAsync(sohbet, iptal);
    }
}

// ---- Yeniden adlandir ----
public sealed record SohbetAdiniDegistirKomutu(Guid Id, string Baslik) : IRequest;

internal sealed class SohbetAdiniDegistirDogrulayici : AbstractValidator<SohbetAdiniDegistirKomutu>
{
    public SohbetAdiniDegistirDogrulayici()
    {
        RuleFor(k => k.Id).SohbetKimligi();
        RuleFor(k => k.Baslik)
            .Must(b => !string.IsNullOrWhiteSpace(b) && b.Trim().Length <= SohbetKurallari.AzamiBaslikUzunlugu)
            .WithMessage($"Başlık 1-{SohbetKurallari.AzamiBaslikUzunlugu} karakter olmalı.");
    }
}

internal sealed class SohbetAdiniDegistirIsleyici(ISohbetDeposu depo, ISaat saat) : IRequestHandler<SohbetAdiniDegistirKomutu>
{
    public async Task Handle(SohbetAdiniDegistirKomutu komut, CancellationToken iptal)
    {
        Sohbet sohbet = await depo.GerekliGetirAsync(komut.Id, iptal);
        sohbet.YenidenAdlandir(komut.Baslik, saat.Simdi);
        await depo.KaydetAsync(sohbet, iptal);
    }
}

// ---- Gecmisi temizle (sohbet kalir, mesajlar silinir) ----
public sealed record GecmisiTemizleKomutu(Guid Id) : IRequest;

internal sealed class GecmisiTemizleDogrulayici : AbstractValidator<GecmisiTemizleKomutu>
{
    public GecmisiTemizleDogrulayici() => RuleFor(k => k.Id).SohbetKimligi();
}

internal sealed class GecmisiTemizleIsleyici(ISohbetDeposu depo, ISaat saat) : IRequestHandler<GecmisiTemizleKomutu>
{
    public async Task Handle(GecmisiTemizleKomutu komut, CancellationToken iptal)
    {
        Sohbet sohbet = await depo.GerekliGetirAsync(komut.Id, iptal);
        sohbet.GecmisiTemizle(saat.Simdi);
        await depo.KaydetAsync(sohbet, iptal);
    }
}

// ---- Sil (sohbet dosyasi tamamen silinir) ----
public sealed record SohbetSilKomutu(Guid Id) : IRequest;

internal sealed class SohbetSilDogrulayici : AbstractValidator<SohbetSilKomutu>
{
    public SohbetSilDogrulayici() => RuleFor(k => k.Id).SohbetKimligi();
}

internal sealed class SohbetSilIsleyici(ISohbetDeposu depo) : IRequestHandler<SohbetSilKomutu>
{
    public Task Handle(SohbetSilKomutu komut, CancellationToken iptal) => depo.SilAsync(komut.Id, iptal);
}
