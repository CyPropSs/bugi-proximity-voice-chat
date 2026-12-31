using System.Reflection;
using CounterStrikeSharp.API.Core;

namespace YakinlikSesi;

// !sesayar ile oyundan degisebilen ayar; acik / kapali olanlarda sinir yok
[AttributeUsage(AttributeTargets.Property)]
public class AyarAttribute(string acik, int enAz = 0, int enCok = 1) : Attribute
{
    public readonly string Acik = acik;
    public readonly int EnAz = enAz, EnCok = enCok;
}

public class Ayarlar : BasePluginConfig
{
    // Yalniz dosyadan: sunucu yeniden acilinca gecerli
    public string Adres { get; set; } = "0.0.0.0";
    public int Port { get; set; } = 27041;                     // oyunun portu olmaz: CS2 onun TCP'sini RCON icin kendisi dinler
    public string GosterilenAdres { get; set; } = "";          // bos = sunucunun internet IP'si kendiliginden bulunur
    public string DiscordNo { get; set; } = "";
    // Kapatirsan sunucuda olmayan da kapiyi calabilir; yalniz interneti her baglantida baska IP'den cikan oyuncu varsa kapat
    public bool YalnizOyuncuIp { get; set; } = true;

    [Ayar("Mesafeli konuşma")] public bool Acik { get; set; } = true;
    [Ayar("Fısıltı mesafesi (birim, 52 = 1 metre)", 50, 10000)] public int Fisilti { get; set; } = 250;
    [Ayar("Normal konuşma mesafesi", 50, 10000)] public int Normal { get; set; } = 1000;
    [Ayar("Bağırma mesafesi", 50, 10000)] public int Bagirma { get; set; } = 2200;
    [Ayar("Karşı takım duyulsun")] public bool KarsiTakim { get; set; } = true;
    [Ayar("Takım arkadaşı her yerden en az bu kadar duyulsun (%), 0 = kapalı", 0, 100)] public int TakimHerYerden { get; set; } = 0;
    [Ayar("Arkadan gelen ses (%)", 5, 100)] public int Arka { get; set; } = 60;
    [Ayar("Duvar arkasından gelen ses (%), 100 = kısılmaz", 0, 100)] public int Duvar { get; set; } = 50;
    [Ayar("Üst ve alt kat ne kadar uzak sayılsın (%), 100 = olduğu gibi", 100, 400)] public int UstAlt { get; set; } = 133;
    [Ayar("Ölüler birbirini duysun")] public bool OlulerBirbirini { get; set; } = true;
    [Ayar("Ölüler, izledikleri oyuncunun duyduğunu duysun")] public bool OlulerCanlilari { get; set; } = true;
    [Ayar("Canlılar ölüleri duysun")] public bool CanlilarOluleri { get; set; } = false;
    [Ayar("Raunt bitince herkes herkesi duysun")] public bool RauntSonuHerkes { get; set; } = true;
    [Ayar("Isınmada herkes herkesi duysun")] public bool IsinmadaHerkes { get; set; } = false;

    public static IEnumerable<(PropertyInfo Alan, AyarAttribute Bilgi)> Liste() =>
        from p in typeof(Ayarlar).GetProperties() let a = p.GetCustomAttribute<AyarAttribute>() where a != null select (p, a);

    // Degisti mi? Sinir disi ve anlasilmayan deger reddedilir
    public bool Koy(string ad, string deger)
    {
        var (p, a) = Liste().FirstOrDefault(x => x.Alan.Name.Equals(ad, StringComparison.OrdinalIgnoreCase));
        if (p == null || !int.TryParse(deger, out int v) || v < a.EnAz || v > a.EnCok) return false;
        p.SetValue(this, p.PropertyType == typeof(bool) ? v == 1 : v);
        return true;
    }
    public static string Yaz(PropertyInfo p, Ayarlar a) => p.GetValue(a) is bool b ? (b ? "1" : "0") : p.GetValue(a)!.ToString()!;
}
