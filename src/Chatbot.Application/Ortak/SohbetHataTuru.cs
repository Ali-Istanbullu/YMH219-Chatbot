namespace Chatbot.Application.Ortak;

// Yapay zeka servisinden neden cevap alinamadi. Kullaniciya gosterilecek mesaj SohbetHatasi'nda, ture gore.
public enum SohbetHataTuru
{
    AnahtarYok,         // API anahtari henuz girilmemis
    AnahtarGecersiz,    // servis anahtari reddetti (yanlis/silinmis anahtar)
    Cevrimdisi,         // internet yok / sunucuya baglanilamadi
    ZamanAsimi,         // servis zamaninda cevap vermedi
    KotaDoldu,          // ucretsiz kullanim siniri doldu (429)
    ModelBulunamadi,    // secilen model yok ya da bu anahtarla kullanilamiyor (404)
    SunucuMesgul,       // servis cok yogun (503), yeniden denemelerden sonra
    SunucuHatasi,       // servis 5xx ya da beklenmeyen bir durum kodu dondu
    IcerikEngellendi,   // guvenlik filtresi mesaji ya da cevabi engelledi
    GecersizCevap,      // cevap geldi ama cozulemedi
    BosCevap,           // servis hic metin dondurmedi
}
