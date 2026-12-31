using System.Numerics;
using System.Text;

namespace YakinlikSesi;

// Iki nokta arasinda duvar var mi: haritanin gorunurluk dosyasindan (maps/<ad>.vpk icinde vvis_c) okunur, ek modul istemez.
// Dosya sekizli agactir: yaprak -> bolgeler (kume no + 4x4x4 maske), maskede olmayan yer doludur. Kume numaralarinin birbirini gorme tablosu ayri durur.
// shortcut: kapi, cam gibi hareketli seyler ve 16 birimden ince duvar gorulmeyebilir; CounterStrikeSharp isin sorgusu getirince ona gec.
sealed class Duvar
{
    readonly byte[] x;
    readonly Vector3 alt;
    readonly float boy;
    readonly int bolge, maske, satir, satirBoy;

    public Duvar(string vpk)
    {
        var b = Kaynak(vpk);
        byte[] veri = [];
        x = [];
        for (int i = 0, bas = 8 + I(b, 8); i < I(b, 12); i++, bas += 12)
        {
            string ad = Encoding.ASCII.GetString(b, bas, 4);
            var blok = b.AsSpan(bas + 4 + I(b, bas + 4), I(b, bas + 8));
            if (ad == "DATA") veri = blok.ToArray(); else if (ad == "VXVS") x = blok.ToArray();
        }
        if (veri.Length < 0x78 || veri[0] != 5 || I(veri, 20) != 1) throw new InvalidDataException("bilinmeyen bicim");
        int c1 = I(veri, 0x4c);
        var metin = Lz4(veri.AsSpan(0x78, c1), I(veri, 0x48));
        var sayi = Lz4(veri.AsSpan(0x78 + c1, I(veri, 0x54)), I(veri, 0x50));
        int S(int n) => I(sayi, n * 4);
        (bolge, maske, satir, satirBoy) = (S(25), S(40), S(45), S(11));
        // Alan sirasi sabit; tutmazsa dosya bicimi degismis demektir
        if (S(25) != S(22) * 8 || S(30) != S(25) + S(27) * 8 || S(45) != S(40) + S(42) * 8 || S(45) + S(47) != x.Length || S(11) <= 0 || S(47) % S(11) != 0) throw new InvalidDataException("blok yerleri tutmuyor");
        float F(int n) => BitConverter.ToSingle(metin, metin.Length - 24 + n * 4);
        alt = new Vector3(F(0), F(1), F(2));
        boy = F(3) - F(0);
    }

    public bool Arada(Vector3 a, Vector3 b)
    {
        int ka = Kume(a), kb = Kume(b);
        if (ka >= 0 && kb >= 0 && (x[satir + ka * satirBoy + (kb >> 3)] >> (kb & 7) & 1) == 0) return true;      // hicbir yerden birbirini gormeyen iki bolge
        float uzak = Vector3.Distance(a, b);
        // Uclardaki 24 birim atlanir: duvara yaslanan oyuncunun gozu dolu sayilabilir
        for (float d = 24; d < uzak - 24; d += 8) if (Kume(Vector3.Lerp(a, b, d / uzak)) < 0) return true;
        return false;
    }

    // Noktanin gorunurluk kumesi; dolu yerde -1
    public int Kume(Vector3 p)
    {
        p -= alt;
        if (MathF.Min(p.X, MathF.Min(p.Y, p.Z)) < 0 || MathF.Max(p.X, MathF.Max(p.Y, p.Z)) >= boy) return -1;
        float s = boy;
        for (int k = 0, derinlik = 0; derinlik < 24; derinlik++)
        {
            uint a = (uint)I(x, k * 8);
            if ((a & 1) == 0)
            {
                s /= 2;
                int c = 0;
                if (p.X >= s) { p.X -= s; c |= 1; }
                if (p.Y >= s) { p.Y -= s; c |= 2; }
                if (p.Z >= s) { p.Z -= s; c |= 4; }
                k = (int)(a >> 1) + c;
                continue;
            }
            int V(float q) => Math.Min(3, (int)(q / s * 4));
            ulong bit = 1UL << (V(p.X) + 4 * V(p.Y) + 16 * V(p.Z));
            for (int r = bolge + (int)(a >> 1) * 8, son = r + x[k * 8 + 4] * 8; r < son; r += 8)
                if ((BitConverter.ToUInt64(x, maske + (x[r + 5] | x[r + 6] << 8 | x[r + 7] << 16) * 8) & bit) != 0) return BitConverter.ToUInt16(x, r);
            return -1;
        }
        return -1;
    }

    static int I(byte[] b, int i) => BitConverter.ToInt32(b, i);

    static byte[] Kaynak(string vpk)
    {
        using var f = new BinaryReader(File.OpenRead(vpk));
        f.ReadUInt32();
        int bas = f.ReadUInt32() == 2 ? 28 : 12, agac = f.ReadInt32();
        f.BaseStream.Position = bas;
        var t = f.ReadBytes(agac);
        int i = 0;
        string Ad() { int j = Array.IndexOf(t, (byte)0, i); string s = Encoding.Latin1.GetString(t, i, j - i); i = j + 1; return s; }
        while (Ad() is { Length: > 0 } uzanti)
            while (Ad() is { Length: > 0 })
                while (Ad() is { Length: > 0 })
                {
                    int on = BitConverter.ToUInt16(t, i + 4), arsiv = BitConverter.ToUInt16(t, i + 6);
                    if (uzanti == "vvis_c" && on == 0 && arsiv == 0x7fff)
                    {
                        f.BaseStream.Position = bas + agac + (uint)I(t, i + 8);
                        return f.ReadBytes(I(t, i + 12));
                    }
                    i += 18 + on;
                }
        throw new InvalidDataException("vvis yok");
    }

    static byte[] Lz4(ReadOnlySpan<byte> s, int boy)
    {
        var o = new byte[boy];
        int i = 0, n = 0;
        int Uzun(ReadOnlySpan<byte> s, int l) { if (l == 15) { byte b; do { b = s[i++]; l += b; } while (b == 255); } return l; }
        while (i < s.Length)
        {
            byte t = s[i++];
            int l = Uzun(s, t >> 4);
            s.Slice(i, l).CopyTo(o.AsSpan(n));
            i += l; n += l;
            if (i >= s.Length || n >= boy) break;
            int geri = s[i] | s[i + 1] << 8;
            i += 2;
            for (l = Uzun(s, t & 15) + 4; l > 0; l--, n++) o[n] = o[n - geri];
        }
        return o;
    }
}
