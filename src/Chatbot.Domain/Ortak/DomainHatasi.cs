namespace Chatbot.Domain.Ortak;

// Is kurali ihlali (bos mesaj, cok uzun baslik...). Normalde Application'daki dogrulama bunlari once yakalar;
// bu hata gelirse bir yerde dogrulama atlanmis demektir (bug), o yuzden arayuzde yakalanmaz, genel yakalayiciya gider.
public sealed class DomainHatasi(string mesaj) : Exception(mesaj);
