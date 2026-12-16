using System.Net;
using Markdig;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;

namespace Chatbot.Presentation.Bicim;

// Mesaj metnini ekranda gosterilecek HTML'e cevirir.
//  - Bot cevabi Markdown'dir (kalin, liste, tablo, kod blogu): Markdig ile HTML'e.
//  - Kullanicinin mesaji duz metin: sadece kacislanir (yazdigi "<b>" aynen gorunur).
// GUVENLIK: model cevabi disaridan gelen icerik sayilir.
//  - Ham HTML kapali (DisableHtml): cevaptaki <script>, <img onerror=...> metin olarak gorunur, calismaz.
//  - Baglantilar sadece http/https/mailto; "javascript:" gibi adresler bos baglantiya cevrilir.
//  - Resimler yuklenmez (dis adrese istek gitmesin): yerine alternatif metin baglanti olarak kalir.
// Form ayrica sayfadaki her gezinmeyi engeller, http/https baglantilarini varsayilan tarayicida acar.
public static class MesajBicimleyici
{
    private static readonly MarkdownPipeline Hat = new MarkdownPipelineBuilder()
        .UsePipeTables()
        .UseEmphasisExtras()
        .UseAutoLinks()
        .UseTaskLists()
        .DisableHtml()
        .Build();

    public static string BotHtml(string markdown)
    {
        MarkdownDocument belge = Markdown.Parse(markdown, Hat);
        foreach (LinkInline baglanti in belge.Descendants<LinkInline>())
        {
            if (baglanti.IsImage)
            {
                baglanti.IsImage = false;   // resim yerine baglanti (istenirse tiklanir, tarayicida acilir)
            }
            if (!GuvenliAdres(baglanti.Url))
            {
                baglanti.Url = "#";
            }
        }
        foreach (AutolinkInline baglanti in belge.Descendants<AutolinkInline>())
        {
            if (!GuvenliAdres(baglanti.Url))
            {
                baglanti.Url = "#";
            }
        }
        return belge.ToHtml(Hat);
    }

    public static string KullaniciHtml(string metin) =>
        "<p>" + WebUtility.HtmlEncode(metin).Replace("\r\n", "\n").Replace("\n", "<br>") + "</p>";

    internal static bool GuvenliAdres(string? adres) =>
        Uri.TryCreate(adres, UriKind.Absolute, out Uri? uri)
        && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeMailto);
}
