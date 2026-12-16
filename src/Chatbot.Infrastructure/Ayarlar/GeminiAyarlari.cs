namespace Chatbot.Infrastructure.Ayarlar;

// Gemini baglanti ayarlari. Anahtar burada DEGIL (IAnahtarKasasi'nda, sifreli). Testler kisa sureler verir.
public sealed record GeminiAyarlari
{
    public Uri AdresTabani { get; init; } = new("https://generativelanguage.googleapis.com/v1beta/");

    // Hizli ve ucretsiz kotasi en genis model (15.12.2026 gercek denemede 5 sn civari cevap).
    public string VarsayilanModel { get; init; } = "gemini-3.5-flash-lite";
    public IReadOnlyList<string> YedekModeller { get; init; } = ["gemini-3.5-flash-lite", "gemini-3.8-flash"];

    // Ilk cevaba (basliklara) kadar tek deneme siniri; gecici hatada (500/503, ag) yeniden deneme.
    public TimeSpan DenemeZamanAsimi { get; init; } = TimeSpan.FromSeconds(30);
    public int YenidenDenemeSayisi { get; init; } = 2;
    public TimeSpan YenidenDenemeBeklemesi { get; init; } = TimeSpan.FromSeconds(1);

    // Akis basladiktan sonra iki parca arasinda en fazla bu kadar beklenir (cevap uzun surebilir, akis takilmamali).
    public TimeSpan ParcaZamanAsimi { get; init; } = TimeSpan.FromSeconds(60);
}
