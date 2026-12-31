// Bir kisinin sesini karisik sesten ceken yapay zeka modeli (VoxLock, Apache-2.0). Windows 11'in kendi onnxruntime.dll'i ile calisir.
using System;
using System.Runtime.InteropServices;
using System.Text;

class Model : IDisposable
{
    public const int Hz = 16000, Adim = 128, Pencere = 512, Kare = 5, Tanima = 3 * Hz;        // 5 kare = 40 ms
    const int Tavan = 100;      // isitirken tek seferde kare

    // Bir kisinin taninmis sesi; H ve C modelin o sesi dinlemis hali, her ayirmada buradan baslanir
    public class Ses { public float[] N, K, V, H, C; }

    [DllImport("onnxruntime.dll")] static extern IntPtr OrtGetApiBase();
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate IntPtr ApiAl(uint surum);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate IntPtr Metin(IntPtr d);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate void Birak(IntPtr p);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate IntPtr OrtamAc(int duzey, byte[] ad, out IntPtr o);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate IntPtr Ac(out IntPtr o);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate IntPtr SayiYaz(IntPtr o, int n);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate IntPtr AyarYaz(IntPtr o, byte[] ad, byte[] deger);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate IntPtr OturumAc(IntPtr ortam, byte[] model, UIntPtr boy, IntPtr ayar, out IntPtr o);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate IntPtr BellekAc(int tur, int yer, out IntPtr o);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate IntPtr DiziAc(IntPtr bellek, IntPtr veri, UIntPtr boy, long[] sekil, UIntPtr n, int tip, out IntPtr o);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate IntPtr KosFn(IntPtr oturum, IntPtr ayar, IntPtr[] adlar, IntPtr[] girdi, UIntPtr ng, IntPtr[] cikAd, UIntPtr nc, IntPtr[] cikti);

    readonly IntPtr api, ortam, bellek, tani, ayir;
    readonly KosFn kos; readonly DiziAc diziAc; readonly Metin metin; readonly Birak durumBirak, diziBirak;

    static byte[] M(string s) { return Encoding.ASCII.GetBytes(s + "\0"); }
    T F<T>(int i) { return (T)(object)Marshal.GetDelegateForFunctionPointer(Marshal.ReadIntPtr(api, i * IntPtr.Size), typeof(T)); }       // sira: onnxruntime_c_api.h (v1.17), yalniz sona eklenir
    void Bak(IntPtr d)
    {
        if (d == IntPtr.Zero) return;
        string s = Marshal.PtrToStringAnsi(metin(d));
        durumBirak(d);
        throw new InvalidOperationException(s);
    }

    public Model(byte[] tanima, byte[] ayirma, int cekirdek)
    {
        IntPtr b = OrtGetApiBase();
        api = ((ApiAl)Marshal.GetDelegateForFunctionPointer(Marshal.ReadIntPtr(b), typeof(ApiAl)))(17);
        if (api == IntPtr.Zero) throw new DllNotFoundException("onnxruntime 1.17'den eski");
        metin = F<Metin>(2); durumBirak = F<Birak>(93); diziBirak = F<Birak>(96); kos = F<KosFn>(9); diziAc = F<DiziAc>(49);
        IntPtr ayar;
        Bak(F<OrtamAc>(3)(3, M("bugi"), out ortam));
        Bak(F<Ac>(10)(out ayar));
        Bak(F<SayiYaz>(24)(ayar, cekirdek));
        Bak(F<AyarYaz>(130)(ayar, M("session.intra_op.allow_spinning"), M("0")));       // bosta islemciyi mesgul etmesin
        Bak(F<BellekAc>(69)(1, 0, out bellek));
        Bak(F<OturumAc>(8)(ortam, tanima, (UIntPtr)tanima.Length, ayar, out tani));
        Bak(F<OturumAc>(8)(ortam, ayirma, (UIntPtr)ayirma.Length, ayar, out ayir));
        F<Birak>(100)(ayar);
    }

    void Kos(IntPtr oturum, string[] girAd, float[][] gir, long[][] girSekil, string[] cikAd, float[][] cik, long[][] cikSekil)
    {
        int g = gir.Length, n = g + cik.Length;
        var tut = new GCHandle[n]; var ad = new GCHandle[n]; var dizi = new IntPtr[n]; var adp = new IntPtr[n];
        try
        {
            for (int i = 0; i < n; i++)
            {
                float[] v = i < g ? gir[i] : cik[i - g]; long[] s = i < g ? girSekil[i] : cikSekil[i - g];
                long boy = 1; foreach (long x in s) boy *= x;
                if (boy > v.Length) throw new ArgumentException("dizi kisa");
                tut[i] = GCHandle.Alloc(v, GCHandleType.Pinned); ad[i] = GCHandle.Alloc(M(i < g ? girAd[i] : cikAd[i - g]), GCHandleType.Pinned); adp[i] = ad[i].AddrOfPinnedObject();
                Bak(diziAc(bellek, tut[i].AddrOfPinnedObject(), (UIntPtr)(boy * 4), s, (UIntPtr)s.Length, 1, out dizi[i]));
            }
            IntPtr[] ga = new IntPtr[g], gd = new IntPtr[g], ca = new IntPtr[n - g], cd = new IntPtr[n - g];
            Array.Copy(adp, ga, g); Array.Copy(dizi, gd, g); Array.Copy(adp, g, ca, 0, n - g); Array.Copy(dizi, g, cd, 0, n - g);
            Bak(kos(oturum, IntPtr.Zero, ga, gd, (UIntPtr)g, ca, (UIntPtr)(n - g), cd));
        }
        finally { for (int i = 0; i < n; i++) { if (dizi[i] != IntPtr.Zero) diziBirak(dizi[i]); if (tut[i].IsAllocated) tut[i].Free(); if (ad[i].IsAllocated) ad[i].Free(); } }
    }

    public void Dispose() { F<Birak>(95)(tani); F<Birak>(95)(ayir); F<Birak>(94)(bellek); F<Birak>(92)(ortam); }

    static readonly long[] sN = { 257, 376 }, sK = { 32, 2, 64, 298 }, sV = { 32, 2, 298, 64 }, sH = { 6, 32, 256 };
    static readonly int bH = 6 * 32 * 256;

    // 3 saniyelik tek kisi sesi -> taninmis ses
    public Ses Tanit(float[] ornek)
    {
        var s = new Ses { N = new float[257 * 376], K = new float[32 * 2 * 64 * 298], V = new float[32 * 2 * 298 * 64], H = new float[bH], C = new float[bH] };
        Kos(tani, new[] { "enroll" }, new[] { ornek }, new[] { new long[] { 1, Tanima } }, new[] { "enroll_n", "k", "v" }, new[] { s.N, s.K, s.V }, new[] { sN, sK, sV });
        // Bos hafizayla baslayinca kisiyi arka plan sanabiliyor: once kendi orneginden gecirilir
        int kare = (ornek.Length - Pencere) / Adim + 1; var p = new float[(Tavan - 1) * Adim + Pencere]; var cop = new float[Tavan * Pencere];
        for (int i = 0; i < kare; i += Tavan) { int k = Math.Min(Tavan, kare - i); Array.Copy(ornek, i * Adim, p, 0, (k - 1) * Adim + Pencere); Ayir(s, s.H, s.C, p, k, cop); }
        return s;
    }

    // k kare: girdi (k-1)*128+512 ornek, cikti k*512 (pencerelenmis kareler, ust uste toplanir). h ve c yerinde ilerler.
    public void Ayir(Ses s, float[] h, float[] c, float[] girdi, int k, float[] cikti)
    {
        var h2 = new float[bH]; var c2 = new float[bH];
        Kos(ayir, new[] { "wav", "enroll_n", "k", "v", "h", "c" }, new[] { girdi, s.N, s.K, s.V, h, c }, new[] { new long[] { 1, (k - 1) * Adim + Pencere }, sN, sK, sV, sH, sH },
            new[] { "frames", "h_out", "c_out" }, new[] { cikti, h2, c2 }, new[] { new long[] { 1, k, Pencere }, sH, sH });
        Array.Copy(h2, h, bH); Array.Copy(c2, c, bH);
    }
}
