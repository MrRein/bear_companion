using System;
using System.Collections.Generic;
using System.Windows.Media;

namespace Mecho;

/// <summary>
/// Цветната палитра (color_palette.png в корена на проекта): всичко, което кодът рисува или
/// оцветява, накрая минава през Snap – става най-близкия цвят от палитрата (по Lab, както
/// го вижда окото). Ако палитрата се смени – смени и цветовете тук.
/// </summary>
public static class Palette
{
    public static readonly uint[] Rgb =
    {
        0x2E222F, 0x3E3546, 0x625565, 0x966C6C, 0xAB947A, 0x694F62,
        0x7F708A, 0x9BABB2, 0xC7DCD0, 0xE2EDE7, 0xFFFFFF, 0x6E2727,
        0xB33831, 0xEA4F36, 0xF57D4A, 0xAE2334, 0xE83B3B, 0xFB6B1D,
        0xF79617, 0xF9C22B, 0xFFECB7, 0x7A3045, 0x9E4539, 0xCD683D,
        0xE6904E, 0xFBB954, 0x4C3E24, 0x676633, 0xA2A947, 0xD5E04B,
        0xFBFF86, 0x165A4C, 0x239063, 0x1EBC73, 0x91DB69, 0xCDDF6C,
        0x313638, 0x374E4A, 0x547E64, 0x92A984, 0xB2BA90, 0x0B5E65,
        0x0B8A8F, 0x0EAF9B, 0x30E1B9, 0x8FF8E2, 0x323353, 0x484A77,
        0x4D65B4, 0x4D9BE6, 0x8FD3FF, 0xBDECFF, 0x45293F, 0x6B3E75,
        0x905EA9, 0xA884F3, 0xEAADED, 0x753C54, 0xA24B6F, 0xCF657F,
        0xED8099, 0x831C5D, 0xC32454, 0xF04F78, 0xF68181, 0xFCA790,
        0xFDCBB0, 0x57293F, 0x87445A, 0xB96157, 0xCF8068, 0xE29F71,
        0xFFE0B8, 0xFFF4E6,
    };

    private static readonly (Color C, double L, double A, double B)[] Colors = Build();
    private static readonly Dictionary<uint, Color> Cache = new();

    private static (Color, double, double, double)[] Build()
    {
        var list = new (Color, double, double, double)[Rgb.Length];
        for (int i = 0; i < Rgb.Length; i++)
        {
            var c = Color.FromRgb((byte)(Rgb[i] >> 16), (byte)(Rgb[i] >> 8), (byte)Rgb[i]);
            var (l, a, b) = Lab(c);
            list[i] = (c, l, a, b);
        }
        return list;
    }

    /// <summary>Най-близкият цвят от палитрата (прозрачността остава).</summary>
    public static Color Snap(Color c)
    {
        uint key = (uint)(c.R << 16 | c.G << 8 | c.B);
        lock (Cache)
            if (Cache.TryGetValue(key, out var hit)) return Color.FromArgb(c.A, hit.R, hit.G, hit.B);
        var (l, a, b) = Lab(c);
        Color best = c;
        double bd = double.MaxValue;
        foreach (var p in Colors)
        {
            double d = (p.L - l) * (p.L - l) + (p.A - a) * (p.A - a) + (p.B - b) * (p.B - b);
            if (d < bd) { bd = d; best = p.C; }
        }
        lock (Cache) Cache[key] = best;
        return Color.FromArgb(c.A, best.R, best.G, best.B);
    }

    /// <summary>
    /// Сянка/отблясък на основния цвят: най-близкият до target от палитрата, но различен от
    /// основния (иначе сянката изчезва) и от същата страна – по-тъмен за сянка, по-светъл за отблясък.
    /// </summary>
    public static Color Shade(Color baseColor, Color target)
    {
        var snapped = Snap(target);
        if (snapped.R != baseColor.R || snapped.G != baseColor.G || snapped.B != baseColor.B) return snapped;
        var (bl, _, _) = Lab(baseColor);
        var (l, a, b) = Lab(target);
        bool darker = l < bl;
        Color best = snapped;
        double bd = double.MaxValue;
        foreach (var p in Colors)
        {
            if (darker ? p.L >= bl : p.L <= bl) continue;
            double d = (p.L - l) * (p.L - l) + (p.A - a) * (p.A - a) + (p.B - b) * (p.B - b);
            if (d < bd) { bd = d; best = p.C; }
        }
        return Color.FromArgb(target.A, best.R, best.G, best.B);
    }

    /// <summary>
    /// Схемата за дрехите (примерът с 16-те тениски): основен цвят → сянка, горен контур и долен
    /// (най-тъмен) контур. Всяка дреха взима най-близката схема до основния си цвят.
    /// </summary>
    private static readonly (uint Base, uint Shade, uint Top, uint Deep)[] RampTable =
    {
        (0xFB6B1D, 0xE83B3B, 0x7A3045, 0x57293F),
        (0xF79617, 0xFB6B1D, 0xAE2334, 0x6E2727),
        (0xF9C22B, 0xF79617, 0xB33831, 0x6E2727),
        (0x91DB69, 0x1EBC73, 0x165A4C, 0x313638),
        (0x8FD3FF, 0x4D9BE6, 0x484A77, 0x323353),
        (0xEAADED, 0xA884F3, 0x6B3E75, 0x45293F),
        (0xA884F3, 0x905EA9, 0x45293F, 0x2E222F),
        (0x8FF8E2, 0x30E1B9, 0x0B8A8F, 0x0B5E65),
        (0xFCA790, 0xF68181, 0xC32454, 0x831C5D),
        (0xD5E04B, 0xA2A947, 0x676633, 0x4C3E24),
        (0xB2BA90, 0x92A984, 0x374E4A, 0x313638),
        (0xFBB954, 0xE6904E, 0x9E4539, 0x7A3045),
        (0xE29F71, 0xCF8068, 0x87445A, 0x57293F),
        (0x7F708A, 0x694F62, 0x3E3546, 0x2E222F),
        (0xC7DCD0, 0x9BABB2, 0x694F62, 0x3E3546),
        (0xFFFFFF, 0xC7DCD0, 0x7F708A, 0x694F62),
    };

    private static Color C(uint v) => Color.FromRgb((byte)(v >> 16), (byte)(v >> 8), (byte)v);

    /// <summary>Схемата на дреха: най-близкият основен цвят от примера (по Lab), ако е достатъчно близо.</summary>
    public static (Color Base, Color Shade, Color Top, Color Deep) Ramp(Color c)
    {
        var (l, a, b) = Lab(c);
        var best = RampTable[0];
        double bd = double.MaxValue;
        foreach (var r in RampTable)
        {
            var (rl, ra, rb) = Lab(C(r.Base));
            double d = (rl - l) * (rl - l) + (ra - a) * (ra - a) + (rb - b) * (rb - b);
            if (d < bd) { bd = d; best = r; }
        }
        // Цвят, който го няма в примера (червено, тъмносиньо…): същият вид схема от стъпалата на палитрата.
        if (bd > 100)
        {
            var own = Snap(c);
            var (dark, _) = Ladder(own);
            return (own, dark[0], dark[2], dark[3]);
        }
        return (C(best.Base), C(best.Shade), C(best.Top), C(best.Deep));
    }

    private static readonly Dictionary<uint, (Color[] Dark, Color[] Light)> Ladders = new();
    private static readonly Color Ink = Color.FromRgb(46, 34, 47);

    /// <summary>
    /// Стъпалата на цвета за сивите шаблони: 4 по-тъмни (сенки, последното – контурът) и
    /// 2 по-светли (отблясък, силен отблясък) – всяко от палитрата и всяко ясно различно от
    /// предишното (по-тъмно/по-светло), за да не се сливат нюансите на рисунката.
    /// </summary>
    public static (Color[] Dark, Color[] Light) Ladder(Color baseColor)
    {
        var b = Snap(baseColor);
        uint key = (uint)(b.R << 16 | b.G << 8 | b.B);
        lock (Ladders)
            if (Ladders.TryGetValue(key, out var hit)) return hit;
        Color Mix(Color a, Color c, double t) => Color.FromRgb((byte)(a.R + (c.R - a.R) * t), (byte)(a.G + (c.G - a.G) * t), (byte)(a.B + (c.B - a.B) * t));
        Color[] Steps(double[] ts, Color toward, bool darker)
        {
            var res = new Color[ts.Length];
            var prev = b;
            for (int i = 0; i < ts.Length; i++)
            {
                var target = Mix(b, toward, ts[i]);
                var (pl, _, _) = Lab(prev);
                var (l, a, bb) = Lab(target);
                Color best = prev;
                double bd = double.MaxValue;
                foreach (var p in Colors)
                {
                    if (darker ? p.L > pl - 4 : p.L < pl + 4) continue;
                    double d = (p.L - l) * (p.L - l) + (p.A - a) * (p.A - a) + (p.B - bb) * (p.B - bb);
                    if (d < bd) { bd = d; best = p.C; }
                }
                res[i] = prev = best;
            }
            return res;
        }
        var ladder = (Steps(new[] { 0.2, 0.38, 0.56, 0.78 }, Ink, true), Steps(new[] { 0.3, 0.55 }, Color.FromRgb(255, 255, 255), false));
        lock (Ladders) Ladders[key] = ladder;
        return ladder;
    }

    private static (double L, double A, double B) Lab(Color c)
    {
        static double Lin(byte v) { double x = v / 255.0; return x <= 0.04045 ? x / 12.92 : Math.Pow((x + 0.055) / 1.055, 2.4); }
        double r = Lin(c.R), g = Lin(c.G), b = Lin(c.B);
        double X = (r * 0.4124 + g * 0.3576 + b * 0.1805) / 0.95047;
        double Y = r * 0.2126 + g * 0.7152 + b * 0.0722;
        double Z = (r * 0.0193 + g * 0.1192 + b * 0.9505) / 1.08883;
        static double F(double t) => t > 0.008856 ? Math.Cbrt(t) : 7.787 * t + 16.0 / 116;
        double fx = F(X), fy = F(Y), fz = F(Z);
        return (116 * fy - 16, 500 * (fx - fy), 200 * (fy - fz));
    }
}
