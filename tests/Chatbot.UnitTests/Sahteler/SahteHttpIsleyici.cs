using System.Net;
using System.Text;

namespace Chatbot.UnitTests.Sahteler;

// Gercek ag yerine: sirayla verilen cevaplari dondurur (bitince sonuncuyu tekrarlar), gelen istekleri saklar.
internal sealed class SahteHttpIsleyici : HttpMessageHandler
{
    private readonly List<Func<CancellationToken, Task<HttpResponseMessage>>> cevaplar = [];
    private int sira;

    public sealed record Istek(HttpMethod Yontem, Uri Adres, string? Anahtar, string? Govde);

    public List<Istek> Istekler { get; } = [];

    public SahteHttpIsleyici Json(string govde, HttpStatusCode durum = HttpStatusCode.OK)
    {
        cevaplar.Add(_ => Task.FromResult(new HttpResponseMessage(durum)
        {
            Content = new StringContent(govde, Encoding.UTF8, "application/json"),
        }));
        return this;
    }

    public SahteHttpIsleyici Durum(HttpStatusCode durum) => Json("{}", durum);

    // SSE akisi: her olay "data: {json}\n\n". gecikme: olaylar arasi bekleme (akis takilmasi taklidi).
    public SahteHttpIsleyici Akis(IEnumerable<string> olaylar, TimeSpan? gecikme = null)
    {
        byte[][] parcalar = olaylar.Select(o => Encoding.UTF8.GetBytes($"data: {o}\r\n\r\n")).ToArray();
        cevaplar.Add(_ => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StreamContent(new ParcaliAkis(parcalar, gecikme ?? TimeSpan.Zero)),
        }));
        return this;
    }

    public SahteHttpIsleyici Hata(Exception hata)
    {
        cevaplar.Add(_ => Task.FromException<HttpResponseMessage>(hata));
        return this;
    }

    // Cevap vermeden bekler (zaman asimi taklidi); iptal gelince durur.
    public SahteHttpIsleyici Bekle(TimeSpan sure)
    {
        cevaplar.Add(async iptal =>
        {
            await Task.Delay(sure, iptal);
            return new HttpResponseMessage(HttpStatusCode.OK);
        });
        return this;
    }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage istek, CancellationToken iptal)
    {
        string? govde = istek.Content is null ? null : await istek.Content.ReadAsStringAsync(iptal);
        Func<CancellationToken, Task<HttpResponseMessage>> cevap;
        lock (Istekler)
        {
            Istekler.Add(new Istek(istek.Method, istek.RequestUri!,
                istek.Headers.TryGetValues("x-goog-api-key", out var a) ? a.Single() : null, govde));
            cevap = cevaplar[Math.Min(sira, cevaplar.Count - 1)];
            sira++;
        }
        return await cevap(iptal);
    }

    // Parcalari tek tek, aralarinda bekleyerek veren okuma akisi.
    private sealed class ParcaliAkis(byte[][] parcalar, TimeSpan gecikme) : Stream
    {
        private int indeks;

        public override async ValueTask<int> ReadAsync(Memory<byte> hedef, CancellationToken iptal = default)
        {
            if (indeks >= parcalar.Length)
            {
                return 0;
            }
            if (indeks > 0 && gecikme > TimeSpan.Zero)
            {
                await Task.Delay(gecikme, iptal);
            }
            byte[] parca = parcalar[indeks++];
            parca.CopyTo(hedef);
            return parca.Length;
        }

        public override int Read(byte[] buffer, int offset, int count) =>
            ReadAsync(buffer.AsMemory(offset, count)).AsTask().GetAwaiter().GetResult();

        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
        public override void Flush() { }
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }
}
