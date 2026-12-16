namespace Chatbot.Domain.Sohbetler;

// Sohbetin sinirlari. Application'daki dogrulayicilar ve arayuz (karakter sayaci) ayni degerleri kullanir.
public static class SohbetKurallari
{
    public const int AzamiMesajUzunlugu = 8000;      // tek kullanici mesaji (karakter)
    public const int AzamiBaslikUzunlugu = 80;
    public const int AzamiTalimatUzunlugu = 4000;    // sistem talimati (rol)
    public const int AzamiModelAdiUzunlugu = 100;
    public const int OtomatikBaslikUzunlugu = 40;    // ilk mesajdan uretilen baslik
    public const string VarsayilanBaslik = "Yeni sohbet";
}
