// CS2: sunucudaki eklentiye (cs2/) baglanir, gelen konumlari ses.txt'teki gibi "discord_no seviye yon" satirlarina cevirir.
// Oyunun kendisine, dosyalarina ve bellegine dokunmaz. Protokol cs2/Ag.cs basinda.
using System;
using System.Globalization;
using System.IO;
using System.Net.Sockets;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

class Cs2
{
    const int Port = 27041;
    const string Girmedi = "Sunucu yanıt vermedi: önce CS2'de sunucuya gir";
    readonly string adres, anahtar;
    public volatile string Ben;                     // Discord numarasi; belli olunca baglanilir
    public volatile string Metin;                   // null = sunucuda degil
    public volatile string Durum = "Bekleniyor";
    public volatile bool Hata;
    volatile bool kapan;
    volatile TcpClient t;

    Cs2(string adres, string anahtar) { this.adres = adres; this.anahtar = anahtar; }

    // cs2.dat: "adres|anahtar", token.dat gibi korunur
    static string Dosya { get { return Kopru.AyarDosyasi("cs2.dat"); } }
    public static void Sil() { File.Delete(Dosya); }
    public static Cs2 Kayitli()
    {
        if (!File.Exists(Dosya)) return null;
        try
        {
            string[] p = Encoding.UTF8.GetString(Kopru.Coz(File.ReadAllBytes(Dosya))).Split('|');
            return p.Length == 2 && AdresGecerli(p[0]) ? new Cs2(p[0], p[1]) : null;
        }
        catch (Exception) { return null; }          // bozuk: yeniden eslesilir
    }

    public static bool AdresGecerli(string a)
    {
        Match m = Regex.Match(a ?? "", @"^[A-Za-z0-9.-]{1,253}(:(\d{1,5}))?$");
        int p;
        return m.Success && (!m.Groups[2].Success || int.TryParse(m.Groups[2].Value, out p) && p > 0 && p < 65536);
    }

    static TcpClient Baglan(string adres)
    {
        string[] p = adres.Split(':');
        var c = new TcpClient();
        try
        {
            if (!c.ConnectAsync(p[0], p.Length > 1 ? int.Parse(p[1]) : Port).Wait(5000)) throw new IOException();
        }
        catch (Exception)
        {
            c.Close();
            throw new IOException("Sunucuya ulaşılamadı: adres yanlış ya da port kapalı");
        }
        c.NoDelay = true;
        c.ReceiveTimeout = 6000;                    // eklenti en az 2 saniyede bir yazar
        return c;
    }

    static void Yaz(TcpClient c, string s) { byte[] b = Encoding.ASCII.GetBytes(s + "\n"); c.GetStream().Write(b, 0, b.Length); }

    // Baglanti kapandiysa null; cok uzun satir da kapanmis sayilir
    static string Satir(StreamReader r)
    {
        var s = new StringBuilder();
        while (s.Length < 16384)
        {
            int k = r.Read();
            if (k < 0) return null;
            if (k == '\n') return s.ToString();
            s.Append((char)k);
        }
        return null;
    }

    static string Anlat(string y)
    {
        if (y == "HATA kod") return "Kod yanlış ya da süresi dolmuş, oyunda !bugi ses yazıp yenisini al";
        if (y == "HATA anahtar") return "Sunucu bu programı tanımıyor, \"Sunucuyu değiştir\"den yeniden eşleş";
        if (y == "HATA discord") return "Bu Discord hesabı oyunda başka birinde açık";
        return Girmedi;
    }

    // Oyundaki !bugi ses koduyla bir kez eslesir, sonra kendiliginden baglanir. Sunucunun verdigi uygulama numarasini dondurur (yoksa null).
    public static string Esles(string adres, string kod)
    {
        // Eklenti bicimi bozuk koda hic yanit vermez, "sunucuya gir" saniliyordu
        kod = Regex.Replace(kod, @"\D", "");
        if (kod.Length != 6) throw new IOException("Kod 6 haneli olmalı, oyunda !bugi ses yazınca çıkar");
        var c = Baglan(adres);
        try
        {
            string y;
            try { Yaz(c, "ESLES " + kod); y = Satir(new StreamReader(c.GetStream(), Encoding.ASCII)) ?? ""; }
            catch (IOException) { y = ""; }
            Match m = Regex.Match(y, @"^ANAHTAR ([0-9a-f]{32}) (\d{1,20})$");
            if (!m.Success) throw new IOException(Anlat(y));
            Kopru.TokenYaz(Dosya, Encoding.UTF8.GetBytes(adres + "|" + m.Groups[1].Value));
            return Kopru.NoGecerli(m.Groups[2].Value) ? m.Groups[2].Value : null;
        }
        finally { c.Close(); }
    }

    public void Basla() { new Thread(Calis) { IsBackground = true }.Start(); }
    public void Dur() { kapan = true; var c = t; if (c != null) c.Close(); }

    void Calis()
    {
        while (!kapan)
        {
            string ben = Ben;
            if (ben != null)
                try
                {
                    using (var c = t = Baglan(adres))
                    {
                        var r = new StreamReader(c.GetStream(), Encoding.ASCII);
                        string s;
                        try { Yaz(c, "BAGLAN " + anahtar + " " + ben); s = Satir(r) ?? ""; }
                        catch (IOException) { s = ""; }     // sunucu kapaniyor ya da oyuncu iceride degil
                        if (s != "TAMAM") throw new IOException(Anlat(s));
                        Hata = false;
                        while (!kapan && ben == Ben && (s = Satir(r)) != null) Metin = Cevir(s);
                        Durum = "Sunucuyla bağlantı koptu, yeniden deneniyor";
                    }
                }
                catch (Exception e) { Durum = Metin != null ? "Sunucuyla bağlantı koptu, yeniden deneniyor" : e.Message; Hata = Durum != Girmedi; }
            Metin = null;
            for (int i = 0; i < 15 && !kapan; i++) Thread.Sleep(200);
        }
    }

    static bool Sayi(string s, out double v) { return double.TryParse(s, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out v) && Math.Abs(v) < 1000000; }

    // "x y z bakis arka% ust_alt%;discord seviye;discord x y z menzil duvar% en_az%;..."
    public static string Cevir(string satir)
    {
        string[] p = satir.Split(';');
        double[] d = Sayilar(p[0], 0);
        var s = new StringBuilder();
        for (int i = 1; i < p.Length && i <= 64; i++)
        {
            string no = p[i].Split(' ')[0];
            double[] k = Sayilar(p[i], 1);
            if (!Kopru.NoGecerli(no) || k == null) continue;
            double ses, yon = 0;
            if (k.Length == 1) ses = k[0];
            else if (k.Length == 6 && d != null && d.Length == 6 && k[3] > 0)
            {
                double x = k[0] - d[0], y = k[1] - d[1], z = (k[2] - d[2]) * d[5] / 100;       // ust / alt kattaki daha uzak sayilir
                ses = 100 * Math.Max(0, 1 - Math.Sqrt(x * x + y * y + z * z) / k[3]) * k[4] / 100;
                if (x * x + y * y >= 40 * 40)       // dip dibe durunca yon anlamsiz
                {
                    double aci = Math.Atan2(y, x) - d[3] * Math.PI / 180;
                    ses *= d[4] / 100 + (1 - d[4] / 100) * (Math.Cos(aci) + 1) / 2;
                    yon = -100 * Math.Sin(aci);
                }
                ses = Math.Max(ses, k[5]);
            }
            else continue;
            s.Append(no + " " + (int)Math.Round(Math.Max(0, Math.Min(ses, 400))) + " " + (int)Math.Round(yon) + "\n");
        }
        return s.ToString();
    }

    static double[] Sayilar(string s, int bas)
    {
        string[] p = s.Split(' ');
        if (p.Length <= bas) return null;
        var v = new double[p.Length - bas];
        for (int i = 0; i < v.Length; i++) if (!Sayi(p[i + bas], out v[i])) return null;
        return v;
    }
}
