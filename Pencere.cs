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
    readonly Panel durum = new Panel(), kurulum = new Panel();
    readonly Button dene, degistir;
    readonly TextBox no = new TextBox();

    static Button Dugme(string t, int x, int y, int w)
    {
        var b = new Button { Text = t, Bounds = new Rectangle(x, y, w, 36), FlatStyle = FlatStyle.Flat, BackColor = Kan, ForeColor = Color.White, Font = new Font("Segoe UI Semibold", 10) };
        b.FlatAppearance.BorderSize = 0;
        return b;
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
        ClientSize = new Size(460, 330);
        StartPosition = FormStartPosition.CenterScreen;
        DoubleBuffered = true;

        durum.Bounds = new Rectangle(20, 70, 420, 200);
        typeof(Panel).GetProperty("DoubleBuffered", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).SetValue(durum, true, null);
        durum.Paint += Ciz;
        dene = Dugme("Tekrar dene", 270, 280, 140);
        dene.Visible = false;
        dene.Click += delegate { kopru.Dene.Set(); };
        degistir = Dugme("Çıkış yap / numara değiştir", 20, 280, 240);
        degistir.BackColor = Satir;
        degistir.Visible = false;
        degistir.Click += delegate { Durdur(); no.Text = Kopru.KayitliNo(); Kopru.Cikis(); Goster(true); no.Focus(); no.SelectAll(); };

        kurulum.Bounds = new Rectangle(20, 70, 420, 240);
        kurulum.Controls.Add(new Label { Text = "Uygulama numarası (Client ID)", ForeColor = Soluk, Bounds = new Rectangle(0, 0, 420, 22) });
        no.Bounds = new Rectangle(0, 24, 420, 28);
        no.BackColor = Satir;
        no.ForeColor = Yazi;
        no.BorderStyle = BorderStyle.FixedSingle;
        kurulum.Controls.Add(no);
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
        AcceptButton = kaydet;
        kurulum.Controls.Add(kaydet);
        Controls.AddRange(new Control[] { durum, kurulum, dene, degistir });

        var saat = new System.Windows.Forms.Timer { Interval = 300 };
        saat.Tick += delegate { if (kurulum.Visible && no.Text == "" && !no.Modified) no.Text = Kopru.OyundakiNo() ?? ""; degistir.Visible = kopru != null; dene.Visible = kopru != null && kopru.Beklemede; durum.Invalidate(); };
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

    void Goster(bool kur) { kurulum.Visible = kur; durum.Visible = !kur; }

    void Basla()
    {
        string n = Kopru.KayitliNo();
        Goster(n == null);
        if (n == null) return;
        kopru = new Kopru(n);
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
    static void Main()
    {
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
