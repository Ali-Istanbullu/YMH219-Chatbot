using System.Net;
using Polly;

namespace Chatbot.Infrastructure.Gemini;

// Yeniden denemeye deger mi? Ag kopmasi, tek deneme zaman asimi, 408, 500, 502, 503, 504: evet.
// 429 (kota) HAYIR: hemen tekrar denemek kotayi daha cok zorlar. 4xx (anahtar, model): HAYIR, tekrar etse de ayni.
internal static class GeciciHata
{
    public static bool Mi(Outcome<HttpResponseMessage> sonuc) => sonuc switch
    {
        { Exception: HttpRequestException } => true,
        { Exception: Polly.Timeout.TimeoutRejectedException } => true,
        { Result: { } cevap } => cevap.StatusCode is HttpStatusCode.RequestTimeout or HttpStatusCode.InternalServerError
            or HttpStatusCode.BadGateway or HttpStatusCode.ServiceUnavailable or HttpStatusCode.GatewayTimeout,
        _ => false,
    };
}
