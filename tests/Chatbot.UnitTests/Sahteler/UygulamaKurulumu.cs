using Chatbot.Application;
using Chatbot.Application.Anahtar;
using Chatbot.Application.Llm;
using Chatbot.Application.Ortak;
using Chatbot.Application.Sohbetler;
using Chatbot.Domain.Sohbetler;
using Chatbot.Presentation;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Chatbot.UnitTests.Sahteler;

// Gercek Application + Sunum kaydi (MediatR + dogrulama hatti, ChatServisi, AnaSunucu) + sahte dis servisler ve
// sahte gorunum. Her test kendi kurulumunu
// olusturur.
internal sealed class UygulamaKurulumu : IDisposable
{
    private readonly ServiceProvider saglayici;

    public SahteLlm Llm { get; } = new();
    public SahteSohbetDeposu Depo { get; } = new();
    public SahteAnahtarKasasi Kasa { get; } = new();
    public SabitSaat Saat { get; } = new();
    public IMediator Arabulucu { get; }
    public SahteGorunum Gorunum { get; } = new();
    public AnaSunucu Sunucu => saglayici.GetRequiredService<AnaSunucu>();

    public UygulamaKurulumu()
    {
        var servisler = new ServiceCollection();
        // Log yok: MediatR'in lisans kontrolu de ILoggerFactory ister.
        servisler.AddSingleton<ILoggerFactory>(NullLoggerFactory.Instance);
        servisler.AddSingleton(typeof(ILogger<>), typeof(NullLogger<>));
        servisler.UygulamaKatmaniniEkle();
        servisler.SunumKatmaniniEkle();
        servisler.AddSingleton<IAnaGorunum>(Gorunum);
        servisler.AddSingleton<ILlmIstemcisi>(Llm);
        servisler.AddSingleton<ISohbetDeposu>(Depo);
        servisler.AddSingleton<IAnahtarKasasi>(Kasa);
        servisler.AddSingleton<ISaat>(Saat);
        saglayici = servisler.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });
        Arabulucu = saglayici.GetRequiredService<IMediator>();
    }

    // Depoda hazir bir sohbet (istenirse gecmisli).
    public Sohbet SohbetEkle(string talimat = "Kısa cevap ver.", string model = "gemini-b", int soruCevapSayisi = 0)
    {
        var sohbet = Sohbet.Yeni(talimat, model, Saat.Simdi);
        for (int i = 1; i <= soruCevapSayisi; i++)
        {
            sohbet.SoruCevapEkle($"soru {i}", $"cevap {i}", Saat.Simdi, Saat.Simdi);
        }
        Depo.Sohbetler[sohbet.Id] = sohbet;
        return sohbet;
    }

    // Akisin butun parcalarini toplar.
    public async Task<List<string>> GonderAsync(Guid sohbetId, string metin, CancellationToken iptal = default)
    {
        var parcalar = new List<string>();
        await foreach (string parca in Arabulucu.CreateStream(new MesajGonderKomutu(sohbetId, metin), iptal))
        {
            parcalar.Add(parca);
        }
        return parcalar;
    }

    public void Dispose() => saglayici.Dispose();
}
