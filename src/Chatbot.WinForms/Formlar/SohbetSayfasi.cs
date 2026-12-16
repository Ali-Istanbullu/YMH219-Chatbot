using System.Security.Cryptography;

namespace Chatbot.WinForms.Formlar;

// Sohbet alaninin (WebView2) sayfasi: mesaj balonlari, acik/koyu tema (Windows ayarina gore), kod bloklari.
// GUVENLIK: Content-Security-Policy ile sayfada sadece bu sayfanin kendi betigi (nonce) calisir; dis kaynaktan hicbir
// sey (resim, betik, yazi tipi) yuklenmez. Mesaj HTML'i zaten MesajBicimleyici'de temizlenmistir.
// Form, sayfaya sadece asagidaki fonksiyonlari cagirarak yazar (ExecuteScriptAsync, metinler JSON olarak).
internal static class SohbetSayfasi
{
    public static string Olustur()
    {
        string nonce = Convert.ToBase64String(RandomNumberGenerator.GetBytes(16));
        return Sablon.Replace("{NONCE}", nonce);
    }

    private const string Sablon = """
        <!DOCTYPE html>
        <html lang="tr">
        <head>
        <meta charset="utf-8">
        <meta http-equiv="Content-Security-Policy"
              content="default-src 'none'; style-src 'unsafe-inline'; script-src 'nonce-{NONCE}'; img-src data:">
        <style>
          :root { color-scheme: light dark; --zemin:#f7f7f8; --bot:#ffffff; --kullanici:#d9ecff; --yazi:#1f2328;
                  --kenar:#d0d7de; --kod:#f0f2f4; --soluk:#6e7781; --baglanti:#0969da; }
          @media (prefers-color-scheme: dark) {
            :root { --zemin:#1e1f22; --bot:#2b2d31; --kullanici:#1f3b5c; --yazi:#e6e6e6; --kenar:#3a3d42;
                    --kod:#232428; --soluk:#9da5ad; --baglanti:#58a6ff; }
          }
          html, body { margin:0; background:var(--zemin); color:var(--yazi);
                       font:15px/1.55 "Segoe UI", system-ui, sans-serif; }
          main { max-width:900px; margin:0 auto; padding:16px 18px 24px; display:flex; flex-direction:column; gap:12px; }
          .mesaj { padding:10px 14px; border-radius:12px; max-width:85%; overflow-wrap:anywhere;
                   border:1px solid var(--kenar); }
          .mesaj.kullanici { align-self:flex-end; background:var(--kullanici); border-bottom-right-radius:4px; }
          .mesaj.bot { align-self:flex-start; background:var(--bot); border-bottom-left-radius:4px; }
          .mesaj > :first-child { margin-top:0; } .mesaj > :last-child { margin-bottom:0; }
          pre { background:var(--kod); border:1px solid var(--kenar); border-radius:8px; padding:10px 12px;
                overflow-x:auto; font:13px/1.45 Consolas, "Cascadia Mono", monospace; }
          code { font-family:Consolas, "Cascadia Mono", monospace; font-size:.92em; background:var(--kod);
                 padding:1px 4px; border-radius:4px; }
          pre code { background:none; padding:0; font-size:inherit; }
          table { border-collapse:collapse; } th, td { border:1px solid var(--kenar); padding:4px 8px; }
          a { color:var(--baglanti); } blockquote { margin:0; padding-left:12px; border-left:3px solid var(--kenar);
                                                   color:var(--soluk); }
          .yaziyor { color:var(--soluk); font-style:italic; }
          #bos { color:var(--soluk); text-align:center; margin-top:30vh; }
        </style>
        </head>
        <body>
        <div id="bos">Bir mesaj yazarak sohbete başlayın.</div>
        <main id="sohbet"></main>
        <script nonce="{NONCE}">
          const sohbet = document.getElementById('sohbet');
          const bos = document.getElementById('bos');
          const enAltta = () => window.innerHeight + window.scrollY >= document.body.scrollHeight - 60;
          const asagiKaydir = () => window.scrollTo(0, document.body.scrollHeight);
          const durumGuncelle = () => { bos.hidden = sohbet.children.length > 0; };
          function balon(kullaniciMi, html) {
            const d = document.createElement('div');
            d.className = 'mesaj ' + (kullaniciMi ? 'kullanici' : 'bot');
            d.innerHTML = html;
            return d;
          }
          // liste: [{ k: kullaniciMi, h: html }, ...]
          window.goster = (liste) => {
            sohbet.replaceChildren(...liste.map(m => balon(m.k, m.h)));
            durumGuncelle(); asagiKaydir();
          };
          window.ekle = (kullaniciMi, html) => { sohbet.append(balon(kullaniciMi, html)); durumGuncelle(); asagiKaydir(); };
          window.botBaslat = () => {
            const d = balon(false, '<span class="yaziyor">yazıyor…</span>');
            d.id = 'akis'; sohbet.append(d); durumGuncelle(); asagiKaydir();
          };
          // Kullanici yukari kaydirip okuyorsa sayfa asagi zipmasin.
          window.botGuncelle = (html) => {
            const alttaydi = enAltta();
            let d = document.getElementById('akis');
            if (!d) { window.botBaslat(); d = document.getElementById('akis'); }
            d.innerHTML = html;
            if (alttaydi) asagiKaydir();
          };
          window.botBitir = () => { const d = document.getElementById('akis'); if (d) d.removeAttribute('id'); };
          durumGuncelle();
        </script>
        </body>
        </html>
        """;
}
