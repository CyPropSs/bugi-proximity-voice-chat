// test_ayir.py icin: "cal" sahte Discord, "kayit" iki surecin sesini zamaniyla kaydeder, digeri ayirmayi zaman cizelgesiyle surer.
using System; using System.Collections.Generic; using System.Diagnostics; using System.Globalization; using System.IO; using System.Media; using System.Runtime.InteropServices; using System.Threading;

static class Kopru { public static string AyarDosyasi(string ad) { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, ad); } }

static partial class Ayir
{
    // Sahte Discord duyulmasin: kendi ana sesini binde bire indirir (program yalniz kanal seslerine dokunur)
    [ComImport, Guid("87CE5498-68D6-44E5-9215-6DA47EF883D8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface ISimpleAudioVolume { [PreserveSig] int SetMasterVolume(float v, ref Guid c); }

    static void Kaydet(int pid, string dosya, int sn)
    {
        var x = new float[(sn + 2) * 96000]; long ilk = -1, son = 0; int kopuk = 0;
        IntPtr f = Marshal.AllocHGlobal(18);
        foreach (var q in new[] { new[] { 0, 3 }, new[] { 2, 2 }, new[] { 12, 8 }, new[] { 14, 32 }, new[] { 16, 0 } }) Marshal.WriteInt16(f, q[0], (short)q[1]);
        Marshal.WriteInt32(f, 4, 48000); Marshal.WriteInt32(f, 8, 384000);
        var c = Yakala(pid); Bak(c.Initialize(0, 0x20000, 2000000, 0, f, IntPtr.Zero)); object o; Guid g = typeof(IAudioCaptureClient).GUID; Bak(c.GetService(ref g, out o)); var gir = (IAudioCaptureClient)o; Bak(c.Start());
        var t = Stopwatch.StartNew(); long yer = 0;
        while (t.ElapsedMilliseconds < sn * 1000)
        {
            uint n, bay; IntPtr d; long x1, x2; Bak(gir.GetNextPacketSize(out n));
            if (n == 0) { Thread.Sleep(3); continue; }
            Bak(gir.GetBuffer(out d, out n, out bay, out x1, out x2));
            if (ilk < 0) ilk = x2;
            long olmasi = (long)Math.Round((x2 - ilk) * 0.0048); if (Math.Abs(olmasi - yer) > 240) { kopuk++; yer = olmasi; }
            if ((yer + n) * 2 <= x.Length && (bay & 2) == 0) Marshal.Copy(d, x, (int)yer * 2, (int)n * 2);
            yer += n; son = x2; Bak(gir.ReleaseBuffer(n));
        }
        var b = new byte[yer * 8]; Buffer.BlockCopy(x, 0, b, 0, b.Length); File.WriteAllBytes(dosya, b); lock (sesler) Console.WriteLine(dosya + " " + ilk + " " + kopuk);
    }

    public static string Puanlar() { lock (kilit) { var s = "puan"; foreach (var h in haller) s += " | " + h.Key + " " + h.Value.Puan.ToString("F1", CultureInfo.InvariantCulture); return s; } }

    public static void Kis()
    {
        for (int i = 0; i < 40; i++, Thread.Sleep(20)) { Yon.Oku(); if (Yon.Secili != null) break; }
        foreach (var v in Yon.Oturumlar) { Guid b = Guid.Empty; ((ISimpleAudioVolume)v).SetMasterVolume(0.001f, ref b); }
        if (Yon.Secili == null) Environment.Exit(3);
    }

    public static void Kayit(string[] a) { var l = new List<Thread>(); for (int i = 1; i + 2 < a.Length; i += 2) { int p = int.Parse(a[i]); string d = a[i + 1]; int sn = int.Parse(a[a.Length - 1]); var t = new Thread(() => Kaydet(p, d, sn)); t.Start(); l.Add(t); } foreach (var t in l) t.Join(); }
}

static partial class Yon { public static List<object> Oturumlar { get { return oturum.ConvertAll(x => (object)x); } } }

static class TestAyir
{
    static double S(string s) { return double.Parse(s, CultureInfo.InvariantCulture); }
    static void Main(string[] a)
    {
        Console.OutputEncoding = new System.Text.UTF8Encoding(false); string ad = Process.GetCurrentProcess().ProcessName; Yon.Adlar = new[] { ad.Substring(0, ad.IndexOf('_')) + "_ses" };
        if (a.Length == 2 && a[0] == "--bekci") { Ayir.Bekci(int.Parse(a[1])); return; }
        if (a[0] == "kayit") { Ayir.Kayit(a); return; }
        if (a[0] == "cal")
        {
            new SoundPlayer(a[1]).Play(); long t0 = DateTime.UtcNow.Ticks; Ayir.Kis(); Console.WriteLine("basladi " + t0); Console.Out.Flush();
            while (true) { var s = Yon.Oku(); Console.WriteLine(s == null ? "-" : s[0].ToString("E1", CultureInfo.InvariantCulture) + " " + s[1].ToString("E1", CultureInfo.InvariantCulture)); Thread.Sleep(50); }
        }
        // sur <baslangic tick> <cizelge> <sn>: cizelge satiri "bas son no yon ses"; ayni anda acik satirlar konusandir
        long bas = long.Parse(a[1]); var c = new List<double[]>(); foreach (string s in File.ReadAllLines(a[2])) if (s != "") c.Add(Array.ConvertAll(s.Split(' '), S));
        Ayir.Acik = true; double yon = 0; string son = ""; var p = Process.GetCurrentProcess(); var sayac = new List<string>(); TimeSpan i0 = p.TotalProcessorTime; double tt = -9;
        while (true)
        {
            double t = (DateTime.UtcNow.Ticks - bas) / 1e7; if (t > S(a[3])) break;
            var k = new List<Ayir.Kisi>(); double top = 0, ag = 0;
            foreach (var x in c) if (t >= x[0] && t < x[1]) { k.Add(new Ayir.Kisi { No = x[2].ToString(), Yon = x[3], Ses = (int)x[4] }); top += x[3] * x[4] * x[4]; ag += x[4] * x[4]; }
            double h = ag > 0 ? top / ag : yon; yon = Math.Abs(h - yon) < 0.02 ? h : yon + (h - yon) * 0.4;
            Ayir.Calis(true); Ayir.Konusan(k, yon); Yon.Ayarla(yon);
            if (Ayir.Durum != son) { son = Ayir.Durum; Console.WriteLine(t.ToString("F1", CultureInfo.InvariantCulture) + " " + son); Console.Out.Flush(); }
            if (t - tt >= 1) { p.Refresh(); sayac.Add(((p.TotalProcessorTime - i0).TotalSeconds / Math.Max(t - tt, .001)).ToString("F2", CultureInfo.InvariantCulture)); i0 = p.TotalProcessorTime; tt = t; }
            Thread.Sleep(20);
        }
        p.Refresh(); Console.WriteLine(Ayir.Puanlar()); Console.WriteLine("yuk " + string.Join(" ", sayac)); Console.WriteLine("bellek " + (p.PrivateMemorySize64 >> 20) + " MB");
        Ayir.Kapat(); Console.WriteLine("kapandi"); 
    }
}
