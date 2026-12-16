using System.Runtime.CompilerServices;
using Chatbot.Application.Llm;
using Chatbot.Application.Ortak;

namespace Chatbot.UnitTests.Sahteler;

// Istenen parcalari sirayla dondurur; istenirse belli bir parcadan sonra hata firlatir ya da iptal bekler.
// Gelen istekleri kaydeder (baglam/rol/model dogru gitti mi diye bakmak icin).
internal sealed class SahteLlm : ILlmIstemcisi
{
    public List<LlmIstegi> Istekler { get; } = [];
    public List<string> Parcalar { get; set; } = ["Merhaba", ", ", "nasıl yardımcı olabilirim?"];
    public SohbetHataTuru? Hata { get; set; }
    public int HataSiraIndeksi { get; set; }          // kac parcadan sonra hata (0: hic parca gelmeden)
    public int? BekleSiraIndeksi { get; set; }        // kac parcadan sonra iptal edilene kadar beklesin
    public IReadOnlyList<string>? Modeller { get; set; } = ["gemini-a", "gemini-b"];
    public SohbetHataTuru? ModelHatasi { get; set; }
    public string? GecerliAnahtar { get; set; } = "AIza-gecerli";
    public List<string> DenetlenenAnahtarlar { get; } = [];

    public string VarsayilanModel => "gemini-b";
    public IReadOnlyList<string> YedekModeller => ["gemini-yedek", "gemini-b"];

    public async IAsyncEnumerable<string> CevapAkisiAsync(LlmIstegi istek, [EnumeratorCancellation] CancellationToken iptal)
    {
        Istekler.Add(istek);
        for (int i = 0; ; i++)
        {
            if (Hata is { } tur && i == HataSiraIndeksi)
            {
                throw new SohbetHatasi(tur);
            }
            if (BekleSiraIndeksi == i)
            {
                await Task.Delay(Timeout.Infinite, iptal);
            }
            if (i >= Parcalar.Count)
            {
                yield break;
            }
            await Task.Yield();
            yield return Parcalar[i];
        }
    }

    public Task<IReadOnlyList<string>> ModelleriGetirAsync(CancellationToken iptal) =>
        ModelHatasi is { } tur ? throw new SohbetHatasi(tur) : Task.FromResult(Modeller!);

    public Task AnahtariDenetleAsync(string anahtar, CancellationToken iptal)
    {
        DenetlenenAnahtarlar.Add(anahtar);
        return anahtar == GecerliAnahtar ? Task.CompletedTask : throw new SohbetHatasi(SohbetHataTuru.AnahtarGecersiz);
    }
}
