using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Mecho;

/// <summary>
/// Менюто от елементи-картинки, по един файл на елемент: assets/ui/menu/<комплект>/<елемент>.png
/// (комплектът по подразбиране е default; после christmas и др.). Рамката, хартията, табовете,
/// бутоните, деленцата, плочките… Тут може да ги прерисува (tools/menu_sheet.py ги събира в
/// един лист за рисуване и го реже обратно). Всеки елемент се реже на 9 части (menu.json →
/// slice): ъглите стоят както са, ръбовете и средата се повтарят – пикселите остават цели и
/// колкото на храната (Ui.P). pad е откъде започва съдържанието.
///
/// Слага се с UiSkin.Set(рамка, "button"); състоянието (посочено, натиснато…) – с SetState
/// („button“ + „_hover“ → button_hover; ако го няма – button). Елементите са в цветовете на
/// класическия скин; другите скинове ги преоцветяват (Recolor), без тези с "recolor": false
/// (деленцата за ситост/енергия). Фонът на рамката е отделен нарисуван файл за всеки цвят на
/// менюто: frame_<скин>.png (menu.json → file).
/// </summary>
public static class UiSkin
{
    private sealed record Def(int L, int T, int R, int B, int PL, int PT, int PR, int PB, bool Recolor, string? File);

    public static readonly DependencyProperty SpriteProperty = DependencyProperty.RegisterAttached(
        "Sprite", typeof(string), typeof(UiSkin), new PropertyMetadata(null, (d, _) => Changed(d)));

    public static readonly DependencyProperty StateProperty = DependencyProperty.RegisterAttached(
        "State", typeof(string), typeof(UiSkin), new PropertyMetadata(null, (d, _) => Changed(d)));

    // За XAML (шаблона на плъзгача).
    public static void SetSprite(DependencyObject d, string? sprite) => d.SetValue(SpriteProperty, sprite);
    public static string? GetSprite(DependencyObject d) => (string?)d.GetValue(SpriteProperty);

    public static void Set(DependencyObject d, string? sprite) => d.SetValue(SpriteProperty, sprite);
    public static string? Get(DependencyObject d) => (string?)d.GetValue(SpriteProperty);
    public static void SetState(DependencyObject d, string? state) => d.SetValue(StateProperty, state);
    public static string? GetState(DependencyObject d) => (string?)d.GetValue(StateProperty);

    private static Dictionary<string, Def>? _defs;
    private static readonly Dictionary<string, BitmapSource?> Images = new();
    private static readonly Dictionary<(string, int, int, int, int), ImageBrush> Parts = new();
    private static readonly ConditionalWeakTable<Border, StrongBox<Thickness>> BasePadding = new();
    private static readonly List<WeakReference<Border>> Skinned = new();
    private static UiTheme _theme = UiThemes.All[0];

    /// <summary>Комплектът елементи (папка в assets/ui/menu); липсващите се взимат от default.</summary>
    public static string Kit { get; set; } = "default";

    private static string KitDir(string kit) => Path.Combine(AppContext.BaseDirectory, "assets", "ui", "menu", kit);

    private static Dictionary<string, Def> Defs
    {
        get
        {
            if (_defs != null) return _defs;
            _defs = new Dictionary<string, Def>();
            try
            {
                string json = Path.Combine(KitDir(Kit), "menu.json");
                if (!File.Exists(json)) json = Path.Combine(KitDir("default"), "menu.json");
                using var doc = JsonDocument.Parse(File.ReadAllText(json));
                foreach (var p in doc.RootElement.EnumerateObject())
                {
                    int[] Ints(string key) => p.Value.GetProperty(key).EnumerateArray().Select(e => e.GetInt32()).ToArray();
                    var s = Ints("slice");
                    var pad = Ints("pad");
                    bool recolor = !(p.Value.TryGetProperty("recolor", out var rc) && rc.ValueKind == JsonValueKind.False);
                    string? file = p.Value.TryGetProperty("file", out var f) ? f.GetString() : null;
                    _defs[p.Name] = new Def(s[0], s[1], s[2], s[3], pad[0], pad[1], pad[2], pad[3], recolor, file);
                }
            }
            catch (Exception)
            {
                // Без спрайтове менюто си остава с нарисуваните от кода рамки.
            }
            return _defs;
        }
    }

    /// <summary>Има ли такъв спрайт (или по-общ: „button_honey_hover“ → „button_honey“ → „button“).</summary>
    private static string? Resolve(string name)
    {
        for (string n = name; ; )
        {
            if (Defs.ContainsKey(n)) return n;
            int cut = n.LastIndexOf('_');
            if (cut <= 0) return null;
            n = n[..cut];
        }
    }

    /// <summary>Има ли такъв спрайт.</summary>
    public static bool Has(string name) => Defs.ContainsKey(name);

    /// <summary>Пунктир, повторен по хоризонтала (чертата под заглавията).</summary>
    public static Brush? Line(string name)
    {
        var img = Image(name);
        if (img == null) return null;
        double p = Ui.P;
        var brush = new ImageBrush(img)
        {
            TileMode = TileMode.Tile,
            ViewportUnits = BrushMappingMode.Absolute,
            Viewport = new Rect(0, 0, img.PixelWidth * p, img.PixelHeight * p),
            Stretch = Stretch.Fill,
        };
        RenderOptions.SetBitmapScalingMode(brush, BitmapScalingMode.NearestNeighbor);
        brush.Freeze();
        return brush;
    }

    /// <summary>Вика се, когато се смени скинът на менюто: преоцветява всичко.</summary>
    public static void UseTheme(UiTheme theme)
    {
        _theme = theme;
        Images.Clear();
        TintCache.Clear();
        SquareCache.Clear();
        Parts.Clear();
        Composed.Clear();
        PartPixels.Clear();
        foreach (var w in Skinned.ToArray())
        {
            if (w.TryGetTarget(out var b)) Render(b);
            else Skinned.Remove(w);
        }
    }

    private static void Changed(DependencyObject d)
    {
        if (d is not Border b) return;
        if (!BasePadding.TryGetValue(b, out _))
        {
            BasePadding.Add(b, new StrongBox<Thickness>(b.Padding));
            b.SizeChanged += (_, _) => Render(b);
            Skinned.Add(new WeakReference<Border>(b));
            RenderOptions.SetBitmapScalingMode(b, BitmapScalingMode.NearestNeighbor);
        }
        Render(b);
    }

    private static void Render(Border b)
    {
        string? sprite = Get(b);
        if (sprite == null) return;
        string? state = GetState(b);
        string? name = Resolve(state == null ? sprite : sprite + "_" + state);   // може да стане рисувана рамка (FrameFor)
        if (name == null || Image(name) is not { } img) return;
        Used.Add(name);
        // Сивите шаблони: черното – цветът на контура, бялото – на фона.
        string key = name;
        if (Autos.TryGetValue(b, out var a) && a.On)
        {
            Color line = ColorOf(a.Line), fill = ColorOf(a.Fill);
            bool tiny = Math.Min(b.ActualWidth, b.ActualHeight) < 8 * Ui.P;
            // Рисуваните рамки (wood, ink, honey…) – по контура и фона; иначе – оцветеният шаблон.
            if (!tiny && name is "box" or "box_left" && FrameFor(line, fill) is { } frame && Image(frame) is { } framed)
            {
                name = key = frame;
                img = framed;
                Used.Add(frame);
            }
            else
            {
                // Малките (квадратчето за отметка) и незаоблените в кода – с прави ъгли.
                bool square = MaxRadius(a.Radius) == 0 || tiny;
                if (square) img = Squared(name, img);
                img = Tinted(name + (square ? "#sq" : ""), img, line, fill);
                key = $"{name}|{square}|{line}|{fill}";
            }
        }
        var def = Defs[name];
        double p = Ui.P;
        // Собствените промени не се броят за „кодът смени рамката“ (виж Touched).
        bool busy = _busy;
        _busy = true;
        try
        {
            b.BorderBrush = null;
            b.BorderThickness = new Thickness(0);
            b.CornerRadius = new CornerRadius(0);
            var pad = BasePadding.TryGetValue(b, out var box) ? box.Value : new Thickness();
            b.Padding = new Thickness(pad.Left + def.PL * p, pad.Top + def.PT * p, pad.Right + def.PR * p, pad.Bottom + def.PB * p);
            double w = b.ActualWidth, h = b.ActualHeight;
            if (w <= 0 || h <= 0) return;
            b.Background = NineSlice(key, img, def, w, h, p);
        }
        finally
        {
            _busy = busy;
        }
    }

    private static Color ColorOf(Brush? brush) => brush is SolidColorBrush c ? c.Color : Colors.Transparent;

    /// <summary>Картинка от менюто (опашката на балончето, кръговата диаграма…), в цветовете на скина.</summary>
    public static BitmapSource? Picture(string name) => Image(name);

    /// <summary>
    /// Лист с няколко кадъра (поничката, малката лента): пикселите (Bgra32) и кадрите поред –
    /// по редове, отляво надясно. Кадрите се делят с прозрачни редове и колони.
    /// </summary>
    public static (byte[] Px, int Stride, List<Int32Rect> Frames)? Sheet(string name)
    {
        if (Image(name) is not { } img) return null;
        var conv = new FormatConvertedBitmap(img, PixelFormats.Bgra32, null, 0);
        int w = conv.PixelWidth, h = conv.PixelHeight, stride = w * 4;
        var px = new byte[h * stride];
        conv.CopyPixels(px, stride, 0);
        bool On(int x, int y) => px[y * stride + x * 4 + 3] > 0;
        static List<(int A, int B)> Runs(IEnumerable<int> v)
        {
            var runs = new List<(int, int)>();
            int start = -2, prev = -2;
            foreach (int i in v)
            {
                if (i != prev + 1) { if (start >= 0) runs.Add((start, prev)); start = i; }
                prev = i;
            }
            if (start >= 0) runs.Add((start, prev));
            return runs;
        }
        var frames = new List<Int32Rect>();
        foreach (var (y0, y1) in Runs(Enumerable.Range(0, h).Where(y => Enumerable.Range(0, w).Any(x => On(x, y)))))
            foreach (var (x0, x1) in Runs(Enumerable.Range(0, w).Where(x => Enumerable.Range(y0, y1 - y0 + 1).Any(y => On(x, y)))))
                frames.Add(new Int32Rect(x0, y0, x1 - x0 + 1, y1 - y0 + 1));
        return (px, stride, frames);
    }

    /// <summary>
    /// Коя рисувана рамка отговаря на кутия от кода (по цветовете на сложения скин):
    ///   дърво + светла хартия → wood, + тъмна хартия → wood_dark, + прозрачно → wood_clear;
    ///   мастило + хартия → ink, + мед → ink_honey; мед + крем → honey.
    /// Посочването (Hover) – медната рамка. Другите цветове остават с оцветения шаблон.
    /// </summary>
    internal static string? FrameFor(Color line, Color fill)
    {
        var t = _theme;
        static bool Is(Color a, params Color[] any) => any.Any(c => c.R == a.R && c.G == a.G && c.B == a.B);
        bool clear = fill.A == 0, light = !clear && Is(fill, t.Paper, t.Cream, t.Tile);
        if (line.A == 0) return null;
        if (Is(line, t.WoodDark, t.Wood, t.WoodLight))
            return clear ? "wood_clear" : light ? "wood" : Is(fill, t.PaperDark, t.TileArt) ? "wood_dark" : Is(fill, t.Hover) ? "honey" : null;
        if (Is(line, t.Ink))
            return clear ? null : Is(fill, t.Honey, t.Hover) ? "ink_honey" : light || Is(fill, t.PaperDark, t.TileArt) ? "ink" : null;
        if (Is(line, t.Honey))
            return light || Is(fill, t.Hover) ? "honey" : null;
        return null;
    }

    // ── Кутиите, нарисувани от кода ──
    // Всяка рамка с плътен контур и фон става сив шаблон (box.png, box_left.png, stripe.png, fill.png),
    // оцветен в нейните цветове: черното – контурът, бялото – фонът (сивото помежду – смесено).
    // Така няколко файла дават формата на всички кутии, а цветовете си идват от кода и скина.
    // Фонът, контурът и дебелината се следят: щом кодът ги смени (посочване, избрано…), картинката
    // се пречертава; ако рамката вече не подхожда (пунктир, текстура), се връща към нарисуваната от кода.

    private sealed class Auto
    {
        public Brush? Line;
        public Thickness Thick;
        public Thickness Pad;
        public CornerRadius Radius;
        public Brush? Fill;
        public bool On;
        public bool Pending;
    }

    private static readonly ConditionalWeakTable<Border, Auto> Autos = new();

    /// <summary>Кои спрайтове са се показвали (за самопроверката).</summary>
    internal static readonly HashSet<string> Used = new();

    /// <summary>Колко пъти рамка е станала спрайт (за самопроверката).</summary>
    internal static int AutoCount { get; private set; }
    private static bool _busy;

    private static readonly DependencyPropertyDescriptor BgDesc = DependencyPropertyDescriptor.FromProperty(Border.BackgroundProperty, typeof(Border));
    private static readonly DependencyPropertyDescriptor LineDesc = DependencyPropertyDescriptor.FromProperty(Border.BorderBrushProperty, typeof(Border));
    private static readonly DependencyPropertyDescriptor ThickDesc = DependencyPropertyDescriptor.FromProperty(Border.BorderThicknessProperty, typeof(Border));

    private static double MaxRadius(CornerRadius r) => Math.Max(Math.Max(r.TopLeft, r.TopRight), Math.Max(r.BottomLeft, r.BottomRight));

    /// <summary>Кой шаблон подхожда на рамката (или null – остава нарисувана от кода).</summary>
    private static string? AutoName(Brush? line, Thickness t, Brush? fill, CornerRadius r)
    {
        // Без фон рамката не се хваща с мишката; като картинка би се хващала – остава си.
        if (fill is not SolidColorBrush f) return null;
        bool hasLine = line is SolidColorBrush { Color.A: > 0 } && t.Left + t.Top + t.Right + t.Bottom > 0;
        if (!hasLine)
        {
            if (line != null && line is not SolidColorBrush) return null;   // пунктир и др.
            // Само фон: заобленото става на стъпала (правоъгълното си е пикселно).
            return f.Color.A > 0 && MaxRadius(r) > 0 ? "fill" : null;
        }
        double max = 2 * Ui.P + 0.5;
        if (t.Left == t.Top && t.Top == t.Right && t.Right == t.Bottom && t.Left <= max) return "box";
        if (t.Top == t.Right && t.Right == t.Bottom && t.Left > t.Top && t.Left <= max) return t.Top == 0 ? "stripe" : "box_left";
        return null;
    }

    /// <summary>Защо рамката (не) е спрайт – за самопроверката.</summary>
    internal static string Why(Border b)
    {
        if (Autos.TryGetValue(b, out var a)) return a.On ? "спрайт" : "не подхожда (" + Named(b.BorderBrush) + " / " + Named(b.Background) + ")";
        if (Get(b) != null) return "свой спрайт";
        if (b.TemplatedParent != null) return "шаблон";
        if (AutoName(b.BorderBrush, b.BorderThickness, b.Background, b.CornerRadius) == null) return "не подхожда (" + Named(b.BorderBrush) + " / " + Named(b.Background) + ")";
        return b.IsLoaded ? "пропусната (Loaded)" : "не е заредена";
    }

    /// <summary>Шаблонът и цветовете на кутия от кода (за самопроверката), или null.</summary>
    internal static (string Name, Color Line, Color Fill)? AutoLook(Border b)
    {
        if (!Autos.TryGetValue(b, out var a) || !a.On) return null;
        var name = AutoName(a.Line, a.Thick, a.Fill, a.Radius);
        return name == null ? null : (name, ColorOf(a.Line), ColorOf(a.Fill));
    }

    private static string Named(Brush? x) => x == null ? "няма" : x is SolidColorBrush ? "цвят" : x.GetType().Name;

    /// <summary>Вика се от PixelLook, щом рамката се появи. true – рамката е спрайт (без стъпалата на PixelLook).</summary>
    internal static bool AutoSkin(Border b)
    {
        if (Autos.TryGetValue(b, out var known))
        {
            Watch(b, true);
            return known.On;
        }
        if (Get(b) != null || b.TemplatedParent != null) return false;
        // Следят се рамките с контур или заобленост: някои подхождат чак после (посочване, избрано).
        if (b.BorderBrush == null && b.BorderThickness == new Thickness(0) && MaxRadius(b.CornerRadius) == 0) return false;
        var a = new Auto { Line = b.BorderBrush, Thick = b.BorderThickness, Pad = b.Padding, Radius = b.CornerRadius, Fill = b.Background };
        Autos.Add(b, a);
        b.Unloaded += (_, _) => Watch(b, false);
        b.Loaded += (_, _) => Watch(b, true);
        Watch(b, true);
        if (AutoName(a.Line, a.Thick, a.Fill, a.Radius) == null) return false;
        SkinOn(b, a);
        return true;
    }

    private static readonly ConditionalWeakTable<Border, StrongBox<bool>> Watching = new();

    private static void Watch(Border b, bool on)
    {
        var box = Watching.GetValue(b, _ => new StrongBox<bool>(false));
        if (box.Value == on) return;
        box.Value = on;
        EventHandler h = Handler(b);
        if (on)
        {
            BgDesc.AddValueChanged(b, h);
            LineDesc.AddValueChanged(b, h);
            ThickDesc.AddValueChanged(b, h);
        }
        else
        {
            BgDesc.RemoveValueChanged(b, h);
            LineDesc.RemoveValueChanged(b, h);
            ThickDesc.RemoveValueChanged(b, h);
        }
    }

    private static readonly ConditionalWeakTable<Border, EventHandler> Handlers = new();

    // След промяната (а не по средата ѝ – WPF не позволява да се сменя фонът, докато още го слага).
    private static EventHandler Handler(Border b) => Handlers.GetValue(b, _ => (_, _) =>
    {
        if (_busy || !Autos.TryGetValue(b, out var a) || a.Pending) return;
        a.Pending = true;
        b.Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Send, new Action(() =>
        {
            a.Pending = false;
            Touched(b);
        }));
    });

    /// <summary>Кодът е сменил фона, контура или дебелината на рамката.</summary>
    private static void Touched(Border b)
    {
        if (_busy || !Autos.TryGetValue(b, out var a)) return;
        if (a.On)
        {
            // Докато е спрайт, контурът е null, дебелината 0, а фонът – картинката.
            if (b.BorderBrush != null) a.Line = b.BorderBrush;
            if (b.BorderThickness != new Thickness(0)) a.Thick = b.BorderThickness;
            if (b.Background is not ImageBrush) a.Fill = b.Background;
        }
        else
        {
            a.Line = b.BorderBrush;
            a.Thick = b.BorderThickness;
            a.Fill = b.Background;
            a.Pad = b.Padding;
        }
        if (AutoName(a.Line, a.Thick, a.Fill, a.Radius) != null) SkinOn(b, a);
        else SkinOff(b, a);
    }

    private static void SkinOn(Border b, Auto a)
    {
        string name = AutoName(a.Line, a.Thick, a.Fill, a.Radius)!;
        var def = Defs[name];
        _busy = true;
        try
        {
            if (!a.On)
            {
                PixelLook.Forget(b);
                b.Clip = null;
                AutoCount++;
                a.On = true;
            }
            // Контурът става част от картинката: съдържанието си стои, където е било (или по-навътре,
            // ако контурът на картинката е по-дебел от нарисувания).
            double p = Ui.P;
            var t = a.Thick;
            var pad = new Thickness(
                a.Pad.Left + Math.Max(0, t.Left - def.PL * p), a.Pad.Top + Math.Max(0, t.Top - def.PT * p),
                a.Pad.Right + Math.Max(0, t.Right - def.PR * p), a.Pad.Bottom + Math.Max(0, t.Bottom - def.PB * p));
            if (BasePadding.TryGetValue(b, out var bp)) bp.Value = pad;
            else b.Padding = pad;
            if (Get(b) == name) Render(b);
            else Set(b, name);
        }
        finally
        {
            _busy = false;
        }
    }

    private static void SkinOff(Border b, Auto a)
    {
        if (!a.On) return;
        _busy = true;
        try
        {
            a.On = false;
            Set(b, null);
            b.Background = a.Fill;
            b.BorderBrush = a.Line;
            b.BorderThickness = a.Thick;
            b.Padding = a.Pad;
            b.CornerRadius = a.Radius;
            PixelLook.Refresh(b);
        }
        finally
        {
            _busy = false;
        }
    }

    private static readonly Dictionary<string, BitmapSource> SquareCache = new();

    /// <summary>Шаблонът с прави ъгли: прозрачните ъглови пиксели взимат цвета на съседа си по ръба.</summary>
    private static BitmapSource Squared(string name, BitmapSource src)
    {
        if (SquareCache.TryGetValue(name, out var done)) return done;
        var conv = new FormatConvertedBitmap(src, PixelFormats.Bgra32, null, 0);
        int w = conv.PixelWidth, h = conv.PixelHeight, stride = w * 4;
        var px = new byte[h * stride];
        conv.CopyPixels(px, stride, 0);
        var orig = (byte[])px.Clone();
        foreach (var (x, y, nx) in new[] { (0, 0, 1), (w - 1, 0, w - 2), (0, h - 1, 1), (w - 1, h - 1, w - 2) })
        {
            int i = y * stride + x * 4, j = y * stride + nx * 4;
            if (orig[i + 3] == 0 && w > 1) Array.Copy(orig, j, px, i, 4);
        }
        // Вътрешното стъпало (1,1) е било в цвета на контура – взима цвета на пиксела под/над него.
        if (w >= 5 && h >= 5)
            foreach (var (x, y, ny) in new[] { (1, 1, 2), (w - 2, 1, 2), (1, h - 2, h - 3), (w - 2, h - 2, h - 3) })
                Array.Copy(orig, ny * stride + x * 4, px, y * stride + x * 4, 4);
        var bmp = BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgra32, null, px, stride);
        bmp.Freeze();
        return SquareCache[name] = bmp;
    }

    private static readonly Dictionary<(string, Color, Color), BitmapSource> TintCache = new();

    /// <summary>Сивият шаблон в два цвята: черно → първият, бяло → вторият, сивото – смесено (с прозрачността им).</summary>
    private static BitmapSource Tinted(string name, BitmapSource src, Color dark, Color light)
    {
        if (TintCache.TryGetValue((name, dark, light), out var done)) return done;
        var conv = new FormatConvertedBitmap(src, PixelFormats.Bgra32, null, 0);
        int w = conv.PixelWidth, h = conv.PixelHeight, stride = w * 4;
        var px = new byte[h * stride];
        conv.CopyPixels(px, stride, 0);
        for (int i = 0; i < px.Length; i += 4)
        {
            if (px[i + 3] == 0) continue;
            double g = px[i + 2] / 255.0;
            byte M(byte x, byte y) => (byte)Math.Round(x + (y - x) * g);
            px[i + 3] = (byte)Math.Round(px[i + 3] / 255.0 * M(dark.A, light.A));
            var c = Palette.Snap(Color.FromRgb(M(dark.R, light.R), M(dark.G, light.G), M(dark.B, light.B)));
            px[i + 2] = c.R;
            px[i + 1] = c.G;
            px[i] = c.B;
        }
        var bmp = BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgra32, null, px, stride);
        bmp.Freeze();
        return TintCache[(name, dark, light)] = bmp;
    }

    private static readonly Dictionary<(string, int, int), BitmapSource> Composed = new();
    private static readonly Dictionary<(string, int, int, int, int), int[]> PartPixels = new();

    /// <summary>
    /// 9 части, сглобени в ЕДНА картинка (в пикселите на елемента), която после се разпъва цяла.
    /// Преди всяка част беше отделна повтаряща се четка – при мащаб (Размер) и дробни DPI
    /// краищата на плочките не падаха на цял пиксел и по рамката се виждаха вертикални ивици.
    /// </summary>
    private static Brush NineSlice(string name, BitmapSource img, Def d, double w, double h, double p)
    {
        int iw = img.PixelWidth, ih = img.PixelHeight;
        int W = Math.Max(1, (int)Math.Round(w / p)), H = Math.Max(1, (int)Math.Round(h / p));
        var key = (name, W, H);
        if (!Composed.TryGetValue(key, out var bmp))
        {
            int[] sx = { 0, d.L, iw - d.R, iw };
            int[] sy = { 0, d.T, ih - d.B, ih };
            // Ъглите – цели; ако нещото е по-малко от ръбовете, средата е 0.
            int l = Math.Min(d.L, W / 2), r = Math.Min(d.R, W - l);
            int t = Math.Min(d.T, H / 2), bt = Math.Min(d.B, H - t);
            int[] tx = { 0, l, W - r, W };
            int[] ty = { 0, t, H - bt, H };
            var px = new int[W * H];
            for (int row = 0; row < 3; row++)
                for (int col = 0; col < 3; col++)
                {
                    int px0 = sx[col], py0 = sy[row];
                    int pw = sx[col + 1] - sx[col], ph = sy[row + 1] - sy[row];
                    if (pw <= 0 || ph <= 0 || tx[col + 1] <= tx[col] || ty[row + 1] <= ty[row]) continue;
                    // Ръб без шарка (бутоните): само средата му – иначе светлият пиксел от ъгъла
                    // (влязъл в ръба) се повтаря и по средата на бутона.
                    if (row != 1 && col == 1 && PlainStrip(name, img, px0, py0, pw, ph, alongX: true) is { } hx) { px0 += hx.Skip; pw = hx.Len; }
                    if (col != 1 && row == 1 && PlainStrip(name, img, px0, py0, pw, ph, alongX: false) is { } hy) { py0 += hy.Skip; ph = hy.Len; }
                    var part = PartPx(name, img, px0, py0, pw, ph);
                    for (int Y = ty[row]; Y < ty[row + 1]; Y++)
                    {
                        // Ъгълът/ръбът отдолу/вдясно – броен от края; средата се повтаря от началото си.
                        int py = row == 2 ? ph - (ty[3] - Y) : (Y - ty[row]) % ph;
                        if (py < 0) py = ((py % ph) + ph) % ph;
                        for (int X = tx[col]; X < tx[col + 1]; X++)
                        {
                            int qx = col == 2 ? pw - (tx[3] - X) : (X - tx[col]) % pw;
                            if (qx < 0) qx = ((qx % pw) + pw) % pw;
                            px[Y * W + X] = part[py * pw + qx];
                        }
                    }
                }
            bmp = BitmapSource.Create(W, H, 96, 96, PixelFormats.Bgra32, null, px, W * 4);
            bmp.Freeze();
            if (Composed.Count > 400) Composed.Clear();
            Composed[key] = bmp;
        }
        // Цялата картинка – точно върху елемента (без плочки, значи без шевове).
        var brush = new ImageBrush(bmp)
        {
            Stretch = Stretch.Fill,
            ViewportUnits = BrushMappingMode.Absolute,
            Viewport = new Rect(0, 0, w, h),
        };
        RenderOptions.SetBitmapScalingMode(brush, BitmapScalingMode.NearestNeighbor);
        brush.Freeze();
        return brush;
    }

    /// <summary>
    /// Ръбът е еднакъв по дължината си (освен до 2 пиксела до ъглите)? Тогава – коя част да се
    /// повтаря (средата). null – има шарка (дъски, листенца): повтаря се целият.
    /// </summary>
    private static (int Skip, int Len)? PlainStrip(string name, BitmapSource img, int x, int y, int w, int h, bool alongX)
    {
        int len = alongX ? w : h;
        if (len < 6) return null;
        var px = PartPx(name, img, x, y, w, h);
        int Line(int i, int j) => alongX ? px[j * w + i] : px[i * w + j];   // i – по дължината, j – напречно
        int across = alongX ? h : w;
        for (int i = 3; i < len - 2; i++)
            for (int j = 0; j < across; j++)
                if (Line(i, j) != Line(2, j)) return null;
        return (2, len - 4);
    }

    private static int[] PartPx(string name, BitmapSource img, int x, int y, int w, int h)
    {
        var key = (name, x, y, w, h);
        if (PartPixels.TryGetValue(key, out var px)) return px;
        var src = Part(name, img, x, y, w, h).ImageSource as BitmapSource;
        px = new int[w * h];
        new FormatConvertedBitmap(src, PixelFormats.Bgra32, null, 0).CopyPixels(px, w * 4, 0);
        PartPixels[key] = px;
        return px;
    }

    private static ImageBrush Part(string name, BitmapSource img, int x, int y, int w, int h)
    {
        var key = (name, x, y, w, h);
        if (Parts.TryGetValue(key, out var brush)) return brush;
        BitmapSource crop = new CroppedBitmap(img, new Int32Rect(x, y, w, h));
        // Частите, които се повтарят (ръбовете и средата), се режат от картинката насред шарката:
        // дребните украси (листенцата на сакурата, петната на брезата) по срязаното излизаха на
        // половинки. Там, където е рязано, украсите стават на цвета на дървото до тях.
        if (w > 4 && h > 4) crop = CleanCutEdges(img, crop, x, y, w, h);
        crop.Freeze();
        brush = new ImageBrush(crop)
        {
            TileMode = TileMode.Tile,
            ViewportUnits = BrushMappingMode.Absolute,
            Stretch = Stretch.Fill,
        };
        RenderOptions.SetBitmapScalingMode(brush, BitmapScalingMode.NearestNeighbor);
        Parts[key] = brush;
        return brush;
    }

    /// <summary>
    /// Украсите (рядко срещани цветове – под 4% от картинката) на 2 пиксела от срязаните страни
    /// се заменят с най-близкия обикновен цвят навътре по реда/колоната. Външните страни на
    /// картинката (рамката) не се пипат.
    /// </summary>
    private static BitmapSource CleanCutEdges(BitmapSource img, BitmapSource crop, int x, int y, int w, int h)
    {
        var full = new FormatConvertedBitmap(img, PixelFormats.Bgra32, null, 0);
        int iw = full.PixelWidth, ih = full.PixelHeight;
        var all = new int[iw * ih];
        full.CopyPixels(all, iw * 4, 0);
        var count = new Dictionary<int, int>();
        foreach (int c in all) if ((c >> 24 & 0xFF) > 0) count[c] = count.TryGetValue(c, out int n) ? n + 1 : 1;
        int total = count.Values.Sum();
        bool Accent(int c) => (c >> 24 & 0xFF) > 0 && count.TryGetValue(c, out int n) && n < total * 0.04;

        var px = new int[w * h];
        new FormatConvertedBitmap(crop, PixelFormats.Bgra32, null, 0).CopyPixels(px, w * 4, 0);
        bool cutLeft = x > 0, cutRight = x + w < iw, cutTop = y > 0, cutBottom = y + h < ih;
        bool changed = false;
        for (int yy = 0; yy < h; yy++)
            for (int xx = 0; xx < w; xx++)
            {
                bool nearCut = (cutLeft && xx < 2) || (cutRight && xx >= w - 2) || (cutTop && yy < 2) || (cutBottom && yy >= h - 2);
                // Външните 2 реда/колони на картинката (контурът и светлият/тъмният ръб) не се пипат:
                // иначе контурът (рядък цвят) се „замазваше“ при всяко повторение на ръба.
                int ax = x + xx, ay = y + yy;
                if (ax < 2 || ay < 2 || ax >= iw - 2 || ay >= ih - 2) continue;
                if (!nearCut || !Accent(px[yy * w + xx])) continue;
                // Най-близкият обикновен цвят навътре (първо по реда, после по колоната).
                int dx = xx < w / 2 ? 1 : -1, dy = yy < h / 2 ? 1 : -1;
                int found = 0;
                for (int k = 1; k < Math.Max(w, h) && found == 0; k++)
                {
                    int nx = xx + dx * k, ny = yy + dy * k;
                    if (nx >= 0 && nx < w && !Accent(px[yy * w + nx])) found = px[yy * w + nx];
                    else if (ny >= 0 && ny < h && !Accent(px[ny * w + xx])) found = px[ny * w + xx];
                }
                if (found == 0) continue;
                px[yy * w + xx] = found;
                changed = true;
            }
        if (!changed) return crop;
        return BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgra32, null, px, w * 4);
    }

    /// <summary>Картинка от комплекта (или от default, ако в комплекта я няма).</summary>
    private static BitmapSource? LoadPng(string name)
    {
        foreach (var kit in new[] { Kit, "default" })
        {
            string path = Path.Combine(KitDir(kit), name + ".png");
            if (!File.Exists(path)) continue;
            var bmp = new BitmapImage();
            bmp.BeginInit();
            bmp.CacheOption = BitmapCacheOption.OnLoad;
            bmp.UriSource = new Uri(path);
            bmp.EndInit();
            bmp.Freeze();
            return bmp;
        }
        return null;
    }

    /// <summary>Един елемент: своят файл, в цветовете на сложения скин на менюто.</summary>
    private static BitmapSource? Image(string name)
    {
        if (Images.TryGetValue(name, out var cached)) return cached;
        BitmapSource? image = null;
        try
        {
            if (Defs.TryGetValue(name, out var def))
            {
                if (def.File != null)
                {
                    // Отделен нарисуван файл за всеки цвят (фонът на рамката); ако го няма – класическият.
                    image = LoadPng(def.File.Replace("{theme}", _theme.Id)) ?? LoadPng(def.File.Replace("{theme}", UiThemes.All[0].Id));
                }
                else if (LoadPng(name) is { } bmp)
                {
                    bool recolor = def.Recolor && _theme.Id != UiThemes.All[0].Id;
                    image = recolor ? Recolor(bmp, UiThemes.All[0], _theme) : bmp;
                }
            }
        }
        catch (Exception)
        {
        }
        Images[name] = image;
        return image;
    }

    /// <summary>
    /// Спрайт от класическия скин в цветовете на друг. Всеки пиксел се разпознава като цвят
    /// от класическия скин, смесен с бяло (светлото на релефа) или с контура (тъмното):
    /// пиксел ≈ цвят + (бяло или контур − цвят)·t. Взима се цветът, който го обяснява най-точно,
    /// и пикселът се прави със същото t от цвета на новия скин. Така тъмната ивица на медния
    /// бутон си остава тъмен мед (а не „светло дърво“, което при Трева става ярко зелено).
    /// </summary>
    private static BitmapSource Recolor(BitmapSource src, UiTheme from, UiTheme to)
    {
        Color[] a = Keys(from), b = Keys(to);
        var conv = new FormatConvertedBitmap(src, PixelFormats.Bgra32, null, 0);
        int w = conv.PixelWidth, h = conv.PixelHeight, stride = w * 4;
        var px = new byte[h * stride];
        conv.CopyPixels(px, stride, 0);
        var white = Color.FromRgb(255, 255, 255);
        for (int i = 0; i < px.Length; i += 4)
        {
            if (px[i + 3] == 0) continue;
            double r = px[i + 2], g = px[i + 1], bl = px[i];
            int bestK = 0;
            bool bestDark = false;
            double bestT = 0, bestRes = double.MaxValue;
            for (int k = 0; k < a.Length; k++)
            {
                foreach (bool dark in new[] { false, true })
                {
                    var target = dark ? from.Ink : white;
                    double dr = target.R - a[k].R, dg = target.G - a[k].G, db = target.B - a[k].B;
                    double pr = r - a[k].R, pg = g - a[k].G, pb = bl - a[k].B;
                    double len = dr * dr + dg * dg + db * db;
                    double t = len > 0 ? Math.Clamp((pr * dr + pg * dg + pb * db) / len, 0, 1) : 0;
                    double er = pr - t * dr, eg = pg - t * dg, eb = pb - t * db;
                    // Малко наказание за силно смесване: при равенство печели по-близкият цвят.
                    double res = er * er + eg * eg + eb * eb + t * 40;
                    if (res < bestRes) { bestRes = res; bestK = k; bestDark = dark; bestT = t; }
                }
            }
            var key = b[bestK];
            var to2 = bestDark ? to.Ink : white;
            px[i + 2] = Clamp((int)Math.Round(key.R + (to2.R - key.R) * bestT));
            px[i + 1] = Clamp((int)Math.Round(key.G + (to2.G - key.G) * bestT));
            px[i] = Clamp((int)Math.Round(key.B + (to2.B - key.B) * bestT));
        }
        var result = BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgra32, null, px, stride);
        result.Freeze();
        return result;
    }

    private static byte Clamp(int v) => (byte)Math.Clamp(v, 0, 255);

    private static Color[] Keys(UiTheme t) =>
        new[] { t.Ink, t.Wood, t.WoodDark, t.WoodLight, t.Paper, t.PaperDark, t.Tile, t.TileArt, t.Hover, t.Honey, t.Cream, t.Muted, t.Empty };
}
