namespace Chatbot.WinForms.Formlar;

// Tek satirlik metin soran kucuk pencere (sohbeti yeniden adlandirma).
internal sealed class GirdiFormu : Form
{
    private readonly TextBox kutu;

    public GirdiFormu(string baslik, string etiket, string deger, int azamiUzunluk)
    {
        Text = baslik;
        Font = new Font("Segoe UI", 9.75f);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterParent;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        Padding = new Padding(12);

        kutu = new TextBox { Text = deger, Width = 360, MaxLength = azamiUzunluk };
        var tamam = new Button { Text = "Tamam", DialogResult = DialogResult.OK, Width = 100, Height = 30 };
        var iptal = new Button { Text = "Vazgeç", DialogResult = DialogResult.Cancel, Width = 100, Height = 30 };
        AcceptButton = tamam;
        CancelButton = iptal;
        var dugmeler = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.RightToLeft, Dock = DockStyle.Fill };
        dugmeler.Controls.AddRange([iptal, tamam]);

        var duzen = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false };
        duzen.Controls.AddRange([new Label { Text = etiket, AutoSize = true }, kutu, dugmeler]);
        Controls.Add(duzen);
        Shown += (_, _) => kutu.SelectAll();
    }

    public string Deger => kutu.Text;
}
