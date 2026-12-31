// Linux: ayni kopru, terminalden
using System;
using System.Runtime.InteropServices;
using System.Threading;

static class Uc
{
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
        kopru = new Kopru(no, Kopru.Cs2Secili ? Cs2.Kayitli() : null);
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

    // CS2: oyundaki !bugi ses koduyla bir kez eslesilir
    static void Esles()
    {
        while (Kopru.Cs2Secili && Cs2.Kayitli() == null)
        {
            string adres = Sor("CS2 sunucusunun adresi: "), kod = Sor("Oyunda !bugi ses yazınca çıkan kod: ");
            if (!Cs2.AdresGecerli(adres)) { Console.WriteLine("Adres geçersiz. Örnek: 1.2.3.4"); continue; }
            try { cs2No = Cs2.Esles(adres, kod); }
            catch (System.IO.IOException e) { Console.WriteLine(e.Message); }
        }
    }
    static string cs2No;

    static string NoSor()
    {
        while (true)
        {
            string oyun = Kopru.Cs2Secili ? cs2No : Kopru.OyundakiNo();
            string s = Sor(oyun == null ? "Uygulama numarası (Client ID). Sunucuya girip Enter'a bas ya da elle yaz: " : "Sunucunun verdiği numara " + oyun + ". Onaylamak için Enter: ");
            if (s == "") s = oyun ?? (Kopru.Cs2Secili ? null : Kopru.OyundakiNo()) ?? "";
            if (Kopru.NoGecerli(s)) { Kopru.NoKaydet(s); return s; }
            Console.WriteLine("17-20 haneli bir sayı olmalı.");
        }
    }

    static void Main(string[] a)
    {
        bool ilk;
        using (new Mutex(true, Kopru.Kilit, out ilk))
        {
            if (!ilk) { Console.WriteLine("Bugi Proximity Voice Chat zaten açık."); return; }
            Action<PosixSignalContext> kapat = c => { c.Cancel = true; Durdur(); Environment.Exit(0); };
            using (PosixSignalRegistration.Create(PosixSignal.SIGINT, kapat))
            using (PosixSignalRegistration.Create(PosixSignal.SIGTERM, kapat))
            using (PosixSignalRegistration.Create(PosixSignal.SIGHUP, kapat))
            {
                Console.WriteLine("Bugi Proximity Voice Chat · kapatmak için Ctrl+C");
                // "cs2" ya da "gmod" secimi sonraki acilista da gecerli; "cs2 yeni" baska sunucuyla eslesir
                if (a.Length > 0 && a[0] == "cikis") Kopru.Cikis();
                if (a.Length > 0 && (a[0] == "cs2" || a[0] == "gmod")) Kopru.Cs2Secili = a[0] == "cs2";
                if (a.Length > 1 && a[1] == "yeni") Cs2.Sil();
                Esles();
                Basla(Kopru.KayitliNo() ?? NoSor());
                var son = new string[3];
                while (true)
                {
                    for (int i = 0; i < 3; i++)
                        if (kopru.Metin[i] != son[i]) Console.WriteLine("{0,-10} {1}", Kopru.Baslik[i], son[i] = kopru.Metin[i]);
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
