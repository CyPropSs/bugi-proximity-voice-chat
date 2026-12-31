// test.py icin sahte Discord sesi: duyulmayan stereo ses calar, kendi sol ve sag kanalini yazar.
using System; using System.IO; using System.Media; using System.Threading;
static class TestSes
{
    static void Main()
    {
        Yon.Adlar = new[] { System.Diagnostics.Process.GetCurrentProcess().ProcessName };
        var m = new MemoryStream(); var w = new BinaryWriter(m); int n = 48000 * 4;
        foreach (object o in new object[] { "RIFF", 36 + n, "WAVE", "fmt ", 16, (short)1, (short)2, 48000, n, (short)4, (short)16, "data", n })
            if (o is string) w.Write(((string)o).ToCharArray()); else if (o is int) w.Write((int)o); else w.Write((short)o);
        w.Write(new byte[n]); m.Position = 0;
        new SoundPlayer(m).PlayLooping();
        // Ayirma acikken bilgisayar kapanmis gibi: Windows kisikligi hatirlar, program geri acmali
        while (Yon.Oku() == null) Thread.Sleep(30);
        Yon.Kisik = true; Yon.Ayarla(0); Yon.Kisik = false; Console.WriteLine("0 0");
        while (true) { var s = Yon.Oku(); Console.WriteLine(s == null ? "-" : (int)Math.Round(s[0] * 100) + " " + (int)Math.Round(s[1] * 100)); Thread.Sleep(30); }
    }
}
