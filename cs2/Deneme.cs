#if DENEME
// Yalniz -p:Deneme=1 ile derlenir: insansiz sunucuda botlarla deneme (test: cs2_yakinlik_sesi projesi dene.py). Yayina girmez.
using System.Globalization;
using CounterStrikeSharp.API;
using CounterStrikeSharp.API.Core;
using CounterStrikeSharp.API.Core.Attributes.Registration;
using CounterStrikeSharp.API.Modules.Commands;
using CounterStrikeSharp.API.Modules.Utils;

namespace YakinlikSesi;

public partial class YakinlikSesi
{
    readonly string?[] denemeIp = new string?[64];
    double sureToplam, sureEnCok; int sureSayi;
    void Olc(double ms) { sureToplam += ms; sureSayi++; sureEnCok = Math.Max(sureEnCok, ms); }

    static float S(CommandInfo c, int i) => float.Parse(c.GetArg(i), CultureInfo.InvariantCulture);
    static CCSPlayerController P(CommandInfo c, int i) => Utilities.GetPlayerFromSlot((int)S(c, i))!;

    [ConsoleCommand("ys_kod")]
    [CommandHelper(whoCanExecute: CommandUsage.SERVER_ONLY)]
    public void DKod(CCSPlayerController? _, CommandInfo c)
    {
        foreach (var p in Utilities.GetPlayers()) { Tani(p); c.ReplyToCommand($"KOD {p.Slot} {kapi.KodVer(p.Slot, Kimlik(p)!.Value.Item1)} {p.TeamNum} {p.PawnIsAlive}"); }
    }

    // !bugi ses'in yaptigi: ys_yaz <slot>. CounterStrikeSharp SteamID'siz botun komutunu kabul etmiyor
    [ConsoleCommand("ys_yaz")]
    [CommandHelper(whoCanExecute: CommandUsage.SERVER_ONLY)]
    public void DYaz(CCSPlayerController? _, CommandInfo c) => KodSoyle(P(c, 1), s => c.ReplyToCommand(s));

    // ys_koy <slot> <kime gore slot> <ileri> <sag> <yukari>
    [ConsoleCommand("ys_koy")]
    [CommandHelper(whoCanExecute: CommandUsage.SERVER_ONLY)]
    public void DKoy(CCSPlayerController? _, CommandInfo c)
    {
        var w = P(c, 1).PlayerPawn.Value!; var g = P(c, 2).PlayerPawn.Value!; var o = g.AbsOrigin!;
        double a = g.EyeAngles.Y * Math.PI / 180; float i = S(c, 3), s = S(c, 4);
        w.MoveType = w.ActualMoveType = MoveType_t.MOVETYPE_NONE;
        w.Teleport(new Vector(o.X + (float)(Math.Cos(a) * i + Math.Sin(a) * s), o.Y + (float)(Math.Sin(a) * i - Math.Cos(a) * s), o.Z + S(c, 5)), null, new Vector(0, 0, 0));
        c.ReplyToCommand("AN " + DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
    }

    // ys_yer <slot> <x> <y> <z> <bakis>
    [ConsoleCommand("ys_yer")]
    [CommandHelper(whoCanExecute: CommandUsage.SERVER_ONLY)]
    public void DYer(CCSPlayerController? _, CommandInfo c)
    {
        var w = P(c, 1).PlayerPawn.Value!;
        w.MoveType = w.ActualMoveType = MoveType_t.MOVETYPE_NONE;
        w.Teleport(new Vector(S(c, 2), S(c, 3), S(c, 4)), new QAngle(0, S(c, 5), 0), new Vector(0, 0, 0));
        c.ReplyToCommand("tamam");
    }

    // ys_bak <slot>: yeri ve baktigi yon
    [ConsoleCommand("ys_bak")]
    [CommandHelper(whoCanExecute: CommandUsage.SERVER_ONLY)]
    public void DBak(CCSPlayerController? _, CommandInfo c) { var k = Yer(0, "", true, P(c, 1).PlayerPawn.Value); c.ReplyToCommand(FormattableString.Invariant($"{k.X:F0} {k.Y:F0} {k.Z:F0} {k.Bakis:F0}")); }

    // ys_izle <slot>: olunun kimi izledigi, ham degerler; yeni kod uretmeden bekleyen kod sayisi
    [ConsoleCommand("ys_izle")]
    [CommandHelper(whoCanExecute: CommandUsage.SERVER_ONLY)]
    public void DIzle(CCSPlayerController? _, CommandInfo c)
    {
        var p = P(c, 1); var g = p.ObserverPawn.Value; var o = g?.ObserverServices; var h = o?.ObserverTarget.Value; var g2 = p.Pawn.Value; var o2 = g2?.ObserverServices;
        c.ReplyToCommand($"IZLE canli={p.PawnIsAlive} gozcu={g?.DesignerName}/{g?.IsValid} mod={o?.ObserverMode} hedef={h?.DesignerName}/{h?.Index} | pawn={g2?.DesignerName} mod={o2?.ObserverMode} hedef={o2?.ObserverTarget.Value?.DesignerName}/{o2?.ObserverTarget.Value?.Index} kod={kapi.KodSayisi} yer={Izledigi(Yer(p.Slot, "", p.PawnIsAlive, p.PlayerPawn.Value))}");
    }

    [ConsoleCommand("ys_oldur")]
    [CommandHelper(whoCanExecute: CommandUsage.SERVER_ONLY)]
    public void DOldur(CCSPlayerController? _, CommandInfo c) { P(c, 1).PlayerPawn.Value!.CommitSuicide(false, true); c.ReplyToCommand("tamam"); }

    [ConsoleCommand("ys_ip")]
    [CommandHelper(whoCanExecute: CommandUsage.SERVER_ONLY)]
    public void DIp(CCSPlayerController? _, CommandInfo c) { foreach (var p in Utilities.GetPlayers()) { denemeIp[p.Slot] = c.GetArg(1).Replace('_', '.'); Tani(p); } c.ReplyToCommand("tamam"); }

    [ConsoleCommand("ys_mod")]
    [CommandHelper(whoCanExecute: CommandUsage.SERVER_ONLY)]
    public void DMod(CCSPlayerController? _, CommandInfo c) { ModKomutu(P(c, 1), c); c.ReplyToCommand("MOD " + mod[P(c, 1).Slot]); }

    [ConsoleCommand("ys_raunt")]
    [CommandHelper(whoCanExecute: CommandUsage.SERVER_ONLY)]
    public void DRaunt(CCSPlayerController? _, CommandInfo c)
    {
        Utilities.FindAllEntitiesByDesignerName<CCSGameRulesProxy>("cs_gamerules").First().GameRules!.TerminateRound(6, CounterStrikeSharp.API.Modules.Entities.Constants.RoundEndReason.RoundDraw);
        c.ReplyToCommand("tamam");
    }

    [ConsoleCommand("ys_durum")]
    [CommandHelper(whoCanExecute: CommandUsage.SERVER_ONLY)]
    public void DDurum(CCSPlayerController? _, CommandInfo c)
    {
        c.ReplyToCommand(string.Format(CultureInfo.InvariantCulture, "BAGLI {0} DUVAR {4} HESAP ort {1:F4} ms en cok {2:F3} ms, {3} kez", kapi.Bagli.Count, sureToplam / Math.Max(sureSayi, 1), sureEnCok, sureSayi, duvar != null));
        sureToplam = sureEnCok = sureSayi = 0;
    }
}
#endif
