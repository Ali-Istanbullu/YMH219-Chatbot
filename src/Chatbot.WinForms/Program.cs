using Chatbot.Application;
using Chatbot.Infrastructure;
using Chatbot.Infrastructure.Ayarlar;
using Chatbot.Infrastructure.Gunluk;
using Chatbot.Presentation;
using Chatbot.WinForms.Formlar;
using Chatbot.WinForms.Platform;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Serilog;
using Serilog.Core;
using WinFormsUygulamasi = System.Windows.Forms.Application;

namespace Chatbot.WinForms;

// ================================================================================
//  CHATBOT BASLANGIC NOKTASI ve "KOMPOZISYON KOKU"
//   1) Genel hata yakalayici ve log
//   2) Katmanlar birbirine baglanir: DI container SADECE burada kurulur
//   3) Pencere acilir; kapaninca suren istek birakilir
// ================================================================================
internal static class Program
{
    // Smoke testi exe'yi gecici bir veri klasoruyle acar (gercek sohbetlere ve anahtara dokunmaz).
    internal const string VeriKlasoruDegiskeni = "CHATBOT_VERI_KLASORU";

    [STAThread]
    private static void Main()
    {
        var genelHataYakalayici = new GenelHataYakalayici();
        genelHataYakalayici.Kur();

        ApplicationConfiguration.Initialize();

        UygulamaYollari yollar = Environment.GetEnvironmentVariable(VeriKlasoruDegiskeni) is { Length: > 0 } klasor
            ? new UygulamaYollari(klasor)
            : UygulamaYollari.Varsayilan();
        using Logger gunluk = GunlukKurulumu.Olustur(yollar);
        genelHataYakalayici.GunluguAta(gunluk);
        gunluk.Information("Chatbot {Surum} acildi", WinFormsUygulamasi.ProductVersion);

        try
        {
            using ServiceProvider servisler = ServisleriKur(yollar, gunluk);
            servisler.GetRequiredService<AnaSunucu>();   // sunucu olusurken formun olaylarina baglanir
            WinFormsUygulamasi.Run(servisler.GetRequiredService<AnaForm>());
        }
        catch (Exception hata) when (!DerlemeModu.HataAyiklamaMi)   // Debug'da debugger dursun
        {
            gunluk.Fatal(hata, "Chatbot baslatilamadi");
            MessageBox.Show("Chatbot başlatılamadı. Ayrıntı log dosyasında.", GenelHataYakalayici.Baslik,
                MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            gunluk.Information("Chatbot kapandi");
        }
    }

    // ================= DI KURULUMU (hepsi Singleton: tek pencere) =================
    // internal: smoke testleri ayni kayitlarla container'i kurabilsin.
    internal static ServiceProvider ServisleriKur(UygulamaYollari yollar, Serilog.ILogger gunluk)
    {
        var servisler = new ServiceCollection();
        servisler.AddLogging(log => log.AddSerilog(gunluk));
        servisler.UygulamaKatmaniniEkle();
        servisler.AltyapiKatmaniniEkle(yollar, new GeminiAyarlari());
        servisler.SunumKatmaniniEkle();

        // ---- Pencere: hem kendisi (Application.Run) hem gorunum (AnaSunucu) olarak ayni ornek ----
        servisler.AddSingleton<AnaForm>();
        servisler.AddSingleton<IAnaGorunum>(saglayici => saglayici.GetRequiredService<AnaForm>());

        return servisler.BuildServiceProvider(new ServiceProviderOptions
        {
            ValidateOnBuild = true,
            ValidateScopes = true,
        });
    }
}
