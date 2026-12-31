// Windows penceresi
using System;
using System.Drawing;
using System.Net;
using System.Threading;
using System.Windows.Forms;

class Pencere : Form
{
    static readonly Color Zemin = Color.FromArgb(17, 18, 23), Satir = Color.FromArgb(33, 36, 45), Yazi = Color.FromArgb(236, 233, 226), Soluk = Color.FromArgb(150, 154, 170), Kan = Color.FromArgb(201, 48, 62);
    static readonly Color[] Isik = { Color.FromArgb(230, 170, 60), Color.FromArgb(72, 187, 128), Color.FromArgb(220, 70, 80) };
    Kopru kopru;
    Thread is_;
    readonly Panel durum = new Panel(), kurulum = new Panel(), esles = new Panel();
    readonly Button dene, degistir, gmod, cs2;
    readonly TextBox no = new TextBox(), adres = new TextBox(), kod = new TextBox();
    readonly LinkLabel sunucu = new LinkLabel { Text = "Sunucuyu değiştir", LinkColor = Soluk, ActiveLinkColor = Kan, Bounds = new Rectangle(300, 78, 140, 22), TextAlign = ContentAlignment.MiddleRight, Visible = false };
    readonly CheckBox ayir = new CheckBox { Text = "Aynı anda konuşanları ayır (deneme)", Bounds = new Rectangle(24, 314, 416, 24), ForeColor = Yazi };
    readonly Label ayirNot = new Label { Bounds = new Rectangle(42, 338, 398, 22), ForeColor = Soluk };
    string cs2No;       // CS2 sunucusunun verdigi uygulama numarasi; kullanici onaylamadan kullanilmaz

    static Button Dugme(string t, int x, int y, int w)
    {
        var b = new Button { Text = t, Bounds = new Rectangle(x, y, w, 36), FlatStyle = FlatStyle.Flat, BackColor = Kan, ForeColor = Color.White, Font = new Font("Segoe UI Semibold", 10) };
        b.FlatAppearance.BorderSize = 0;
        return b;
    }

    void Kutu(Panel p, TextBox t, string baslik, int y)
    {
        p.Controls.Add(new Label { Text = baslik, ForeColor = Soluk, Bounds = new Rectangle(0, y, 420, 22) });
        t.Bounds = new Rectangle(0, y + 24, 420, 28);
        t.BackColor = Satir;
        t.ForeColor = Yazi;
        t.BorderStyle = BorderStyle.FixedSingle;
        p.Controls.Add(t);
    }

    public Pencere()
    {
        Text = "Bugi Proximity Voice Chat";
        Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        BackColor = Zemin;
        ForeColor = Yazi;
        Font = new Font("Segoe UI", 10);
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        AutoScaleMode = AutoScaleMode.None;
        ClientSize = new Size(460, 418);
        StartPosition = FormStartPosition.CenterScreen;
        DoubleBuffered = true;

        durum.Bounds = new Rectangle(20, 114, 420, 200);
        typeof(Panel).GetProperty("DoubleBuffered", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).SetValue(durum, true, null);
        durum.Paint += Ciz;
        ayir.Checked = Ayir.Acik;
        ayir.CheckedChanged += delegate { Ayir.Acik = ayir.Checked; };
        dene = Dugme("Tekrar dene", 270, 368, 140);
        dene.Visible = false;
        dene.Click += delegate { kopru.Dene.Set(); };
        degistir = Dugme("Çıkış yap / numara değiştir", 20, 368, 240);
        degistir.BackColor = Satir;
        degistir.Visible = false;
        degistir.Click += delegate { Durdur(); no.Text = Kopru.KayitliNo(); Kopru.Cikis(); Goster(kurulum); no.Focus(); no.SelectAll(); };

        gmod = Dugme("Garry's Mod", 20, 66, 130);
        cs2 = Dugme("CS2", 158, 66, 90);
        gmod.Click += delegate { Sec(false); };
        cs2.Click += delegate { Sec(true); };
        sunucu.LinkClicked += delegate { Durdur(); Cs2.Sil(); Basla(); };

        kurulum.Bounds = new Rectangle(20, 114, 420, 240);
        Kutu(kurulum, no, "Uygulama numarası (Client ID)", 0);
        kurulum.Controls.Add(new Label { Text = "Oyunda sunucuya girince kendiliğinden gelir.", ForeColor = Soluk, Bounds = new Rectangle(0, 62, 420, 22) });
        var nasil = new LinkLabel { Text = "Grubu ben kuruyorum, numarayı nasıl alırım?", LinkColor = Yazi, ActiveLinkColor = Kan, Bounds = new Rectangle(0, 86, 420, 22) };
        nasil.LinkClicked += delegate { System.Diagnostics.Process.Start("https://github.com/CyPropSs/bugi-proximity-voice-chat#kurulum"); };
        kurulum.Controls.Add(nasil);
        var kaydet = Dugme("Kaydet ve bağlan", 0, 124, 170);
        kaydet.Click += delegate
        {
            string s = no.Text.Trim();
            if (!Kopru.NoGecerli(s)) { MessageBox.Show(this, "Uygulama numarası 17-20 haneli bir sayı olmalı.", Text); return; }
            Kopru.NoKaydet(s);
            Basla();
        };
        kurulum.Controls.Add(kaydet);

        esles.Bounds = new Rectangle(20, 114, 420, 240);
        Kutu(esles, adres, "Sunucu adresi", 0);
        Kutu(esles, kod, "Kod", 62);
        esles.Controls.Add(new Label { Text = "CS2'de sunucuya gir, sohbete !bugi ses yaz: ikisi de orada çıkar. Bir kez yeter.", ForeColor = Soluk, Bounds = new Rectangle(0, 120, 420, 40) });
        var baglan = Dugme("Eşleş", 0, 164, 170);
        baglan.Click += delegate
        {
            string a = adres.Text.Trim(), k = kod.Text.Trim();
            if (!Cs2.AdresGecerli(a)) { MessageBox.Show(this, "Sunucu adresi geçersiz. Örnek: 1.2.3.4", Text); return; }
            baglan.Enabled = false;
            // Ag beklerken pencere donmasin
            new Thread(delegate()
            {
                string hata = null, n = null;
                try { n = Cs2.Esles(a, k); } catch (Exception e) { hata = e.Message; }
                try { BeginInvoke((MethodInvoker)delegate { baglan.Enabled = true; kod.Text = ""; if (hata == null) { cs2No = n; if (Kopru.Cs2Secili) Basla(); } else MessageBox.Show(this, hata, Text); }); }
                catch (InvalidOperationException) { }       // o arada pencere kapandi
            }) { IsBackground = true }.Start();
        };
        esles.Controls.Add(baglan);
        kurulum.VisibleChanged += delegate { AcceptButton = kurulum.Visible ? kaydet : baglan; };
        AcceptButton = kaydet;
        Controls.AddRange(new Control[] { durum, kurulum, esles, dene, degistir, gmod, cs2, sunucu, ayir, ayirNot });

        var saat = new System.Windows.Forms.Timer { Interval = 300 };
        saat.Tick += delegate { ayir.Visible = ayirNot.Visible = durum.Visible; ayirNot.Text = ayir.Checked ? Ayir.Durum : "Sesler yaklaşık 0,2 sn geç gelir, işlemciyi yorar"; if (kurulum.Visible && no.Text == "" && !no.Modified) no.Text = (Kopru.Cs2Secili ? cs2No : Kopru.OyundakiNo()) ?? ""; degistir.Visible = kopru != null; dene.Visible = kopru != null && kopru.Beklemede; sunucu.Visible = kopru != null && Kopru.Cs2Secili; durum.Invalidate(); };
        saat.Start();
        FormClosing += delegate { Durdur(); };
        Basla();
    }

    // Herkesin sesi normale doner; takilirsa beklemeden cikilir
    void Durdur()
    {
        if (kopru == null) return;
        kopru.Kapan = true;
        kopru.Dene.Set();
        is_.Join(3000);
        kopru = null;
    }

    void Goster(Panel p) { foreach (var x in new[] { durum, kurulum, esles }) x.Visible = x == p; }

    void Sec(bool c)
    {
        if (c == Kopru.Cs2Secili) return;
        Durdur();
        Kopru.Cs2Secili = c;
        Basla();
    }

    void Basla()
    {
        bool c = Kopru.Cs2Secili;
        gmod.BackColor = c ? Satir : Kan;
        cs2.BackColor = c ? Kan : Satir;
        var s = c ? Cs2.Kayitli() : null;
        string n = Kopru.KayitliNo();
        Goster(c && s == null ? esles : n == null ? kurulum : durum);
        if (c && s == null || n == null) return;
        kopru = new Kopru(n, s);
        is_ = new Thread(kopru.Calis) { IsBackground = true };
        is_.Start();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
        using (var f = new Font("Segoe UI Semibold", 15)) TextRenderer.DrawText(e.Graphics, "Bugi Proximity Voice Chat", f, new Point(30, 20), Yazi);
        using (var k = new SolidBrush(Kan)) e.Graphics.FillRectangle(k, 20, 24, 4, 24);
    }

    void Ciz(object g, PaintEventArgs e)
    {
        if (kopru == null) return;
        e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        using (var kalin = new Font("Segoe UI Semibold", 10.5f))
            for (int i = 0; i < 3; i++)
            {
                int y = i * 66;
                using (var f = new SolidBrush(Satir)) e.Graphics.FillRectangle(f, 0, y, 420, 58);
                using (var f = new SolidBrush(Isik[kopru.Renk[i]])) e.Graphics.FillEllipse(f, 16, y + 24, 10, 10);
                TextRenderer.DrawText(e.Graphics, Kopru.Baslik[i], kalin, new Point(38, y + 8), Yazi);
                TextRenderer.DrawText(e.Graphics, kopru.Metin[i], Font, new Rectangle(38, y + 29, 375, 24), Soluk, TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            }
    }

    [STAThread]
    static void Main(string[] a)
    {
        Kopru.Hazirla();
        if (a.Length == 2 && a[0] == "--bekci") { Ayir.Bekci(int.Parse(a[1])); return; }
        bool ilk;
        using (new Mutex(true, Kopru.Kilit, out ilk))
        {
            if (!ilk) { MessageBox.Show("Bugi Proximity Voice Chat zaten açık.", "Bugi Proximity Voice Chat"); return; }
            ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new Pencere());
        }
    }
}
