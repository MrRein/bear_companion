using System;
using System.Collections.Generic;
using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Mecho;

/// <summary>
/// Пикселните ленти (ситост, енергия) и малките ленти на храната – рисувани пиксел по пиксел
/// като рисунката на Тут: обща черна рамка със заоблени ъгли, звената делят по една черта,
/// всяко звено има светъл горен ред, среден и тъмен долен; половинка – запълнена отляво.
///   Голямо звено – 4×4 вътре; малко (на храната) – 2×2, половинката е 1 пиксел широка.
/// Цветът на пълните звена – по нивото (1 – червено … 10 – зелено); празните – сиво-бежови.
/// </summary>
public static class PixelBar
{
    public readonly record struct Tone(Color Light, Color Mid, Color Dark);

    private static Color C(byte r, byte g, byte b) => Color.FromRgb(r, g, b);

    public static readonly Color Outline = C(46, 34, 47);
    public static readonly Tone Empty = new(C(255, 244, 230), C(255, 224, 184), C(171, 148, 122));   // като старите празни звена
    public static readonly Tone Good = new(C(178, 186, 144), C(145, 219, 105), C(35, 144, 99));
    public static readonly Tone Okay = new(C(255, 236, 183), C(251, 185, 84), C(230, 144, 78));
    public static readonly Tone Honey = new(C(255, 236, 183), C(251, 185, 84), C(162, 169, 71));
    public static readonly Tone Bad = new(C(252, 167, 144), C(179, 56, 49), C(158, 69, 57));

    /// <summary>Цветът на ниво 1–10: червено → жълто → зелено.</summary>
    public static Tone Level(int level)
    {
        double t = (Math.Clamp(level, 1, 10) - 1) / 9.0;
        var (a, b, k) = t < 0.5 ? (Bad, Okay, t * 2) : (Okay, Good, (t - 0.5) * 2);
        Color L(Color x, Color y) => Color.FromRgb((byte)Math.Round(x.R + (y.R - x.R) * k), (byte)Math.Round(x.G + (y.G - x.G) * k), (byte)Math.Round(x.B + (y.B - x.B) * k));
        return new Tone(L(a.Light, b.Light), L(a.Mid, b.Mid), L(a.Dark, b.Dark));
    }

    private static readonly Dictionary<string, BitmapSource> Cache = new();

    /// <summary>
    /// Голяма лента: cells звена, halves – колко половинки са пълни (0…2·cells). Пълните – в тона fill,
    /// останалите – празни.
    /// </summary>
    public static BitmapSource Big(int halves, int cells, Tone fill) => RenderFramed(halves, cells, fill.Mid);

    /// <summary>Кафявата рамка и преградите (стилът от рисунката на Тут).</summary>
    public static readonly Color Wood = C(158, 69, 57);

    /// <summary>Тонът на звено от основен цвят (както на рисунката: светла ивица, основа, сянка, по-светъл ръб отдолу).</summary>
    private static (Color Base, Color Hi, Color Shade, Color Rim) Shades(Color c) =>
        (c, Hsl(c, 14, 0.22, -0.09), Hsl(c, -9, -0.07, 0), Hsl(c, -7, 0.02, 0));

    /// <summary>Отмества цвета в HSL: оттенък (градуси), светлина и наситеност (−1…1).</summary>
    private static Color Hsl(Color c, double dh, double dl, double ds)
    {
        double r = c.R / 255.0, g = c.G / 255.0, b = c.B / 255.0;
        double max = Math.Max(r, Math.Max(g, b)), min = Math.Min(r, Math.Min(g, b)), l = (max + min) / 2, h = 0, sat = 0;
        if (max != min)
        {
            double d = max - min;
            sat = l > 0.5 ? d / (2 - max - min) : d / (max + min);
            h = max == r ? (g - b) / d + (g < b ? 6 : 0) : max == g ? (b - r) / d + 2 : (r - g) / d + 4;
            h /= 6;
        }
        h = ((h + dh / 360) % 1 + 1) % 1;
        l = Math.Clamp(l + dl, 0, 1);
        sat = Math.Clamp(sat + ds, 0, 1);
        double Hue(double p, double q, double t)
        {
            t = (t % 1 + 1) % 1;
            return t < 1 / 6.0 ? p + (q - p) * 6 * t : t < 0.5 ? q : t < 2 / 3.0 ? p + (q - p) * (2 / 3.0 - t) * 6 : p;
        }
        double q2 = l < 0.5 ? l * (1 + sat) : l + sat - l * sat, p2 = 2 * l - q2;
        return sat == 0 ? Color.FromRgb((byte)(l * 255), (byte)(l * 255), (byte)(l * 255))
            : Color.FromRgb((byte)Math.Round(Hue(p2, q2, h + 1 / 3.0) * 255), (byte)Math.Round(Hue(p2, q2, h) * 255), (byte)Math.Round(Hue(p2, q2, h - 1 / 3.0) * 255));
    }

    /// <summary>
    /// Голямата лента в рамка: кафява рамка и прегради, звено 4×7 вътре – ред 1 основа, ред 2 светла
    /// ивица, редове 3–4 основа, 5–6 сянка, 7 по-светъл ръб. Празните – бежови в същия ред.
    /// Половинка – лявата половина на звеното.
    /// </summary>
    private static BitmapSource RenderFramed(int halves, int cells, Color baseColor)
    {
        cells = Math.Max(1, cells);
        halves = Math.Clamp(halves, 0, cells * 2);
        string key = $"framed|{halves}|{cells}|{baseColor}";
        if (Cache.TryGetValue(key, out var hit)) return hit;
        const int inner = 4, rows = 7;
        int w = 1 + cells * (inner + 1), h = rows + 2;
        var full = Shades(baseColor);
        var empty = (Base: C(255, 224, 184), Hi: C(255, 244, 230), Shade: C(171, 148, 122), Rim: C(178, 186, 144));
        var bytes = new byte[w * h * 4];
        void Put(int x, int y, Color c) { int o = (y * w + x) * 4; bytes[o] = c.B; bytes[o + 1] = c.G; bytes[o + 2] = c.R; bytes[o + 3] = 255; }
        for (int x = 0; x < w; x++) for (int y = 0; y < h; y++) Put(x, y, Wood);
        for (int i = 0; i < cells; i++)
        {
            int filledCols = halves >= (i + 1) * 2 ? inner : halves == i * 2 + 1 ? inner / 2 : 0;
            for (int dx = 0; dx < inner; dx++)
            {
                var t = dx < filledCols ? full : empty;
                for (int dy = 0; dy < rows; dy++)
                    Put(1 + i * (inner + 1) + dx, 1 + dy, dy == 1 ? t.Hi : dy <= 3 ? t.Base : dy <= 5 ? t.Shade : t.Rim);
            }
        }
        var bmp = BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgra32, null, bytes, w * 4);
        bmp.Freeze();
        return Cache[key] = bmp;
    }


    /// <summary>Малка лента (на храната): само пълните звена; половинката – тясно звено (1 пиксел).</summary>
    public static BitmapSource Small(int halves, Tone fill) => Render(halves, (halves + 1) / 2, fill, small: true);

    private static BitmapSource Render(int halves, int cells, Tone fill, bool small)
    {
        cells = Math.Max(1, cells);
        halves = Math.Clamp(halves, 0, cells * 2);
        string key = $"{small}|{halves}|{cells}|{fill.Light}{fill.Mid}{fill.Dark}";
        if (Cache.TryGetValue(key, out var hit)) return hit;

        int inner = small ? 2 : 4, h = small ? 4 : 6;
        // Ширини на звената (малката половинка – 1 пиксел).
        var widths = new int[cells];
        for (int i = 0; i < cells; i++) widths[i] = small && halves == i * 2 + 1 ? 1 : inner;
        int w = 1;
        foreach (int cw in widths) w += cw + 1;
        // Голямата има отдолу мека сянка (ред с полупрозрачно тъмно).
        int shadow = small ? 0 : 1;
        var px = new Color?[w, h + shadow];
        // Рамка и прегради.
        for (int x = 0; x < w; x++) { px[x, 0] = Outline; px[x, h - 1] = Outline; }
        int cx = 0;
        for (int i = 0; i <= cells; i++)
        {
            for (int y = 0; y < h; y++) px[cx, y] = Outline;
            if (i < cells) cx += widths[i] + 1;
        }
        // Бледият тон (започнато звено – половинка на голямата лента).
        static Color Mix(Color a, Color b, double k) => Color.FromRgb((byte)(a.R + (b.R - a.R) * k), (byte)(a.G + (b.G - a.G) * k), (byte)(a.B + (b.B - a.B) * k));
        var pale = new Tone(Mix(fill.Light, Empty.Light, 0.5), Mix(fill.Mid, Empty.Mid, 0.5), Mix(fill.Dark, Empty.Dark, 0.5));
        var shine = Mix(fill.Light, Colors.White, 0.6);
        // Звената.
        cx = 1;
        int rows = h - 2;
        for (int i = 0; i < cells; i++)
        {
            int cw = widths[i];
            bool whole = halves >= (i + 1) * 2, half = halves == i * 2 + 1;
            for (int dx = 0; dx < cw; dx++)
                for (int dy = 0; dy < rows; dy++)
                {
                    Color c;
                    if (whole || (half && small))
                    {
                        c = dy == 0 ? fill.Light : small || dy < rows - 1 ? fill.Mid : fill.Dark;
                        if (!small && dy == 0 && dx == 0) c = shine;   // отблясък в горния ляв ъгъл
                    }
                    else if (half)
                        c = dy == 0 ? pale.Light : dy < rows - 1 ? pale.Mid : pale.Dark;
                    else
                        // Празно – „хлътнало“: тъмно горе, светло долу.
                        c = dy == 0 ? Empty.Dark : dy < rows - 1 ? Empty.Mid : Empty.Light;
                    px[cx + dx, 1 + dy] = c;
                }
            cx += cw + 1;
        }
        // Заоблени ъгли: ъгловите пиксели – прозрачни (малката на храната – само отдясно).
        px[w - 1, 0] = px[w - 1, h - 1] = null;
        if (!small) px[0, 0] = px[0, h - 1] = null;
        var shadowColor = Color.FromArgb(70, 40, 25, 15);
        if (shadow > 0) for (int x = 2; x < w - 1; x++) px[x, h] = shadowColor;
        h += shadow;

        var bytes = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                if (px[x, y] is not { } c) continue;
                int o = (y * w + x) * 4;
                bytes[o] = c.B; bytes[o + 1] = c.G; bytes[o + 2] = c.R; bytes[o + 3] = c.A;
            }
        var bmp = BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgra32, null, bytes, w * 4);
        bmp.Freeze();
        return Cache[key] = bmp;
    }

    /// <summary>Мъничък пикселен „+“ (зелен) или „−“ (червен).</summary>
    public static BitmapSource Sign(bool minus)
    {
        string key = "sign|" + minus;
        if (Cache.TryGetValue(key, out var hit)) return hit;
        // Мъничък: 3×3 „+“ и 3×1 „−“, без контур (тъмният тон – да се вижда).
        string[] rows = minus
            ? new[] { "ggg" }
            : new[] { ".g.", "ggg", ".g." };
        var tone = minus ? Bad.Dark : Good.Dark;
        int w = rows[0].Length, h = rows.Length;
        var bytes = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                char ch = rows[y][x];
                if (ch == '.') continue;
                var c = ch == '#' ? Outline : tone;
                int o = (y * w + x) * 4;
                bytes[o] = c.B; bytes[o + 1] = c.G; bytes[o + 2] = c.R; bytes[o + 3] = 255;
            }
        var bmp = BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgra32, null, bytes, w * 4);
        bmp.Freeze();
        return Cache[key] = bmp;
    }

    // ───────────── Дизайнът на Тут (ноември): едноцветни звена в дървена рамка ─────────────

    /// <summary>Цветовете на пълно звено по броя звена (1 – червено … 10 – зелено): основа, светла ивица, сянка.</summary>
    private static readonly (Color Base, Color Light, Color Dark)[] Levels =
    {
        (C(251, 107, 29), C(253, 203, 176), C(234, 79, 54)),      // 1
        (C(251, 107, 29), C(253, 203, 176), C(234, 79, 54)),     // 2
        (C(247, 150, 23), C(255, 224, 184), C(230, 144, 78)),  // 3
        (C(247, 150, 23), C(255, 224, 184), C(230, 144, 78)),  // 4
        (C(249, 194, 43), C(255, 236, 183), C(251, 185, 84)),  // 5
        (C(249, 194, 43), C(255, 236, 183), C(251, 185, 84)),  // 6
        (C(213, 224, 75), C(255, 236, 183), C(162, 169, 71)),  // 7
        (C(213, 224, 75), C(255, 236, 183), C(162, 169, 71)),  // 8
        (C(213, 224, 75), C(255, 236, 183), C(145, 219, 105)),  // 9
        (C(213, 224, 75), C(255, 236, 183), C(145, 219, 105)),  // 10
    };

    private static readonly Color Ink = C(46, 34, 47), WoodTop = C(226, 159, 113), WoodSide = C(207, 128, 104),
        WoodLow = C(76, 62, 36), WoodBottom = C(150, 108, 108), Warn = C(234, 79, 54);
    // Празно звено – отгоре надолу.
    private static readonly Color[] EmptyRows = { C(255, 224, 184), C(255, 244, 230), C(226, 237, 231), C(255, 244, 230), C(253, 203, 176) };

    /// <summary>
    /// Лентата (ситост, енергия, страници): filled от cells звена, всички в цвета на level (1–10).
    /// warn – червена рамка отвън (гладен). Мястото за рамката е запазено винаги (размерът не скача).
    /// </summary>
    public static BitmapSource Bar(int filled, int cells, int level, bool warn)
    {
        cells = Math.Max(1, cells);
        filled = Math.Clamp(filled, 0, cells);
        level = Math.Clamp(level, 1, 10);
        string key = $"bar|{filled}|{cells}|{level}|{warn}";
        if (Cache.TryGetValue(key, out var hit)) return hit;
        if (BarArt() is { } art) return Cache[key] = FromArt(art, filled, cells);
        // Рамката: 1 (контур) + 1 (дърво) + звената (по 5: 4 вътре + обща черта) + 1 черта + 1 дърво + 1 контур.
        int iw = 3 + cells * 5 + 1 + 1, ih = 12;          // вътрешната част (без червената рамка)
        int w = iw + 2, h = ih + 2;                        // +1 отвсякъде за червената рамка
        var px = new Color?[w, h];
        void P(int x, int y, Color c) => px[x + 1, y + 1] = c;
        // Червената рамка (заоблена).
        if (warn)
        {
            for (int x = 1; x < w - 1; x++) { px[x, 0] = Warn; px[x, h - 1] = Warn; }
            for (int y = 1; y < h - 1; y++) { px[0, y] = Warn; px[w - 1, y] = Warn; }
        }
        // Контур и дърво.
        for (int x = 1; x < iw - 1; x++) { P(x, 0, Ink); P(x, ih - 1, Ink); }
        for (int y = 1; y < ih - 1; y++) { P(0, y, Ink); P(iw - 1, y, Ink); }
        for (int x = 1; x < iw - 1; x++)
            for (int y = 1; y < ih - 1; y++)
                P(x, y, y == 1 ? WoodTop : y == ih - 3 ? WoodLow : y == ih - 2 ? WoodBottom : WoodSide);
        P(1, ih - 3, WoodBottom); P(iw - 2, ih - 3, WoodBottom);
        P(1, 2, WoodTop); P(iw - 2, 2, WoodTop);
        // Звената: обща черна рамка, между тях черти; ъглите на всяко звено – дърво (заоблени).
        int x0 = 2, y0 = 2, cw = 4, rows = 5;
        int right = x0 + cells * (cw + 1);
        for (int x = x0; x <= right; x++) { P(x, y0, Ink); P(x, y0 + rows + 1, Ink); }
        for (int i = 0; i <= cells; i++)
        {
            int cx = x0 + i * (cw + 1);
            for (int y = y0 + 1; y <= y0 + rows; y++) P(cx, y, Ink);
            P(cx, y0, WoodSide); P(cx, y0 + rows + 1, WoodSide);
        }
        var lv = Levels[level - 1];
        for (int i = 0; i < cells; i++)
        {
            bool full = i < filled;
            for (int dx = 0; dx < cw; dx++)
                for (int dy = 0; dy < rows; dy++)
                {
                    var c = full ? (dy == 1 ? lv.Light : dy >= 3 ? lv.Dark : lv.Base) : EmptyRows[dy];
                    P(x0 + 1 + i * (cw + 1) + dx, y0 + 1 + dy, c);
                }
        }
        return Cache[key] = Bitmap(px, w, h);
    }

    /// <summary>
    /// Малки звена на храната (рисунката на Тут): свързани звенца 2×3 с обща черта между тях,
    /// контур отгоре/отдолу само над звената (ъглите – празни) – зелени (дава) или червени (взима).
    /// </summary>
    public static BitmapSource Mini(int cells, bool minus)
    {
        cells = Math.Clamp(cells, 1, 10);
        string key = $"mini2|{cells}|{minus}";
        if (Cache.TryGetValue(key, out var hit)) return hit;
        if (MiniArt(cells, minus) is { } art) return Cache[key] = art;
        var lv = Levels[minus ? 0 : 9];
        int w = 1 + cells * 3, h = 5;
        var px = new Color?[w, h];
        for (int i = 0; i <= cells; i++)
            for (int y = 1; y <= 3; y++) px[i * 3, y] = Ink;
        for (int i = 0; i < cells; i++)
            for (int dx = 1; dx <= 2; dx++)
            {
                int x = i * 3 + dx;
                px[x, 0] = Ink; px[x, 4] = Ink;
                px[x, 1] = lv.Light; px[x, 2] = lv.Base; px[x, 3] = lv.Dark;
            }
        return Cache[key] = Bitmap(px, w, h);
    }

    /// <summary>
    /// Звената от картинка (gain.png): горе – плюс, звено, две звена; долу – минус, звено, две звена.
    /// Знакът отпред, после звеното толкова пъти, колкото трябва (съседните делят една колона).
    /// </summary>
    private static BitmapSource? MiniArt(int cells, bool minus)
    {
        if (UiSkin.Sheet("gain") is not { Frames.Count: >= 6 } sheet) return null;
        var sign = sheet.Frames[minus ? 3 : 0];
        var cell = sheet.Frames[minus ? 4 : 1];
        int step = Math.Max(1, cell.Width - 1);
        int h = Math.Max(sign.Height, cell.Height);
        int w = sign.Width + 1 + step * cells + 1;
        int stride = w * 4;
        var px = new byte[h * stride];
        void Blit(System.Windows.Int32Rect r, int dx)
        {
            int dy = (h - r.Height) / 2;
            for (int y = 0; y < r.Height; y++)
                for (int x = 0; x < r.Width; x++)
                {
                    int s = (r.Y + y) * sheet.Stride + (r.X + x) * 4;
                    if (sheet.Px[s + 3] == 0) continue;
                    Array.Copy(sheet.Px, s, px, (dy + y) * stride + (dx + x) * 4, 4);
                }
        }
        Blit(sign, 0);
        for (int i = 0; i < cells; i++) Blit(cell, sign.Width + 1 + i * step);
        var bmp = BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgra32, null, px, stride);
        bmp.Freeze();
        return bmp;
    }

    // ── Лентата от картинка: assets/ui/menu/default/bar.png ──
    // Лист с готови ленти една под друга (разделени с прозрачни редове): най-горе – пълната,
    // най-долу – празната. Колкото ленти има в листа, толкова стъпки (11 – от 10 до 0 звена).
    // Цветовете са от самата рисунка (зелено → червено), нищо не се оцветява.

    private static BitmapSource[]? _barFrames;
    private static bool _barTried;

    private static BitmapSource[]? BarArt()
    {
        if (_barTried) return _barFrames;
        _barTried = true;
        try
        {
            string path = Path.Combine(AppContext.BaseDirectory, "assets", "ui", "menu", "default", "bar.png");
            if (!File.Exists(path)) return null;
            var dec = BitmapDecoder.Create(new Uri(path), BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
            var f = new FormatConvertedBitmap(dec.Frames[0], PixelFormats.Bgra32, null, 0);
            int w = f.PixelWidth, h = f.PixelHeight;
            var b = new byte[w * h * 4];
            f.CopyPixels(b, w * 4, 0);
            bool Empty(int y) { for (int x = 0; x < w; x++) if (b[(y * w + x) * 4 + 3] > 0) return false; return true; }
            var frames = new List<BitmapSource>();
            for (int y = 0; y < h;)
            {
                if (Empty(y)) { y++; continue; }
                int y0 = y;
                while (y < h && !Empty(y)) y++;
                var crop = new CroppedBitmap(f, new System.Windows.Int32Rect(0, y0, w, y - y0));
                crop.Freeze();
                frames.Add(crop);
            }
            if (frames.Count >= 2) _barFrames = frames.ToArray();
        }
        catch (Exception)
        {
            _barFrames = null;
        }
        return _barFrames;
    }

    /// <summary>Лентата от листа: filled от cells звена → най-близката стъпка в листа.</summary>
    private static BitmapSource FromArt(BitmapSource[] frames, int filled, int cells)
    {
        int steps = frames.Length - 1;
        int i = (int)Math.Round((double)filled / cells * steps);
        if (filled > 0 && i == 0) i = 1;   // нещичко има – поне едно звено
        return frames[steps - Math.Clamp(i, 0, steps)];
    }

    /// <summary>
    /// Малката лента на проекта от листа progress_bar.png (рисувана на ръка): първият кадър – пълна,
    /// последният – празна. Лента на клетки (progress_bar_5_segments – рецептите) – кадърът по frac, в истинския си размер.
    /// Иначе се разтяга до width пиксела (крайщата по 2 пиксела остават), а
    /// пълното е отляво – колкото frac. Null, ако листа го няма.
    /// </summary>
    public static BitmapSource? Progress(int width, double frac, string name = "progress_bar")
    {
        if (UiSkin.Sheet(name) is not { Frames.Count: >= 2 } sheet) return null;
        var (src, stride, frames) = sheet;
        // Лента от клетки (кадър за всяко пълнене: първият – пълна, последният – празна):
        // не се разтяга – взима се кадърът, който е най-близо до frac.
        if (name != "progress_bar" && frames.Count > 2)
        {
            int steps = frames.Count - 1;
            int k = (int)Math.Round(Math.Clamp(frac, 0, 1) * steps);
            if (frac > 0 && k == 0) k = 1;
            if (frac < 1 && k == steps) k = steps - 1;
            var fr = frames[steps - k];
            var cell = new byte[fr.Width * fr.Height * 4];
            for (int y = 0; y < fr.Height; y++)
                Array.Copy(src, (fr.Y + y) * stride + fr.X * 4, cell, y * fr.Width * 4, fr.Width * 4);
            var seg = BitmapSource.Create(fr.Width, fr.Height, 96, 96, PixelFormats.Bgra32, null, cell, fr.Width * 4);
            seg.Freeze();
            return seg;
        }
        System.Windows.Int32Rect full = frames[0], empty = frames[^1];
        int fw = Math.Min(full.Width, empty.Width), h = Math.Min(full.Height, empty.Height);
        const int edge = 2;
        int w = Math.Max(width, 2 * edge + 1), inner = w - 2 * edge;
        int filled = (int)Math.Round(Math.Clamp(frac, 0, 1) * inner);
        if (frac > 0 && filled == 0) filled = 1;
        var px = new byte[w * h * 4];
        for (int x = 0; x < w; x++)
        {
            int col = x < edge ? x : x >= w - edge ? fw - (w - x) : edge;
            var f = x >= edge && x < w - edge && x - edge >= filled ? empty : full;
            for (int y = 0; y < h; y++)
                Array.Copy(src, (f.Y + y) * stride + (f.X + col) * 4, px, (y * w + x) * 4, 4);
        }
        var bmp = BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgra32, null, px, w * 4);
        bmp.Freeze();
        return bmp;
    }

    private static BitmapSource Bitmap(Color?[,] px, int w, int h)
    {
        var bytes = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                if (px[x, y] is not { } c) continue;
                int o = (y * w + x) * 4;
                bytes[o] = c.B; bytes[o + 1] = c.G; bytes[o + 2] = c.R; bytes[o + 3] = 255;
            }
        var bmp = BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgra32, null, bytes, w * 4);
        bmp.Freeze();
        return bmp;
    }
}
