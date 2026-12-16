using System.Runtime.CompilerServices;
using System.Text;
using Chatbot.Application.Llm;
using Chatbot.Application.Ortak;
using Chatbot.Domain.Sohbetler;
using Microsoft.Extensions.Logging;

namespace Chatbot.Application.Sohbetler;

// SOHBET MANTIGI (foyde istenen servis sinifi). Bir soruyu sohbetin baglamiyla modele gonderir, cevabi parca parca
// verir ve bitince soruyu + cevabi gecmise ekleyip kaydeder.
//  - Baglam: botun rolu (sistem talimati) + gecmis + yeni soru. Bot boylece onceki mesajlari "hatirlar".
//    Cok uzun sohbetlerde en eski mesajlar baglamdan cikarilir (BaglamAzamiKarakter); gecmiste yine durur.
//  - Kullanici "Durdur" derse o ana kadar gelen cevap gecmise yazilir (bos degilse).
//  - Hata olursa (SohbetHatasi) gecmis DEGISMEZ: kullanici ayni mesaji tekrar gonderebilir.
public sealed class ChatServisi(ILlmIstemcisi llm, ISohbetDeposu depo, ISaat saat, ILogger<ChatServisi> log)
{
    // ~15 bin token: ucretsiz kotayi hizli bitirmeden uzun sohbetleri tasir.
    public const int BaglamAzamiKarakter = 60_000;

    public async IAsyncEnumerable<string> CevapAlAsync(Sohbet sohbet, string soru,
        [EnumeratorCancellation] CancellationToken iptal)
    {
        DateTimeOffset soruZamani = saat.Simdi;
        var istek = new LlmIstegi(sohbet.Model, sohbet.SistemTalimati, BaglamOlustur(sohbet.Mesajlar, soru.Trim(), soruZamani));
        var cevap = new StringBuilder();
        bool durduruldu = false;

        // yield, catch'li try icinde yazilamaz: bir sonraki parca try icinde alinir, disarida verilir.
        IAsyncEnumerator<string> akis = llm.CevapAkisiAsync(istek, iptal).GetAsyncEnumerator(iptal);
        try
        {
            while (true)
            {
                try
                {
                    if (!await akis.MoveNextAsync())
                    {
                        break;
                    }
                }
                catch (OperationCanceledException) when (iptal.IsCancellationRequested)
                {
                    durduruldu = true;
                    break;
                }
                cevap.Append(akis.Current);
                yield return akis.Current;
            }
        }
        finally
        {
            await akis.DisposeAsync();
        }

        if (string.IsNullOrWhiteSpace(cevap.ToString()))
        {
            if (durduruldu)
            {
                yield break;   // cevap gelmeden durduruldu: gecmise bir sey yazilmaz
            }
            throw new SohbetHatasi(SohbetHataTuru.BosCevap);
        }

        sohbet.SoruCevapEkle(soru, cevap.ToString(), soruZamani, saat.Simdi);
        // Durdurulsa bile kayit iptal edilmez (gelen cevap kaybolmasin).
        await depo.KaydetAsync(sohbet, CancellationToken.None);
        log.LogInformation("Cevap alindi: model {Model}, {Karakter} karakter{Durum}", sohbet.Model, cevap.Length,
            durduruldu ? " (kullanici durdurdu)" : "");
    }

    // Gecmisin sonundan geriye dogru, sinira sigdigi kadar mesaj + yeni soru. Baglam her zaman kullanicinin
    // mesajiyla baslar (yarim kalan soru-cevap cifti olmasin).
    internal static IReadOnlyList<Mesaj> BaglamOlustur(IReadOnlyList<Mesaj> gecmis, string soru, DateTimeOffset zaman)
    {
        int toplam = soru.Length;
        int baslangic = gecmis.Count;
        while (baslangic > 0 && toplam + gecmis[baslangic - 1].Metin.Length <= BaglamAzamiKarakter)
        {
            baslangic--;
            toplam += gecmis[baslangic].Metin.Length;
        }
        while (baslangic < gecmis.Count && gecmis[baslangic].Rol != MesajRolu.Kullanici)
        {
            baslangic++;
        }
        var baglam = new List<Mesaj>(gecmis.Count - baslangic + 1);
        for (int i = baslangic; i < gecmis.Count; i++)
        {
            baglam.Add(gecmis[i]);
        }
        baglam.Add(new Mesaj(MesajRolu.Kullanici, soru, zaman));
        return baglam;
    }
}
