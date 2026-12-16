namespace Chatbot.Application.Ortak;

// Yapay zeka servisinden cevap alinamadi. Mesaj ture gore TEK yerde (burada) yazilir; ayrinti (durum kodu, servis
// mesaji) sadece ic hatada/logda kalir.
public sealed class SohbetHatasi(SohbetHataTuru tur, Exception? icHata = null)
    : Exception(MesajOlustur(tur), icHata)
{
    public SohbetHataTuru Tur { get; } = tur;

    // Bu hatalarda kullanici API anahtarini (yeniden) girmeli: arayuz anahtar penceresini acar.
    public bool AnahtarGerekli => Tur is SohbetHataTuru.AnahtarYok or SohbetHataTuru.AnahtarGecersiz;

    private static string MesajOlustur(SohbetHataTuru tur) => tur switch
    {
        SohbetHataTuru.AnahtarYok =>
            "Gemini API anahtarı girilmemiş. Ayarlar > API anahtarı'ndan anahtarınızı girin.",
        SohbetHataTuru.AnahtarGecersiz =>
            "Gemini API anahtarı geçersiz ya da iptal edilmiş. Google AI Studio'dan anahtarınızı kontrol edip yeniden girin.",
        SohbetHataTuru.Cevrimdisi =>
            "Yapay zekâ servisine bağlanılamadı. İnternet bağlantınızı kontrol edip tekrar deneyin.",
        SohbetHataTuru.ZamanAsimi =>
            "Yapay zekâ servisi zamanında cevap vermedi. Biraz sonra tekrar deneyin.",
        SohbetHataTuru.KotaDoldu =>
            "Ücretsiz kullanım sınırı doldu. Bir dakika sonra tekrar deneyin; sürerse günlük sınır dolmuştur, yarın deneyin.",
        SohbetHataTuru.ModelBulunamadi =>
            "Seçilen model bulunamadı ya da bu anahtarla kullanılamıyor. Listeden başka bir model seçin.",
        SohbetHataTuru.SunucuMesgul =>
            "Seçilen model şu an çok yoğun. Biraz sonra tekrar deneyin ya da başka bir model seçin.",
        SohbetHataTuru.SunucuHatasi =>
            "Yapay zekâ servisi şu an hata veriyor. Biraz sonra tekrar deneyin.",
        SohbetHataTuru.IcerikEngellendi =>
            "Mesaj ya da cevap, servisin güvenlik filtresine takıldı. Mesajınızı farklı yazıp tekrar deneyin.",
        SohbetHataTuru.GecersizCevap =>
            "Yapay zekâ servisinden anlaşılamayan bir cevap geldi. Tekrar deneyin.",
        SohbetHataTuru.BosCevap =>
            "Yapay zekâ boş bir cevap döndürdü. Mesajınızı farklı yazıp tekrar deneyin.",
        _ => throw new ArgumentOutOfRangeException(nameof(tur), tur, null),
    };
}
