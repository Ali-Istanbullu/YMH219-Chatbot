namespace Chatbot.Application.Llm;

// Buyuk dil modeli servisi (uygulamada Gemini). Hatalar SohbetHatasi olarak gelir (tur + Turkce mesaj).
public interface ILlmIstemcisi
{
    // Hic secim yokken kullanilan model ve servisten liste alinamazsa gosterilecek modeller.
    string VarsayilanModel { get; }
    IReadOnlyList<string> YedekModeller { get; }

    // Cevap parca parca (akis) gelir; her parca ekrana hemen yazilabilir. Iptal edilirse akis durur.
    IAsyncEnumerable<string> CevapAkisiAsync(LlmIstegi istek, CancellationToken iptal);

    // Kayitli anahtarla kullanilabilen sohbet modelleri.
    Task<IReadOnlyList<string>> ModelleriGetirAsync(CancellationToken iptal);

    // Verilen anahtar servis tarafindan kabul ediliyor mu? Gecersizse SohbetHatasi(AnahtarGecersiz).
    Task AnahtariDenetleAsync(string anahtar, CancellationToken iptal);
}
