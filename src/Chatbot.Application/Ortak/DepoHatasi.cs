namespace Chatbot.Application.Ortak;

// Sohbet dosyalari ya da API anahtari okunamadi/yazilamadi (izin yok, dosya kilitli, disk dolu) ya da istenen sohbet
// artik yok. Mesaj Turkce ve kullaniciya aynen gosterilir; ayrinti logda.
public sealed class DepoHatasi(string mesaj, Exception? icHata = null) : Exception(mesaj, icHata);
