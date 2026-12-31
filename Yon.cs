// Discord'un sag ve sol hoparlor seviyesi. Discord kisiyi yana kaydirmayi desteklemiyor; bu yuzden Windows'taki ses oturumunun
// sol ve sag kanali, o an konusanin yonune gore ayri kisilir. Sesi dinlemez, yalniz iki seviyeyi degistirir.
using System;
#if NET
// shortcut: Linux'ta yon yok; istenirse pactl set-sink-input-volume ile eklenir
static class Yon { public static string[] Adlar; public static void Ayarla(double y) { } }
#else
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;

static partial class Yon
{
    public static string[] Adlar = { "Discord", "DiscordPTB", "DiscordCanary" };
    static readonly List<IChannelAudioVolume> oturum = new List<IChannelAudioVolume>();
    static DateTime sonArama = DateTime.MinValue;
    static double son;
    static bool sonKisik;

    // Ayirma acikken Discord'un oturumu duyulmaz seviyede tutulur; sesi oradan alinip Ayir.cs'te calinir
    public const float En = 1e-6f;
    public class Oturum { public uint Pid; public IMMDevice Aygit; public string Kimlik; }
    public static volatile Oturum Secili;
    public static volatile bool Kisik, Kisildi, Yenile;

    // -1 tam sol, 0 orta, 1 tam sag. Karsi kulakta da az ses kalir, yoksa kulaklikta rahatsiz eder.
    public static void Ayarla(double y)
    {
        bool yeni = Yenile || (DateTime.UtcNow - sonArama).TotalSeconds > 2, kis = Kisik;
        if (!yeni && kis == sonKisik && (kis || y == son)) return;
        if (!kis) Kisildi = false;
        try
        {
            if (yeni) { sonArama = DateTime.UtcNow; Yenile = false; Ara(); }
            Guid bos = Guid.Empty;
            foreach (var o in oturum)
            {
                o.SetChannelVolume(0, kis ? En : (float)(1 - 0.85 * Math.Max(y, 0)), ref bos);
                o.SetChannelVolume(1, kis ? En : (float)(1 - 0.85 * Math.Max(-y, 0)), ref bos);
            }
            Kisildi = kis && oturum.Count > 0;
        }
        // Ses aygiti cikarildi ya da Discord kapandi: iki saniye sonra yeniden aranir
        catch (COMException) { oturum.Clear(); Kisildi = false; }
        catch (InvalidCastException) { oturum.Clear(); Kisildi = false; }
        son = y;
        sonKisik = kis;
    }

    public static float[] Oku()
    {
        Ara();
        var s = new float[2];
        if (oturum.Count == 0) return null;
        oturum[0].GetChannelVolume(0, out s[0]);
        oturum[0].GetChannelVolume(1, out s[1]);
        return s;
    }

    // Discord varsayilandan baska bir aygita ses verebilir; hepsine bakilir
    static void Ara()
    {
        oturum.Clear();
        Oturum sec = null; bool acik = false;
        var no = new HashSet<uint>();
        foreach (string ad in Adlar) foreach (var p in Process.GetProcessesByName(ad)) using (p) no.Add((uint)p.Id);
        if (no.Count == 0) { Secili = null; return; }
        IMMDeviceCollection aygitlar;
        uint n;
        if (((IMMDeviceEnumerator)new MMDeviceEnumerator()).EnumAudioEndpoints(0, 1, out aygitlar) != 0) return;
        aygitlar.GetCount(out n);
        for (uint i = 0; i < n; i++)
        {
            IMMDevice d;
            object y;
            Guid g = typeof(IAudioSessionManager2).GUID;
            IAudioSessionEnumerator liste;
            int k;
            if (aygitlar.Item(i, out d) != 0 || d.Activate(ref g, 23, IntPtr.Zero, out y) != 0 || ((IAudioSessionManager2)y).GetSessionEnumerator(out liste) != 0) continue;
            liste.GetCount(out k);
            for (int j = 0; j < k; j++)
            {
                object o;
                uint pid, kanal;
                if (liste.GetSession(j, out o) != 0) continue;
                ((IAudioSessionControl2)o).GetProcessId(out pid);
                var v = o as IChannelAudioVolume;
                if (!no.Contains(pid) || v == null || v.GetChannelCount(out kanal) != 0 || kanal != 2) continue;
                oturum.Add(v);
                // Birden cok oturumdan o an calan secilir
                int hal; string kimlik;
                ((IAudioSessionControl2)o).GetState(out hal);
                ((IAudioSessionControl2)o).GetSessionInstanceIdentifier(out kimlik);
                if (sec == null || hal == 1 && !acik) { sec = new Oturum { Pid = pid, Aygit = d, Kimlik = kimlik }; acik = hal == 1; }
            }
        }
        Secili = sec;
    }

    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
    class MMDeviceEnumerator { }
    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDeviceEnumerator { [PreserveSig] int EnumAudioEndpoints(int akis, int durum, out IMMDeviceCollection c); }
    [ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDeviceCollection { [PreserveSig] int GetCount(out uint n); [PreserveSig] int Item(uint i, out IMMDevice d); }
    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IMMDevice { [PreserveSig] int Activate(ref Guid id, int ctx, IntPtr p, [MarshalAs(UnmanagedType.IUnknown)] out object o); }
    // Kullanilmayan yontemler yalniz tablodaki siralari icin yazildi
    [ComImport, Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioSessionManager2 { void a(); void b(); [PreserveSig] int GetSessionEnumerator(out IAudioSessionEnumerator e); }
    [ComImport, Guid("E2F5BB11-0570-40CA-ACDD-3AA01277DEE8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioSessionEnumerator { [PreserveSig] int GetCount(out int n); [PreserveSig] int GetSession(int i, [MarshalAs(UnmanagedType.IUnknown)] out object s); }
    [ComImport, Guid("BFB7FF88-7239-4FC9-8FA2-07C950BE9C6D"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IAudioSessionControl2 { [PreserveSig] int GetState(out int hal); void b(); void c(); void d(); void e(); void f(); void g(); void h(); void i(); void j(); [PreserveSig] int GetSessionInstanceIdentifier([MarshalAs(UnmanagedType.LPWStr)] out string s); [PreserveSig] int GetProcessId(out uint pid); void m(); [PreserveSig] int SetDuckingPreference([MarshalAs(UnmanagedType.Bool)] bool kapali); }
    [ComImport, Guid("1C158861-B533-4B30-B1CF-E853E51C59B8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IChannelAudioVolume { [PreserveSig] int GetChannelCount(out uint n); [PreserveSig] int SetChannelVolume(uint i, float v, ref Guid c); [PreserveSig] int GetChannelVolume(uint i, out float v); }
}
#endif
