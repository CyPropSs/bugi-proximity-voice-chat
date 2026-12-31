// Bugi Proximity Voice Chat, CS2 sunucu eklentisi: oyuncularin yerini programlarina yollar, program Discord'daki sesleri ona gore kisar.
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using CounterStrikeSharp.API;
using CounterStrikeSharp.API.Core;
using CounterStrikeSharp.API.Core.Attributes.Registration;
using CounterStrikeSharp.API.Modules.Admin;
using CounterStrikeSharp.API.Modules.Commands;
using CounterStrikeSharp.API.Modules.Cvars;
using CounterStrikeSharp.API.Modules.Extensions;
using Microsoft.Extensions.Logging;

namespace YakinlikSesi;

public partial class YakinlikSesi : BasePlugin, IPluginConfig<Ayarlar>
{
    public override string ModuleName => "Bugi Proximity Voice Chat";
    public override string ModuleVersion => "0.9.0";
    public Ayarlar Config { get; set; } = new();
    public void OnConfigParsed(Ayarlar c)
    {
        foreach (var (p, a) in Ayarlar.Liste())      // elle yazilmis sinir disi sayi
            if (p.GetValue(c) is int v) p.SetValue(c, Math.Clamp(v, a.EnAz, a.EnCok));
        Config = c;
    }

    static readonly string[] modAdi = ["Fısıltı", "Normal", "Bağırma"];
    readonly int[] mod = Enumerable.Repeat(1, 64).ToArray();
    readonly bool[,] arada = new bool[64, 64];
    Duvar? duvar;       // haritanin duvarlari; okunamazsa duvar arkasi kisilmaz
    Kapi kapi = null!;
    int tik, port;
    bool rauntBitti, isinma;

    public override void Load(bool hotReload)
    {
        kapi = new Kapi(() => Config, Path.Combine(ModuleDirectory, "anahtarlar.json"));
        RegisterListener<Listeners.OnTick>(Tik);
        RegisterListener<Listeners.OnMapStart>(HaritaBasi);
        if (hotReload) HaritaBasi(Server.MapName);
        RegisterListener<Listeners.OnClientDisconnect>(s => { kapi.Oyuncular.TryRemove(s, out _); kapi.Kes(s); mod[s] = 1; });
        RegisterEventHandler<EventRoundEnd>((_, _) => { rauntBitti = true; return HookResult.Continue; });
        RegisterEventHandler<EventRoundPrestart>((_, _) => { rauntBitti = false; return HookResult.Continue; });
        // RCON da oyunun portunda TCP dinler, ikisi birlikte calismaz
        port = Config.Port != 0 ? Config.Port : Environment.GetCommandLineArgs().Contains("-usercon") ? 27041 : ConVar.Find("hostport")?.GetPrimitiveValue<int>() ?? 27015;
        try { kapi.Ac(port); Logger.LogInformation("[Ses] {A}:{P} dinleniyor", Config.Adres, port); }
        catch (Exception e) { Logger.LogError("[Ses] {A}:{P} acilamadi: {M}", Config.Adres, port, e.Message); }
    }
    public override void Unload(bool hotReload) => kapi.Kapat();
    void HaritaBasi(string harita)
    {
        rauntBitti = false;
        duvar = null;
        Array.Clear(arada);
        try { duvar = new Duvar(Path.Combine(Server.GameDirectory, "csgo", "maps", harita + ".vpk")); }
        catch (Exception e) { Logger.LogWarning("[Ses] {H}: duvarlar okunamadi, duvar arkasi kisilmaz ({M})", harita, e.Message); }
    }

    // SteamID ve IP; bot ya da kimligi belli olmayan icin null
    (ulong, string)? Kimlik(CCSPlayerController p)
    {
#if DENEME
        if (p.IsBot) return ((ulong)(1000 + p.Slot), denemeIp[p.Slot] ?? "127.0.0.1");
#endif
        if (p.IsBot || p.IsHLTV || p.SteamID == 0 || p.IpAddress is not { Length: > 0 } ip) return null;
        ip = ip.Split(':')[0];
        return (p.SteamID, ip == "loopback" ? "127.0.0.1" : ip);
    }
    void Tani(CCSPlayerController p) { if (Kimlik(p) is { } k) kapi.Oyuncular[p.Slot] = k; }

    readonly record struct Kisi(int Slot, string Discord, bool Canli, byte Takim, uint Beden, float X, float Y, float Z, float Boy, float Bakis);
    static Kisi Yer(int slot, string discord, bool canli, CBasePlayerPawn? b)
    {
        var o = b?.AbsOrigin;
        return o == null ? new Kisi(slot, discord, false, 0, 0, 0, 0, 0, 0, 0) : new Kisi(slot, discord, canli, b!.TeamNum, b.Index, o.X, o.Y, o.Z, b.ViewOffset.Z, b is CCSPlayerPawn c ? c.EyeAngles.Y : b.V_angle.Y);
    }

    void Tik()
    {
        if (++tik % 64 == 0)
        {
            foreach (var p in Utilities.GetPlayers()) Tani(p);
            isinma = Config.IsinmadaHerkes && Utilities.FindAllEntitiesByDesignerName<CCSGameRulesProxy>("cs_gamerules").FirstOrDefault()?.GameRules?.WarmupPeriod == true;
        }
        if (tik % 4 != 0 || kapi.Bagli.IsEmpty) return;       // saniyede 16 kez
        long bas = Stopwatch.GetTimestamp();
        var t = new List<Kisi>();
        foreach (var (slot, b) in kapi.Bagli)
            if (Utilities.GetPlayerFromSlot(slot) is { IsValid: true } p) t.Add(Yer(slot, b.Discord, p.PawnIsAlive, p.PlayerPawn.Value));
        Duvarlar(t);
        bool herkes = !Config.Acik || isinma || rauntBitti && Config.RauntSonuHerkes;
        foreach (var d in t)
        {
            var yer = d.Canli || herkes || !Config.OlulerCanlilari ? d : Izledigi(d);
            var s = new StringBuilder(yer.Canli ? FormattableString.Invariant($"{yer.X:F0} {yer.Y:F0} {yer.Z:F0} {yer.Bakis:F0} {Config.Arka} {Config.UstAlt}") : "-");
            foreach (var k in t)
                if (k.Slot != d.Slot) s.Append(';').Append(k.Discord).Append(' ').Append(herkes ? "100" : Duyma(d, yer, k));
            if (kapi.Bagli.TryGetValue(d.Slot, out var b)) b.Satir = s.ToString();
        }
#if DENEME
        Olc(Stopwatch.GetElapsedTime(bas).TotalMilliseconds);
#endif
    }

    // Olunun izledigi canli oyuncu, serbest kamerada kameranin yeri; ikisi de yoksa kendisi (olu)
    static Kisi Izledigi(Kisi d)
    {
        var g = Utilities.GetPlayerFromSlot(d.Slot)?.ObserverPawn.Value;
        if (g?.ObserverServices is not { } o) return d;
        if (o.ObserverMode == (byte)ObserverMode_t.OBS_MODE_ROAMING) return Yer(d.Slot, d.Discord, true, g);
        var h = o.ObserverTarget.Value;
        if (h == null || !h.IsValid || h.DesignerName != "player") return d;
        var b = new CCSPlayerPawn(h.Handle);
        return b.LifeState == (byte)LifeState_t.LIFE_ALIVE ? Yer(d.Slot, d.Discord, true, b) : d;
    }

    // "seviye" ya da "x y z menzil duvar% en_az%"
    string Duyma(Kisi d, Kisi yer, Kisi k)
    {
        if (!k.Canli) return (d.Canli ? Config.CanlilarOluleri : Config.OlulerBirbirini) ? "100" : "0";
        if (!yer.Canli) return "0";
        if (yer.Beden == k.Beden) return "100";       // olu, konusani izliyor
        bool takim = yer.Takim == k.Takim;
        if (!takim && !Config.KarsiTakim) return "0";
        int enAz = takim ? Config.TakimHerYerden : 0, menzil = mod[k.Slot] switch { 0 => Config.Fisilti, 2 => Config.Bagirma, _ => Config.Normal };
        float x = k.X - yer.X, y = k.Y - yer.Y, z = (k.Z - yer.Z) * Config.UstAlt / 100;
        if (x * x + y * y + z * z >= (float)menzil * menzil) return enAz.ToString();
        return FormattableString.Invariant($"{k.X:F0} {k.Y:F0} {k.Z:F0} {menzil} {(arada[d.Slot, k.Slot] ? Config.Duvar : 100)} {enAz}");
    }

    // Her cagrida dinleyenlerin dortte biri: kisi basina saniyede 4 kez yeter
    void Duvarlar(List<Kisi> t)
    {
        if (duvar == null || Config.Duvar == 100) { Array.Clear(arada); return; }
        float en = Math.Max(Config.Normal, Math.Max(Config.Fisilti, Config.Bagirma));
        foreach (var d in t)
        {
            if ((d.Slot + tik / 4) % 4 != 0) continue;
            var a = d.Canli || !Config.OlulerCanlilari ? d : Izledigi(d);
            if (!a.Canli) continue;
            foreach (var k in t)
            {
                if (!k.Canli || k.Slot == d.Slot) continue;
                float x = k.X - a.X, y = k.Y - a.Y, z = k.Z - a.Z;
                if (x * x + y * y + z * z >= en * en) continue;
                arada[d.Slot, k.Slot] = duvar.Arada(new(a.X, a.Y, a.Z + a.Boy), new(k.X, k.Y, k.Z + k.Boy));
            }
        }
    }

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    struct SteamIp { public uint V4; readonly uint b, c, d; public int Tur; }      // SteamIPAddress_t, Tur 0 = IPv4

    // Steam'in bu sunucu icin gordugu adres; Steam'e baglanmadiysa null
    static unsafe string? InternetIp()
    {
        if (!NativeLibrary.TryLoad(OperatingSystem.IsWindows() ? "steam_api64.dll" : "libsteam_api.so", out nint steam)
            || !NativeLibrary.TryGetExport(steam, "SteamAPI_SteamGameServer_v015", out nint al)
            || !NativeLibrary.TryGetExport(steam, "SteamAPI_ISteamGameServer_GetPublicIP", out nint ipAl)) return null;
        nint sunucu = ((delegate* unmanaged[Cdecl]<nint>)al)();
        if (sunucu == 0) return null;
        var ip = ((delegate* unmanaged[Cdecl]<nint, SteamIp>)ipAl)(sunucu);
        return ip.Tur != 0 || ip.V4 == 0 ? null : $"{ip.V4 >> 24}.{ip.V4 >> 16 & 255}.{ip.V4 >> 8 & 255}.{ip.V4 & 255}";
    }

    readonly long[] yazdi = new long[64];

    // Sohbette !bugi ses. Yanit sunucu konsolundan soylenir, herkes gorur: kod yalniz sahibinin IP'sinden gecer
    [ConsoleCommand("css_bugi", "css_bugi ses: ses programina yazilacak kod")]
    [CommandHelper(whoCanExecute: CommandUsage.CLIENT_ONLY)]
    public void SesKomutu(CCSPlayerController? p, CommandInfo c)
    {
        if (!c.GetArg(1).Equals("ses", StringComparison.OrdinalIgnoreCase)) { c.ReplyToCommand("[Ses] Kod için !bugi ses yaz."); return; }
        if (p == null || Kimlik(p) is not { } k) { c.ReplyToCommand("[Ses] Steam kimliğin henüz gelmedi, birazdan yeniden yaz."); return; }
        Tani(p);
        string adres = Config.GosterilenAdres != "" ? Config.GosterilenAdres : InternetIp() ?? "sunucunun IP'si";
        if (!adres.Contains(':')) adres += ":" + port;
        string kod = $"ses programına yaz: Adres: {adres}   Kod: {kapi.KodVer(p.Slot, k.Item1)}   (3 dakika geçerli)";
        // IP denetimi kapaliysa sohbette gorunen kodu herkes kullanabilirdi
        if (!Config.YalnizOyuncuIp) { c.ReplyToCommand("[Ses] " + kod); return; }
        if (Environment.TickCount64 - yazdi[p.Slot] < 5000) return;     // sohbeti doldurmasin
        yazdi[p.Slot] = Environment.TickCount64;
        // Oyuncu adi sunucu konsoluna gidiyor: ; ya da " ile komut kacirilmasin
        Server.ExecuteCommand($"say {Regex.Replace(p.PlayerName, @"[^\p{L}\p{N} _-]", "").Trim()}, {kod}");
    }

    [ConsoleCommand("css_ses_mod", "Fisilti / normal / bagirma. Tusa baglamak icin: bind alt css_ses_mod")]
    [CommandHelper(whoCanExecute: CommandUsage.CLIENT_ONLY)]
    public void ModKomutu(CCSPlayerController? p, CommandInfo c)
    {
        if (p == null) return;
        mod[p.Slot] = (mod[p.Slot] + 1) % 3;
        p.PrintToCenter("Ses: " + modAdi[mod[p.Slot]]);
    }

    [ConsoleCommand("css_sesayar", "Ses ayarlari: css_sesayar [ad deger]")]
    [RequiresPermissions("@css/config")]
    public void AyarKomutu(CCSPlayerController? p, CommandInfo c)
    {
        if (c.ArgCount >= 3)
        {
            if (!Config.Koy(c.GetArg(1), c.GetArg(2))) { c.ReplyToCommand("[Ses] Olmadı: ad ya da sınır yanlış. Liste için yalnız !sesayar yaz."); return; }
            Config.Update();
            c.ReplyToCommand($"[Ses] {c.GetArg(1)} = {c.GetArg(2)}");
            return;
        }
        foreach (var (a, b) in Ayarlar.Liste())
        {
            string s = $"{a.Name} = {Ayarlar.Yaz(a, Config)}   {b.Acik} ({b.EnAz}-{b.EnCok})";
            if (p == null) c.ReplyToCommand(s); else p.PrintToConsole(s);
        }
        if (p != null) c.ReplyToCommand("[Ses] Liste konsolda. Değiştirmek için: !sesayar Normal 1200");
    }
}
