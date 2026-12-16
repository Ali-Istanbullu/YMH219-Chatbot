using System.Diagnostics;
using System.Net.Http.Json;
using System.Runtime.CompilerServices;
using System.Text;
using Chatbot.Application.Anahtar;
using Chatbot.Application.Llm;
using Chatbot.Application.Ortak;
using Chatbot.Infrastructure.Ayarlar;
using Microsoft.Extensions.Logging;
using Polly.Timeout;

namespace Chatbot.Infrastructure.Gemini;

// Google Gemini REST istemcisi (HttpClient fabrikadan; yeniden deneme ve zaman asimi hatti BagimlilikKaydi'nda).
//  - Sohbet: POST models/{model}:streamGenerateContent?alt=sse -> cevap SSE ("data: {json}") olaylariyla parca parca.
//  - Anahtar x-goog-api-key basliginda gider (adreste DEGIL: adres loglara dusebilir).
//  - Butun hatalar SohbetHatasi'na cevrilir (tur + Turkce mesaj); Ingilizce ayrinti ic hatada, loga gider.
internal sealed class GeminiIstemcisi(HttpClient http, IAnahtarKasasi kasa, GeminiAyarlari ayarlar,
    ILogger<GeminiIstemcisi> log) : ILlmIstemcisi
{
    private const string AnahtarBasligi = "x-goog-api-key";

    public string VarsayilanModel => ayarlar.VarsayilanModel;
    public IReadOnlyList<string> YedekModeller => ayarlar.YedekModeller;

    public async IAsyncEnumerable<string> CevapAkisiAsync(LlmIstegi istek, [EnumeratorCancellation] CancellationToken iptal)
    {
        string anahtar = await AnahtarGetirAsync(iptal);
        var sure = Stopwatch.StartNew();
        using var mesaj = new HttpRequestMessage(HttpMethod.Post,
            $"models/{Uri.EscapeDataString(istek.Model)}:streamGenerateContent?alt=sse")
        {
            Content = JsonContent.Create(GeminiIstekGovdesi.Olustur(istek)),
        };
        mesaj.Headers.Add(AnahtarBasligi, anahtar);

        using HttpResponseMessage cevap = await GonderAsync(mesaj, iptal);
        await using Stream akis = await OkuAsync(() => cevap.Content.ReadAsStreamAsync(iptal), iptal);
        using var okuyucu = new StreamReader(akis, Encoding.UTF8);

        // Her parca icin ayri sure: akis takilirsa (sunucu susarsa) sonsuza kadar beklenmez.
        using var parcaSiniri = CancellationTokenSource.CreateLinkedTokenSource(iptal);
        int parcaSayisi = 0;
        bool metinGeldi = false;
        while (true)
        {
            parcaSiniri.CancelAfter(ayarlar.ParcaZamanAsimi);
            string? veri = await OkuAsync(() => SonrakiVeriAsync(okuyucu, parcaSiniri.Token), iptal);
            if (veri is null)
            {
                break;   // akis bitti
            }
            GeminiCevapCozucu.Olay olay = GeminiCevapCozucu.OlayCoz(veri);
            if (olay.Metin.Length > 0)
            {
                metinGeldi = true;
                parcaSayisi++;
                yield return olay.Metin;
            }
            if (olay.Engellendi)
            {
                if (!metinGeldi)
                {
                    throw new SohbetHatasi(SohbetHataTuru.IcerikEngellendi);
                }
                log.LogWarning("Cevap guvenlik filtresi yuzunden yarida kesildi");
                break;
            }
        }
        log.LogInformation("Gemini akisi bitti: {Model}, {Parca} parca, {Sure} ms", istek.Model, parcaSayisi,
            sure.ElapsedMilliseconds);
    }

    public async Task<IReadOnlyList<string>> ModelleriGetirAsync(CancellationToken iptal) =>
        GeminiCevapCozucu.ModelleriCoz(await ModelListesiAsync(await AnahtarGetirAsync(iptal), 1000, iptal));

    // Anahtari denemenin en ucuz yolu: tek modellik liste (kota harcamaz).
    public async Task AnahtariDenetleAsync(string anahtar, CancellationToken iptal) =>
        await ModelListesiAsync(anahtar, 1, iptal);

    private async Task<string> ModelListesiAsync(string anahtar, int sayfaBoyutu, CancellationToken iptal)
    {
        using var mesaj = new HttpRequestMessage(HttpMethod.Get, $"models?pageSize={sayfaBoyutu}");
        mesaj.Headers.Add(AnahtarBasligi, anahtar);
        using HttpResponseMessage cevap = await GonderAsync(mesaj, iptal);
        return await OkuAsync(() => cevap.Content.ReadAsStringAsync(iptal), iptal);
    }

    private async Task<string> AnahtarGetirAsync(CancellationToken iptal) =>
        await kasa.OkuAsync(iptal) is { Length: > 0 } anahtar ? anahtar : throw new SohbetHatasi(SohbetHataTuru.AnahtarYok);

    // Istegi gonderir (basliklar gelince doner, govde akisla okunur). Basarisiz durum kodunu SohbetHatasi yapar.
    private async Task<HttpResponseMessage> GonderAsync(HttpRequestMessage mesaj, CancellationToken iptal)
    {
        HttpResponseMessage cevap = await OkuAsync(
            () => http.SendAsync(mesaj, HttpCompletionOption.ResponseHeadersRead, iptal), iptal);
        if (cevap.IsSuccessStatusCode)
        {
            return cevap;
        }
        using (cevap)
        {
            string govde = await OkuAsync(() => cevap.Content.ReadAsStringAsync(iptal), iptal);
            SohbetHatasi hata = GeminiCevapCozucu.DurumHatasi(cevap.StatusCode, govde);
            log.LogWarning(hata.InnerException, "Gemini istegi basarisiz: {Tur}", hata.Tur);
            throw hata;
        }
    }

    // Ag/zaman asimi hatalarini SohbetHatasi'na cevirir. Kullanicinin iptali (Durdur) oldugu gibi gecer.
    private async Task<T> OkuAsync<T>(Func<Task<T>> islem, CancellationToken iptal)
    {
        try
        {
            return await islem();
        }
        catch (OperationCanceledException) when (iptal.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception hata) when (hata is TimeoutRejectedException or OperationCanceledException)
        {
            log.LogWarning(hata, "Gemini zaman asimi");
            throw new SohbetHatasi(SohbetHataTuru.ZamanAsimi, hata);
        }
        catch (Exception hata) when (hata is HttpRequestException or IOException)
        {
            log.LogWarning(hata, "Gemini'ye baglanilamadi");
            throw new SohbetHatasi(SohbetHataTuru.Cevrimdisi, hata);
        }
    }

    // SSE: "data: ..." satirlari, olaylar bos satirla ayrilir (bir olay birden fazla data satiri olabilir).
    internal static async Task<string?> SonrakiVeriAsync(TextReader okuyucu, CancellationToken iptal)
    {
        var veri = new StringBuilder();
        while (await okuyucu.ReadLineAsync(iptal) is { } satir)
        {
            if (satir.Length == 0)
            {
                if (veri.Length > 0)
                {
                    return veri.ToString();
                }
                continue;
            }
            if (satir.StartsWith("data:", StringComparison.Ordinal))
            {
                if (veri.Length > 0)
                {
                    veri.Append('\n');
                }
                veri.Append(satir.AsSpan(5).TrimStart(' '));
            }
            // "event:", "id:", ":" yorum satirlari Gemini'de kullanilmaz; atlanir.
        }
        return veri.Length > 0 ? veri.ToString() : null;
    }
}
