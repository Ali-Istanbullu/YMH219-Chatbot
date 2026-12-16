using Chatbot.Application.Anahtar;
using Chatbot.Application.Llm;
using Chatbot.Infrastructure;
using Chatbot.Infrastructure.Ayarlar;
using Microsoft.Extensions.DependencyInjection;

namespace Chatbot.UnitTests.Sahteler;

// Gercek Infrastructure kaydi (HttpClient + yeniden deneme hatti dahil), ag yerine SahteHttpIsleyici, DPAPI yerine
// SahteAnahtarKasasi. Sureler kisa: deneme 300 ms, bekleme 1 ms, parca arasi 300 ms.
internal sealed class AltyapiKurulumu : IDisposable
{
    private readonly ServiceProvider saglayici;

    public SahteHttpIsleyici Http { get; } = new();
    public SahteAnahtarKasasi Kasa { get; } = new() { Anahtar = "AIza-test" };
    public ILlmIstemcisi Llm => saglayici.GetRequiredService<ILlmIstemcisi>();

    public AltyapiKurulumu()
    {
        var ayarlar = new GeminiAyarlari
        {
            DenemeZamanAsimi = TimeSpan.FromMilliseconds(300),
            YenidenDenemeBeklemesi = TimeSpan.FromMilliseconds(1),
            ParcaZamanAsimi = TimeSpan.FromMilliseconds(300),
        };
        var servisler = new ServiceCollection();
        servisler.AddLogging();
        servisler.AltyapiKatmaniniEkle(new UygulamaYollari(Path.GetTempPath()), ayarlar);
        servisler.AddSingleton<IAnahtarKasasi>(Kasa);   // son kayit gecerli
        servisler.ConfigureHttpClientDefaults(b => b.ConfigurePrimaryHttpMessageHandler(() => Http));
        saglayici = servisler.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true });
    }

    public void Dispose() => saglayici.Dispose();
}
