using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Unicode;
using Chatbot.Application.Ortak;
using Chatbot.Application.Sohbetler;
using Chatbot.Domain.Ortak;
using Chatbot.Domain.Sohbetler;
using Chatbot.Infrastructure.Ayarlar;
using Microsoft.Extensions.Logging;

namespace Chatbot.Infrastructure.Sohbetler;

// Sohbetler: %LocalAppData%\Chatbot\sohbetler\<id>.json (her sohbet ayri dosya; biri bozulursa digerleri etkilenmez).
// Dosyalar ilk istekte bir kez okunur, sonra bellekte tutulur; her degisiklikte o sohbetin dosyasi butunuyle yeniden
// yazilir (once gecici dosyaya, sonra yerine: yari yazilmis dosya kalmaz).
// - Klasor yoksa: bos liste. Klasor/dosya silinmisse ilk yazmada yeniden olusur.
// - Bozuk dosya (elle bozulmus JSON ya da kurala uymayan icerik): <ad>.bozuk-<zaman>.json olarak yedeklenir, loglanir,
//   digerleriyle devam edilir.
// - Okunamaz/yazilamaz (izin yok, kilitli, disk dolu): DepoHatasi (Turkce sebep), ayrinti loga.
internal sealed class JsonSohbetDeposu(UygulamaYollari yollar, ILogger<JsonSohbetDeposu> log) : ISohbetDeposu, IDisposable
{
    // Turkce harfler dosyada okunur kalsin; rol "Kullanici"/"Bot" diye yazilsin.
    private static readonly JsonSerializerOptions JsonAyarlari = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.Create(UnicodeRanges.All),
        Converters = { new JsonStringEnumConverter() },
    };

    private readonly SemaphoreSlim kilit = new(1, 1);
    private Dictionary<Guid, Sohbet>? sohbetler;

    public async Task<IReadOnlyList<Sohbet>> TumunuGetirAsync(CancellationToken iptal)
    {
        await kilit.WaitAsync(iptal);
        try
        {
            return (await YukleAsync(iptal)).Values.ToList();
        }
        finally
        {
            kilit.Release();
        }
    }

    public async Task<Sohbet?> GetirAsync(Guid id, CancellationToken iptal)
    {
        await kilit.WaitAsync(iptal);
        try
        {
            return (await YukleAsync(iptal)).GetValueOrDefault(id);
        }
        finally
        {
            kilit.Release();
        }
    }

    public async Task KaydetAsync(Sohbet sohbet, CancellationToken iptal)
    {
        await kilit.WaitAsync(iptal);
        try
        {
            Dictionary<Guid, Sohbet> hepsi = await YukleAsync(iptal);
            try
            {
                await YazAsync(sohbet, iptal);
            }
            catch (DepoHatasi)
            {
                // Bellekteki hali diskteki ile ayni kalsin: bir sonraki istekte dosyadan yeniden okunur.
                sohbetler = null;
                throw;
            }
            hepsi[sohbet.Id] = sohbet;
        }
        finally
        {
            kilit.Release();
        }
    }

    public async Task SilAsync(Guid id, CancellationToken iptal)
    {
        await kilit.WaitAsync(iptal);
        try
        {
            Dictionary<Guid, Sohbet> hepsi = await YukleAsync(iptal);
            try
            {
                File.Delete(Yol(id));   // dosya zaten yoksa hata vermez
            }
            catch (Exception hata) when (hata is IOException or UnauthorizedAccessException)
            {
                throw new DepoHatasi($"Sohbet silinemedi: {Neden(hata)}", hata);
            }
            hepsi.Remove(id);
        }
        finally
        {
            kilit.Release();
        }
    }

    public void Dispose() => kilit.Dispose();

    private string Yol(Guid id) => Path.Combine(yollar.SohbetKlasoru, $"{id:N}.json");

    private async Task<Dictionary<Guid, Sohbet>> YukleAsync(CancellationToken iptal)
    {
        if (sohbetler is not null)
        {
            return sohbetler;
        }
        var sonuc = new Dictionary<Guid, Sohbet>();
        string[] dosyalar;
        try
        {
            dosyalar = Directory.Exists(yollar.SohbetKlasoru)
                ? Directory.GetFiles(yollar.SohbetKlasoru, "*.json").Where(d => !d.Contains(".bozuk-")).ToArray()
                : [];
        }
        catch (Exception hata) when (hata is IOException or UnauthorizedAccessException)
        {
            throw new DepoHatasi($"Sohbetler okunamadı: {Neden(hata)}", hata);
        }
        foreach (string dosya in dosyalar)
        {
            if (await DosyaOkuAsync(dosya, iptal) is { } sohbet)
            {
                sonuc[sohbet.Id] = sohbet;
            }
        }
        return sohbetler = sonuc;
    }

    private async Task<Sohbet?> DosyaOkuAsync(string dosya, CancellationToken iptal)
    {
        string json;
        try
        {
            json = await File.ReadAllTextAsync(dosya, iptal);
        }
        catch (Exception hata) when (hata is FileNotFoundException or DirectoryNotFoundException)
        {
            return null;   // tam bu sirada silindi
        }
        catch (Exception hata) when (hata is IOException or UnauthorizedAccessException)
        {
            throw new DepoHatasi($"Sohbet dosyası okunamadı: {Neden(hata)}", hata);
        }

        try
        {
            Sohbet? sohbet = JsonSerializer.Deserialize<SohbetDosyasi>(json, JsonAyarlari)?.SohbeteCevir();
            if (sohbet is not null && Path.GetFileNameWithoutExtension(dosya) == sohbet.Id.ToString("N"))
            {
                return sohbet;
            }
            BozukDosyayiYedekle(dosya, null);
        }
        catch (Exception hata) when (hata is JsonException or DomainHatasi)
        {
            BozukDosyayiYedekle(dosya, hata);
        }
        return null;
    }

    private void BozukDosyayiYedekle(string dosya, Exception? sebep)
    {
        string yedek = Path.ChangeExtension(dosya, null) + $".bozuk-{DateTime.Now:yyyyMMdd-HHmmss}.json";
        try
        {
            File.Move(dosya, yedek, overwrite: true);
            log.LogWarning(sebep, "Bozuk sohbet dosyasi {Yedek} olarak yedeklendi, atlaniyor", Path.GetFileName(yedek));
        }
        catch (Exception hata) when (hata is IOException or UnauthorizedAccessException)
        {
            // Yedeklenemese de diger sohbetler acilsin; bu dosya sadece atlanir.
            log.LogWarning(hata, "Bozuk sohbet dosyasi {Dosya} yedeklenemedi, atlaniyor", Path.GetFileName(dosya));
        }
    }

    private async Task YazAsync(Sohbet sohbet, CancellationToken iptal)
    {
        string json = JsonSerializer.Serialize(SohbetDosyasi.Olustur(sohbet), JsonAyarlari);
        string yol = Yol(sohbet.Id);
        string gecici = yol + ".tmp";
        try
        {
            Directory.CreateDirectory(yollar.SohbetKlasoru);
            await File.WriteAllTextAsync(gecici, json, iptal);
            File.Move(gecici, yol, overwrite: true);
        }
        catch (Exception hata) when (hata is IOException or UnauthorizedAccessException)
        {
            throw new DepoHatasi($"Sohbet kaydedilemedi: {Neden(hata)}", hata);
        }
    }

    // Kullaniciya giden Turkce sebep (ayrintili Ingilizce mesaj sadece logda).
    internal static string Neden(Exception hata) => hata switch
    {
        UnauthorizedAccessException => "dosyaya erişim izni yok.",
        DirectoryNotFoundException => "klasör bulunamadı.",
        _ => "dosya başka bir programda açık ya da disk dolu.",
    };
}
