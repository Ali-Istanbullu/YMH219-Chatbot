using WinFormsUygulamasi = System.Windows.Forms.Application;

namespace Chatbot.WinForms.Platform;

// Uygulamanin "son savunma hatti": beklenmeyen (bug) hatalar buraya duser. Beklenen hatalar (ag, dosya, yapay zeka servisi)
// AnaSunucu'da turleriyle yakalanir; buraya gelmez.
// DI'dan gelmez: DI kurulmadan ONCE devreye girmeli. Log hazir olunca GunluguAta ile verilir.
internal sealed class GenelHataYakalayici
{
    public const string Baslik = "Chatbot";
    private const string GenelMesaj =
        "Beklenmeyen bir hata oluştu. Ayrıntı log dosyasına yazıldı.\n" +
        "Sorun sürerse Chatbot'u kapatıp yeniden açın.";

    private Serilog.ILogger? gunluk;

    // Mesaj kutusu en fazla bir kez acilir; sonrakiler sadece loga gider.
    private bool ekrandaGosterildi;

    public void Kur()
    {
        // Arka plan is parcaciklarindaki yakalanmamis hata en azindan loga yazilsin.
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
            Bildir(e.ExceptionObject as Exception ?? new InvalidOperationException("Bilinmeyen hata"));

        if (DerlemeModu.HataAyiklamaMi)
        {
            // Debug: arayuz hatalari YAKALANMAZ, debugger hatanin oldugu satirda durur.
            WinFormsUygulamasi.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
            return;
        }

        // Release: arayuz is parcacigindaki hata uygulamayi kapatmaz; loga yazilir, kullanici bilgilendirilir.
        WinFormsUygulamasi.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        WinFormsUygulamasi.ThreadException += (_, e) => Bildir(e.Exception);

        // await edilmemis Task hatalari: loga yaz ve "goruldu" isaretle.
        TaskScheduler.UnobservedTaskException += (_, e) =>
        {
            Bildir(e.Exception);
            e.SetObserved();
        };
    }

    public void GunluguAta(Serilog.ILogger gunluk) => this.gunluk = gunluk;

    private void Bildir(Exception hata)
    {
        gunluk?.Error(hata, "Yakalanmamis hata (bug)");
        if (ekrandaGosterildi)
        {
            return;
        }
        ekrandaGosterildi = true;
        MessageBox.Show(GenelMesaj, Baslik, MessageBoxButtons.OK, MessageBoxIcon.Error);
    }
}
