namespace Chatbot.Application.Ortak;

// Uygulamanin BEKLENEN hatalari (DogrulamaHatasi, SohbetHatasi, DepoHatasi): mesajlari Turkce ve kullaniciya aynen
// gosterilir; arayuz bunlari yakalar, ekranda gosterir ve loglar. Bunlarin disindaki her hata bug sayilir ve genel
// yakalayiciya gider.

// Girilen bilgi gecersiz (bos mesaj, cok uzun talimat...). Istek servise HIC gitmez.
public sealed class DogrulamaHatasi(IReadOnlyList<string> mesajlar)
    : Exception(string.Join(Environment.NewLine, mesajlar))
{
    public IReadOnlyList<string> Mesajlar { get; } = mesajlar;
}
