// Ayni anda konusanlari ayirma (ayar, kapali gelir; yalniz Windows 11). Discord herkesin sesini tek parca verir: o parca Windows'un
// kendi surec yakalamasiyla alinir, Discord'un oturumu duyulmaz seviyeye iner, ses biraz gecikmeyle buradan calinir. Yapay zeka bir kisinin
// sesini ceker, kalan = Discord'un sesi - o kisi. Ikisi ayri yonlere konur; iki kulagin toplami hep Discord'un kendi sesidir.
// Ses diske yazilmaz, hicbir yere yollanmaz.
using System;
using System.Collections.Generic;
#if NET
static class Ayir
{
    public struct Kisi { public string No; public double Yon; public int Ses; }
    public static bool Acik { get { return false; } }
    public static void Calis(bool ac) { }
    public static void Kapat() { }
    public static void Konusan(List<Kisi> k, double y) { }
}
#else
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;

static partial class Ayir
{
    public struct Kisi { public string No; public double Yon; public int Ses; }

    // 115 ms: 40 parca + 24 model + islem payi. Yetismeyen parca yerine Discord'un sesi tek yonden calinir.
    const int N = 1 << 17, Gecikme = 5520, Blok = 480, Pay = 12000, Dolu = 960, Yarim = 31;
    static readonly float[] sol = new float[N], sag = new float[N], cek = new float[N], suzgec = Suzgec();
    static long yaz, cal, hazirBas, hazirSon, tekBas;
    static double yon, hedefYon, kalanYon;
    static string tekNo, hedefNo, oteki;
    static DateTime sonUst, sonIstek = DateTime.MinValue;
    static readonly object kilit = new object();
    static readonly Dictionary<string, Model.Ses> sesler = new Dictionary<string, Model.Ses>();
    // "cekilen oteki" (oteki "" = yalniz kendi sesi) -> modelin ikisini de dinlemis hafizasi ve o ciftte kac dB ayirabildigi
    class Hal { public float[] H = new float[Model.Boy], C = new float[Model.Boy]; public double Puan = 5; }
    static readonly Dictionary<string, Hal> haller = new Dictionary<string, Hal>();
    const double EnAz = 3;      // bundan kotu ayrilan benzer sesler ayrilmaz, eskisi gibi tek yonden gelir
    static Thread ses, model;
    static volatile bool dur, hazir, bozuk;
    static bool bekci;
    public static volatile string Hata;

    public static bool Acik
    {
        get { return File.Exists(Kopru.AyarDosyasi("ayir.txt")); }
        set { if (value) File.WriteAllText(Kopru.AyarDosyasi("ayir.txt"), "1"); else File.Delete(Kopru.AyarDosyasi("ayir.txt")); Hata = null; bozuk = false; }
    }

    public static string Durum
    {
        get { int n; lock (kilit) n = sesler.Count; return Hata ?? (ses == null ? "Oyuna girince başlar" : n == 0 ? "Sesler tanınıyor" : n + " kişinin sesi tanındı"); }
    }

    // Kopru'nun dongusunden cagrilir. Oyunda degilken calismaz: gecikme de yuk de olmaz.
    public static void Calis(bool ac)
    {
        if (ac) sonIstek = DateTime.UtcNow;
        else if (Acik && DateTime.UtcNow - sonIstek < TimeSpan.FromSeconds(3)) ac = true;       // liste bir an kaybolunca ses gidip gelmesin
        if (bozuk) ac = false;
        if (!ac) { Kapat(); return; }
        if (ses == null)
        {
            if (!bekci) { bekci = true; Process.Start(new ProcessStartInfo(Assembly.GetExecutingAssembly().Location, "--bekci " + Process.GetCurrentProcess().Id) { UseShellExecute = false, CreateNoWindow = true }); }
            dur = hazir = false;
            ses = new Thread(SesIsi) { IsBackground = true, Priority = ThreadPriority.Highest };
            model = new Thread(ModelIsi) { IsBackground = true };
            ses.Start(); model.Start();
        }
        Yon.Kisik = hazir;
    }

    public static void Kapat()
    {
        if (ses == null) return;
        dur = true;
        ses.Join(1000);
        Yon.Kisik = false;
        Yon.Yenile = true;
        Yon.Ayarla(0);
        model.Join(2000);
        ses = model = null;
        lock (kilit) { hedefNo = tekNo = null; hazirBas = hazirSon = 0; }
    }

    // O an sesi duyulanlar ve genel yon; saniyede 50 kez
    public static void Konusan(List<Kisi> k, double y)
    {
        if (ses == null) return;
        lock (kilit)
        {
            yon = y;
            string tek = k.Count == 1 ? k[0].No : null;
            if (tek != tekNo) { tekNo = tek; tekBas = Volatile.Read(ref yaz) + Pay; }
            // Cekilecek kisi: iki kisiden modelin daha iyi ayirdigi, kalabalikta en gur olan; surdugu surece degismez
            var h = new Kisi(); double puan = 0; string diger = "";
            if (k.Count > 1)
                foreach (var x in k)
                {
                    var o = new Kisi(); Hal hal;
                    foreach (var z in k) if (z.No != x.No && (o.No == null || z.Ses > o.Ses)) o = z;
                    string od = o.No;
                    if (!haller.TryGetValue(x.No + " " + od, out hal) && !haller.TryGetValue(x.No + " " + (od = ""), out hal)) continue;
                    double p = x.No == hedefNo ? 1e9 : hal.Puan < EnAz ? 0 : k.Count == 2 ? hal.Puan : 100 + x.Ses;
                    if (p > puan) { puan = p; h = x; diger = od; }
                }
            double t = 0, a = 0;
            foreach (var x in k) if (x.No != h.No) { t += x.Yon * x.Ses * x.Ses; a += x.Ses * (double)x.Ses; }
            if (h.No != null && h.No == hedefNo) hedefYon = h.Yon;
            if (h.No != null && a > 0 && Math.Abs(h.Yon - t / a) > 0.25) { if (h.No != hedefNo) oteki = diger; hedefNo = h.No; hedefYon = h.Yon; kalanYon = t / a; sonUst = DateTime.UtcNow; }
            else if (DateTime.UtcNow - sonUst > TimeSpan.FromSeconds(0.3)) hedefNo = null;
        }
    }

    // Program aniden olurse Discord sessiz kalmasin: ikinci kopya bekler, seviyeyi geri acar
    public static void Bekci(int no)
    {
        try { using (var p = Process.GetProcessById(no)) p.WaitForExit(); } catch (ArgumentException) { }
        Yon.Ayarla(0);
    }

    static float[] Suzgec()      // 48 <-> 16 kHz, 7,4 kHz alcak geciren
    {
        var h = new float[2 * Yarim + 1]; double t = 0;
        for (int i = -Yarim; i <= Yarim; i++) { double x = 2 * Math.PI * 7400 / 48000 * i; t += h[i + Yarim] = (float)((i == 0 ? 1 : Math.Sin(x) / x) * (0.54 + 0.46 * Math.Cos(Math.PI * i / Yarim))); }
        for (int i = 0; i < h.Length; i++) h[i] /= (float)t;
        return h;
    }

    static void Indir(long bas, float[] o, int adet)
    {
        for (int j = 0; j < adet; j++) { float t = 0; for (int i = -Yarim; i <= Yarim; i++) { int p = (int)((bas + 3L * j + i) & (N - 1)); t += suzgec[i + Yarim] * (sol[p] + sag[p]); } o[j] = t / 2; }
    }

    static byte[] Kaynak(string ad)
    {
        using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream(ad))
        {
            if (s == null) throw new FileNotFoundException("Bu sürümde ayırma modeli yok");
            var b = new byte[s.Length]; int n = 0;
            while (n < b.Length) n += s.Read(b, n, b.Length - n);
            return b;
        }
    }

    // ------------------------------------------------------------ yapay zeka
    // Windows arkadaki programi yavas cekirdeklere atiyor: 40 ms'lik parca 47-67 ms suruyor, boyle 14, islemci doluyken 26 (olculdu, i7-13650HX).
    // Oncelik yukseltilmez, oyunun onune gecmez.
    [DllImport("kernel32.dll")] static extern bool SetProcessInformation(IntPtr surec, int sinif, int[] ayar, int boy);
    static void Hizli(bool ac) { try { SetProcessInformation(Process.GetCurrentProcess().Handle, 4, new[] { 1, ac ? 1 : 0, 0 }, 12); } catch (EntryPointNotFoundException) { } }

    static void ModelIsi()
    {
        Model m = null;
        try
        {
            Hizli(true); m = new Model(Kaynak("enroll.onnx"), Kaynak("chunk_int8.onnx"), Math.Max(2, Math.Min(4, Environment.ProcessorCount / 2)));
            GC.Collect();
            ModelDongu(m);
        }
        catch (DllNotFoundException) { Hata = "Bu Windows'ta çalışmıyor, Windows 11 gerekiyor"; bozuk = true; }
        catch (Exception e) { Hata = e.Message; bozuk = true; }
        finally { if (m != null) m.Dispose(); Hizli(false); }
    }

    static void ModelDongu(Model m)
    {
        const int K = Model.Kare, A = Model.Adim, P = Model.Pencere, Boy = (K - 1) * A + P;
        float[] gir = new float[Boy], cik = new float[K * P], ola = new float[Boy], e = new float[32 + K * A], h = null, c = null;
        string kim = null; Model.Ses s = null; long bas = 0, kare = 0; int gec = 0, parca = 0; var saat = new Stopwatch();
        while (!dur)
        {
            string no; Model.Ses yeni = null; Hal hal = null;
            lock (kilit) { no = hedefNo; if (no != null) { sesler.TryGetValue(no, out yeni); haller.TryGetValue(no + " " + oteki, out hal); } }
            long y = Volatile.Read(ref yaz);
            if (no != kim || kim != null && y - (bas + 3 * kare * A) > Gecikme + 3 * Boy)      // yeni kisi, bitti ya da geride kaldi
            {
                if (no != kim) { kim = no; s = yeni; if (s != null) { h = (float[])hal.H.Clone(); c = (float[])hal.C.Clone(); } }
                bas = y - 2880; kare = 0; Array.Clear(ola, 0, ola.Length); Array.Clear(e, 0, e.Length);
            }
            if (kim == null || s == null) { Ogren(m); Isit(m); Thread.Sleep(5); continue; }
            if (y < bas + 3 * (kare * A + Boy) + Yarim) { Thread.Sleep(1); continue; }
            Indir(bas + 3 * kare * A, gir, Boy);
            for (int i = 0; i < Boy; i++) gir[i] *= s.Kazanc;       // cok kisik seste model kisileri ayiramiyor
            saat.Restart();
            m.Ayir(s, h, c, gir, K, cik);
            long sure = saat.ElapsedMilliseconds;
            for (int f = 0; f < K; f++) for (int i = 0; i < P; i++) ola[f * A + i] += cik[f * P + i];
            Array.Copy(e, K * A, e, 0, 32);
            for (int i = 0; i < K * A; i++) e[32 + i] = -ola[i] / 3 / s.Kazanc;        // -0,5: modelin olcegi, 1,5: ust uste binen pencerelerin toplami
            Array.Copy(ola, K * A, ola, 0, Boy - K * A); Array.Clear(ola, Boy - K * A, K * A);
            // 16 -> 48 kHz; suzgec icin 11 ornek geriden
            long q0 = 3 * (kare * A - 11), q1 = 3 * ((kare + K) * A - 11);
            for (long q = Math.Max(q0, 0); q < q1; q++)
            {
                float t = 0;
                for (long i = (q - Yarim + 2) / 3; 3 * i <= q + Yarim; i++) { long z = i - kare * A + 32; if (z >= 0) t += e[z] * suzgec[(int)(3 * i - q) + Yarim]; }
                cek[(bas + q) & (N - 1)] = 3 * t;
            }
            kare += K;
            lock (kilit) { hazirBas = bas + 3 * (P - A) + 3 * 11; hazirSon = Math.Max(hazirBas, bas + q1); }
            parca++; if (sure > K * 8) gec++;
            if (parca == 75) { if (gec > 25) { Hata = "Bu bilgisayar yetişemedi, ayırma kapandı"; bozuk = true; } parca = gec = 0; }      // 3 saniyelik ust uste konusmanin ucte biri
        }
    }

    static string okuNo; static long okuBas;
    static readonly Dictionary<string, List<float>> ornek = new Dictionary<string, List<float>>();
    // Tek basina konusandan 3 saniye biriktirir. Discord'un "konusuyor" haberi biraz kaydigi icin iki uctan 0,25 sn atilir.
    // shortcut: ses bir kez taninir, program kapanana kadar kalir; yanlis taninan olursa yeniden tanima eklenir
    static void Ogren(Model m)
    {
        string no; long b0;
        lock (kilit) { no = tekNo; b0 = tekBas; if (no == null || sesler.ContainsKey(no)) return; }
        if (okuNo != no || okuBas < b0) { okuNo = no; okuBas = b0; }
        List<float> b; var p = new float[160];
        if (!ornek.TryGetValue(no, out b)) ornek[no] = b = new List<float>();
        while (okuBas + Blok + Pay <= Volatile.Read(ref yaz) && b.Count < Model.Tanima)
        {
            Indir(okuBas, p, 160); okuBas += Blok;
            double g = 0, t = 0; foreach (float x in p) g += x * x;
            for (int i = 0; i < b.Count; i += 7) t += b[i] * b[i];
            if (g / 160 > 1e-12 && (b.Count == 0 || g / 160 > 0.02 * t / (b.Count / 7 + 1))) b.AddRange(p);      // kelime aralari alinmaz
        }
        if (b.Count < Model.Tanima) return;
        double e = 0; var o = b.GetRange(0, Model.Tanima).ToArray(); foreach (float x in o) e += x * x;
        float k = (float)(0.08 / Math.Sqrt(e / o.Length)); for (int i = 0; i < o.Length; i++) o[i] *= k;
        var s = m.Tanit(o); s.Kazanc = k;
        ornek.Remove(no);
        lock (kilit) sesler[no] = s;
    }

    // Model bos hafizayla baslayinca ilk saniyelerde kisiyi sasiriyor. Bosta, her cift icin once otekinin sonra kisinin ornegi dinletilir,
    // ardindan ikisinin karisimi ayrilip sonucu olculur. Olcum: ilk 1,5 saniyede ayrim ortalama 5,8 -> 9 dB.
    static void Isit(Model m)
    {
        string ad = null; Model.Ses s = null, o = null;
        lock (kilit)
            foreach (var x in sesler)
            {
                if (!haller.ContainsKey(x.Key + " ")) { ad = x.Key + " "; s = x.Value; o = null; break; }
                foreach (var y in sesler) if (y.Key != x.Key && ad == null && !haller.ContainsKey(x.Key + " " + y.Key)) { ad = x.Key + " " + y.Key; s = x.Value; o = y.Value; }
            }
        if (ad == null) return;
        const int A = Model.Adim, P = Model.Pencere, B = 50, Ara = Model.Hz / 5; int iki = o == null ? 0 : 2 * Model.Hz, hz = iki + (o == null ? 0 : Ara), son = hz + Model.Tanima + Ara, n = son + iki;
        var g = new float[n + P];
        if (o != null) { Array.Copy(o.Ornek, 0, g, 0, iki); for (int i = 0; i < iki; i++) g[son + i] = s.Ornek[i] + o.Ornek[i]; }
        Array.Copy(s.Ornek, 0, g, hz, Model.Tanima);
        var hal = new Hal(); float[] h = new float[Model.Boy], c = new float[Model.Boy], p = new float[(B - 1) * A + P], q = new float[B * P], e = new float[n + 2 * P];
        for (int f = 0; f * A < n; )
        {
            lock (kilit) if (dur || hedefNo != null) return;        // birileri birlikte konusuyor: sonra bastan
            int k = Math.Min(B, (f * A < son ? son : n) / A - f); if (k <= 0) break;
            Array.Copy(g, f * A, p, 0, (k - 1) * A + P);
            m.Ayir(s, h, c, p, k, q);
            for (int j = 0; j < k; j++) for (int i = 0; i < P; i++) e[(f + j) * A + i] += q[j * P + i];
            f += k;
            if (f == son / A) { Array.Copy(h, hal.H, Model.Boy); Array.Copy(c, hal.C, Model.Boy); }
            Thread.Sleep(100);      // oyunu takmasin
        }
        if (o != null)
        {
            double ses = 0, hata = 0;
            for (int i = 0; i < iki - P; i++) { double x = s.Ornek[i], y = -e[son + i] / 3 - x; ses += x * x; hata += y * y; }
            hal.Puan = 10 * Math.Log10(ses / hata);
        }
        lock (kilit) haller[ad] = hal;
    }

    // ------------------------------------------------------------ ses
    static void SesIsi()
    {
        uint g = 0; AvSetMmThreadCharacteristics("Pro Audio", ref g); timeBeginPeriod(1);
        while (!dur)
        {
            try { SesDongu(); }
            // Aygit cikarildi, Discord kapandi: birazdan yeniden denenir. O arada Discord kendi sesini calar.
            catch (COMException) { }
            catch (InvalidCastException) { }
            hazir = false;
            for (int i = 0; i < 20 && !dur; i++) Thread.Sleep(50);
        }
        timeEndPeriod(1);
    }

    static void SesDongu()
    {
        var o = Yon.Secili;
        if (o == null) return;
        IAudioClient gc = null, cc = null;
        try
        {
            IntPtr f = Marshal.AllocHGlobal(18);        // 48 kHz, 2 kanal, float
            foreach (var x in new[] { new[] { 0, 3 }, new[] { 2, 2 }, new[] { 12, 8 }, new[] { 14, 32 }, new[] { 16, 0 } }) Marshal.WriteInt16(f, x[0], (short)x[1]);
            Marshal.WriteInt32(f, 4, 48000); Marshal.WriteInt32(f, 8, 384000);
            object n; Guid g = typeof(IAudioClient).GUID;
            Bak(o.Aygit.Activate(ref g, 23, IntPtr.Zero, out n)); cc = (IAudioClient)n;
            Bak(cc.Initialize(0, 0x88000000, 300000, 0, f, IntPtr.Zero));       // bicimi Windows cevirir
            g = typeof(IAudioRenderClient).GUID; Bak(cc.GetService(ref g, out n)); var cikis = (IAudioRenderClient)n;
            g = new Guid("F4B1A599-7266-4319-A8CA-E70ACB11E8CD"); Bak(cc.GetService(ref g, out n)); ((Yon.IAudioSessionControl2)n).SetDuckingPreference(true);     // Windows arama var diye kismasin
            gc = Yakala((int)o.Pid);
            Bak(gc.Initialize(0, 0x20000, 0, 0, f, IntPtr.Zero));
            g = typeof(IAudioCaptureClient).GUID; Bak(gc.GetService(ref g, out n)); var giris = (IAudioCaptureClient)n;
            Marshal.FreeHGlobal(f);
            Bak(gc.Start());
            Aktar(o, cc, cikis, giris);
        }
        finally
        {
            hazir = false;
            if (cc != null) { cc.Stop(); Marshal.ReleaseComObject(cc); }
            if (gc != null) { gc.Stop(); Marshal.ReleaseComObject(gc); }
        }
    }

    static void Aktar(Yon.Oturum o, IAudioClient cc, IAudioRenderClient cikis, IAudioCaptureClient giris)
    {
        float gl = 1, gr = 1, tl = 1, tr = 1, kl = 1, kr = 1, w = 0, ac = 0; bool basladi = false; long acik = long.MaxValue; var b = new float[0];
        DateTime sonPaket = DateTime.UtcNow, kisildi = DateTime.MaxValue; var c = new float[2 * Blok];
        cal = Volatile.Read(ref yaz) - Gecikme;
        while (!dur && Yon.Secili != null && Yon.Secili.Kimlik == o.Kimlik)
        {
            uint n, bay; IntPtr d; long x1, x2;
            Bak(giris.GetNextPacketSize(out n));
            while (n > 0)
            {
                Bak(giris.GetBuffer(out d, out n, out bay, out x1, out x2));
                if (b.Length < n * 2) b = new float[n * 2];
                if ((bay & 2) != 0) Array.Clear(b, 0, (int)n * 2); else Marshal.Copy(d, b, 0, (int)n * 2);
                Bak(giris.ReleaseBuffer(n));
                sonPaket = DateTime.UtcNow;
                // Kisilmamis paket (Discord yeni oturum acti) buyutulurse kulagi patlatir: atilir, zaten Discord'dan duyuluyor
                float tepe = 0; for (int i = 0; i < n * 2; i++) tepe = Math.Max(tepe, Math.Abs(b[i]));
                if (!Yon.Kisildi) kisildi = DateTime.MaxValue; else if (kisildi == DateTime.MaxValue) kisildi = DateTime.UtcNow;
                bool at = tepe > 8 * Yon.En;
                if (at && kisildi != DateTime.MaxValue && DateTime.UtcNow - kisildi > TimeSpan.FromSeconds(0.1)) { Yon.Yenile = true; kisildi = DateTime.UtcNow; }
                float k = at || kisildi == DateTime.MaxValue || DateTime.UtcNow - kisildi < TimeSpan.FromSeconds(0.1) ? 0 : 1 / Yon.En;
                long y = yaz;
                for (int i = 0; i < n; i++, y++) { sol[y & (N - 1)] = b[2 * i] * k; sag[y & (N - 1)] = b[2 * i + 1] * k; }
                if (k > 0 && acik == long.MaxValue) acik = yaz;
                Volatile.Write(ref yaz, y);
                Bak(giris.GetNextPacketSize(out n));
            }
            hazir = DateTime.UtcNow - sonPaket < TimeSpan.FromSeconds(1);      // ses gelmiyorsa Discord'u kisma
            uint dolu; Bak(cc.GetCurrentPadding(out dolu));
            long fark = yaz - Gecikme - cal;
            if (fark > 4800) cal += fark - Blok;        // saatler kaydi ya da bilgisayar takildi
            while (dolu + Blok <= Dolu + Blok && yaz - Gecikme - cal >= Blok)
            {
                double y, ty, ky; bool ayri, sonraki;
                lock (kilit) { y = yon; ty = hedefYon; ky = kalanYon; ayri = cal >= hazirBas && cal + Blok <= hazirSon; sonraki = ayri && cal + 2 * Blok <= hazirSon && hedefNo != null; }
                float hgl = Kulak(y), hgr = Kulak(-y), htl = Kulak(ty), htr = Kulak(-ty), hkl = Kulak(ky), hkr = Kulak(-ky), hw = sonraki ? 1 : 0, adim = 1f / Blok;
                if (!ayri) w = 0;
                float hac = cal >= acik ? 1 : 0;
                for (int i = 0; i < Blok; i++, cal++)
                {
                    int p = (int)(cal & (N - 1)); float a = sol[p], s = sag[p], e = w > 0 || hw > 0 ? cek[p] : 0;
                    gl += (hgl - gl) * 0.004f; gr += (hgr - gr) * 0.004f; tl += (htl - tl) * 0.004f; tr += (htr - tr) * 0.004f; kl += (hkl - kl) * 0.004f; kr += (hkr - kr) * 0.004f;       // ~5 ms
                    w += Math.Max(-adim, Math.Min(adim, hw - w)); ac += Math.Max(-adim, Math.Min(adim, hac - ac));
                    c[2 * i] = ac * Math.Max(-1, Math.Min(1, (1 - w) * a * gl + w * (e * tl + (a - e) * kl)));
                    c[2 * i + 1] = ac * Math.Max(-1, Math.Min(1, (1 - w) * s * gr + w * (e * tr + (s - e) * kr)));
                }
                IntPtr h; Bak(cikis.GetBuffer(Blok, out h)); Marshal.Copy(c, 0, h, c.Length); Bak(cikis.ReleaseBuffer(Blok, 0));
                dolu += Blok;
                if (!basladi) { Bak(cc.Start()); basladi = true; }
            }
            Thread.Sleep(2);
        }
    }

    static float Kulak(double y) { return (float)(1 - 0.85 * Math.Max(y, 0)); }      // Yon.Ayarla ile ayni
    static void Bak(int hr) { if (hr < 0) throw new COMException("ses", hr); }

    static IAudioClient Yakala(int pid)
    {
        IntPtr p = Marshal.AllocHGlobal(12), v = Marshal.AllocHGlobal(24);
        try
        {
            Marshal.WriteInt32(p, 0, 1); Marshal.WriteInt32(p, 4, pid); Marshal.WriteInt32(p, 8, 0);       // yalniz bu surec ve cocuklari
            for (int i = 0; i < 24; i++) Marshal.WriteByte(v, i, 0);
            Marshal.WriteInt16(v, 0, 65); Marshal.WriteInt32(v, 8, 12); Marshal.WriteIntPtr(v, 16, p);
            Guid g = typeof(IAudioClient).GUID; var b = new Bitti(); IActivateAudioInterfaceAsyncOperation op;
            Bak(ActivateAudioInterfaceAsync("VAD\\Process_Loopback", ref g, v, b, out op));
            if (!b.Oldu.WaitOne(3000)) throw new COMException("ses", -1);
            Bak(b.Hr);
            return (IAudioClient)b.Sonuc;
        }
        finally { Marshal.FreeHGlobal(p); Marshal.FreeHGlobal(v); }
    }

    class Bitti : IActivateAudioInterfaceCompletionHandler, IAgileObject
    {
        public readonly ManualResetEvent Oldu = new ManualResetEvent(false);
        public object Sonuc; public int Hr;
        public int ActivateCompleted(IActivateAudioInterfaceAsyncOperation op) { op.GetActivateResult(out Hr, out Sonuc); Oldu.Set(); return 0; }
    }

    [DllImport("Mmdevapi.dll", ExactSpelling = true, CharSet = CharSet.Unicode)] static extern int ActivateAudioInterfaceAsync(string yol, ref Guid id, IntPtr prm, IActivateAudioInterfaceCompletionHandler h, out IActivateAudioInterfaceAsyncOperation op);
    [DllImport("avrt.dll", CharSet = CharSet.Unicode)] static extern IntPtr AvSetMmThreadCharacteristics(string ad, ref uint i);
    [DllImport("winmm.dll")] static extern uint timeBeginPeriod(uint ms);
    [DllImport("winmm.dll")] static extern uint timeEndPeriod(uint ms);
    [ComImport, Guid("1CB9AD4C-DBFA-4C32-B178-C2F568A703B2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioClient { [PreserveSig] int Initialize(int m, uint f, long d, long p, IntPtr w, IntPtr g); [PreserveSig] int GetBufferSize(out uint n); [PreserveSig] int GetStreamLatency(out long l); [PreserveSig] int GetCurrentPadding(out uint n); [PreserveSig] int IsFormatSupported(int m, IntPtr w, IntPtr c); [PreserveSig] int GetMixFormat(out IntPtr w); [PreserveSig] int GetDevicePeriod(out long a, out long b); [PreserveSig] int Start(); [PreserveSig] int Stop(); [PreserveSig] int Reset(); [PreserveSig] int SetEventHandle(IntPtr h); [PreserveSig] int GetService(ref Guid id, [MarshalAs(UnmanagedType.IUnknown)] out object o); }
    [ComImport, Guid("C8ADBD64-E71E-48A0-A4DE-185C395CD317"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioCaptureClient { [PreserveSig] int GetBuffer(out IntPtr d, out uint n, out uint f, out long p, out long q); [PreserveSig] int ReleaseBuffer(uint n); [PreserveSig] int GetNextPacketSize(out uint n); }
    [ComImport, Guid("F294ACFC-3146-4483-A7BF-ADDCA7C260E2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioRenderClient { [PreserveSig] int GetBuffer(uint n, out IntPtr d); [PreserveSig] int ReleaseBuffer(uint n, uint f); }
    [ComImport, Guid("72A22D78-CDE4-431D-B8CC-843A71199B6D"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IActivateAudioInterfaceAsyncOperation { [PreserveSig] int GetActivateResult(out int hr, [MarshalAs(UnmanagedType.IUnknown)] out object o); }
    [ComImport, Guid("41D949AB-9862-444A-80F6-C261334DA5EB"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IActivateAudioInterfaceCompletionHandler { [PreserveSig] int ActivateCompleted(IActivateAudioInterfaceAsyncOperation op); }
    [ComImport, Guid("94EA2B94-E9CC-49E0-C0FF-EE64CA8F5B90"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAgileObject { }
}
#endif
