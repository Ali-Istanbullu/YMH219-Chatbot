namespace Chatbot.Infrastructure.Ayarlar;

// Uygulamanin yazdigi her sey %LocalAppData%\Chatbot altinda (program klasorune degisen veri yazilmaz).
// Klasor ya da icindeki bir sey silinirse ilk yazmada yeniden olusturulur. Testler gecici bir kok klasor verir.
public sealed class UygulamaYollari(string kokKlasor)
{
    public string KokKlasor { get; } = kokKlasor;
    public string SohbetKlasoru => Path.Combine(KokKlasor, "sohbetler");
    public string AnahtarDosyasi => Path.Combine(KokKlasor, "anahtar.dat");
    public string LogKlasoru => Path.Combine(KokKlasor, "logs");
    public string WebView2Klasoru => Path.Combine(KokKlasor, "WebView2");   // tarayici bileseninin onbellegi

    public static UygulamaYollari Varsayilan() => new(Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Chatbot"));
}
