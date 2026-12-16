using Chatbot.Infrastructure.Ayarlar;
using Serilog;
using Serilog.Core;

namespace Chatbot.Infrastructure.Gunluk;

// Serilog: logs klasorunde tarih-saatli satirlar, dosya 1 MB'a gelince yenisi acilir, en fazla 5 dosya (en eskisi
// otomatik silinir). Mesaj metinleri, cevaplar ve API anahtari LOGLANMAZ (sadece model, sure, uzunluk, hata).
public static class GunlukKurulumu
{
    public static Logger Olustur(UygulamaYollari yollar) => new LoggerConfiguration()
        .MinimumLevel.Information()
        .MinimumLevel.Override("System.Net.Http", Serilog.Events.LogEventLevel.Warning)   // istek adresleri loga dolmasin
        .WriteTo.File(
            Path.Combine(yollar.LogKlasoru, "chatbot.log"),
            outputTemplate: "{Timestamp:yyyy-MM-dd HH:mm:ss.fff zzz} [{Level:u3}] {SourceContext}: {Message:lj}{NewLine}{Exception}",
            fileSizeLimitBytes: 1024 * 1024,
            rollOnFileSizeLimit: true,
            retainedFileCountLimit: 5)
        .CreateLogger();
}
