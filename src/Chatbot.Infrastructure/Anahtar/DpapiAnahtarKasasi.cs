using System.Runtime.Versioning;
using System.Security.Cryptography;
using System.Text;
using Chatbot.Application.Anahtar;
using Chatbot.Application.Ortak;
using Chatbot.Infrastructure.Ayarlar;
using Chatbot.Infrastructure.Sohbetler;
using Microsoft.Extensions.Logging;

namespace Chatbot.Infrastructure.Anahtar;

// API anahtari: %LocalAppData%\Chatbot\anahtar.dat, Windows DPAPI ile sifreli (CurrentUser: sadece bu Windows
// kullanicisi cozebilir; dosya baska bilgisayara/kullaniciya kopyalansa da okunamaz). Anahtar hicbir yerde duz metin
// yazilmaz ve LOGLANMAZ.
// - Dosya yoksa (ilk acilis ya da silindi): null -> arayuz anahtari yeniden ister.
// - Cozulemiyorsa (bozuk ya da baska kullanicidan kopyalanmis): loglanir, null -> yeniden istenir (sonraki kayit uzerine yazar).
// - Okunamaz/yazilamaz (izin yok, disk dolu): DepoHatasi.
[SupportedOSPlatform("windows")]
internal sealed class DpapiAnahtarKasasi(UygulamaYollari yollar, ILogger<DpapiAnahtarKasasi> log) : IAnahtarKasasi
{
    // Ek entropi: ayni kullanicinin baska bir DPAPI verisiyle karismasin.
    private static readonly byte[] Entropi = "YMH219-Chatbot/anahtar"u8.ToArray();

    private string? onbellek;

    public async Task<string?> OkuAsync(CancellationToken iptal)
    {
        if (onbellek is not null && File.Exists(yollar.AnahtarDosyasi))
        {
            return onbellek;
        }
        byte[] sifreli;
        try
        {
            sifreli = await File.ReadAllBytesAsync(yollar.AnahtarDosyasi, iptal);
        }
        catch (Exception hata) when (hata is FileNotFoundException or DirectoryNotFoundException)
        {
            return onbellek = null;
        }
        catch (Exception hata) when (hata is IOException or UnauthorizedAccessException)
        {
            throw new DepoHatasi($"API anahtarı okunamadı: {JsonSohbetDeposu.Neden(hata)}", hata);
        }

        try
        {
            return onbellek = Encoding.UTF8.GetString(ProtectedData.Unprotect(sifreli, Entropi, DataProtectionScope.CurrentUser));
        }
        catch (CryptographicException hata)
        {
            log.LogWarning(hata, "anahtar.dat cozulemedi (bozuk ya da baska kullaniciya ait); anahtar yeniden istenecek");
            return onbellek = null;
        }
    }

    public async Task KaydetAsync(string anahtar, CancellationToken iptal)
    {
        byte[] sifreli = ProtectedData.Protect(Encoding.UTF8.GetBytes(anahtar), Entropi, DataProtectionScope.CurrentUser);
        string gecici = yollar.AnahtarDosyasi + ".tmp";
        try
        {
            Directory.CreateDirectory(yollar.KokKlasor);
            await File.WriteAllBytesAsync(gecici, sifreli, iptal);
            File.Move(gecici, yollar.AnahtarDosyasi, overwrite: true);
        }
        catch (Exception hata) when (hata is IOException or UnauthorizedAccessException)
        {
            throw new DepoHatasi($"API anahtarı kaydedilemedi: {JsonSohbetDeposu.Neden(hata)}", hata);
        }
        onbellek = anahtar;
        log.LogInformation("API anahtari kaydedildi (sifreli)");
    }
}
