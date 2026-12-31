using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace YakinlikSesi;

// Oyuncularin programlariyla konusan kapi. Oyunun API'sine hic dokunmaz; oyuncu listesini oyun tarafi Oyuncular'a yazar.
//   program:  "ESLES <!bugi ses kodu>"            eklenti:  "ANAHTAR <32 hane> <Discord uygulama no ya da 0>", kapanir
//   program:  "BAGLAN <anahtar> <discord>"   eklenti:  "TAMAM", sonra degisince (en az 2 sn'de bir) bir satir:
//     dinleyen;kisi;kisi...   dinleyen = "x y z bakis arka% ust_alt%" ya da "-"    kisi = "discord seviye" ya da "discord x y z menzil duvar% en_az%"
// Sunucuda oynamayanin IP'sine hic yanit verilmez. Duyma mesafesi disindakinin konumu gitmez, yalniz "discord 0".
public partial class Kapi(Func<Ayarlar> ayar, string anahtarDosyasi)
{
    public class Baglanti(TcpClient t, string discord)
    {
        public readonly TcpClient T = t;
        public readonly string Discord = discord;
        public volatile string Satir = "-";
        public volatile bool Bitti;
    }

    public readonly ConcurrentDictionary<int, (ulong Steam, string Ip)> Oyuncular = new();
    public readonly ConcurrentDictionary<int, Baglanti> Bagli = new();
    readonly ConcurrentDictionary<string, (int Slot, ulong Steam, DateTime Son)> kodlar = new();
    readonly ConcurrentDictionary<string, (int Sayi, DateTime An)> yanlis = new();
    readonly Dictionary<ulong, string> anahtarlar = Oku(anahtarDosyasi);     // SteamID -> anahtarin ozeti; anahtarin kendisi yalniz oyuncuda durur
    TcpListener? dinle;
    int bekleyen;

    static Dictionary<ulong, string> Oku(string yol)
    {
        try { return JsonSerializer.Deserialize<Dictionary<ulong, string>>(File.ReadAllText(yol)) ?? new(); }
        catch (Exception e) when (e is IOException or JsonException) { return new(); }      // yok ya da bozuk: oyuncular yeniden !bugi ses yazar
    }

    public void Ac(int port)
    {
        dinle = new TcpListener(IPAddress.Parse(ayar().Adres), port);
        dinle.Start(32);
        _ = Kabul(dinle);
    }

#if DENEME
    public int KodSayisi => kodlar.Count;
#endif
    public void Kapat() { dinle?.Stop(); foreach (int s in Bagli.Keys) Kes(s); }
    public void Kes(int slot) { if (Bagli.TryRemove(slot, out var b)) { b.Bitti = true; b.T.Close(); } }

    public string KodVer(int slot, ulong steam)
    {
        // Yeniden yazan, kullanilmamis kodunu geri alir: programa girerken degismesin
        foreach (var k in kodlar) if (k.Value.Slot == slot && k.Value.Steam == steam && k.Value.Son > DateTime.UtcNow && kodlar.TryUpdate(k.Key, (slot, steam, DateTime.UtcNow.AddMinutes(3)), k.Value)) return k.Key;
        foreach (var k in kodlar) if (k.Value.Slot == slot || k.Value.Son < DateTime.UtcNow) kodlar.TryRemove(k);
        string kod;
        do kod = RandomNumberGenerator.GetInt32(1000000).ToString("D6"); while (!kodlar.TryAdd(kod, (slot, steam, DateTime.UtcNow.AddMinutes(3))));
        return kod;
    }

    // Ev / yurt agi: oyun yerel adresten, program disaridan (ya da tersi) gorunmesin diye yerel adresler tek sayilir
    static bool Yerel(string ip) => IPAddress.TryParse(ip, out var a) && a.GetAddressBytes() is [10, ..] or [127, ..] or [192, 168, ..] or [172, >= 16 and <= 31, ..];
    bool Ayni(string a, string b) => !ayar().YalnizOyuncuIp || a == b || Yerel(a) && Yerel(b);

    async Task Kabul(TcpListener l)
    {
        while (true)
        {
            TcpClient t;
            try { t = await l.AcceptTcpClientAsync(); }
            catch (Exception e) when (e is ObjectDisposedException or InvalidOperationException) { return; }
            catch (SocketException) { if (!l.Server.IsBound) return; await Task.Delay(50); continue; }
            string ip = (t.Client.RemoteEndPoint as IPEndPoint)?.Address.ToString() ?? "";
            if (Volatile.Read(ref bekleyen) >= 32 || !Oyuncular.Values.Any(o => Ayni(o.Ip, ip)) || Engelli(ip)) { t.Close(); continue; }
            Interlocked.Increment(ref bekleyen);
            _ = Konus(t, ip);
        }
    }

    bool Engelli(string ip) => yanlis.TryGetValue(ip, out var y) && y.Sayi >= 10 && DateTime.UtcNow - y.An < TimeSpan.FromMinutes(1);
    void Yanlis(string ip)
    {
        var simdi = DateTime.UtcNow;
        foreach (var y in yanlis) if (simdi - y.Value.An > TimeSpan.FromMinutes(1)) yanlis.TryRemove(y);
        yanlis.AddOrUpdate(ip, (1, simdi), (_, e) => (e.Sayi + 1, e.An));
    }

    [GeneratedRegex(@"^ESLES (\d{6})$")] private static partial Regex Esles();
    [GeneratedRegex(@"^BAGLAN ([0-9a-f]{32}) (\d{17,20})$")] private static partial Regex Baglan();

    async Task Konus(TcpClient t, string ip)
    {
        int slot = -1; Baglanti? b = null; bool sayildi = true;
        try
        {
            t.NoDelay = true;
            var s = t.GetStream();
            string istek = await Satir(s);
            if (Esles().Match(istek) is { Success: true } e)
            {
                if (kodlar.TryGetValue(e.Groups[1].Value, out var k) && k.Son > DateTime.UtcNow && Oyuncular.TryGetValue(k.Slot, out var o) && o.Steam == k.Steam && Ayni(o.Ip, ip) && kodlar.TryRemove(e.Groups[1].Value, out _))
                {
                    string yeni = Convert.ToHexString(RandomNumberGenerator.GetBytes(16)).ToLowerInvariant(), no = ayar().DiscordNo.Trim();
                    AnahtarYaz(k.Steam, Ozet(yeni));
                    await s.WriteAsync(Encoding.ASCII.GetBytes($"ANAHTAR {yeni} {(Regex.IsMatch(no, @"^\d{17,20}$") ? no : "0")}\n"));
                    return;
                }
                Yanlis(ip);
                await s.WriteAsync("HATA kod\n"u8.ToArray());
                return;
            }
            if (Baglan().Match(istek) is not { Success: true } m) { Yanlis(ip); return; }
            string ozet = Ozet(m.Groups[1].Value), discord = m.Groups[2].Value;
            ulong steam;
            lock (anahtarlar) steam = anahtarlar.FirstOrDefault(x => CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(x.Value), Encoding.ASCII.GetBytes(ozet))).Key;
            if (steam == 0) { Yanlis(ip); await s.WriteAsync("HATA anahtar\n"u8.ToArray()); return; }
            slot = Oyuncular.Where(x => x.Value.Steam == steam && Ayni(x.Value.Ip, ip)).Select(x => x.Key).DefaultIfEmpty(-1).First();
            if (slot < 0) return;       // oyunda degil: program birazdan yeniden dener
            if (Bagli.Any(x => x.Key != slot && x.Value.Discord == discord)) { await s.WriteAsync("HATA discord\n"u8.ToArray()); return; }
            Kes(slot);
            Bagli[slot] = b = new Baglanti(t, discord);
            Interlocked.Decrement(ref bekleyen); sayildi = false;
            await s.WriteAsync("TAMAM\n"u8.ToArray());
            string giden = ""; var an = DateTime.MinValue;
            while (!b.Bitti)
            {
                string son = b.Satir;
                if (son != giden || DateTime.UtcNow - an > TimeSpan.FromSeconds(2))
                {
                    await s.WriteAsync(Encoding.ASCII.GetBytes(son + "\n"));
                    giden = son; an = DateTime.UtcNow;
                }
                await Task.Delay(15);
            }
        }
        catch (Exception e) when (e is IOException or SocketException or ObjectDisposedException or OperationCanceledException or InvalidOperationException) { }
        finally
        {
            if (sayildi) Interlocked.Decrement(ref bekleyen);
            if (b != null) Bagli.TryRemove(new KeyValuePair<int, Baglanti>(slot, b));
            t.Close();
        }
    }

    static string Ozet(string a) => Convert.ToHexString(SHA256.HashData(Encoding.ASCII.GetBytes(a)));

    void AnahtarYaz(ulong steam, string ozet)
    {
        lock (anahtarlar)
        {
            anahtarlar[steam] = ozet;
            File.WriteAllText(anahtarDosyasi + ".yeni", JsonSerializer.Serialize(anahtarlar));
            File.Move(anahtarDosyasi + ".yeni", anahtarDosyasi, true);
        }
    }

    // En cok 64 bayt, 5 saniye
    static async Task<string> Satir(NetworkStream s)
    {
        using var iptal = new CancellationTokenSource(5000);
        var b = new byte[64]; int n = 0;
        while (n < b.Length)
        {
            int o = await s.ReadAsync(b.AsMemory(n), iptal.Token);
            if (o == 0) return "";
            n += o;
            int i = Array.IndexOf(b, (byte)'\n', 0, n);
            if (i >= 0) return Encoding.ASCII.GetString(b, 0, i).TrimEnd('\r');
        }
        return "";
    }
}
