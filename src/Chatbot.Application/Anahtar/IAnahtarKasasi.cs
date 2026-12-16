namespace Chatbot.Application.Anahtar;

// API anahtarinin saklandigi yer (uygulamada Windows DPAPI ile sifreli dosya). Okunamazsa/yazilamazsa DepoHatasi.
public interface IAnahtarKasasi
{
    // Kayitli anahtar; yoksa (hic girilmemis, dosya silinmis ya da cozulemiyor) null.
    Task<string?> OkuAsync(CancellationToken iptal);

    Task KaydetAsync(string anahtar, CancellationToken iptal);
}
