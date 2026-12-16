using Chatbot.Application.Anahtar;
using Chatbot.Application.Llm;
using Chatbot.Application.Ortak;
using Chatbot.Application.Sohbetler;
using Chatbot.Infrastructure.Anahtar;
using Chatbot.Infrastructure.Ayarlar;
using Chatbot.Infrastructure.Gemini;
using Chatbot.Infrastructure.Sohbetler;
using Chatbot.Infrastructure.Zaman;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http.Resilience;
using Polly;

namespace Chatbot.Infrastructure;

// Infrastructure servisleri. WinForms'un Program.cs'i cagirir (DI container sadece orada kurulur).
// Loglama (AddLogging + Serilog) Program.cs'te eklenir.
public static class BagimlilikKaydi
{
    public static IServiceCollection AltyapiKatmaniniEkle(this IServiceCollection servisler, UygulamaYollari yollar,
        GeminiAyarlari ayarlar)
    {
        servisler.AddSingleton(yollar);
        servisler.AddSingleton(ayarlar);
        servisler.AddSingleton<ISaat, SistemSaati>();
        servisler.AddSingleton<ISohbetDeposu, JsonSohbetDeposu>();
        servisler.AddSingleton<IAnahtarKasasi, DpapiAnahtarKasasi>();   // Windows'a ozel (testler sahtesini koyar)

        // HttpClient fabrikadan (soket tukenmesi yok). Hat disaridan iceriye:
        //   yeniden deneme (gecici hatada 2 kez, 1 sn / 2 sn bekleyerek) -> tek deneme siniri (ilk cevaba kadar).
        // Akis basladiktan sonraki bekleme GeminiIstemcisi'nde (parca basina sure).
        servisler.AddHttpClient<ILlmIstemcisi, GeminiIstemcisi>(istemci =>
            {
                istemci.BaseAddress = ayarlar.AdresTabani;
                istemci.Timeout = Timeout.InfiniteTimeSpan;   // sureler asagidaki hatta ve parca sinirinda
                istemci.DefaultRequestHeaders.UserAgent.ParseAdd("YMH219-Chatbot/1.0");
            })
            .AddResilienceHandler("gemini", hat =>
            {
                hat.AddRetry(new HttpRetryStrategyOptions
                {
                    MaxRetryAttempts = ayarlar.YenidenDenemeSayisi,
                    Delay = ayarlar.YenidenDenemeBeklemesi,
                    BackoffType = DelayBackoffType.Exponential,
                    UseJitter = false,
                    ShouldHandle = arguman => ValueTask.FromResult(GeciciHata.Mi(arguman.Outcome)),
                });
                hat.AddTimeout(ayarlar.DenemeZamanAsimi);
            });
        return servisler;
    }
}
