using System.Net;
using System.Text.Json;
using Chatbot.Application.Ortak;

namespace Chatbot.Infrastructure.Gemini;

// Gemini cevaplarini cozer. Akista her olay bir GenerateContentResponse JSON'udur:
//   { "candidates": [ { "content": { "parts": [ { "text": "..." } ] }, "finishReason": "STOP" } ],
//     "promptFeedback": { "blockReason": "SAFETY" } }
// Hata cevabi: { "error": { "code": 400, "message": "...", "status": "INVALID_ARGUMENT",
//                            "details": [ { "reason": "API_KEY_INVALID" } ] } }
internal static class GeminiCevapCozucu
{
    // Cevabi guvenlik nedeniyle kesen bitis sebepleri.
    private static readonly HashSet<string> EngelSebepleri =
        ["SAFETY", "PROHIBITED_CONTENT", "BLOCKLIST", "SPII", "RECITATION", "IMAGE_SAFETY"];

    // Bir akis olayindaki metin parcasi ve cevabin engellenip engellenmedigi.
    public sealed record Olay(string Metin, bool Engellendi);

    public static Olay OlayCoz(string json)
    {
        try
        {
            using JsonDocument belge = JsonDocument.Parse(json);
            JsonElement kok = belge.RootElement;
            if (kok.TryGetProperty("error", out JsonElement hata))
            {
                throw HataCoz(hata, null);
            }
            if (kok.TryGetProperty("promptFeedback", out JsonElement geribildirim)
                && geribildirim.TryGetProperty("blockReason", out _))
            {
                return new Olay("", Engellendi: true);
            }
            if (!kok.TryGetProperty("candidates", out JsonElement adaylar) || adaylar.GetArrayLength() == 0)
            {
                return new Olay("", false);   // sadece kullanim bilgisi olan olay
            }
            JsonElement aday = adaylar[0];
            string metin = "";
            if (aday.TryGetProperty("content", out JsonElement icerik) && icerik.TryGetProperty("parts", out JsonElement parcalar))
            {
                metin = string.Concat(parcalar.EnumerateArray()
                    .Where(p => !(p.TryGetProperty("thought", out JsonElement d) && d.ValueKind == JsonValueKind.True))   // modelin "dusunce" parcalari gosterilmez
                    .Select(p => p.TryGetProperty("text", out JsonElement t) ? t.GetString() : null)
                    .Where(t => t is not null));
            }
            bool engellendi = aday.TryGetProperty("finishReason", out JsonElement sebep)
                && EngelSebepleri.Contains(sebep.GetString() ?? "");
            return new Olay(metin, engellendi);
        }
        catch (Exception hata) when (hata is JsonException or InvalidOperationException or KeyNotFoundException)
        {
            throw new SohbetHatasi(SohbetHataTuru.GecersizCevap, hata);
        }
    }

    // Model listesi: { "models": [ { "name": "models/gemini-...", "supportedGenerationMethods": ["generateContent", ...] } ] }
    // Sadece sohbet edilebilen Gemini metin modelleri (gomme, ses, resim, canli modeller elenir).
    public static IReadOnlyList<string> ModelleriCoz(string json)
    {
        try
        {
            using JsonDocument belge = JsonDocument.Parse(json);
            if (!belge.RootElement.TryGetProperty("models", out JsonElement modeller))
            {
                return [];
            }
            string[] elenen = ["embedding", "tts", "image", "audio", "live", "aqa"];
            return modeller.EnumerateArray()
                .Where(m => m.TryGetProperty("supportedGenerationMethods", out JsonElement y)
                    && y.EnumerateArray().Any(e => e.GetString() == "generateContent"))
                .Select(m => m.GetProperty("name").GetString() ?? "")
                .Where(ad => ad.StartsWith("models/gemini", StringComparison.Ordinal))
                .Select(ad => ad["models/".Length..])
                .Where(ad => !elenen.Any(e => ad.Contains(e, StringComparison.OrdinalIgnoreCase)))
                .Distinct()
                .Order(StringComparer.Ordinal)
                .ToList();
        }
        catch (Exception hata) when (hata is JsonException or InvalidOperationException or KeyNotFoundException)
        {
            throw new SohbetHatasi(SohbetHataTuru.GecersizCevap, hata);
        }
    }

    // Basarisiz durum kodu + (varsa) hata govdesi -> tur. Ayrinti ic hatada (log icin).
    public static SohbetHatasi DurumHatasi(HttpStatusCode kod, string govde)
    {
        JsonElement? hata = null;
        try
        {
            using JsonDocument belge = JsonDocument.Parse(govde);
            if (belge.RootElement.TryGetProperty("error", out JsonElement e))
            {
                hata = e.Clone();
            }
        }
        catch (JsonException)
        {
            // govde JSON degil (ara sunucu sayfasi vb.): sadece durum koduna bakilir
        }
        return hata is { } h ? HataCoz(h, kod) : new SohbetHatasi(TurBul(kod, null, null),
            new HttpRequestException($"Gemini {(int)kod}", null, kod));
    }

    private static SohbetHatasi HataCoz(JsonElement hata, HttpStatusCode? kod)
    {
        int sayi = hata.TryGetProperty("code", out JsonElement c) && c.TryGetInt32(out int k) ? k : (int?)kod ?? 0;
        string? durum = hata.TryGetProperty("status", out JsonElement s) ? s.GetString() : null;
        string mesaj = hata.TryGetProperty("message", out JsonElement m) ? m.GetString() ?? "" : "";
        bool anahtarHatasi = mesaj.Contains("API key", StringComparison.OrdinalIgnoreCase)
            || (hata.TryGetProperty("details", out JsonElement d) && d.ValueKind == JsonValueKind.Array
                && d.EnumerateArray().Any(x => x.TryGetProperty("reason", out JsonElement r)
                    && r.GetString() is "API_KEY_INVALID" or "API_KEY_EXPIRED"));
        // Servisin (Ingilizce) mesaji sadece ic hatada: loga gider, kullaniciya Turkce mesaj.
        return new SohbetHatasi(TurBul((HttpStatusCode)sayi, durum, anahtarHatasi ? true : null),
            new HttpRequestException($"Gemini {sayi} {durum}: {mesaj}", null, (HttpStatusCode)sayi));
    }

    private static SohbetHataTuru TurBul(HttpStatusCode kod, string? durum, bool? anahtarHatasi)
    {
        if (anahtarHatasi == true || kod is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden
            || durum is "UNAUTHENTICATED" or "PERMISSION_DENIED")
        {
            return SohbetHataTuru.AnahtarGecersiz;
        }
        return kod switch
        {
            HttpStatusCode.NotFound => SohbetHataTuru.ModelBulunamadi,
            HttpStatusCode.TooManyRequests => SohbetHataTuru.KotaDoldu,
            HttpStatusCode.ServiceUnavailable => SohbetHataTuru.SunucuMesgul,
            HttpStatusCode.RequestTimeout or HttpStatusCode.GatewayTimeout => SohbetHataTuru.ZamanAsimi,
            _ => durum == "RESOURCE_EXHAUSTED" ? SohbetHataTuru.KotaDoldu : SohbetHataTuru.SunucuHatasi,
        };
    }
}
