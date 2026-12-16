using System.Diagnostics;
using Chatbot.WinForms.Platform;

namespace Chatbot.WinForms.Formlar;

// Gemini API anahtarini sorar. Anahtar gizli yazilir (istenirse gosterilir); gecerli mi diye sunucu denetler,
// gecersizse sebebiyle birlikte bu pencere yeniden acilir.
internal sealed class AnahtarFormu : Form
{
    private const string AnahtarSayfasi = "https://aistudio.google.com/apikey";

    private readonly TextBox anahtar = new() { Width = 420, UseSystemPasswordChar = true, Margin = new Padding(3, 3, 3, 0) };

    public AnahtarFormu(string? hataMesaji)
    {
        Text = $"{GenelHataYakalayici.Baslik} — Gemini API anahtarı";
        Font = new Font("Segoe UI", 9.75f);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterParent;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        Padding = new Padding(12);

        var aciklama = new Label
        {
            AutoSize = true, MaximumSize = new Size(440, 0),
            Text = "Sohbet için ücretsiz bir Google Gemini API anahtarı gerekiyor. Google hesabınızla Google AI Studio'ya " +
                   "girip \"Create API key\" ile oluşturun, buraya yapıştırın.\n\nAnahtar bu bilgisayarda, Windows " +
                   "kullanıcınıza özel şifreli olarak saklanır; hiçbir yere yazılmaz.",
        };
        var baglanti = new LinkLabel { Text = AnahtarSayfasi, AutoSize = true, Margin = new Padding(3, 8, 3, 8) };
        baglanti.LinkClicked += (_, _) => Process.Start(new ProcessStartInfo(AnahtarSayfasi) { UseShellExecute = true });

        var goster = new CheckBox { Text = "Anahtarı göster", AutoSize = true };
        goster.CheckedChanged += (_, _) => anahtar.UseSystemPasswordChar = !goster.Checked;

        var hata = new Label
        {
            AutoSize = true, MaximumSize = new Size(440, 0), ForeColor = Color.Firebrick, Text = hataMesaji ?? "",
            Visible = hataMesaji is not null, Margin = new Padding(3, 8, 3, 0),
        };

        var tamam = new Button { Text = "Kaydet", DialogResult = DialogResult.OK, Width = 100, Height = 30 };
        var iptal = new Button { Text = "Vazgeç", DialogResult = DialogResult.Cancel, Width = 100, Height = 30 };
        AcceptButton = tamam;
        CancelButton = iptal;
        var dugmeler = new FlowLayoutPanel
        {
            AutoSize = true, FlowDirection = FlowDirection.RightToLeft, Dock = DockStyle.Fill, Margin = new Padding(0, 12, 0, 0),
        };
        dugmeler.Controls.AddRange([iptal, tamam]);

        var duzen = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false };
        duzen.Controls.AddRange([aciklama, baglanti, new Label { Text = "API anahtarı:", AutoSize = true }, anahtar, goster, hata, dugmeler]);
        Controls.Add(duzen);
    }

    public string Anahtar => anahtar.Text;
}
