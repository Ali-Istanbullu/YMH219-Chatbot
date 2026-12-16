using Chatbot.Application.Ortak;
using Chatbot.Application.Sohbetler;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;

namespace Chatbot.Application;

// Application katmaninin servisleri. WinForms'un Program.cs'i cagirir (DI container sadece orada kurulur).
// MediatR lisans anahtari koda/repoya YAZILMAZ: MediatR onu MEDIATR_LICENSE_KEY ortam degiskeninden kendisi okur;
// yoksa sadece bir uyari loglar (islevsellik kisitlanmaz).
public static class BagimlilikKaydi
{
    public static IServiceCollection UygulamaKatmaniniEkle(this IServiceCollection servisler)
    {
        servisler.AddMediatR(ayar =>
        {
            ayar.RegisterServicesFromAssembly(typeof(BagimlilikKaydi).Assembly);
            ayar.AddOpenBehavior(typeof(DogrulamaDavranisi<,>));
            ayar.AddOpenStreamBehavior(typeof(AkisDogrulamaDavranisi<,>));
        });
        // Dogrulayicilar durumsuz: masaustu uygulamasinda istek kapsami (scope) yok, tek ornek yeterli.
        servisler.AddValidatorsFromAssembly(typeof(BagimlilikKaydi).Assembly, ServiceLifetime.Singleton,
            includeInternalTypes: true);
        servisler.AddSingleton<ChatServisi>();
        return servisler;
    }
}
