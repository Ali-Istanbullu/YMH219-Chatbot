using System.ComponentModel;
using System.Diagnostics;
using System.Text.Json;
using Chatbot.Application.Sohbetler;
using Chatbot.Infrastructure.Ayarlar;
using Chatbot.Presentation;
using Chatbot.WinForms.Platform;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;
using WinFormsUygulamasi = System.Windows.Forms.Application;

namespace Chatbot.WinForms.Formlar;

// Tek pencere (pasif gorunum): sadece gosterir ve kullanicinin yaptigini olayla AnaSunucu'ya bildirir.
// Karar yok: beklenen hatalari sunucu yakalar, burada sadece gosterilir. Tek istisna WebView2'nin kurulu olmamasi
// (pencerenin kendisi acilamaz): mesaj verip kapanir.
//   Sol:   sohbet listesi, yeni / yeniden adlandir / sil
//   Ust:   model, rol, gecmisi temizle, API anahtari; altinda rol talimati
//   Orta:  sohbet (WebView2: balonlar, Markdown)
//   Alt:   mesaj kutusu (Enter gonderir, Shift+Enter alt satir), Gonder/Durdur; en altta durum cubugu
internal sealed class AnaForm : Form, IAnaGorunum
{
    private const string WebView2Adresi = "https://go.microsoft.com/fwlink/p/?LinkId=2124703";

    private readonly UygulamaYollari yollar;

    private readonly ListBox sohbetListesi = new()
    {
        Dock = DockStyle.Fill, IntegralHeight = false, BorderStyle = BorderStyle.None, ItemHeight = 28,
        DrawMode = DrawMode.OwnerDrawFixed,
    };
    private readonly Button yeniSohbet = Dugme("＋  Yeni sohbet", 0);
    private readonly Button yenidenAdlandir = Dugme("Yeniden adlandır", 0);
    private readonly Button sohbetiSil = Dugme("Sil", 0);

    private readonly ComboBox model = Kutu(230);
    private readonly ComboBox rol = Kutu(260);
    private readonly Button gecmisiTemizle = Dugme("Geçmişi temizle", 125);
    private readonly Button apiAnahtari = Dugme("🔑 API anahtarı", 125);
    private readonly TextBox talimat = new()
    {
        Dock = DockStyle.Fill, Multiline = true, ScrollBars = ScrollBars.Vertical, Height = 46,
        PlaceholderText = "Botun rolü / sistem talimatı (boş bırakılabilir). Değiştirince bu sohbete kaydedilir.",
    };

    private readonly WebView2 sohbetAlani = new() { Dock = DockStyle.Fill, DefaultBackgroundColor = Color.Transparent };

    private readonly TextBox mesaj = new()
    {
        Dock = DockStyle.Fill, Multiline = true, ScrollBars = ScrollBars.Vertical, AcceptsReturn = true, Height = 72,
        Font = new Font("Segoe UI", 11f), PlaceholderText = "Mesajınızı yazın... (Enter: gönder, Shift+Enter: alt satır)",
    };
    private readonly Button gonder = new() { Text = "Gönder", Dock = DockStyle.Fill, Font = new Font("Segoe UI", 10f, FontStyle.Bold) };

    private readonly ToolStripStatusLabel durum = new() { Spring = true, TextAlign = ContentAlignment.MiddleLeft };
    private readonly ToolStripStatusLabel sayac = new() { ForeColor = Color.DimGray };
    private readonly ToolTip ipucu = new();

    // Programla yapilan secimler "kullanici secti" sayilmasin.
    private bool programlaSeciliyor;
    private bool gonderiyor;
    private string sonTalimat = "";
    private bool sayfaHazir;

    public event EventHandler? Yuklendi;
    public event EventHandler? GonderIstendi;
    public event EventHandler? DurdurIstendi;
    public event EventHandler? MesajMetniDegisti;
    public event EventHandler? YeniSohbetIstendi;
    public event EventHandler<Guid>? SohbetSecildi;
    public event EventHandler? YenidenAdlandirIstendi;
    public event EventHandler? SohbetSilIstendi;
    public event EventHandler? GecmisiTemizleIstendi;
    public event EventHandler? ModelDegisti;
    public event EventHandler<int>? RolSecildi;
    public event EventHandler? TalimatDegisti;
    public event EventHandler? AnahtarIstendi;
    public event EventHandler? Kapaniyor;

    public AnaForm(UygulamaYollari yollar)
    {
        this.yollar = yollar;
        Text = "Chatbot — Gemini ile sohbet";
        Font = new Font("Segoe UI", 9.75f);
        Icon = Icon.ExtractAssociatedIcon(WinFormsUygulamasi.ExecutablePath) ?? Icon;
        StartPosition = FormStartPosition.CenterScreen;
        KeyPreview = true;
        EkranaSigdir();

        var bolme = new SplitContainer
        {
            Dock = DockStyle.Fill, FixedPanel = FixedPanel.Panel1, SplitterWidth = 5, Panel1MinSize = 180,
        };
        bolme.Panel1.Controls.Add(SolBolum());
        bolme.Panel2.Controls.Add(SagBolum());
        Controls.Add(bolme);
        Shown += (_, _) => bolme.SplitterDistance = 230;

        var durumCubugu = new StatusStrip { SizingGrip = true };
        durumCubugu.Items.AddRange([durum, sayac]);
        Controls.Add(durumCubugu);

        ipucu.SetToolTip(model, "Bu sohbette kullanılacak Gemini modeli");
        ipucu.SetToolTip(rol, "Hazır rol seçin ya da talimatı kendiniz yazın");
        ipucu.SetToolTip(gecmisiTemizle, "Bu sohbetin mesajlarını siler; bot önceki mesajları artık hatırlamaz");
        ipucu.SetToolTip(apiAnahtari, "Gemini API anahtarını gir / değiştir");
        ipucu.SetToolTip(sohbetListesi, "F2: yeniden adlandır, Delete: sil");

        // Kullanici bir sey yapti -> olay (ne yapilacagina sunucu karar verir)
        Load += async (_, _) => await AcilAsync();
        gonder.Click += (_, _) => (gonderiyor ? DurdurIstendi : GonderIstendi)?.Invoke(this, EventArgs.Empty);
        mesaj.TextChanged += (_, _) => MesajMetniDegisti?.Invoke(this, EventArgs.Empty);
        mesaj.KeyDown += (_, e) =>
        {
            if (e is { KeyCode: Keys.Enter, Shift: false, Control: false })
            {
                e.SuppressKeyPress = true;
                if (!gonderiyor)
                {
                    GonderIstendi?.Invoke(this, EventArgs.Empty);
                }
            }
        };
        yeniSohbet.Click += (_, _) => YeniSohbetIstendi?.Invoke(this, EventArgs.Empty);
        yenidenAdlandir.Click += (_, _) => YenidenAdlandirIstendi?.Invoke(this, EventArgs.Empty);
        sohbetiSil.Click += (_, _) => SohbetSilIstendi?.Invoke(this, EventArgs.Empty);
        gecmisiTemizle.Click += (_, _) => GecmisiTemizleIstendi?.Invoke(this, EventArgs.Empty);
        apiAnahtari.Click += (_, _) => AnahtarIstendi?.Invoke(this, EventArgs.Empty);
        model.SelectionChangeCommitted += (_, _) => ModelDegisti?.Invoke(this, EventArgs.Empty);
        rol.SelectionChangeCommitted += (_, _) => RolSecildi?.Invoke(this, rol.SelectedIndex);
        talimat.Leave += (_, _) =>
        {
            if (talimat.Text != sonTalimat)
            {
                sonTalimat = talimat.Text;
                TalimatDegisti?.Invoke(this, EventArgs.Empty);
            }
        };
        sohbetListesi.SelectedIndexChanged += (_, _) =>
        {
            if (!programlaSeciliyor && sohbetListesi.SelectedItem is SohbetOgesi oge)
            {
                SohbetSecildi?.Invoke(this, oge.Id);
            }
        };
        sohbetListesi.DrawItem += SohbetCiz;
        sohbetListesi.KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.F2)
            {
                YenidenAdlandirIstendi?.Invoke(this, EventArgs.Empty);
            }
            else if (e.KeyCode == Keys.Delete)
            {
                SohbetSilIstendi?.Invoke(this, EventArgs.Empty);
            }
        };
        KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Escape && gonderiyor)
            {
                DurdurIstendi?.Invoke(this, EventArgs.Empty);
            }
            else if (e is { Control: true, KeyCode: Keys.N })
            {
                e.SuppressKeyPress = true;
                YeniSohbetIstendi?.Invoke(this, EventArgs.Empty);
            }
        };
        FormClosing += (_, _) => Kapaniyor?.Invoke(this, EventArgs.Empty);
    }

    // Once sohbet alani (WebView2) hazirlanir, sonra sunucuya "yuklendi" denir.
    private async Task AcilAsync()
    {
        try
        {
            CoreWebView2Environment ortam = await CoreWebView2Environment.CreateAsync(null, yollar.WebView2Klasoru);
            await sohbetAlani.EnsureCoreWebView2Async(ortam);
        }
        catch (WebView2RuntimeNotFoundException)
        {
            // Beklenen kurulum eksigi: kurulum programi WebView2'yi kurar; elle calistirilan exe'de olabilir.
            MessageBox.Show(this,
                "Sohbet alanı için Microsoft Edge WebView2 Runtime gerekli ama bu bilgisayarda bulunamadı.\n\n" +
                $"Chatbot'u kurulum programıyla kurun ya da WebView2'yi şu adresten indirin:\n{WebView2Adresi}",
                GenelHataYakalayici.Baslik, MessageBoxButtons.OK, MessageBoxIcon.Error);
            Close();
            return;
        }

        CoreWebView2 cekirdek = sohbetAlani.CoreWebView2;
        CoreWebView2Settings ayar = cekirdek.Settings;
        ayar.AreDevToolsEnabled = DerlemeModu.HataAyiklamaMi;
        ayar.AreBrowserAcceleratorKeysEnabled = DerlemeModu.HataAyiklamaMi;   // F5 ile sayfa yenilenip sohbet silinmesin
        ayar.IsStatusBarEnabled = false;
        ayar.IsWebMessageEnabled = false;
        ayar.AreHostObjectsAllowed = false;
        ayar.IsGeneralAutofillEnabled = false;
        ayar.IsPasswordAutosaveEnabled = false;
        ayar.AreDefaultScriptDialogsEnabled = false;

        // Sayfa disina hicbir gezinmeye izin yok: http/https/mailto baglantilari varsayilan tarayicida acilir.
        bool ilkSayfa = true;
        cekirdek.NavigationStarting += (_, e) =>
        {
            if (ilkSayfa)
            {
                ilkSayfa = false;
                return;
            }
            e.Cancel = true;
            DisaridaAc(e.Uri);
        };
        cekirdek.NewWindowRequested += (_, e) =>
        {
            e.Handled = true;
            DisaridaAc(e.Uri);
        };

        var yuklendi = new TaskCompletionSource();
        cekirdek.NavigationCompleted += (_, _) => yuklendi.TrySetResult();
        cekirdek.NavigateToString(SohbetSayfasi.Olustur());
        await yuklendi.Task;
        sayfaHazir = true;

        mesaj.Select();
        Yuklendi?.Invoke(this, EventArgs.Empty);
    }

    // ============================ IAnaGorunum ============================

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public string MesajMetni
    {
        get => mesaj.Text;
        set
        {
            mesaj.Text = value;
            mesaj.SelectionStart = mesaj.TextLength;
        }
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public string SistemTalimati
    {
        get => talimat.Text;
        set => talimat.Text = sonTalimat = value;
    }

    public string? SeciliModel => model.SelectedItem as string;

    public void RolleriGoster(IReadOnlyList<string> adlar)
    {
        rol.Items.Clear();
        rol.Items.AddRange(adlar.Cast<object>().ToArray());
    }

    public void RolSec(int sira) => rol.SelectedIndex = sira < rol.Items.Count ? sira : -1;

    public void ModelleriGoster(IReadOnlyList<string> modeller, string secili)
    {
        model.Items.Clear();
        model.Items.AddRange(modeller.Cast<object>().ToArray());
        model.SelectedItem = secili;
    }

    public void SohbetleriGoster(IReadOnlyList<SohbetOzetiDto> sohbetler, Guid? secili)
    {
        programlaSeciliyor = true;
        sohbetListesi.BeginUpdate();
        sohbetListesi.Items.Clear();
        foreach (SohbetOzetiDto sohbet in sohbetler)
        {
            sohbetListesi.Items.Add(new SohbetOgesi(sohbet.Id, sohbet.Baslik));
        }
        sohbetListesi.SelectedItem = sohbetListesi.Items.OfType<SohbetOgesi>().FirstOrDefault(o => o.Id == secili);
        sohbetListesi.EndUpdate();
        programlaSeciliyor = false;
    }

    public void SohbetiGoster(IReadOnlyList<MesajGorunumu> mesajlar) =>
        Betik($"goster({Json(mesajlar.Select(m => new { k = m.KullaniciMi, h = m.Html }))})");

    public void MesajEkle(MesajGorunumu mesajGorunumu) =>
        Betik($"ekle({Json(mesajGorunumu.KullaniciMi)}, {Json(mesajGorunumu.Html)})");

    public void BotCevabiBaslat() => Betik("botBaslat()");

    public void BotCevabiniGuncelle(string html) => Betik($"botGuncelle({Json(html)})");

    public void GonderiyorGoster(bool gonderiyor)
    {
        this.gonderiyor = gonderiyor;
        gonder.Text = gonderiyor ? "■ Durdur" : "Gönder";
        foreach (Control kontrol in new Control[] { sohbetListesi, yeniSohbet, yenidenAdlandir, sohbetiSil, model, rol,
                     gecmisiTemizle, apiAnahtari, talimat })
        {
            kontrol.Enabled = !gonderiyor;
        }
        if (!gonderiyor)
        {
            Betik("botBitir()");
            mesaj.Select();
        }
    }

    public void SayaciGoster(int karakter, int azami)
    {
        sayac.Text = $"{karakter} / {azami} karakter";
        sayac.ForeColor = karakter > azami ? Color.Firebrick : Color.DimGray;
    }

    public void DurumGoster(string mesajMetni, DurumTuru tur)
    {
        durum.Text = mesajMetni;
        durum.ForeColor = tur switch
        {
            DurumTuru.Basari => Color.SeaGreen,
            DurumTuru.Uyari => Color.DarkOrange,
            DurumTuru.Hata => Color.Firebrick,
            _ => SystemColors.ControlText,
        };
    }

    public void HataGoster(string baslik, string mesajMetni) =>
        MessageBox.Show(this, mesajMetni, baslik, MessageBoxButtons.OK, MessageBoxIcon.Warning);

    public bool OnayIste(string soru) =>
        MessageBox.Show(this, soru, GenelHataYakalayici.Baslik, MessageBoxButtons.YesNo, MessageBoxIcon.Question,
            MessageBoxDefaultButton.Button2) == DialogResult.Yes;

    public string? AnahtarIste(string? hataMesaji)
    {
        using var pencere = new AnahtarFormu(hataMesaji);
        return pencere.ShowDialog(this) == DialogResult.OK ? pencere.Anahtar : null;
    }

    public string? YeniAdIste(string mevcutAd)
    {
        using var pencere = new GirdiFormu("Sohbeti yeniden adlandır", "Yeni ad:", mevcutAd,
            Chatbot.Domain.Sohbetler.SohbetKurallari.AzamiBaslikUzunlugu);
        return pencere.ShowDialog(this) == DialogResult.OK ? pencere.Deger : null;
    }

    // ============================ Yardimcilar ============================

    // Sayfaya yazma: metinler JSON olarak (kacislanmis) gider. Sira korunur (ayni is parcacigi, sirayla).
    private void Betik(string kod)
    {
        if (sayfaHazir && sohbetAlani.CoreWebView2 is not null)
        {
            _ = sohbetAlani.CoreWebView2.ExecuteScriptAsync(kod);
        }
    }

    private static string Json<T>(T deger) => JsonSerializer.Serialize(deger);

    // Sadece http/https/mailto, varsayilan tarayicida/e-posta programinda.
    private static void DisaridaAc(string adres)
    {
        if (Uri.TryCreate(adres, UriKind.Absolute, out Uri? uri)
            && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeMailto))
        {
            Process.Start(new ProcessStartInfo(uri.AbsoluteUri) { UseShellExecute = true });
        }
    }

    // Uzun basliklar "..." ile kesilir, secili satir vurgulanir.
    private void SohbetCiz(object? gonderen, DrawItemEventArgs e)
    {
        e.DrawBackground();
        if (e.Index >= 0 && sohbetListesi.Items[e.Index] is SohbetOgesi oge)
        {
            Rectangle alan = Rectangle.Inflate(e.Bounds, -8, 0);
            TextRenderer.DrawText(e.Graphics, oge.Baslik, e.Font ?? Font, alan, e.ForeColor,
                TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }
        e.DrawFocusRectangle();
    }

    private Control SolBolum()
    {
        var tablo = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, Padding = new Padding(6) };
        tablo.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        tablo.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        tablo.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        yeniSohbet.Dock = DockStyle.Fill;
        tablo.Controls.Add(yeniSohbet, 0, 0);
        tablo.Controls.Add(sohbetListesi, 0, 1);

        var alt = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, AutoSize = true };
        alt.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 65));
        alt.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 35));
        yenidenAdlandir.Dock = DockStyle.Fill;
        sohbetiSil.Dock = DockStyle.Fill;
        alt.Controls.Add(yenidenAdlandir, 0, 0);
        alt.Controls.Add(sohbetiSil, 1, 0);
        tablo.Controls.Add(alt, 0, 2);
        return tablo;
    }

    private Control SagBolum()
    {
        var tablo = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4, Padding = new Padding(4, 4, 6, 6) };
        tablo.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        tablo.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        tablo.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        tablo.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        var ayarlar = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, WrapContents = true };
        ayarlar.Controls.AddRange([Etiket("Model:"), model, Etiket("Rol:"), rol, gecmisiTemizle, apiAnahtari]);
        tablo.Controls.Add(ayarlar, 0, 0);

        var talimatSatiri = new Panel { Dock = DockStyle.Fill, Height = 50, Padding = new Padding(3, 0, 0, 4) };
        talimatSatiri.Controls.Add(talimat);
        tablo.Controls.Add(talimatSatiri, 0, 1);

        var cerceve = new Panel { Dock = DockStyle.Fill, BorderStyle = BorderStyle.FixedSingle, Margin = new Padding(3) };
        cerceve.Controls.Add(sohbetAlani);
        tablo.Controls.Add(cerceve, 0, 2);

        var giris = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, Height = 80, Margin = new Padding(3, 6, 3, 0) };
        giris.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        giris.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 120));
        giris.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        giris.Controls.Add(mesaj, 0, 0);
        giris.Controls.Add(gonder, 1, 0);
        tablo.Controls.Add(giris, 0, 3);
        return tablo;
    }

    // Ali'nin ekrani 1280x720: pencere calisma alanina sigar (kapat dugmesi her zaman gorunur).
    private void EkranaSigdir()
    {
        Rectangle alan = Screen.FromPoint(Cursor.Position).WorkingArea;
        Size = new Size(Math.Min(1150, alan.Width - 20), Math.Min(700, alan.Height - 20));
        MinimumSize = new Size(Math.Min(860, alan.Width), Math.Min(520, alan.Height));
    }

    private static ComboBox Kutu(int genislik) =>
        new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = genislik, Margin = new Padding(3, 5, 10, 3) };

    private static Button Dugme(string yazi, int genislik) =>
        new() { Text = yazi, Width = genislik, Height = 32, Margin = new Padding(3) };

    private static Label Etiket(string yazi) => new() { Text = yazi, AutoSize = true, Margin = new Padding(3, 9, 0, 3) };

    // Listedeki bir sohbet (ekranda basligi gorunur).
    private sealed record SohbetOgesi(Guid Id, string Baslik)
    {
        public override string ToString() => Baslik;
    }
}
