namespace Chatbot.Presentation;

// Ekranda gosterilecek bir mesaj: kim yazdi ve hazir (guvenli) HTML'i.
public sealed record MesajGorunumu(bool KullaniciMi, string Html);
