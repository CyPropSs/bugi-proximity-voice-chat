// Bugi Proximity Voice Chat: oyunun hesapladigi ses seviyelerini Discord'daki kisilere uygular.
// Oyun     -> bugi_voice/ses.txt      ilk satir "unix_zaman", sonra kisi basina "discord_no seviye(0..400) yon(-100 sol..100 sag)"
// Bugi Proximity Voice Chat -> bugi_voice/discord.txt "discord_no unix_zaman kanal_no surum"
// Sag-sol yon Yon.cs'te: Discord, SET_USER_VOICE_SETTINGS'teki "pan"i artik uygulamiyor (discord-api-docs #3960)
// Windows'ta derle.bat (C# 5), Linux'ta BugiProximityVoice.csproj ile derlenir; NET yalniz ikincisinde tanimlidir.
using System;
using System.Collections;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
#if NET
using System.Net.Sockets;
using System.Text.Json;
using System.Text.Json.Nodes;
#else
using System.IO.Pipes;
using System.Web.Script.Serialization;
#endif
using Sozluk = System.Collections.Generic.Dictionary<string, object>;

[assembly: AssemblyTitle("Bugi Proximity Voice Chat")]
[assembly: AssemblyProduct("BugiProximityVoice")]
[assembly: AssemblyDescription("Discord için mesafeli konuşma")]
[assembly: AssemblyCopyright("MIT, github.com/CyPropSs/bugi-proximity-voice-chat")]
[assembly: AssemblyVersion("0.10.0.0")]

static class Json
{
#if NET
    public static string Yaz(Sozluk o) { return Dugum(o).ToJsonString(); }
    static JsonNode Dugum(object o)
    {
        if (o is Sozluk s)
        {
            var n = new JsonObject();
            foreach (var k in s) n[k.Key] = Dugum(k.Value);
            return n;
        }
        if (o is string[] d) return new JsonArray(Array.ConvertAll(d, x => (JsonNode)x));
        if (o is int i) return i;
        if (o is double f) return f;
        if (o is bool b) return b;
        return (string)o;
    }

    public static Sozluk Oku(string s) { using (var d = JsonDocument.Parse(s)) return Cevir(d.RootElement) as Sozluk; }
    static object Cevir(JsonElement e)
    {
        if (e.ValueKind == JsonValueKind.Null) return null;
        if (e.ValueKind == JsonValueKind.Array)
        {
            var l = new ArrayList();
            foreach (var x in e.EnumerateArray()) l.Add(Cevir(x));
            return l;
        }
        if (e.ValueKind != JsonValueKind.Object) return e.ToString();
        var o = new Sozluk();
        foreach (var p in e.EnumerateObject()) o[p.Name] = Cevir(p.Value);
        return o;
    }
#else
    public static string Yaz(Sozluk o) { return new JavaScriptSerializer().Serialize(o); }
    public static Sozluk Oku(string s) { return new JavaScriptSerializer().Deserialize<Sozluk>(s); }
#endif
}

// Kullanici bir sey yapmadan duzelmeyecek hata: pencerede "Tekrar dene" beklenir, pes pese izin penceresi acilmaz.
class IzinHatasi : Exception { public IzinHatasi(string m) : base(m) { } }

class Boru : IDisposable
{
    readonly Stream s;
    // Okuma ayri is parcaciginda: "su kisi konusuyor" olaylari biz komut yollamadan da gelir
    readonly BlockingCollection<Sozluk> gelen = new BlockingCollection<Sozluk>();
    volatile Exception hata;
    public Action<string, object> Olay = delegate { };      // olay adi, verisi

    public Boru(string ad)
    {
#if NET
        // Discord'un kendi arama sirasi: ilk tanimli klasor. Flatpak ve snap surumleri bunun alt klasorunu kullanir.
        string d = "/tmp";
        foreach (string k in new[] { "TEMP", "TMP", "TMPDIR", "XDG_RUNTIME_DIR" })
            if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable(k))) d = Environment.GetEnvironmentVariable(k);
        foreach (string alt in new[] { "", "app/com.discordapp.Discord", "snap.discord" })
            for (int i = 0; i < 10; i++)
            {
                var p = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
                try { p.Connect(new UnixDomainSocketEndPoint(Path.Combine(d, alt, ad + i))); s = new NetworkStream(p, true); return; }
                catch (Exception) { p.Dispose(); }
            }
#else
        for (int i = 0; i < 10; i++)
        {
            var p = new NamedPipeClientStream(".", ad + i, PipeDirection.InOut, PipeOptions.Asynchronous);
            try { p.Connect(150); s = p; return; }
            catch (Exception) { p.Dispose(); }
        }
#endif
        throw new IOException("Discord açık değil");
    }

    public void Yaz(int op, Sozluk o) { Yaz(op, Encoding.UTF8.GetBytes(Json.Yaz(o))); }

    public void Yaz(int op, byte[] v)
    {
        byte[] c = new byte[8 + v.Length];
        BitConverter.GetBytes(op).CopyTo(c, 0);
        BitConverter.GetBytes(v.Length).CopyTo(c, 4);
        v.CopyTo(c, 8);
        lock (gelen) { s.Write(c, 0, c.Length); s.Flush(); }
    }

    byte[] Al(int n)
    {
        var b = new byte[n];
        for (int i = 0; i < n; )
        {
            int k;
            try { k = s.ReadAsync(b, i, n - i).Result; }
            catch (Exception) { throw new IOException("Discord bağlantısı kapandı"); }
            if (k <= 0) throw new IOException("Discord bağlantısı kapandı");
            i += k;
        }
        return b;
    }

    public void Selam(string id)
    {
        new Thread(Dinle) { IsBackground = true }.Start();
        Yaz(0, new Sozluk { { "v", 1 }, { "client_id", id } });
        Siradaki(10000);      // READY
    }

    void Dinle()
    {
        try
        {
            while (true)
            {
                var o = Oku();
                if (Al(o, "cmd") == "DISPATCH" && Al(o, "evt") != "READY") Olay(Al(o, "evt"), Bul(o, "data"));
                else gelen.Add(o);
            }
        }
        catch (Exception e) { hata = e; }
        gelen.CompleteAdding();
    }

    // Discord bu kadar ms susarsa donmus sayilir, yeniden baglanilir
    Sozluk Siradaki(int ms)
    {
        Sozluk o;
        if (gelen.TryTake(out o, ms)) return o;
        if (gelen.IsCompleted) throw hata;
        s.Dispose();
        throw new IOException("Discord yanıt vermiyor, yeniden bağlanılıyor");
    }

    Sozluk Oku()
    {
        while (true)
        {
            byte[] b = Al(8);
            int op = BitConverter.ToInt32(b, 0), n = BitConverter.ToInt32(b, 4);
            if (n < 0 || n > 16 << 20) throw new IOException("Discord'dan bozuk yanıt");
            byte[] v = Al(n);
            if (op == 3) { Yaz(4, v); continue; }
            var o = Json.Oku(Encoding.UTF8.GetString(v)) ?? new Sozluk();
            if (op == 2) throw new IzinHatasi("Discord bağlantıyı reddetti: " + Al(o, "message"));
            return o;
        }
    }

    // Komutu yollar, ayni nonce ile gelen yaniti bekler. Hata yanitinda evt = "ERROR".
    public Sozluk Sor(string cmd, Sozluk args, string evt = null)
    {
        string nonce = Guid.NewGuid().ToString();
        var istek = new Sozluk { { "cmd", cmd }, { "args", args }, { "nonce", nonce } };
        if (evt != null) istek["evt"] = evt;
        Yaz(1, istek);
        while (true)
        {
            var o = Siradaki(cmd == "AUTHORIZE" ? Timeout.Infinite : 10000);     // izin penceresinde kullanici beklenir
            if (Al(o, "nonce") == nonce) return o;
        }
    }

    public static string Al(object o, params string[] yol) { return (Bul(o, yol) ?? "").ToString(); }

    public static object Bul(object x, params string[] yol)
    {
        foreach (string k in yol)
        {
            var d = x as Sozluk;
            if (d == null || !d.TryGetValue(k, out x)) return null;
        }
        return x;
    }

    public void Dispose() { s.Dispose(); }
}

class Kopru
{
    public volatile bool Kapan;
    public readonly AutoResetEvent Dene = new AutoResetEvent(false);
    public static readonly string[] Baslik = { "Discord", "Ses kanalı", "Oyun" };
    public readonly string[] Metin = { "Aranıyor", "Bekleniyor", "Bekleniyor" };
    public readonly int[] Renk = { 0, 0, 0 };       // 0 bekliyor, 1 tamam, 2 hata
    public volatile bool Beklemede;

    readonly string id;
    readonly Cs2 cs2;           // null: Garry's Mod
    readonly string boru = "discord-ipc-", api = "https://discord.com/api", tokenYolu, kayitYolu, ilkYolu;
    string veri;                // Garry's Mod'un bugi_voice klasoru; CS2'de null
    string ben, kanal = "";
    int[] sus = { 0, 0 };       // oyundan kapatilan mikrofon ve kulaklik
    bool kapi;                  // bas konus: tusa basili degil
    double girdi = 100;         // kullanicinin Discord'daki mikrofon seviyesi
    readonly HashSet<string> konusan = new HashSet<string>();
    // Kisi -> son uygulanan seviye; hata verenler bir sure sonra yeniden denenir
    readonly Dictionary<string, int> uygulanan = new Dictionary<string, int>();
    readonly Dictionary<string, DateTime> bekle = new Dictionary<string, DateTime>();
    // Kisinin Discord'daki kendi ses ayari. Oyundaki duzey bunun yuzdesi olarak uygulanir, is bitince buna donulur.
    // Dosyada da durur: program aniden kapanirsa sonraki acilista geri konur.
    readonly Dictionary<string, int> ilk = new Dictionary<string, int>();
    readonly Dictionary<string, int> okunan = new Dictionary<string, int>();      // ses kanalindakilerin Discord'dan okunan seviyesi
    readonly Dictionary<string, int> duzey = new Dictionary<string, int>();       // uygulanan seviyenin oyundaki yuzdesi
    readonly Dictionary<string, List<KeyValuePair<DateTime, int>>> yazilan = new Dictionary<string, List<KeyValuePair<DateTime, int>>>();
    readonly ConcurrentQueue<KeyValuePair<string, int>> degisen = new ConcurrentQueue<KeyValuePair<string, int>>();
    bool olcek;                 // Discord'un bildirdigi sayi bizim yazdigimizla ayni olcekte, denendi
    Dictionary<string, int> oyunda;       // oyunun son listesi, oyunda degilken null
    readonly Dictionary<string, int> yonler = new Dictionary<string, int>();
    double yon;                 // su anki sag-sol
    DateTime sonSes;

    // Yalniz test.py icin: "boru|api|veri klasoru ya da ?oyun sureci|ayar klasoru"
    static readonly string[] deneme = (Environment.GetEnvironmentVariable("BUGI_VOICE_TEST") ?? "").Split('|');

    // Ayni anda tek kopya calisir; test, kullanicinin acik programina takilmaz
    public static readonly string Kilit = "BugiProximityVoice" + (deneme.Length == 4 ? deneme[0] : "");

    public Kopru(string id, Cs2 cs2)
    {
        this.id = id;
        this.cs2 = cs2;
        if (deneme.Length == 4) { boru = deneme[0]; api = deneme[1]; }
        tokenYolu = AyarDosyasi("token.dat");
        kayitYolu = AyarDosyasi("kayit.txt");
        ilkYolu = AyarDosyasi("sesler.txt");
        if (File.Exists(ilkYolu))
            foreach (Match m in Regex.Matches(File.ReadAllText(ilkYolu), @"(\d{17,20}) (\d{1,3})")) ilk[m.Groups[1].Value] = Math.Min(int.Parse(m.Groups[2].Value), 200);
        Dosya(kayitYolu, "Bugi Proximity Voice Chat " + Assembly.GetExecutingAssembly().GetName().Version + ", " + Environment.OSVersion + Environment.NewLine);
    }

    // Yon ve bekci kopya icin; test kullanicinin Discord'una dokunmaz
    public static void Hazirla() { if (deneme.Length == 4) Yon.Adlar = new[] { deneme[0] + "ses" }; }

    public static string AyarDosyasi(string ad)
    {
        string t = deneme.Length == 4 ? deneme[3] : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "BugiProximityVoice");
        Directory.CreateDirectory(t);
        return Path.Combine(t, ad);
    }

    // Secili oyun; dosya yoksa Garry's Mod
    public static bool Cs2Secili
    {
        get { string y = AyarDosyasi("oyun.txt"); return File.Exists(y) && File.ReadAllText(y).Trim() == "cs2"; }
        set { File.WriteAllText(AyarDosyasi("oyun.txt"), value ? "cs2" : "gmod"); }
    }

    // Uygulama numarasi (Client ID); gizli degildir
    public static bool NoGecerli(string s) { return Regex.IsMatch(s ?? "", @"^\d{17,20}$"); }
    public static void NoKaydet(string s) { File.WriteAllText(AyarDosyasi("uygulama.txt"), s); }
    public static void Cikis() { File.Delete(AyarDosyasi("token.dat")); File.Delete(AyarDosyasi("uygulama.txt")); }
    public static string KayitliNo()
    {
        string y = AyarDosyasi("uygulama.txt"), s = File.Exists(y) ? File.ReadAllText(y).Trim() : "";
        return NoGecerli(s) ? s : null;
    }

    // Biz okurken oyun ayni dosyaya yazabilsin; File.ReadAllText onu kilitler
    static string Oku(string yol)
    {
        using (var f = new FileStream(yol, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
        using (var r = new StreamReader(f)) return r.ReadToEnd();
    }

    static string VeriKlasoru()
    {
        if (deneme.Length < 4 || deneme[2] == "") return AcikOyun("gmod_win64", "gmod", "hl2", "hl2_linux") ?? OyunKlasoru();
        return deneme[2][0] == '?' ? AcikOyun(deneme[2].Substring(1)) : deneme[2];
    }

    // Acik oyunun kendi klasoru: Steam kaydi eksik ya da oyun baska yerde olsa da dogrudur
    static string AcikOyun(params string[] adlar)
    {
        foreach (string ad in adlar)
            foreach (var p in System.Diagnostics.Process.GetProcessesByName(ad))
                using (p)
                {
                    string d = null;
                    try { d = Path.GetDirectoryName(p.MainModule.FileName); }
                    catch (System.ComponentModel.Win32Exception) { }        // oyun yonetici olarak acilmis
                    catch (InvalidOperationException) { }                   // o arada kapanmis
                    for (; d != null; d = Path.GetDirectoryName(d))
                        if (Directory.Exists(Path.Combine(d, "garrysmod", "data"))) return Path.Combine(d, "garrysmod", "data", "bugi_voice");
                }
        return null;
    }

    // Oyun sunucusunun verdigi uygulama numarasi; kullanici onaylamadan kullanilmaz
    public static string OyundakiNo()
    {
        try
        {
            string v = VeriKlasoru(), s = v == null ? "" : Oku(Path.Combine(v, "uygulama.txt")).Trim();
            return NoGecerli(s) ? s : null;
        }
        catch (IOException) { return null; }
    }

    static string OyunKlasoru()
    {
        var yollar = new List<string>();
#if NET
        string ev = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        foreach (string y in new[] { ".steam/steam", ".local/share/Steam", ".var/app/com.valvesoftware.Steam/.local/share/Steam", "snap/steam/common/.local/share/Steam" })
            yollar.Add(Path.Combine(ev, y));
#else
        string steam = Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath", null) as string;
        if (steam != null) yollar.Add(steam);
#endif
        foreach (string y in yollar.ToArray())
        {
            string vdf = Path.Combine(y, "steamapps", "libraryfolders.vdf");
            if (File.Exists(vdf))
                foreach (Match m in Regex.Matches(File.ReadAllText(vdf), "\"path\"\\s+\"([^\"]+)\"")) yollar.Add(m.Groups[1].Value.Replace(@"\\", @"\"));
        }
        foreach (string y in yollar)
        {
            string d = Path.Combine(y, "steamapps", "common", "GarrysMod", "garrysmod", "data");
            if (Directory.Exists(d)) return Path.Combine(d, "bugi_voice");
        }
        return null;
    }

    void Durum(int i, int renk, string m)
    {
        Renk[i] = renk;
        if (Metin[i] == m) return;
        Metin[i] = m;
        try { File.AppendAllText(kayitYolu, DateTime.Now.ToString("HH:mm:ss ") + Baslik[i] + ": " + m + Environment.NewLine); } catch (IOException) { }
    }
    static long Simdi() { return (long)(DateTime.UtcNow - new DateTime(1970, 1, 1)).TotalSeconds; }

    public void Calis()
    {
        if (cs2 != null) cs2.Basla();
        try { Dongu(); }
        finally { if (cs2 != null) cs2.Dur(); }
    }

    void Dongu()
    {
        while (!Kapan)
        {
            Yon.Ayarla(0);      // bilgisayar ayirma acikken kapandiysa Windows Discord'u kisik hatirlar
            try { Oturum(); }
            catch (IzinHatasi e)
            {
                Durum(0, 2, e.Message);
                Beklemede = true;
                Dene.WaitOne();
                Beklemede = false;
            }
            catch (Exception e) { Durum(0, 2, e.Message); Durum(1, 0, "Bekleniyor"); }
            for (int i = 0; i < 15 && !Kapan; i++) Thread.Sleep(200);
        }
    }

    void Oturum()
    {
        while (cs2 == null && (veri = VeriKlasoru()) == null)
        {
            Durum(0, 0, "Garry's Mod'u aç, kendiliğinden bağlanacak");
            Thread.Sleep(1000);
            if (Kapan) return;
        }
        if (veri != null) Directory.CreateDirectory(veri);
        kanal = "";
        sus = new[] { 0, 0 };
        kapi = false;
        Durum(0, 0, "Discord aranıyor");
        using (var b = new Boru(boru))
        {
            b.Olay = Olay;
            b.Selam(id);
            ben = GirisYap(b);
            if (cs2 != null) cs2.Ben = ben;
            uygulanan.Clear();
            bekle.Clear();
            foreach (string k in ilk.Keys) uygulanan[k] = -1;       // onceki oturumdan yarim kalan: seviyesi bilinmiyor, geri konacak
            try
            {
                DateTime sonBen = DateTime.MinValue, sonKanal = DateTime.MinValue;
                while (!Kapan)
                {
                    DateTime t = DateTime.UtcNow;
                    if ((t - sonBen).TotalSeconds > 2) { VeriYaz("discord.txt", ben + " " + Simdi() + " " + (kanal == "" ? "0" : kanal) + " 8"); sonBen = t; }
                    // Kanal sorgusu ayni zamanda Discord'un kapandigini fark ettirir
                    if ((t - sonKanal).TotalSeconds > 2 && Kanal(b)) sonBen = DateTime.MinValue;
                    if ((t - sonKanal).TotalSeconds > 2) sonKanal = t;
                    Uygula(b);
                    Ayir.Calis(oyunda != null && kanal != "" && Ayir.Acik);
                    Yonel();
                    Thread.Sleep(20);
                }
            }
            finally
            {
                try { if (veri != null) File.Delete(Path.Combine(veri, "discord.txt")); } catch (IOException) { }
                KonusanSil();
                Ayir.Kapat();
                Yon.Ayarla(yon = 0);
                try { Sustur(b, 0, 0); Kapi(b, false); } catch (Exception) { }
                try { foreach (string k in new List<string>(uygulanan.Keys)) GeriKoy(b, k); } catch (Exception) { }
            }
        }
    }

    // Oyun ayni anda okuyor olabilir; bir tur kacsa sonraki yazar.
    static void Dosya(string yol, string s) { try { File.WriteAllText(yol, s); } catch (IOException) { } }
    void VeriYaz(string ad, string s) { if (veri != null) Dosya(Path.Combine(veri, ad), s); }

    // Oyun konusanin basinda simge gosterir: konusan.txt "0" ve o an konusanlarin numaralari (bos dosya = yazim surerken okundu)
    void Olay(string olay, object veriler)
    {
        if (olay == "VOICE_STATE_UPDATE")
        {
            int v = Seviye(veriler);
            if (v >= 0) degisen.Enqueue(new KeyValuePair<string, int>(Boru.Al(veriler, "user", "id"), v));
            return;
        }
        string kisi = Boru.Al(veriler, "user_id");
        lock (konusan)
        {
            if (olay == "SPEAKING_START" ? !konusan.Add(kisi) : olay != "SPEAKING_STOP" || !konusan.Remove(kisi)) return;
            VeriYaz("konusan.txt", "0 " + string.Join(" ", konusan));
        }
    }

    void KonusanSil() { lock (konusan) { konusan.Clear(); VeriYaz("konusan.txt", "0"); } }

    // Discord'un butun sesi konusanin yonune kayar. Ayni anda konusanlarda gur olan agir basar: tek cikis, iki yone birden kayamaz.
    void Yonel()
    {
        double toplam = 0, agirlik = 0, hedef = yon;
        var kisiler = new List<Ayir.Kisi>();
        lock (konusan)
            foreach (string k in konusan)
            {
                int s, y = 0;
                if (oyunda == null) continue;
                if (oyunda.TryGetValue(k, out s)) yonler.TryGetValue(k, out y);
                else if (!okunan.TryGetValue(k, out s)) continue;       // okunan'da kendi sesimiz yok; oyunda olmayan ortadan sayilir
                if (s > 0) kisiler.Add(new Ayir.Kisi { No = k, Yon = y / 100.0, Ses = s });
                toplam += y / 100.0 * s * s;
                agirlik += s * s;
            }
        if (agirlik > 0) { hedef = toplam / agirlik; sonSes = DateTime.UtcNow; }
        // Kimse konusmuyorken Discord'un kendi sesleri ortadan gelsin
        else if (DateTime.UtcNow - sonSes > TimeSpan.FromSeconds(0.6)) hedef = 0;
        yon = Math.Abs(hedef - yon) < 0.02 ? hedef : yon + (hedef - yon) * 0.4;
        Ayir.Konusan(kisiler, yon);
        Yon.Ayarla(yon);
    }

    // Oyunda M / N: gercekten Discord'da kapatilir. Oyunda hic dokunulmadiysa Discord'daki ayara karisilmaz.
    void Sustur(Boru b, int mik, int kulak)
    {
        if (sus[0] == mik && sus[1] == kulak) return;
        sus = new[] { mik, kulak };
        b.Sor("SET_VOICE_SETTINGS", new Sozluk { { "mute", mik == 1 }, { "deaf", kulak == 1 } });
    }

    // Bas konus: tusa basilmadikca mikrofon seviyesi 0. Discord'un susturmasi her basista ses cikarirdi.
    void Kapi(Boru b, bool kapali)
    {
        if (kapi == kapali) return;
        if (kapali)
        {
            double v;
            if (double.TryParse(Convert.ToString(Boru.Bul(b.Sor("GET_VOICE_SETTINGS", new Sozluk()), "data", "input", "volume"), CultureInfo.InvariantCulture), NumberStyles.Float, CultureInfo.InvariantCulture, out v) && v > 0) girdi = v;
        }
        // Yanit beklenmez: Discord 2.0 yalniz seviye tasiyan komutu uyguluyor ama bazen yanitlamiyor (discord-api-docs #8778)
        b.Yaz(1, new Sozluk { { "cmd", "SET_VOICE_SETTINGS" }, { "nonce", Guid.NewGuid().ToString() },
            { "args", new Sozluk { { "input", new Sozluk { { "volume", kapali ? 0 : girdi } } } } } });
        kapi = kapali;
    }

    // Kanal degistiyse true
    bool Kanal(Boru b)
    {
        var o = b.Sor("GET_SELECTED_VOICE_CHANNEL", new Sozluk());
        string ad = Boru.Al(o, "data", "name"), yeni = Boru.Al(o, "data", "id");
        bool degisti = yeni != kanal;
        if (degisti)
        {
            foreach (string olay in new[] { "SPEAKING_START", "SPEAKING_STOP", "VOICE_STATE_UPDATE" })
            {
                if (kanal != "") b.Sor("UNSUBSCRIBE", new Sozluk { { "channel_id", kanal } }, olay);
                if (yeni != "") b.Sor("SUBSCRIBE", new Sozluk { { "channel_id", yeni } }, olay);
            }
            kanal = yeni;
            KonusanSil();
        }
        okunan.Clear();
        if (yeni == "") { Durum(1, 2, "Bir ses kanalına gir"); return degisti; }
        if (ad == "") ad = "Özel arama";
        // Kanalda olup oyunun listesinde olmayan: programi acmamis ya da oyunda degil; onu herkes her yerden duyar
        var yok = new List<string>();
        var kisiler = Boru.Bul(o, "data", "voice_states") as IList;
        if (kisiler != null)
            foreach (object k in kisiler)
            {
                string no = Boru.Al(k, "user", "id"), nick = Boru.Al(k, "nick");
                if (no == "" || no == ben) continue;
                int v = Seviye(k);
                okunan[no] = v < 0 ? 100 : Guncel(no, v);
                if (v >= 0) Elle(no, v);
                if (oyunda != null && !oyunda.ContainsKey(no)) yok.Add(nick != "" ? nick : Boru.Al(k, "user", "username"));
            }
        if (yok.Count == 0) Durum(1, 1, ad);
        else Durum(1, 0, "Programı açmayan: " + string.Join(", ", yok));
        return degisti;
    }

    // 0-200, bildirilmemisse -1
    static int Seviye(object kisi)
    {
        double v;
        return double.TryParse(Convert.ToString(Boru.Bul(kisi, "volume"), CultureInfo.InvariantCulture), NumberStyles.Float, CultureInfo.InvariantCulture, out v) ? (int)Math.Round(Math.Max(0, Math.Min(v, 200))) : -1;
    }

    // Son 2 saniyede yazdigimiz bir degerin gec gelen haberiyse en son yazdigimiz, degilse kendisi
    int Guncel(string no, int v)
    {
        List<KeyValuePair<DateTime, int>> y;
        if (!yazilan.TryGetValue(no, out y) || !y.Exists(x => Math.Abs(x.Value - v) <= 2 && DateTime.UtcNow - x.Key < TimeSpan.FromSeconds(2))) return v;
        return y[y.Count - 1].Value;
    }

    // Discord'un bildirdigi seviye bizim yazdigimiz degilse kisi kaydiriciyi Discord'da elle oynatmistir: artik ilk deger odur.
    void Elle(string no, int v)
    {
        int e;
        if (!uygulanan.TryGetValue(no, out e) || e < 0) return;
        if (Math.Abs(v - e) <= 2) { if (e != 0 && e != 100) olcek = true; return; }
        if (!olcek || Guncel(no, v) != v) return;
        ilk[no] = duzey[no] > 0 ? Math.Min(v * 100 / duzey[no], 200) : v;
        uygulanan[no] = v;
        IlkYaz();
    }

    void IlkYaz()
    {
        var s = new StringBuilder();
        foreach (var k in ilk) s.Append(k.Key + " " + k.Value + "\n");
        try { if (s.Length == 0) File.Delete(ilkYolu); else File.WriteAllText(ilkYolu, s.ToString()); } catch (IOException) { }
    }

    void GeriKoy(Boru b, string no)
    {
        if (!Ayarla(b, no, ilk[no])) { bekle[no] = DateTime.UtcNow.AddSeconds(5); return; }
        if (okunan.ContainsKey(no)) okunan[no] = ilk[no];       // hemen geri gelirse bayat deger ilk sanilmasin
        uygulanan.Remove(no);
        ilk.Remove(no);
        IlkYaz();
    }

    bool Bekliyor(string no) { DateTime t; return bekle.TryGetValue(no, out t) && t > DateTime.UtcNow; }

    void Uygula(Boru b)
    {
        KeyValuePair<string, int> h;
        while (degisen.TryDequeue(out h))
        {
            if (okunan.ContainsKey(h.Key)) okunan[h.Key] = Guncel(h.Key, h.Value);
            Elle(h.Key, h.Value);
        }
        var yeni = new Dictionary<string, int>();
        bool acik = false, basmiyor = false;
        int mik = 0, kulak = 0;
        try
        {
            string metin = cs2 == null ? Oku(Path.Combine(veri, "ses.txt")) : cs2.Metin == null ? "" : Simdi() + "\n" + cs2.Metin;
            // Oyun dosyayi yeni bosaltti, birazdan dolduracak
            if (cs2 == null && metin == "" && DateTime.UtcNow - File.GetLastWriteTimeUtc(Path.Combine(veri, "ses.txt")) < TimeSpan.FromSeconds(10)) return;
            string[] satir = metin.Replace("\r", "").Split('\n');
            long z;
            if (satir.Length > 0 && long.TryParse(satir[0], out z) && Math.Abs(Simdi() - z) < 10)
            {
                for (int i = 1; i < satir.Length; i++)
                {
                    Match m = Regex.Match(satir[i], @"^(\d{17,20}) (\d{1,3})( -?\d{1,3})?$");
                    if (satir[i].StartsWith("ben ") && satir[i].Length == 7) { mik = satir[i][4] == '1' ? 1 : 0; kulak = satir[i][6] == '1' ? 1 : 0; }
                    if (satir[i] == "kapi 1") basmiyor = true;
                    if (!m.Success) continue;
                    yeni[m.Groups[1].Value] = Math.Min(int.Parse(m.Groups[2].Value), 400);
                    yonler[m.Groups[1].Value] = m.Groups[3].Success ? Math.Max(-100, Math.Min(int.Parse(m.Groups[3].Value), 100)) : 0;
                }
                acik = true;
                Durum(2, 1, "Oyunda, " + yeni.Count + " kişinin sesi ayarlanıyor");
            }
            else if (cs2 != null) Durum(2, cs2.Hata ? 2 : 0, cs2.Durum);
            else Durum(2, 0, "Sunucuya girmen bekleniyor");
        }
        catch (FileNotFoundException) { Durum(2, 0, "Sunucuya girmen bekleniyor"); }
        catch (IOException) { return; }     // oyun tam o an yaziyor

        oyunda = acik ? yeni : null;
        Sustur(b, mik, kulak);
        Kapi(b, basmiyor);
        // Oyundan ya da ses kanalindan cikan kisi kendi seviyesine doner
        foreach (string k in new List<string>(uygulanan.Keys))
            if (!(yeni.ContainsKey(k) && okunan.ContainsKey(k)) && !Bekliyor(k)) GeriKoy(b, k);
        foreach (var k in yeni)
        {
            int e, i;
            // Ses kanalinda olmayana dokunulmaz: kendi seviyesi bilinmiyor
            if (!okunan.TryGetValue(k.Key, out i) || Bekliyor(k.Key)) continue;
            if (ilk.ContainsKey(k.Key)) i = ilk[k.Key];
            int hedef = Math.Min((int)Math.Round(i * k.Value / 100.0), 200);     // Discord en cok 200 kabul eder
            // Kucuk farklar duyulmaz; sessize gecis ve sessizden cikis her zaman uygulanir
            if (uygulanan.TryGetValue(k.Key, out e) && e >= 0 && (e == hedef || Math.Abs(e - hedef) < 4 * i / 100.0 && (e == 0) == (hedef == 0))) continue;
            if (!ilk.ContainsKey(k.Key)) { ilk[k.Key] = i; IlkYaz(); }
            // Kisi basina saniyede en fazla 10 komut; hata verirse 5 saniye rahat birak
            bool oldu = Ayarla(b, k.Key, hedef);
            if (oldu) { uygulanan[k.Key] = hedef; duzey[k.Key] = k.Value; }
            else if (!uygulanan.ContainsKey(k.Key)) { ilk.Remove(k.Key); IlkYaz(); }
            bekle[k.Key] = DateTime.UtcNow.AddSeconds(oldu ? 0.1 : 5);
        }
    }

    bool Ayarla(Boru b, string kisi, int seviye)
    {
        List<KeyValuePair<DateTime, int>> y;
        if (!yazilan.TryGetValue(kisi, out y)) yazilan[kisi] = y = new List<KeyValuePair<DateTime, int>>();
        if (y.Count > 30) y.RemoveAt(0);
        y.Add(new KeyValuePair<DateTime, int>(DateTime.UtcNow, seviye));
        return Boru.Al(b.Sor("SET_USER_VOICE_SETTINGS", new Sozluk { { "user_id", kisi }, { "volume", seviye } }), "evt") != "ERROR";
    }

    // ------------------------------------------------------------ Discord izni
    string GirisYap(Boru b)
    {
        string token = KayitliToken();
        if (token == null)
        {
            Durum(0, 0, "Discord'da açılan pencereden izin ver");
            // PKCE: programin icinde gizli anahtar yok, kodu yalniz bu dogrulayiciyi bilen kullanabilir
            var r = new byte[32];
            using (var g = RandomNumberGenerator.Create()) g.GetBytes(r);
            string dogrula = Base64Url(r), ozet;
            using (var h = SHA256.Create()) ozet = Base64Url(h.ComputeHash(Encoding.ASCII.GetBytes(dogrula)));
            var o = b.Sor("AUTHORIZE", new Sozluk { { "client_id", id }, { "scopes", new[] { "rpc", "rpc.voice.read", "rpc.voice.write" } }, { "code_challenge", ozet }, { "code_challenge_method", "S256" } });
            string kod = Boru.Al(o, "data", "code");
            if (kod == "") throw new IzinHatasi("İzin alınamadı; tester davetini kabul ettin mi? (" + Boru.Al(o, "data", "message") + ")");
            token = TokenAl("grant_type=authorization_code&redirect_uri=http%3A%2F%2Flocalhost&code_verifier=" + dogrula + "&code=" + Uri.EscapeDataString(kod));
        }
        var c = b.Sor("AUTHENTICATE", new Sozluk { { "access_token", token } });
        string ben = Boru.Al(c, "data", "user", "id");
        if (ben == "")
        {
            File.Delete(tokenYolu);
            throw new IOException("Oturum yenileniyor");
        }
        Durum(0, 1, "Bağlı: " + Boru.Al(c, "data", "user", "username"));
        return ben;
    }

    static string Base64Url(byte[] b) { return Convert.ToBase64String(b).TrimEnd('=').Replace('+', '-').Replace('/', '_'); }

#if NET
    // Linux'ta ortak bir sifreleme servisi yok; dosyayi yalniz bu kullanici okuyabilir
    public static byte[] Coz(byte[] b) { return b; }
    public static void TokenYaz(string yol, byte[] b)
    {
        using (var f = new FileStream(yol, new FileStreamOptions { Mode = FileMode.Create, Access = FileAccess.Write, UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite })) f.Write(b, 0, b.Length);
    }
#else
    public static byte[] Coz(byte[] b) { return ProtectedData.Unprotect(b, null, DataProtectionScope.CurrentUser); }
    public static void TokenYaz(string yol, byte[] b) { File.WriteAllBytes(yol, ProtectedData.Protect(b, null, DataProtectionScope.CurrentUser)); }
#endif

    string KayitliToken()
    {
        if (!File.Exists(tokenYolu)) return null;
        try
        {
            // uygulama no | bitis | erisim | yenileme
            string[] p = Encoding.UTF8.GetString(Coz(File.ReadAllBytes(tokenYolu))).Split('|');
            if (p[0] != id) return null;
            if (long.Parse(p[1]) > Simdi() + 3600) return p[2];
            return TokenAl("grant_type=refresh_token&refresh_token=" + Uri.EscapeDataString(p[3]));
        }
        catch (Exception) { return null; }      // bozuk ya da iptal edilmis: yeniden izin istenir
    }

    string TokenAl(string govde)
    {
        try
        {
            using (var w = new WebClient())
            {
                w.Headers[HttpRequestHeader.ContentType] = "application/x-www-form-urlencoded";
                string y = w.UploadString(api + "/oauth2/token", govde + "&client_id=" + id);
                var o = Json.Oku(y);
                string kayit = id + "|" + (Simdi() + long.Parse(Boru.Al(o, "expires_in"))) + "|" + Boru.Al(o, "access_token") + "|" + Boru.Al(o, "refresh_token");
                TokenYaz(tokenYolu, Encoding.UTF8.GetBytes(kayit));
                return Boru.Al(o, "access_token");
            }
        }
        catch (WebException e)
        {
            if (e.Response == null) throw new IOException("İnternete ulaşılamadı");
            string y;
            using (var o = new StreamReader(e.Response.GetResponseStream())) y = o.ReadToEnd();
            throw new IzinHatasi("Discord girişi reddetti: " + (y.Length > 120 ? y.Substring(0, 120) : y));
        }
    }
}
