using Chatbot.Presentation.Bicim;

namespace Chatbot.UnitTests.Sunum;

[TestClass]
public sealed class MesajBicimleyiciTestleri
{
    [TestMethod]
    public void Markdown_KalinListeKodTablo()
    {
        string html = MesajBicimleyici.BotHtml("**Kalın** ve `kod`\n\n- bir\n- iki\n\n```csharp\nvar x = 1 < 2;\n```\n\n| A | B |\n|---|---|\n| 1 | 2 |");

        StringAssert.Contains(html, "<strong>Kalın</strong>");
        StringAssert.Contains(html, "<code>kod</code>");
        StringAssert.Contains(html, "<li>bir</li>");
        StringAssert.Contains(html, "<pre><code class=\"language-csharp\">var x = 1 &lt; 2;");
        StringAssert.Contains(html, "<table>");
    }

    [TestMethod]
    [DataRow("<script>alert(1)</script>")]
    [DataRow("<img src=x onerror=alert(1)>")]
    [DataRow("<iframe src=\"https://kotu.example\"></iframe>")]
    public void HamHtml_CalismazMetinOlurGorunur(string kotu)
    {
        string html = MesajBicimleyici.BotHtml("Merhaba " + kotu);

        Assert.DoesNotContain("<script", html);
        Assert.DoesNotContain("<img", html);
        Assert.DoesNotContain("<iframe", html);
        StringAssert.Contains(html, "&lt;");
    }

    [TestMethod]
    public void TehlikeliBaglantilarEtkisiz_GuvenliBaglantiKalir()
    {
        string html = MesajBicimleyici.BotHtml(
            "[tıkla](javascript:alert(1)) [dosya](file:///C:/Windows) [site](https://learn.microsoft.com) <mailto:ali@ornek.com>");

        Assert.DoesNotContain("javascript:", html);
        Assert.DoesNotContain("file:", html);
        StringAssert.Contains(html, "href=\"https://learn.microsoft.com\"");
        StringAssert.Contains(html, "href=\"mailto:ali@ornek.com\"");
    }

    [TestMethod]
    public void Resim_YuklenmezBaglantiOlur()
    {
        string html = MesajBicimleyici.BotHtml("![logo](https://izleyici.example/p.png)");

        Assert.DoesNotContain("<img", html);
        StringAssert.Contains(html, "<a href=\"https://izleyici.example/p.png\">logo</a>");
    }

    [TestMethod]
    public void KullaniciMesaji_DuzMetin_SatirSonlariKorunur()
    {
        Assert.AreEqual("<p>&lt;b&gt;kalın değil&lt;/b&gt;<br>**yıldız kalır**</p>",
            MesajBicimleyici.KullaniciHtml("<b>kalın değil</b>\r\n**yıldız kalır**"));
    }
}
