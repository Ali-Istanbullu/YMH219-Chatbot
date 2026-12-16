using System.Runtime.Versioning;
using Chatbot.Infrastructure.Anahtar;
using Chatbot.Infrastructure.Ayarlar;
using Chatbot.UnitTests.Sahteler;
using Microsoft.Extensions.Logging.Abstractions;

namespace Chatbot.UnitTests.Altyapi;

// DPAPI sadece Windows'ta var: bu testler Linux'ta "atlandi" sayilir, CI (Windows) calistirir.
[TestClass]
[OSCondition(OperatingSystems.Windows)]
[SupportedOSPlatform("windows")]
public sealed class DpapiAnahtarKasasiTestleri
{
    private static DpapiAnahtarKasasi Kasa(GeciciKlasor k) =>
        new(new UygulamaYollari(k.Yol), NullLogger<DpapiAnahtarKasasi>.Instance);

    [TestMethod]
    public async Task Kaydet_SifreliYazilir_YeniKasaCozer()
    {
        using var k = new GeciciKlasor();
        await Kasa(k).KaydetAsync("AIzaGizliAnahtar123", default);

        byte[] dosya = await File.ReadAllBytesAsync(Path.Combine(k.Yol, "anahtar.dat"));
        Assert.DoesNotContain("AIzaGizli", System.Text.Encoding.UTF8.GetString(dosya));   // duz metin yok
        Assert.AreEqual("AIzaGizliAnahtar123", await Kasa(k).OkuAsync(default));
    }

    [TestMethod]
    public async Task DosyaYoksaNull_SilinirseNull()
    {
        using var k = new GeciciKlasor();
        DpapiAnahtarKasasi kasa = Kasa(k);
        Assert.IsNull(await kasa.OkuAsync(default));

        await kasa.KaydetAsync("AIza1", default);
        File.Delete(Path.Combine(k.Yol, "anahtar.dat"));   // kullanici dosyayi sildi

        Assert.IsNull(await kasa.OkuAsync(default));
    }

    [TestMethod]
    public async Task BozukDosya_NullDoner_YenisiUzerineYazilir()
    {
        using var k = new GeciciKlasor();
        await File.WriteAllBytesAsync(Path.Combine(k.Yol, "anahtar.dat"), [1, 2, 3, 4]);
        DpapiAnahtarKasasi kasa = Kasa(k);

        Assert.IsNull(await kasa.OkuAsync(default));
        await kasa.KaydetAsync("AIza2", default);
        Assert.AreEqual("AIza2", await Kasa(k).OkuAsync(default));
    }

    [TestMethod]
    public async Task KokKlasorSilinmisse_KayittaYenidenOlusur()
    {
        using var k = new GeciciKlasor();
        string kok = Path.Combine(k.Yol, "Chatbot");
        var kasa = new DpapiAnahtarKasasi(new UygulamaYollari(kok), NullLogger<DpapiAnahtarKasasi>.Instance);

        await kasa.KaydetAsync("AIza3", default);

        Assert.IsTrue(File.Exists(Path.Combine(kok, "anahtar.dat")));
    }
}
