using System.Text;
using Chatbot.Application.Anahtar;
using Chatbot.Application.Modeller;
using Chatbot.Application.Ortak;
using Chatbot.Application.Roller;
using Chatbot.Application.Sohbetler;
using Chatbot.Domain.Sohbetler;
using Chatbot.Presentation.Bicim;
using MediatR;
using Microsoft.Extensions.Logging;

namespace Chatbot.Presentation;

// Ana ekranin sunucusu (MVP). Gorunumun olaylarini dinler, istegi Application'a MediatR ile gonderir, sonucu gorunume
// gosterir. BEKLENEN hatalar burada, turleriyle yakalanir:
//   DogrulamaHatasi -> durum cubugunda uyari (pencere acilmaz, kullanici hemen duzeltir)
//   SohbetHatasi, DepoHatasi -> mesaj penceresi + durum cubugu + log (anahtar hatasinda anahtar penceresi acilir)
// Bunlarin disindaki her hata bug'dir: yakalanmaz, genel yakalayiciya gider.
public sealed class AnaSunucu : IDisposable
{
    public const string OzelRolAdi = "Özel talimat";

    private readonly IAnaGorunum gorunum;
    private readonly ISender arabulucu;
    private readonly ILogger<AnaSunucu> log;

    // Pencere kapaninca suren istek birakilir; "Durdur" sadece suren cevabi keser.
    private readonly CancellationTokenSource kapanis = new();
    private CancellationTokenSource? gonderimIptali;

    private IReadOnlyList<HazirRolDto> roller = [];
    private List<string> modeller = [];
    private string varsayilanModel = "";
    private SohbetDto? secili;          // ekrandaki sohbet (rol/model degisikligini karsilastirmak icin)
    private int seciliMesajSayisi;
    private bool gonderiyor;

    public AnaSunucu(IAnaGorunum gorunum, ISender arabulucu, ILogger<AnaSunucu> log)
    {
        this.gorunum = gorunum;
        this.arabulucu = arabulucu;
        this.log = log;

        // Olay -> gorev. Gorevler testlerde dogrudan cagrilir.
        gorunum.Yuklendi += async (_, _) => await BaslatAsync();
        gorunum.GonderIstendi += async (_, _) => await GonderAsync();
        gorunum.DurdurIstendi += (_, _) => Durdur();
        gorunum.MesajMetniDegisti += (_, _) => SayaciGuncelle();
        gorunum.YeniSohbetIstendi += async (_, _) => await YeniSohbetAsync();
        gorunum.SohbetSecildi += async (_, id) => await SohbetSecAsync(id);
        gorunum.YenidenAdlandirIstendi += async (_, _) => await YenidenAdlandirAsync();
        gorunum.SohbetSilIstendi += async (_, _) => await SohbetSilAsync();
        gorunum.GecmisiTemizleIstendi += async (_, _) => await GecmisiTemizleAsync();
        gorunum.ModelDegisti += async (_, _) => await AyarlariKaydetAsync();
        gorunum.RolSecildi += async (_, sira) => await RolSecAsync(sira);
        gorunum.TalimatDegisti += async (_, _) => await TalimatDegistiAsync();
        gorunum.AnahtarIstendi += async (_, _) => await AnahtarAlAsync(null);
        gorunum.Kapaniyor += (_, _) => Kapat();
    }

    // ================= Acilis =================

    public async Task BaslatAsync()
    {
        roller = await arabulucu.Send(new HazirRollerSorgusu(), kapanis.Token);
        gorunum.RolleriGoster(roller.Select(r => r.Ad).Append(OzelRolAdi).ToList());
        SayaciGuncelle();
        try
        {
            if (!await arabulucu.Send(new AnahtarDurumuSorgusu(), kapanis.Token))
            {
                await AnahtarAlAsync(null, modelleriYenile: false);
            }
            await ModelleriYukleAsync();
            IReadOnlyList<SohbetOzetiDto> liste = await arabulucu.Send(new SohbetlerSorgusu(), kapanis.Token);
            if (liste.Count == 0)
            {
                await YeniSohbetOlusturAsync(roller.Count > 0 ? roller[0].Talimat : "");
            }
            else
            {
                gorunum.SohbetleriGoster(liste, liste[0].Id);
                await SohbetiGosterAsync(liste[0].Id);
            }
            gorunum.DurumGoster("Hazır. Mesajınızı yazıp Enter'a basın (alt satır: Shift+Enter).", DurumTuru.Bilgi);
        }
        catch (DepoHatasi hata)
        {
            DepoHatasiniGoster(hata);
        }
    }

    private async Task ModelleriYukleAsync()
    {
        ModelListesiDto liste = await arabulucu.Send(new ModellerSorgusu(), kapanis.Token);
        modeller = liste.Modeller.ToList();
        varsayilanModel = liste.Varsayilan;
        ModeliGoster(secili?.Model ?? varsayilanModel);
        if (liste.Uyari is not null)
        {
            gorunum.DurumGoster($"Model listesi alınamadı, bilinen modeller gösteriliyor. {liste.Uyari}", DurumTuru.Uyari);
        }
    }

    // ================= Mesaj gonderme =================

    public async Task GonderAsync()
    {
        if (gonderiyor || secili is null)
        {
            return;   // cift Enter / sohbet yuklenmeden
        }
        string metin = gorunum.MesajMetni;
        if (string.IsNullOrWhiteSpace(metin))
        {
            gorunum.DurumGoster("Bir mesaj yazın.", DurumTuru.Uyari);
            return;
        }
        if (!await AyarlariKaydetAsync())
        {
            return;   // rol/model kaydedilemedi: sebep zaten gosterildi
        }

        Guid sohbetId = secili.Id;
        using var iptal = CancellationTokenSource.CreateLinkedTokenSource(kapanis.Token);
        gonderimIptali = iptal;
        gonderiyor = true;
        gorunum.GonderiyorGoster(true);
        gorunum.MesajEkle(new MesajGorunumu(true, MesajBicimleyici.KullaniciHtml(metin.Trim())));
        gorunum.MesajMetni = "";
        gorunum.BotCevabiBaslat();
        gorunum.DurumGoster("Cevap yazılıyor... (durdurmak için Durdur)", DurumTuru.Bilgi);

        var cevap = new StringBuilder();
        bool geriAl = true;   // cevap gecmise yazilmadiysa: ekrandaki balonlar kalkar, mesaj kutuya geri gelir
        string? anahtarSebebi = null;
        try
        {
            await foreach (string parca in arabulucu.CreateStream(new MesajGonderKomutu(sohbetId, metin), iptal.Token))
            {
                cevap.Append(parca);
                gorunum.BotCevabiniGuncelle(MesajBicimleyici.BotHtml(cevap.ToString()));
            }
            if (cevap.Length > 0)
            {
                geriAl = false;
                seciliMesajSayisi += 2;
                gorunum.DurumGoster(iptal.IsCancellationRequested ? "Durduruldu; gelen kısım kaydedildi." : "Cevap geldi.",
                    iptal.IsCancellationRequested ? DurumTuru.Bilgi : DurumTuru.Basari);
            }
            else
            {
                gorunum.DurumGoster("Durduruldu; cevap gelmeden durdurulduğu için mesaj kaydedilmedi.", DurumTuru.Bilgi);
            }
        }
        catch (DogrulamaHatasi hata)
        {
            gorunum.DurumGoster(string.Join(" ", hata.Mesajlar), DurumTuru.Uyari);
        }
        catch (SohbetHatasi hata)
        {
            log.LogWarning(hata, "Cevap alinamadi: {Tur}", hata.Tur);
            gorunum.DurumGoster(hata.Message, DurumTuru.Hata);
            if (hata.AnahtarGerekli)
            {
                anahtarSebebi = hata.Message;   // asagida anahtar penceresi acilir
            }
            else
            {
                gorunum.HataGoster("Cevap alınamadı", hata.Message);
            }
        }
        catch (DepoHatasi hata)
        {
            DepoHatasiniGoster(hata);
        }
        catch (OperationCanceledException) when (kapanis.IsCancellationRequested)
        {
            return;   // pencere kapaniyor: gosterecek yer yok
        }
        finally
        {
            gonderimIptali = null;
            gonderiyor = false;
            if (!kapanis.IsCancellationRequested)
            {
                gorunum.GonderiyorGoster(false);
            }
        }

        if (geriAl)
        {
            await GeriAlAsync(sohbetId, metin);
            if (anahtarSebebi is not null && await AnahtarAlAsync(anahtarSebebi))
            {
                gorunum.DurumGoster("Anahtar kaydedildi; mesajınızı tekrar gönderebilirsiniz.", DurumTuru.Basari);
            }
            return;
        }
        await ListeyiYenileAsync();   // baslik (ilk mesaj) ve sira (en son kullanilan uste) degisti
    }

    public void Durdur()
    {
        if (gonderimIptali is { IsCancellationRequested: false } iptal)
        {
            iptal.Cancel();
        }
    }

    // Hata ya da cevapsiz durdurmada: sohbet kayittaki haliyle yeniden cizilir, yazilan mesaj kaybolmaz.
    private async Task GeriAlAsync(Guid sohbetId, string metin)
    {
        gorunum.MesajMetni = metin;
        try
        {
            await SohbetiGosterAsync(sohbetId);
        }
        catch (DepoHatasi hata)
        {
            DepoHatasiniGoster(hata);
        }
    }

    public void SayaciGuncelle() =>
        gorunum.SayaciGoster(gorunum.MesajMetni.Trim().Length, SohbetKurallari.AzamiMesajUzunlugu);

    // ================= Sohbet listesi =================

    public async Task YeniSohbetAsync()
    {
        if (gonderiyor)
        {
            return;
        }
        if (secili is not null && seciliMesajSayisi == 0)
        {
            gorunum.DurumGoster("Bu sohbet zaten boş; mesajınızı yazabilirsiniz.", DurumTuru.Bilgi);
            return;
        }
        try
        {
            await YeniSohbetOlusturAsync(gorunum.SistemTalimati);
            gorunum.DurumGoster("Yeni sohbet açıldı.", DurumTuru.Bilgi);
        }
        catch (DepoHatasi hata)
        {
            DepoHatasiniGoster(hata);
        }
    }

    private async Task YeniSohbetOlusturAsync(string talimat)
    {
        try
        {
            SohbetDto yeni = await arabulucu.Send(new YeniSohbetKomutu(talimat.Trim(), gorunum.SeciliModel ?? varsayilanModel),
                kapanis.Token);
            await ListeyiYenileAsync(yeni.Id);
            Goster(yeni);
        }
        catch (DogrulamaHatasi hata)
        {
            gorunum.DurumGoster(string.Join(" ", hata.Mesajlar), DurumTuru.Uyari);
        }
    }

    public async Task SohbetSecAsync(Guid id)
    {
        if (gonderiyor || secili?.Id == id)
        {
            return;
        }
        try
        {
            await SohbetiGosterAsync(id);
        }
        catch (DepoHatasi hata)
        {
            DepoHatasiniGoster(hata);
            await ListeyiYenileAsync();   // silinmis olabilir
        }
    }

    public async Task YenidenAdlandirAsync()
    {
        if (gonderiyor || secili is null || gorunum.YeniAdIste(secili.Baslik) is not { } ad)
        {
            return;
        }
        try
        {
            await arabulucu.Send(new SohbetAdiniDegistirKomutu(secili.Id, ad), kapanis.Token);
            secili = secili with { Baslik = ad.Trim() };
            await ListeyiYenileAsync();
            gorunum.DurumGoster("Sohbetin adı değiştirildi.", DurumTuru.Basari);
        }
        catch (DogrulamaHatasi hata)
        {
            gorunum.DurumGoster(string.Join(" ", hata.Mesajlar), DurumTuru.Uyari);
        }
        catch (DepoHatasi hata)
        {
            DepoHatasiniGoster(hata);
        }
    }

    public async Task SohbetSilAsync()
    {
        if (gonderiyor || secili is null
            || !gorunum.OnayIste($"\"{secili.Baslik}\" sohbeti silinsin mi? Bu işlem geri alınamaz."))
        {
            return;
        }
        try
        {
            string talimat = secili.SistemTalimati;
            await arabulucu.Send(new SohbetSilKomutu(secili.Id), kapanis.Token);
            secili = null;
            IReadOnlyList<SohbetOzetiDto> liste = await arabulucu.Send(new SohbetlerSorgusu(), kapanis.Token);
            if (liste.Count == 0)
            {
                await YeniSohbetOlusturAsync(talimat);
            }
            else
            {
                gorunum.SohbetleriGoster(liste, liste[0].Id);
                await SohbetiGosterAsync(liste[0].Id);
            }
            gorunum.DurumGoster("Sohbet silindi.", DurumTuru.Basari);
        }
        catch (DepoHatasi hata)
        {
            DepoHatasiniGoster(hata);
        }
    }

    public async Task GecmisiTemizleAsync()
    {
        if (gonderiyor || secili is null)
        {
            return;
        }
        if (seciliMesajSayisi == 0)
        {
            gorunum.DurumGoster("Bu sohbette silinecek mesaj yok.", DurumTuru.Bilgi);
            return;
        }
        if (!gorunum.OnayIste("Bu sohbetteki bütün mesajlar silinsin mi? Bot önceki mesajları artık hatırlamaz. " +
                              "Bu işlem geri alınamaz."))
        {
            return;
        }
        try
        {
            await arabulucu.Send(new GecmisiTemizleKomutu(secili.Id), kapanis.Token);
            seciliMesajSayisi = 0;
            gorunum.SohbetiGoster([]);
            gorunum.DurumGoster("Geçmiş temizlendi; bot önceki mesajları artık hatırlamaz.", DurumTuru.Basari);
        }
        catch (DepoHatasi hata)
        {
            DepoHatasiniGoster(hata);
        }
    }

    // ================= Rol ve model =================

    public async Task RolSecAsync(int sira)
    {
        if (sira >= 0 && sira < roller.Count)
        {
            gorunum.SistemTalimati = roller[sira].Talimat;
        }
        // "Ozel talimat": kutudaki metin kalir, kullanici duzenler (kutudan cikinca kaydedilir).
        await AyarlariKaydetAsync();
    }

    public async Task TalimatDegistiAsync()
    {
        gorunum.RolSec(RolSirasi(gorunum.SistemTalimati));
        await AyarlariKaydetAsync();
    }

    // Ekrandaki rol/model sohbettekinden farkliysa sohbete kaydeder. Basarisizsa false (sebep gosterildi).
    public async Task<bool> AyarlariKaydetAsync()
    {
        if (secili is null || gonderiyor)
        {
            return true;
        }
        string talimat = gorunum.SistemTalimati.Trim();
        string model = gorunum.SeciliModel ?? secili.Model;
        if (talimat == secili.SistemTalimati && model == secili.Model)
        {
            return true;
        }
        try
        {
            await arabulucu.Send(new SohbetAyarlariniDegistirKomutu(secili.Id, talimat, model), kapanis.Token);
            string ne = talimat != secili.SistemTalimati ? "Rol" : "Model";
            secili = secili with { SistemTalimati = talimat, Model = model };
            gorunum.DurumGoster($"{ne} bu sohbete kaydedildi; sonraki mesajlardan itibaren geçerli.", DurumTuru.Bilgi);
            return true;
        }
        catch (DogrulamaHatasi hata)
        {
            gorunum.DurumGoster(string.Join(" ", hata.Mesajlar), DurumTuru.Uyari);
        }
        catch (DepoHatasi hata)
        {
            DepoHatasiniGoster(hata);
        }
        return false;
    }

    // ================= API anahtari =================

    // Anahtar gecerli olana kadar (ya da kullanici vazgecene kadar) sorar. Gecerliyse model listesi yenilenir.
    public async Task<bool> AnahtarAlAsync(string? ilkMesaj, bool modelleriYenile = true)
    {
        string? hataMesaji = ilkMesaj;
        while (gorunum.AnahtarIste(hataMesaji) is { } anahtar)
        {
            gorunum.DurumGoster("API anahtarı denetleniyor...", DurumTuru.Bilgi);
            try
            {
                await arabulucu.Send(new AnahtarKaydetKomutu(anahtar), kapanis.Token);
                gorunum.DurumGoster("API anahtarı doğrulandı ve şifreli olarak kaydedildi.", DurumTuru.Basari);
                if (modelleriYenile)
                {
                    await ModelleriYukleAsync();
                }
                return true;
            }
            catch (DogrulamaHatasi hata)
            {
                hataMesaji = string.Join(" ", hata.Mesajlar);
            }
            catch (SohbetHatasi hata)
            {
                log.LogWarning(hata, "API anahtari kaydedilemedi: {Tur}", hata.Tur);
                hataMesaji = hata.Message;
            }
            catch (DepoHatasi hata)
            {
                DepoHatasiniGoster(hata);
                return false;
            }
        }
        gorunum.DurumGoster("API anahtarı girilmedi. Sohbet için 'API anahtarı' düğmesinden anahtarınızı girin.",
            DurumTuru.Uyari);
        return false;
    }

    // ================= Yardimcilar =================

    private async Task SohbetiGosterAsync(Guid id) => Goster(await arabulucu.Send(new SohbetSorgusu(id), kapanis.Token));

    private void Goster(SohbetDto sohbet)
    {
        secili = sohbet;
        seciliMesajSayisi = sohbet.Mesajlar.Count;
        gorunum.SohbetiGoster(sohbet.Mesajlar.Select(m => new MesajGorunumu(m.KullaniciMi,
            m.KullaniciMi ? MesajBicimleyici.KullaniciHtml(m.Metin) : MesajBicimleyici.BotHtml(m.Metin))).ToList());
        ModeliGoster(sohbet.Model);
        gorunum.SistemTalimati = sohbet.SistemTalimati;
        gorunum.RolSec(RolSirasi(sohbet.SistemTalimati));
    }

    // Sohbetin modeli listede yoksa (servis kaldirdi ya da liste alinamadi) listeye eklenir: secim kaybolmasin.
    private void ModeliGoster(string model)
    {
        if (model.Length > 0 && !modeller.Contains(model))
        {
            modeller.Add(model);
        }
        gorunum.ModelleriGoster(modeller, model);
    }

    private async Task ListeyiYenileAsync(Guid? seciliId = null)
    {
        try
        {
            IReadOnlyList<SohbetOzetiDto> liste = await arabulucu.Send(new SohbetlerSorgusu(), kapanis.Token);
            gorunum.SohbetleriGoster(liste, seciliId ?? secili?.Id);
        }
        catch (DepoHatasi hata)
        {
            DepoHatasiniGoster(hata);
        }
    }

    private int RolSirasi(string talimat)
    {
        for (int i = 0; i < roller.Count; i++)
        {
            if (roller[i].Talimat == talimat.Trim())
            {
                return i;
            }
        }
        return roller.Count;   // ozel talimat
    }

    private void DepoHatasiniGoster(DepoHatasi hata)
    {
        log.LogWarning(hata, "Dosya islemi yapilamadi");
        gorunum.DurumGoster(hata.Message, DurumTuru.Hata);
        gorunum.HataGoster("Sohbetler", hata.Message);
    }

    public void Kapat()
    {
        if (!kapanis.IsCancellationRequested)
        {
            kapanis.Cancel();
        }
    }

    public void Dispose()
    {
        Kapat();
        kapanis.Dispose();
    }
}
