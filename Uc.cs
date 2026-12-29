// Linux: ayni kopru, terminalden
using System;
using System.Runtime.InteropServices;
using System.Threading;

static class Uc
{
    static readonly string[] Baslik = { "Discord", "Ses kanalı", "Oyun" };
    static Kopru kopru;
    static Thread is_;

    static void Durdur()
    {
        if (kopru == null) return;
        kopru.Kapan = true;
        kopru.Dene.Set();
        is_.Join(3000);     // herkesin sesi normale doner
    }

    static void Basla(string no)
    {
        Durdur();
        kopru = new Kopru(no);
        is_ = new Thread(kopru.Calis) { IsBackground = true };
        is_.Start();
    }

    static string Sor(string metin)
    {
        Console.Write(metin);
        string s = Console.ReadLine();
        if (s == null) { Durdur(); Environment.Exit(1); }      // girdi yok (servis olarak calisiyor)
        return s.Trim();
    }

    static string NoSor()
    {
        while (true)
        {
            string s = Sor("Uygulama numarası (Client ID), grubu kuran kişiden iste: ");
            if (Kopru.NoGecerli(s)) { Kopru.NoKaydet(s); return s; }
            Console.WriteLine("17-20 haneli bir sayı olmalı.");
        }
    }

    static void Main()
    {
        bool ilk;
        using (new Mutex(true, "YakinSes", out ilk))
        {
            if (!ilk) { Console.WriteLine("Yakın Ses zaten açık."); return; }
            Action<PosixSignalContext> kapat = c => { c.Cancel = true; Durdur(); Environment.Exit(0); };
            using (PosixSignalRegistration.Create(PosixSignal.SIGINT, kapat))
            using (PosixSignalRegistration.Create(PosixSignal.SIGTERM, kapat))
            using (PosixSignalRegistration.Create(PosixSignal.SIGHUP, kapat))
            {
                Console.WriteLine("Yakın Ses · kapatmak için Ctrl+C");
                Basla(Kopru.KayitliNo() ?? NoSor());
                var son = new string[3];
                while (true)
                {
                    for (int i = 0; i < 3; i++)
                        if (kopru.Metin[i] != son[i]) Console.WriteLine("{0,-10} {1}", Baslik[i], son[i] = kopru.Metin[i]);
                    if (kopru.Beklemede)
                    {
                        string s = Sor("Tekrar denemek için Enter, numarayı değiştirmek için yenisini yaz: ");
                        if (Kopru.NoGecerli(s)) { Kopru.NoKaydet(s); Basla(s); }
                        else { kopru.Dene.Set(); Thread.Sleep(300); }
                    }
                    Thread.Sleep(300);
                }
            }
        }
    }
}
