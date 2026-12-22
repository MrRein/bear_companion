using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Rectangle = System.Windows.Shapes.Rectangle;
using Shape = System.Windows.Shapes.Shape;

namespace Mecho;

/// <summary>
/// Общият вид като в игра: шрифт Pixeloid, дървена рамка, хартия на точици,
/// „дебели“ бутони с ръб отдолу, еднакви пикселни иконки 14×14.
/// </summary>
public static class Ui
{
    /// <summary>Pixeloid Sans (OFL, GGBotNet), с резервен шрифт за емоджитата в репликите.</summary>
    public static readonly FontFamily GameFont =
        new(new Uri("pack://application:,,,/"), "./fonts/#Pixeloid Sans, Segoe UI Emoji, Segoe UI");

    /// <summary>Pixeloid Mono: за часовниците, за да не подскачат цифрите.</summary>
    public static readonly FontFamily MonoFont =
        new(new Uri("pack://application:,,,/"), "./fonts/#Pixeloid Mono, Consolas");

    // Pixeloid е нарисуван на мрежа от 9 пиксела: рязък е при 9, 18, 27… физически пиксела.
    // K е колко физически пиксела е една „точка“ от шрифта и от иконките.
    private static double _dpi = 1;

    /// <summary>Мащабът на екрана (1 = 100%).</summary>
    public static double Dpi => _dpi;
    private static int _k = 2;

    /// <summary>Обикновен текст (около 14 DIP, но на цели точки на шрифта).</summary>
    public static double Body => 9.0 * _k / _dpi;

    /// <summary>Заглавия.</summary>
    public static double Title => 9.0 * (_k + 1) / _dpi;

    /// <summary>Големи цифри (часовник).</summary>
    public static double Huge => 9.0 * (_k * 2 + 1) / _dpi;

    /// <summary>Вика се веднъж с мащаба на екрана (1 = 100%, 1.25 = 125%…).</summary>
    public static void Init(double dpi)
    {
        _dpi = dpi <= 0 ? 1 : dpi;
        _k = Math.Max(1, (int)Math.Round(14 * _dpi / 9));
    }

    private static SolidColorBrush Rgb(byte r, byte g, byte b)
    {
        var brush = new SolidColorBrush(Color.FromRgb(r, g, b));
        brush.Freeze();
        return brush;
    }

    /// <summary>
    /// Цвят от скина на менюто: четката НЕ е замразена, а сменя цвета си (Apply),
    /// така всичко нарисувано с нея се оцветява наново без да се прави отначало.
    /// Затова в шаблони и стилове се слага през Binding (иначе WPF я замразява).
    /// </summary>
    private static SolidColorBrush Live(Color c) => new(c);

    private static readonly UiTheme Start = UiThemes.All[0];
    public static readonly Brush Ink = Live(Start.Ink);
    public static readonly Brush Wood = Live(Start.Wood);
    public static readonly Brush WoodDark = Live(Start.WoodDark);
    public static readonly Brush WoodLight = Live(Start.WoodLight);
    public static readonly Brush Paper = Live(Start.Paper);
    public static readonly Brush PaperDark = Live(Start.PaperDark);
    public static readonly Brush Tile = Live(Start.Tile);
    public static readonly Brush TileArt = Live(Start.TileArt);
    public static readonly Brush Hover = Live(Start.Hover);
    public static readonly Brush Honey = Live(Start.Honey);
    public static readonly Brush Cream = Live(Start.Cream);

    /// <summary>Текст върху дървото (заглавието „МЕЧО“): кремав, а при светло дърво – тъмен.</summary>
    public static readonly Brush OnWood = Live(OnWoodColor(Start));

    private static Color OnWoodColor(UiTheme t) =>
        0.299 * t.Wood.R + 0.587 * t.Wood.G + 0.114 * t.Wood.B > 150 ? t.Ink : t.Cream;
    public static readonly Brush Muted = Live(Start.Muted);
    public static readonly Brush Empty = Live(Start.Empty);

    /// <summary>Слага скина на менюто (всички отворени прозорци се оцветяват веднага).</summary>
    public static void Apply(UiTheme t)
    {
        void Set(Brush b, Color c) => ((SolidColorBrush)b).Color = c;
        Set(Ink, t.Ink);
        Set(Wood, t.Wood);
        Set(WoodDark, t.WoodDark);
        Set(WoodLight, t.WoodLight);
        Set(Paper, t.Paper);
        Set(PaperDark, t.PaperDark);
        Set(Tile, t.Tile);
        Set(TileArt, t.TileArt);
        Set(Hover, t.Hover);
        Set(Honey, t.Honey);
        Set(Cream, t.Cream);
        Set(Muted, t.Muted);
        Set(Empty, t.Empty);
        Set(OnWood, OnWoodColor(t));
        UiSkin.UseTheme(t);
    }

    public static readonly Brush Good = Rgb(145, 219, 105);
    public static readonly Brush Okay = Rgb(251, 185, 84);
    public static readonly Brush Bad = Rgb(179, 56, 49);
    public static readonly Brush Sky = Rgb(189, 236, 255);
    public static readonly Brush Grass = Rgb(162, 169, 71);

    /// <summary>Хартия с едва видими точици, за да не е „суха“.</summary>
    /// <summary>
    /// Плъзгачът (scroll bar) в стила на менюто: дървен улей и меден палец, без
    /// стрелки. Слага се като стил по подразбиране в ресурсите на прозореца.
    /// </summary>
    public static Style ScrollBarStyle()
    {
        // Широк 5 пиксела на менюто: контур, 3 за палеца, контур (scroll_track.png / scroll_thumb.png).
        string width = (5 * P).ToString(System.Globalization.CultureInfo.InvariantCulture);
        string xaml = @"
<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'
       xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'
       xmlns:m='clr-namespace:Mecho;assembly=Mecho' TargetType='ScrollBar'>
  <Setter Property='Width' Value='" + width + @"'/>
  <Setter Property='MinWidth' Value='" + width + @"'/>
  <Setter Property='Margin' Value='6,0,0,0'/>
  <Setter Property='Template'>
    <Setter.Value>
      <ControlTemplate TargetType='ScrollBar'>
        <Border m:UiSkin.Sprite='scroll_track' Background='{Binding Source={x:Static m:Ui.PaperDark}}' BorderBrush='{Binding Source={x:Static m:Ui.Ink}}' BorderThickness='2' CornerRadius='5' Padding='0'>
          <Track x:Name='PART_Track' IsDirectionReversed='True'>
            <Track.DecreaseRepeatButton>
              <RepeatButton Command='ScrollBar.PageUpCommand' Focusable='False' Opacity='0'/>
            </Track.DecreaseRepeatButton>
            <Track.IncreaseRepeatButton>
              <RepeatButton Command='ScrollBar.PageDownCommand' Focusable='False' Opacity='0'/>
            </Track.IncreaseRepeatButton>
            <Track.Thumb>
              <Thumb Cursor='Hand'>
                <Thumb.Template>
                  <ControlTemplate TargetType='Thumb'>
                    <Border x:Name='T' m:UiSkin.Sprite='scroll_thumb' Background='{Binding Source={x:Static m:Ui.Honey}}' BorderBrush='{Binding Source={x:Static m:Ui.Ink}}' BorderThickness='2,2,2,3' CornerRadius='3' MinHeight='24'/>
                    <ControlTemplate.Triggers>
                      <Trigger Property='IsMouseOver' Value='True'>
                        <Setter TargetName='T' Property='m:UiSkin.State' Value='hover'/>
                      </Trigger>
                      <Trigger Property='IsDragging' Value='True'>
                        <Setter TargetName='T' Property='m:UiSkin.State' Value='down'/>
                      </Trigger>
                    </ControlTemplate.Triggers>
                  </ControlTemplate>
                </Thumb.Template>
              </Thumb>
            </Track.Thumb>
          </Track>
        </Border>
      </ControlTemplate>
    </Setter.Value>
  </Setter>
</Style>";
        return (Style)System.Windows.Markup.XamlReader.Parse(xaml);
    }

    private static ControlTemplate? _input;
    private static bool _inputTried;

    /// <summary>
    /// Полето за писане от рисунка: input.png, при посочване и докато пишеш – input_hover.png
    /// (assets/ui/menu/default). Ако input.png я няма – null (полето си е както в WPF).
    /// </summary>
    public static ControlTemplate? InputTemplate()
    {
        if (_inputTried) return _input;
        _inputTried = true;
        if (!UiSkin.Has("input")) return null;
        string xaml = @"
<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'
                 xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'
                 xmlns:m='clr-namespace:Mecho;assembly=Mecho' TargetType='TextBox'>
  <Border x:Name='bd' m:UiSkin.Sprite='input' Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}' BorderThickness='{TemplateBinding BorderThickness}' SnapsToDevicePixels='True'>
    <ScrollViewer x:Name='PART_ContentHost' Focusable='False' Margin='{TemplateBinding Padding}' VerticalAlignment='{TemplateBinding VerticalContentAlignment}'
                  HorizontalScrollBarVisibility='Hidden' VerticalScrollBarVisibility='{TemplateBinding VerticalScrollBarVisibility}'/>
  </Border>
  <ControlTemplate.Triggers>
    <Trigger Property='IsMouseOver' Value='True'>
      <Setter TargetName='bd' Property='m:UiSkin.State' Value='hover'/>
    </Trigger>
    <Trigger Property='IsKeyboardFocusWithin' Value='True'>
      <Setter TargetName='bd' Property='m:UiSkin.State' Value='hover'/>
    </Trigger>
  </ControlTemplate.Triggers>
</ControlTemplate>";
        try { _input = (ControlTemplate)System.Windows.Markup.XamlReader.Parse(xaml); }
        catch (Exception ex) { CrashLog.Write(ex); }
        return _input;
    }

    // Преди текстурите: те ги ползват (полетата се правят по реда в файла).
    private static readonly Brush BevelLight = Frozen(new SolidColorBrush(Color.FromArgb(115, 255, 255, 255)));
    private static readonly Brush BevelDark = Frozen(new SolidColorBrush(Color.FromArgb(56, 13, 18, 28)));

    /// <summary>Твърда пикселна сянка под бутона (без размазване), както под рисунките.</summary>
    /// <summary>Текст без емоджитата отпред (за записания отговор: „🤗 Да!“ → „Да!“).</summary>
    public static string StripEmoji(string s) =>
        new string(s.Where(c => !char.IsSurrogate(c) && c != '\uFE0F' && c != '\u200D' && !(c >= '\u2190' && c <= '\u2BFF')).ToArray()).Trim();

    public static System.Windows.Media.Effects.Effect HardShadow() => new System.Windows.Media.Effects.DropShadowEffect
    {
        Color = Color.FromRgb(46, 34, 47), Direction = 270, ShadowDepth = P, BlurRadius = 0, Opacity = 0.22,
    };

    private static Brush Frozen(Brush b)
    {
        b.Freeze();
        return b;
    }

    // Правят се при първото ползване (след Init): пикселите им са колкото на храната (P).
    private static Brush? _paper, _wood;

    public static Brush PaperTexture => _paper ??= MakePaper();

    /// <summary>Дърво с ивици (дъски) за рамката.</summary>
    public static Brush WoodTexture => _wood ??= MakeWood();

    private static Brush Tiled(DrawingGroup group, double w, double h)
    {
        var brush = new DrawingBrush(group)
        {
            TileMode = TileMode.Tile,
            Viewport = new Rect(0, 0, w, h),
            ViewportUnits = BrushMappingMode.Absolute,
            Stretch = Stretch.None,
        };
        RenderOptions.SetEdgeMode(brush, EdgeMode.Aliased);
        // Не се замразява: цветовете идват от скина на менюто и се сменят.
        return brush;
    }

    private static GeometryDrawing Box(Brush b, double x, double y, double w, double h) =>
        new(b, null, new RectangleGeometry(new Rect(x, y, w, h)));

    /// <summary>Правоъгълник в пиксели на менюто (P).</summary>
    private static GeometryDrawing PBox(Brush b, double x, double y, double w, double h) => Box(b, x * P, y * P, w * P, h * P);

    private static Brush MakePaper()
    {
        // Хартия на пиксели: по една точица на разминаване.
        var g = new DrawingGroup();
        g.Children.Add(PBox(Paper, 0, 0, 8, 8));
        g.Children.Add(PBox(PaperDark, 0, 0, 1, 1));
        g.Children.Add(PBox(PaperDark, 4, 4, 1, 1));
        return Tiled(g, 8 * P, 8 * P);
    }

    private static Brush MakeWood()
    {
        // Дъски: светла ивица горе, тъмна фуга долу и отстрани, жилки и гвоздейче.
        var g = new DrawingGroup();
        g.Children.Add(PBox(Wood, 0, 0, 20, 5));
        g.Children.Add(PBox(WoodLight, 0, 0, 19, 1));
        g.Children.Add(PBox(WoodDark, 0, 4, 20, 1));
        g.Children.Add(PBox(WoodDark, 19, 0, 1, 4));
        g.Children.Add(PBox(WoodLight, 2, 2, 5, 1));
        g.Children.Add(PBox(WoodDark, 10, 2, 5, 1));
        g.Children.Add(PBox(WoodDark, 17, 2, 1, 1));
        return Tiled(g, 20 * P, 5 * P);
    }

    private static Brush MakeDash()
    {
        var g = new DrawingGroup();
        g.Children.Add(PBox(Brushes.Transparent, 0, 0, 3, 1));
        g.Children.Add(PBox(WoodLight, 0, 0, 2, 1));
        return Tiled(g, 3 * P, P);
    }

    // ───────────────────────── Иконки ─────────────────────────

    private static readonly Dictionary<string, BitmapSource?> IconCache = new();

    internal static BitmapSource? LoadIcon(string name)
    {
        if (IconCache.TryGetValue(name, out var cached)) return cached;
        BitmapSource? image = null;
        try
        {
            // Иконките са в assets/ui; храната и предметите от магазина – в assets/props.
            string path = Path.Combine(AppContext.BaseDirectory, "assets", "ui", name + ".png");
            if (!File.Exists(path)) path = SpriteLibrary.PropFile(name) ?? "";
            if (File.Exists(path))
            {
                var bmp = new BitmapImage();
                bmp.BeginInit();
                bmp.CacheOption = BitmapCacheOption.OnLoad;
                bmp.UriSource = new Uri(path);
                bmp.EndInit();
                bmp.Freeze();
                image = bmp;
            }
        }
        catch (Exception)
        {
        }
        IconCache[name] = image;
        return image;
    }

    /// <summary>Страната на клетката на иконките (в пиксели на рисунката).</summary>
    public const int IconCells = 14;

    /// <summary>Прозрачната рамка около 12×12 рисунка в клетката (един пиксел на иконката) – с нея се
    /// намаляват отстъпите до текста, за да остане разстоянието колкото преди.</summary>
    internal static double IconPad => (double)_k / _dpi;

    private static readonly Dictionary<string, BitmapSource?> CellCache = new();

    /// <summary>
    /// Рисунката, поставена в клетка 14×14 без мащабиране: файловете в assets/ui са 14×14; по-малките
    /// получават прозрачна рамка, а по-големите (храните 16×16) се изрязват около
    /// нарисуваното. Ако нарисуваното не се побира в 14×14 – null (тогава се свива).
    /// </summary>
    internal static BitmapSource? IconCell(string name)
    {
        if (CellCache.TryGetValue(name, out var cached)) return cached;
        BitmapSource? cell = null;
        if (LoadIcon(name) is { } src)
        {
            try
            {
                const int n = IconCells;
                var bgra = new FormatConvertedBitmap(src, PixelFormats.Bgra32, null, 0);
                int w = bgra.PixelWidth, h = bgra.PixelHeight;
                var px = new byte[w * h * 4];
                bgra.CopyPixels(px, w * 4, 0);
                // Къде е нарисуваното (непрозрачните пиксели).
                int x0 = w, y0 = h, x1 = -1, y1 = -1;
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                        if (px[(y * w + x) * 4 + 3] > 0)
                        {
                            x0 = Math.Min(x0, x); x1 = Math.Max(x1, x);
                            y0 = Math.Min(y0, y); y1 = Math.Max(y1, y);
                        }
                if (x1 < 0 || x1 - x0 + 1 <= n && y1 - y0 + 1 <= n)
                {
                    // Отместването: платното – в средата; ако нарисуваното излиза – побутваме го вътре.
                    int Off(int size, int lo, int hi)
                    {
                        int off = (n - size) / 2;
                        if (hi < 0) return off;
                        if (lo + off < 0) off = -lo;
                        if (hi + off > n - 1) off = n - 1 - hi;
                        return off;
                    }
                    int ox = Off(w, x0, x1), oy = Off(h, y0, y1);
                    var dst = new byte[n * n * 4];
                    for (int y = 0; y < h; y++)
                        for (int x = 0; x < w; x++)
                        {
                            int dx = x + ox, dy = y + oy;
                            if (dx < 0 || dy < 0 || dx >= n || dy >= n) continue;
                            Array.Copy(px, (y * w + x) * 4, dst, (dy * n + dx) * 4, 4);
                        }
                    var bmp = BitmapSource.Create(n, n, 96, 96, PixelFormats.Bgra32, null, dst, n * 4);
                    bmp.Freeze();
                    cell = bmp;
                }
            }
            catch (Exception)
            {
            }
        }
        CellCache[name] = cell;
        return cell;
    }

    /// <summary>
    /// Иконка 14×14, увеличена на цели физически пиксели. Всички иконки до текст са
    /// еднакво големи (колкото е висок текстът); size 2 е за табовете.
    /// </summary>
    public static FrameworkElement Icon(string name, int size = 1)
    {
        double dip = (double)IconCells * (_k + size - 1) / _dpi;
        var source = IconCell(name) ?? LoadIcon(name);
        if (source == null) return new Border { Width = dip, Height = dip };
        var image = new Image { Source = source, Width = dip, Height = dip, SnapsToDevicePixels = true, Stretch = Stretch.Fill };
        RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.NearestNeighbor);
        return image;
    }

    /// <summary>
    /// Малка картинка (не квадратна, напр. стрелката 3×5) със същия размер на пиксела като иконките 14×14.
    /// </summary>
    public static FrameworkElement SmallArt(string name)
    {
        var source = LoadIcon(name);
        if (source == null) return new Border();
        double px = (double)IconCells * _k / 14 / _dpi;
        var image = new Image { Source = source, Width = source.PixelWidth * px, Height = source.PixelHeight * px, SnapsToDevicePixels = true, Stretch = Stretch.Fill };
        RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.NearestNeighbor);
        return image;
    }

    // ───────────────────────── Емоджи → пикселни иконки ─────────────────────────

    /// <summary>Кое емоджи (или знак) с коя пикселна иконка се показва.</summary>
    private static readonly Dictionary<string, string> EmojiIcons = new()
    {
        ["🌰"] = "nut", ["⏰"] = "clock", ["⏲"] = "focus_mechodoro", ["🍯"] = "honey", ["☕"] = "tea", ["⚡"] = "energy",
        ["■"] = "stop", ["▶"] = "play", ["▲"] = "arrow_up", ["▼"] = "arrow_down",
        // Стрелките в изреченията („Десен бутон → „Обнови““).
        ["📍"] = "unpin", ["➕"] = "plus", ["→"] = "arrow_right", ["↑"] = "arrow_up", ["↓"] = "arrow_down", ["✓"] = "check", ["✔"] = "check", ["✕"] = "close", ["✗"] = "close",
        ["🫐"] = "food_berries", ["🍿"] = "food_popcorn", ["🍖"] = "food_meatballs", ["🥔"] = "food_potatoes", ["🍵"] = "food_tea",
        ["🍲"] = "shop_pot", ["🫖"] = "shop_kettle", ["🍳"] = "shop_pan", ["🔥"] = "shop_oven", ["🎧"] = "shop_headphones",
        ["🛏"] = "shop_bed", ["🧊"] = "shop_fridge", ["📖"] = "shop_cookbook", ["🌱"] = "shop_plant", ["🧘"] = "shop_yoga_mat", ["🏋"] = "shop_yoga_mat",
        ["📻"] = "shop_radio", ["🎲"] = "dice", ["🎨"] = "shop_easel", ["🎮"] = "shop_computer", ["🤸"] = "shop_trampoline",
        ["💡"] = "pencil", ["📝"] = "notes", ["📋"] = "tasks", ["🛋"] = "couch", ["🎁"] = "gift", ["🚶"] = "walk", ["🔒"] = "lock",
        ["💤"] = "moon", ["🌙"] = "moon", ["☀"] = "sun", ["❤"] = "heart", ["♪"] = "music",
        ["🌡"] = "shop_heater", ["🗄"] = "shop_desk", ["🐦"] = "shop_feeder", ["🫓"] = "food_sandwich_veg", ["🫕"] = "food_soup_roast", ["🥙"] = "food_pressed_pizza", ["🍅"] = "mechodoro",   /* 🍅 е мечо-дорото */ ["🫒"] = "food_sandwich_olives",
        ["🥯"] = "food_sandwich_egg", ["🥓"] = "food_pressed_ham", ["📌"] = "pin", ["➖"] = "minimize", ["⧉"] = "copy", ["★"] = "star", ["🔄"] = "reroll", ["👁"] = "hide", ["🔊"] = "sound", ["☰"] = "menu", ["🐻"] = "bear", ["🧶"] = "shop_yarn_basket", ["🎸"] = "shop_guitar", ["🪔"] = "shop_lamp",
        ["🥄"] = "shop_mixer", ["🧇"] = "shop_sandwich", ["🍨"] = "shop_icecream", ["♨"] = "shop_grill",
        ["🍋"] = "food_lemonade", ["🥣"] = "food_soup_veg", ["🌽"] = "food_corn", ["🍫"] = "food_cocoa", ["🌼"] = "food_linden_tea",
        ["🥚"] = "food_eggs", ["🥞"] = "food_pancakes", ["🫘"] = "food_espresso", ["🥛"] = "food_latte",
        ["🫧"] = "food_cappuccino", ["🧋"] = "food_iced_coffee", ["🍪"] = "food_cookies", ["🧁"] = "food_muffins", ["🍕"] = "food_pizza_margarita",
        ["🥤"] = "food_smoothie", ["🍞"] = "food_pressed_cheese", ["🥪"] = "food_sandwich_ham",
        ["🟦"] = "food_waffle_blueberry", ["🟫"] = "food_waffle_chocolate", ["🍧"] = "food_waffle_icecream", ["🍦"] = "food_icecream_choko", ["🍥"] = "food_icecream_vanilla",
        ["🟣"] = "food_icecream_berry", ["🍢"] = "food_skewers",
        // Диалозите и разговорите (razgovori.txt): всяко емоджи – с най-близката пикселна иконка.
        ["⏳"] = "hourglass", ["⏱"] = "clock", ["📅"] = "clock", ["😴"] = "emote_zzz", ["🥱"] = "emote_zzz", ["🛌"] = "bed",
        ["🦉"] = "moon", ["🌑"] = "moon", ["🌕"] = "moon", ["🌌"] = "moon", ["🌠"] = "star", ["🤔"] = "emote_question",
        ["❓"] = "emote_question", ["🤷"] = "emote_question", ["🤫"] = "quiet", ["🙊"] = "quiet", ["🤐"] = "quiet", ["🙉"] = "quiet",
        ["😊"] = "emote_happy", ["😄"] = "emote_happy", ["🙂"] = "emote_happy", ["😂"] = "emote_happy", ["😅"] = "emote_sweat", ["😉"] = "emote_happy",
        ["🥰"] = "heart", ["😌"] = "emote_happy", ["🤗"] = "heart", ["😋"] = "food", ["😐"] = "emote_sweat", ["😶"] = "emote_sweat",
        ["😒"] = "emote_sweat", ["😳"] = "emote_sweat", ["🧱"] = "emote_sweat", ["👀"] = "emote_sweat", ["🤯"] = "emote_exclaim", ["😮"] = "emote_exclaim",
        ["😲"] = "emote_exclaim", ["😱"] = "emote_exclaim", ["😤"] = "emote_sad", ["😣"] = "emote_sad", ["😔"] = "emote_sad", ["😩"] = "emote_sad",
        ["😟"] = "emote_sad", ["🥀"] = "emote_sad", ["🤧"] = "emote_cold", ["❄"] = "w_snow", ["💛"] = "heart", ["💖"] = "heart",
        ["💙"] = "heart", ["💚"] = "heart", ["🩶"] = "heart", ["✅"] = "check", ["👍"] = "check", ["🙆"] = "check",
        ["🙋"] = "check", ["👏"] = "star", ["🙅"] = "close", ["🙈"] = "hide", ["🙏"] = "check", ["✏"] = "pencil",
        ["🖊"] = "pencil", ["🖍"] = "pencil", ["🖌"] = "shop_easel", ["📄"] = "notes", ["📒"] = "notes", ["📧"] = "notes",
        ["💪"] = "tasks", ["🚀"] = "star", ["✨"] = "emote_sparkle", ["🌟"] = "star", ["🎞"] = "picture", ["🎬"] = "picture",
        ["🖼"] = "picture", ["🌄"] = "picture", ["📚"] = "book", ["📱"] = "game", ["💻"] = "shop_computer", ["📺"] = "game",
        ["🃏"] = "board", ["🧩"] = "board", ["🎵"] = "music", ["🎤"] = "music", ["🎹"] = "music", ["🎙"] = "music",
        ["🌲"] = "plant", ["🌳"] = "plant", ["🌿"] = "plant", ["🪴"] = "plant", ["🌵"] = "plant", ["🌸"] = "plant",
        ["🌻"] = "shop_feeder", ["💧"] = "plant", ["☁"] = "w_cloud", ["🌧"] = "w_rain", ["☔"] = "w_rain", ["⛈"] = "w_storm",
        ["🌤"] = "w_partly", ["🌪"] = "w_wind", ["🌞"] = "sun", ["🌅"] = "sun", ["🌇"] = "sun", ["🌴"] = "sun",
        ["🏖"] = "sun", ["🏡"] = "couch", ["🏠"] = "couch", ["🍽"] = "food", ["🍜"] = "food", ["🍝"] = "food",
        ["🥗"] = "food", ["🍰"] = "food", ["🥐"] = "food", ["🍎"] = "food", ["🥜"] = "nut", ["🧀"] = "food",
        ["🍓"] = "food_berries", ["🍭"] = "food", ["🧣"] = "scarf", ["👕"] = "shirt", ["👖"] = "pajama", ["🧸"] = "bear",
        ["🎈"] = "gift", ["🎄"] = "gift", ["🎂"] = "gift", ["🎆"] = "star", ["🏃"] = "walk",
    };

    /// <summary>
    /// Пише текст в TextBlock, като сменя познатите емоджи с пикселни иконки
    /// (останалите емоджи остават като букви).
    /// </summary>
    /// <summary>
    /// Като SetRichText, но в ред (StackPanel): иконките са центрирани спрямо буквите
    /// (в TextBlock с моно шрифта стояха забити горе). style – шрифт/цвят на буквите.
    /// </summary>
    /// <param name="nudge">С колко пиксела на иконката да я свали надолу (табелката с таймера: 1).</param>
    public static void SetIconLine(StackPanel row, string text, Action<TextBlock> style, int nudge = 0)
    {
        row.Children.Clear();
        var plain = new System.Text.StringBuilder();
        void Flush()
        {
            if (plain.Length == 0) return;
            var t = new TextBlock { Text = plain.ToString(), VerticalAlignment = VerticalAlignment.Center };
            style(t);
            row.Children.Add(t);
            plain.Clear();
        }
        var e = System.Globalization.StringInfo.GetTextElementEnumerator(text);
        while (e.MoveNext())
        {
            string el = e.GetTextElement().Replace("\uFE0F", "");
            if (IconFor(el) is { } icon)
            {
                Flush();
                var image = Icon(icon);
                image.VerticalAlignment = VerticalAlignment.Center;
                image.Margin = new Thickness(1 - IconPad, 0, 3 - IconPad, 0);
                row.Children.Add(image);
            }
            else if (!IsEmoji(el)) plain.Append(el);
        }
        Flush();
        AlignIconsToDigits(row, nudge);
    }

    /// <summary>Отместването на иконката (отгоре), за да е средата ѝ на средата на цифрите.</summary>
    internal static double LastIconOffset { get; private set; }

    /// <summary>
    /// Иконките и буквите в реда: средата на иконката – точно на средата на цифрите
    /// (по очертанията на шрифта; редът на шрифта има празно място отгоре, затова
    /// „центрирано“ по реда изглеждаше забито нагоре).
    /// </summary>
    private static void AlignIconsToDigits(StackPanel row, int nudge = 0)
    {
        var text = row.Children.OfType<TextBlock>().FirstOrDefault();
        if (text == null) return;
        double icon = row.Children.OfType<FrameworkElement>().Where(c => c is not TextBlock).Select(c => c.Height).DefaultIfEmpty(0).Max();
        if (double.IsNaN(icon) || icon <= 0) return;
        var (top, bottom, height) = DigitInk(text);
        if (height <= 0) return;
        // Средата на иконката – на средата на изрисуваните цифри (мерено по пикселите).
        double center = (top + bottom) / 2;
        double textTop = Math.Max(0, icon / 2 - center);
        double iconTop = Math.Round(textTop + center - icon / 2) + nudge * (double)_k / _dpi;
        LastIconOffset = iconTop - textTop;
        foreach (FrameworkElement c in row.Children)
        {
            c.VerticalAlignment = VerticalAlignment.Top;
            var m = c.Margin;
            c.Margin = new Thickness(m.Left, c is TextBlock ? textTop : iconTop, m.Right, 0);
        }
    }

    private static readonly Dictionary<string, (double Top, double Bottom, double Height)> DigitInkCache = new();

    /// <summary>
    /// Къде са изрисувани цифрите в реда на TextBlock-а (горе/долу, в DIP): рисува „0“
    /// със същия шрифт и търси първия и последния ред с пиксели. Пази се за шрифт и размер.
    /// </summary>
    private static (double Top, double Bottom, double Height) DigitInk(TextBlock like)
    {
        string key = $"{like.FontFamily}|{like.FontSize}|{like.FontWeight}";
        if (DigitInkCache.TryGetValue(key, out var known)) return known;
        var probe = new TextBlock
        {
            Text = "0",
            FontFamily = like.FontFamily,
            FontSize = like.FontSize,
            FontWeight = like.FontWeight,
            Foreground = Brushes.Black,
        };
        TextOptions.SetTextRenderingMode(probe, TextRenderingMode.Aliased);
        TextOptions.SetTextFormattingMode(probe, TextFormattingMode.Display);
        probe.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        var size = probe.DesiredSize;
        probe.Arrange(new Rect(size));
        int w = Math.Max(1, (int)Math.Ceiling(size.Width)), h = Math.Max(1, (int)Math.Ceiling(size.Height));
        var bmp = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
        bmp.Render(probe);
        var px = new byte[w * h * 4];
        bmp.CopyPixels(px, w * 4, 0);
        int first = -1, last = -1;
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
                if (px[(y * w + x) * 4 + 3] > 40)
                {
                    if (first < 0) first = y;
                    last = y;
                    break;
                }
        var result = first < 0 ? (0.0, 0.0, 0.0) : (first, last + 1.0, (double)h);
        DigitInkCache[key] = result;
        return result;
    }

    public static void SetRichText(TextBlock block, string text)
    {
        block.Inlines.Clear();
        var plain = new System.Text.StringBuilder();
        bool skipSpace = false;
        // *действие* (напр. „*прозява се*“) е със сиви букви, без звездичките.
        bool action = false;
        void Flush()
        {
            if (plain.Length == 0) return;
            var run = new System.Windows.Documents.Run(plain.ToString());
            if (action) run.Foreground = ActionInk;
            block.Inlines.Add(run);
            plain.Clear();
        }
        var e = System.Globalization.StringInfo.GetTextElementEnumerator(text);
        while (e.MoveNext())
        {
            string el = e.GetTextElement().Replace("\uFE0F", "");
            if (el == "*")
            {
                Flush();
                action = !action;
                continue;
            }
            if (IconFor(el) is { } icon)
            {
                Flush();
                var image = Icon(icon);
                image.Margin = new Thickness(1 - IconPad, 0, 1 - IconPad, 0);
                block.Inlines.Add(new System.Windows.Documents.InlineUIContainer(image)
                {
                    BaselineAlignment = BaselineAlignment.Center,
                });
            }
            else if (IsEmoji(el))
            {
                // Непознато емоджи: не го показваме (в пикселния шрифт стои неравно).
                if (plain.Length == 0 && block.Inlines.Count == 0) skipSpace = true;
            }
            else if (skipSpace && el == " ") skipSpace = false;
            else
            {
                skipSpace = false;
                plain.Append(el);
            }
        }
        Flush();
    }

    /// <summary>Цветът на *действията* в балончетата.</summary>
    public static readonly Brush ActionInk = Frozen(Color.FromRgb(155, 171, 178));

    private static Brush Frozen(Color c)
    {
        var b = new SolidColorBrush(c);
        b.Freeze();
        return b;
    }

    /// <summary>Пикселната иконка за емоджи (или null); сложните („🧑‍🎨“) – по първото.</summary>
    internal static string? IconFor(string el)
    {
        if (EmojiIcons.TryGetValue(el, out var icon) && LoadIcon(icon) != null) return icon;
        int zwj = el.IndexOf('\u200D');
        if (zwj > 0 && EmojiIcons.TryGetValue(el[..zwj], out icon) && LoadIcon(icon) != null) return icon;
        return null;
    }

    // Емоджи без иконка не се показва (в пикселния шрифт стои неравно). Знаците за смятане
    // (−, ≠) и чертите (─) са си текст. „0️⃣“ започва с обикновена цифра – познава се по \u20E3.
    private static bool IsEmoji(string el) =>
        char.IsSurrogate(el[0]) || el.Contains('\u20E3')
        || el[0] is >= '\u2190' and <= '\u21FF' or >= '\u2300' and <= '\u23FF' or >= '\u25A0' and <= '\u27BF' or >= '\u2B00' and <= '\u2BFF';

    /// <summary>TextBlock с текст, в който емоджитата са пикселни иконки.</summary>
    public static TextBlock RichText(string text, double? size = null, bool bold = false)
    {
        var block = new TextBlock
        {
            FontWeight = bold ? FontWeights.Bold : FontWeights.Normal,
            FontSize = size ?? Body,
            VerticalAlignment = VerticalAlignment.Center,
        };
        SetRichText(block, text);
        return block;
    }

    /// <summary>Иконка и текст на един ред, подравнени по средата.</summary>
    private static readonly Dictionary<(BitmapSource, Color, Color), BitmapSource> ThemedCache = new();

    /// <summary>
    /// Рисунка (балонче) в цветовете на менюто: тъмният контур (59,36,20) става цветът на
    /// буквите, а бялото – на хартията. Сменя се, когато се смени скинът на менюто.
    /// </summary>
    public static BitmapSource Themed(BitmapSource src)
    {
        var ink = ((SolidColorBrush)Ink).Color;
        var paper = ((SolidColorBrush)Paper).Color;
        if (ThemedCache.TryGetValue((src, ink, paper), out var done)) return done;
        var conv = new FormatConvertedBitmap(src, PixelFormats.Bgra32, null, 0);
        int w = conv.PixelWidth, h = conv.PixelHeight, stride = w * 4;
        var px = new byte[h * stride];
        conv.CopyPixels(px, stride, 0);
        for (int i = 0; i < px.Length; i += 4)
        {
            if (px[i + 3] == 0) continue;
            byte b = px[i], g = px[i + 1], r = px[i + 2];
            if (r == 59 && g == 36 && b == 20) { px[i] = ink.B; px[i + 1] = ink.G; px[i + 2] = ink.R; }
            else if (r == 255 && g == 255 && b == 255) { px[i] = paper.B; px[i + 1] = paper.G; px[i + 2] = paper.R; }
        }
        var result = BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgra32, null, px, stride);
        result.Freeze();
        ThemedCache[(src, ink, paper)] = result;
        return result;
    }

    /// <summary>„+3 🌰“: числото, после лешникът.</summary>
    public static StackPanel RewardText(int nuts, bool bold = false)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        row.Children.Add(RichText($"+{nuts}", null, true));   // навсякъде еднакво – в получер
        var i = Icon("nut");
        i.VerticalAlignment = VerticalAlignment.Center;
        i.Margin = new Thickness(4 - IconPad, 0, -IconPad, 0);
        row.Children.Add(i);
        return row;
    }

    public static StackPanel IconText(string? icon, string text, bool bold = false, double? size = null)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        if (icon != null)
        {
            var i = Icon(icon);
            i.VerticalAlignment = VerticalAlignment.Center;
            i.Margin = text.Length > 0 ? new Thickness(-IconPad, 0, 6 - IconPad, 0) : new Thickness(0);
            row.Children.Add(i);
        }
        if (text.Length > 0) row.Children.Add(RichText(text, size, bold));
        return row;
    }

    // ───────────────────────── Бутони ─────────────────────────

    /// <summary>Дебел бутон с ръб отдолу (по желание с иконка); при натискане „хлътва“.</summary>
    public static Button Button(string text, Action onClick, bool primary = false, string? icon = null)
    {
        var b = new Button
        {
            Content = IconText(icon, text, bold: true),
            Padding = new Thickness(10, 5, 10, 6),
            Margin = new Thickness(0, 0, 6, 6),
            Background = primary ? Honey : PaperDark,
            Foreground = Ink,
            BorderBrush = Ink,
            BorderThickness = Raised,
            Cursor = Cursors.Hand,
            Template = ChunkyTemplate(),
            HorizontalContentAlignment = HorizontalAlignment.Center,
            Effect = HardShadow(),
        };
        UiSkin.Set(b, primary ? "button_honey" : "button");
        b.Click += (_, _) => onClick();
        return b;
    }

    /// <summary>Сменя текста (и иконката) на бутон.</summary>
    public static void SetButton(Button button, string text, string? icon = null)
    {
        // Менюто се опреснява всяка секунда: сменяме съдържанието само ако нещо е различно.
        string key = icon + "\u0001" + text;
        if (ButtonText.TryGetValue(button, out var old) && old.Value == key) return;
        ButtonText.AddOrUpdate(button, new System.Runtime.CompilerServices.StrongBox<string>(key));
        button.Content = IconText(icon, text, bold: true);
    }

    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Button, System.Runtime.CompilerServices.StrongBox<string>> ButtonText = new();

    // Три вида неща, навсякъде еднакво:
    // * натиска се – изпъкнало: дебел ръб отдолу (Raised), свети при посочване;
    // * избрано (включено) – медено и натиснато навътре: дебел ръб отгоре (Sunken);
    // * не се натиска – заглавие (само текст с черта отдолу) или плоска рамка (Flat).
    public static Thickness Raised => Px(1, 1, 1, 2);
    public static Thickness Sunken => Px(1, 2, 1, 1);
    public static Thickness Flat => Px(1);

    /// <summary>
    /// Един „пиксел“ на менюто – колкото е пикселът на храната в плочките (16×16, ArtScale(4)).
    /// Контурите, релефът, сенките и деленцата са на цели такива пиксели, за да не изглеждат
    /// по-фини от рисунките.
    /// </summary>
    public static double P => ArtScale(4) / _dpi;

    public static Thickness Px(double all) => new(all * P);
    public static Thickness Px(double l, double t, double r, double b) => new(l * P, t * P, r * P, b * P);

    /// <summary>Избрано или не (копче или бутон-превключвател).</summary>
    public static void SetOn(FrameworkElement element, bool on)
    {
        element.Tag = on;
        switch (element)
        {
            case Border b:
                UiSkin.Set(b, on ? "button_on" : "button");
                UiSkin.SetState(b, null);
                break;
            case Control c:
                UiSkin.Set(c, on ? "button_on" : "button");
                c.Effect = on ? null : HardShadow();     // включеното е натиснато навътре – без сянка
                break;
        }
    }

    private static bool IsOn(FrameworkElement e) => e.Tag is true;

    /// <summary>Съкратено до толкова знака (на един ред), с „…“ накрая.</summary>
    public static string Shorten(string text, int max)
    {
        string t = text.Replace('\n', ' ').Trim();
        return t.Length > max ? t[..max].TrimEnd() + "…" : t;
    }

    /// <summary>Копче само с иконка (например нарисуваните стрелки nav_prev / nav_next).</summary>
    public static Border IconChip(string icon, Action onClick, string? tip = null)
    {
        var chip = Chip("", onClick);
        var i = Icon(icon);
        i.HorizontalAlignment = HorizontalAlignment.Center;
        i.VerticalAlignment = VerticalAlignment.Center;
        chip.Child = i;
        if (tip != null) chip.ToolTip = Tip(tip);
        return chip;
    }

    /// <summary>Малко копче (размер на задача, ✕ и др.).</summary>
    public static Border Chip(string text, Action onClick)
    {
        var chip = new Border
        {
            Background = PaperDark,
            BorderBrush = Ink,
            BorderThickness = Raised,
            CornerRadius = new CornerRadius(3),
            Padding = new Thickness(8, 3, 8, 4),
            Cursor = Cursors.Hand,
            Child = ChipContent(text),
        };
        UiSkin.Set(chip, "button");
        chip.MouseEnter += (_, _) => { if (!IsOn(chip)) UiSkin.SetState(chip, "hover"); };
        chip.MouseLeave += (_, _) => UiSkin.SetState(chip, null);
        // Натискането не стига до родителя (например до дръжката за местене на панела).
        chip.MouseLeftButtonDown += (_, e) => e.Handled = true;
        chip.MouseLeftButtonUp += (_, e) =>
        {
            onClick();
            e.Handled = true;
        };
        return chip;
    }

    private static TextBlock ChipContent(string text)
    {
        var t = RichText(text, bold: true);
        t.HorizontalAlignment = HorizontalAlignment.Center;
        return t;
    }

    /// <summary>Сменя текста на копче.</summary>
    public static void SetChip(Border chip, string text) => SetRichText((TextBlock)chip.Child, text);

    private static ControlTemplate ChunkyTemplate()
    {
        // Бутонът е спрайт (Skin): „button“ / „button_honey“ / „button_on“ + състоянието
        // (hover, down – натиснат, flat – изключен).
        var border = new FrameworkElementFactory(typeof(Border), "bd");
        border.SetBinding(UiSkin.SpriteProperty, new Binding { Path = new PropertyPath(UiSkin.SpriteProperty), RelativeSource = RelativeSource.TemplatedParent });

        var presenter = new FrameworkElementFactory(typeof(ContentPresenter));
        presenter.SetBinding(FrameworkElement.HorizontalAlignmentProperty, new Binding(nameof(Control.HorizontalContentAlignment)) { RelativeSource = RelativeSource.TemplatedParent });
        presenter.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
        presenter.SetBinding(FrameworkElement.MarginProperty, new Binding(nameof(Control.Padding)) { RelativeSource = RelativeSource.TemplatedParent });
        border.AppendChild(presenter);

        var template = new ControlTemplate(typeof(Button)) { VisualTree = border };
        var hover = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
        hover.Setters.Add(new Setter(UiSkin.StateProperty, "hover", "bd"));
        template.Triggers.Add(hover);
        var pressed = new Trigger { Property = System.Windows.Controls.Primitives.ButtonBase.IsPressedProperty, Value = true };
        pressed.Setters.Add(new Setter(UiSkin.StateProperty, "down", "bd"));
        pressed.Setters.Add(new Setter(UIElement.EffectProperty, null));          // натиснат: без сянка
        template.Triggers.Add(pressed);
        var disabled = new Trigger { Property = UIElement.IsEnabledProperty, Value = false };
        disabled.Setters.Add(new Setter(UIElement.OpacityProperty, 0.5));
        disabled.Setters.Add(new Setter(UiSkin.StateProperty, "flat", "bd"));       // не изпъква: не се натиска
        disabled.Setters.Add(new Setter(UIElement.EffectProperty, null));
        template.Triggers.Add(disabled);
        return template;
    }

    // ───────────────────────── Рамки, ленти, подсказки ─────────────────────────

    /// <summary>Рамката на прозорец: дърво отвън, хартия отвътре.</summary>
    public static Border Frame(UIElement child, Thickness padding) => Skinned(new Border
    {
        Background = WoodTexture,
        BorderBrush = Ink,
        BorderThickness = Flat,
        CornerRadius = new CornerRadius(8),
        Padding = new Thickness(5),
        Child = new Border
        {
            Background = PaperTexture,
            BorderBrush = Ink,
            BorderThickness = Flat,
            CornerRadius = new CornerRadius(5),
            Padding = padding,
            Child = child,
        }.Skinned("card"),
    }, "frame");

    /// <summary>Отблясък: горният пиксел на квадратче е по-светъл.</summary>
    public static Rectangle Shine() => new() { Fill = BevelLight, Height = P, VerticalAlignment = VerticalAlignment.Top, IsHitTestVisible = false };

    /// <summary>Рамката е спрайт (Skin), ако го има; иначе си остава нарисувана от кода.</summary>
    public static Border Skinned(this Border b, string sprite)
    {
        UiSkin.Set(b, sprite);
        return b;
    }

    /// <summary>Заглавна лента (като панделка) за раздел.</summary>
    /// Не е бутон: само текст с черта отдолу през цялата ширина.
    public static Border Ribbon(string text, string? icon = null) => new()
    {
        Background = Brushes.Transparent,
        BorderBrush = UiSkin.Line("dash") ?? MakeDash(),
        BorderThickness = new Thickness(0, 0, 0, P),
        Padding = new Thickness(2, 0, 2, 3),
        Margin = new Thickness(0, 12, 0, 8),
        HorizontalAlignment = HorizontalAlignment.Stretch,
        Child = IconText(icon, text, bold: true),
    };

    /// <summary>Табелка с мед (брой лешници и др.).</summary>
    public static Border Pill(UIElement content) => Skinned(new Border
    {
        Background = Honey,
        BorderBrush = Ink,
        BorderThickness = Flat,
        CornerRadius = new CornerRadius(10),
        Padding = new Thickness(8, 2, 10, 3),
        Child = content,
        VerticalAlignment = VerticalAlignment.Center,
    }, "pill");

    /// <summary>Подсказка (при посочване) в стила на играта.</summary>
    public static ToolTip Tip(string text) => new()
    {
        Content = Wrapped(text, 280),
        FontFamily = GameFont,
        Background = Cream,
        Foreground = Ink,
        BorderBrush = Ink,
        BorderThickness = new Thickness(2),
        Padding = new Thickness(8, 5, 8, 6),
    };

    internal static TextBlock Wrapped(string text, double maxWidth)
    {
        var t = RichText(text);
        t.TextWrapping = TextWrapping.Wrap;
        t.MaxWidth = maxWidth;
        return t;
    }

    /// <summary>Колко физически пиксела на точка за картинките (храна, портрет): big = 2 → „нормално“.</summary>
    public static int ArtScale(int big) => Math.Max(1, _k * big / 2);

    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<BitmapSource, BitmapSource> Shadows = new();

    /// <summary>
    /// Храна със сянка: под долния ѝ ред – тънка полупрозрачна черта (в краищата по-бледа),
    /// колкото е широко дъното. Ако рисунката стига до долу, става с един ред по-висока.
    /// </summary>
    public static BitmapSource WithShadow(BitmapSource art)
    {
        if (Shadows.TryGetValue(art, out var done)) return done;
        var conv = new FormatConvertedBitmap(art, PixelFormats.Bgra32, null, 0);
        int w = conv.PixelWidth, h = conv.PixelHeight, stride = w * 4;
        var src = new byte[h * stride];
        conv.CopyPixels(src, stride, 0);
        bool Solid(int x, int y) => src[y * stride + x * 4 + 3] > 128;
        int bottom = -1;
        for (int y = h - 1; y >= 0 && bottom < 0; y--)
            for (int x = 0; x < w; x++)
                if (Solid(x, y)) { bottom = y; break; }
        if (bottom < 0) return art;
        // Сянката: силуетът на самото нещо, 1 пиксел надолу и съвсем леко размазан, в топлия
        // кафяв на контурите – зад рисунката.
        int nh = h + 2;
        var sil = new double[nh, w];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
                if (Solid(x, y)) sil[y + 1, x] = 1;
        var px = new byte[nh * stride];
        // Леко размазване и бледо.
        int[,] k = { { 0, 1, 0 }, { 1, 8, 1 }, { 0, 1, 0 } };
        const double Strength = 45, KSum = 12;
        for (int y = 0; y < nh; y++)
            for (int x = 0; x < w; x++)
            {
                double sum = 0;
                for (int dy = -1; dy <= 1; dy++)
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        int yy = y + dy, xx = x + dx;
                        if (yy >= 0 && yy < nh && xx >= 0 && xx < w) sum += sil[yy, xx] * k[dy + 1, dx + 1];
                    }
                int i = y * stride + x * 4;
                byte a = (byte)(Strength * sum / KSum);
                if (a == 0) continue;
                px[i] = 30; px[i + 1] = 40; px[i + 2] = 70; px[i + 3] = a;   // Bgra: топло тъмнокафяво
            }
        // Отгоре – самата рисунка (където е плътна – тя; полупрозрачните ръбове – върху сянката).
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int si = y * stride + x * 4;
                byte sa = src[si + 3];
                if (sa == 0) continue;
                if (sa == 255 || px[si + 3] == 0) { Array.Copy(src, si, px, si, 4); continue; }
                double fa = sa / 255.0, ba = px[si + 3] / 255.0, oa = fa + ba * (1 - fa);
                for (int c = 0; c < 3; c++) px[si + c] = (byte)((src[si + c] * fa + px[si + c] * ba * (1 - fa)) / oa);
                px[si + 3] = (byte)(oa * 255);
            }
        var result = BitmapSource.Create(w, nh, 96, 96, PixelFormats.Bgra32, null, px, stride);
        result.Freeze();
        Shadows.Add(art, result);
        return result;
    }

    /// <summary>Пикселна картинка, увеличена без размазване на цели физически пиксели.</summary>
    public static Image Pixel(BitmapSource source, int pixelsPerDot)
    {
        var image = new Image
        {
            Source = source,
            Width = source.PixelWidth * pixelsPerDot / _dpi,
            Height = source.PixelHeight * pixelsPerDot / _dpi,
            SnapsToDevicePixels = true,
            Stretch = Stretch.Fill,
        };
        RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.NearestNeighbor);
        return image;
    }
}

/// <summary>Курсор „стрелка с +“ – там, където цъкане прави нова задача (календар, „По часове“).</summary>
internal static class PlusCursor
{
    private static System.Windows.Input.Cursor? _cursor;

    public static System.Windows.Input.Cursor Get()
    {
        if (_cursor != null) return _cursor;
        try { _cursor = Make(); }
        catch (Exception) { _cursor = System.Windows.Input.Cursors.Hand; }
        return _cursor;
    }

    private static System.Windows.Input.Cursor Make()
    {
        // Стрелката (# – тъмен контур, . – бяло) и „+“ в мед долу вдясно.
        string[] arrow =
        {
            "#           ",
            "##          ",
            "#.#         ",
            "#..#        ",
            "#...#       ",
            "#....#      ",
            "#.....#     ",
            "#......#    ",
            "#.......#   ",
            "#........#  ",
            "#.....#####  ",
            "#..#..#      ",
            "#.# #..#     ",
            "##  #..#     ",
            "#    #..#    ",
            "     ####    ",
        };
        const int size = 32;
        var px = new uint[size * size];
        const uint ink = 0xFF2B1D16, white = 0xFFFFFFFF, honey = 0xFFFFC94A;
        for (int y = 0; y < arrow.Length; y++)
            for (int x = 0; x < arrow[y].Length; x++)
                px[y * size + x] = arrow[y][x] == '#' ? ink : arrow[y][x] == '.' ? white : 0;
        // „+“: 9x9 с контур, в долния десен ъгъл.
        int ox = 13, oy = 13;
        for (int y = 0; y < 11; y++)
            for (int x = 0; x < 11; x++)
            {
                bool vbar = x >= 4 && x <= 6, hbar = y >= 4 && y <= 6;
                bool inside = (vbar && y >= 1 && y <= 9) || (hbar && x >= 1 && x <= 9);
                bool core = (x == 5 && y >= 2 && y <= 8) || (y == 5 && x >= 2 && x <= 8);
                if (inside) px[(oy + y) * size + ox + x] = core ? honey : ink;
            }
        var bmp = System.Windows.Media.Imaging.BitmapSource.Create(size, size, 96, 96, System.Windows.Media.PixelFormats.Bgra32, null, px, size * 4);
        var enc = new System.Windows.Media.Imaging.PngBitmapEncoder();
        enc.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bmp));
        using var png = new System.IO.MemoryStream();
        enc.Save(png);
        var bytes = png.ToArray();
        // .cur: заглавие, един запис (горещата точка – върхът на стрелката), после PNG.
        var cur = new System.IO.MemoryStream();
        var w = new System.IO.BinaryWriter(cur);
        w.Write((short)0); w.Write((short)2); w.Write((short)1);
        w.Write((byte)size); w.Write((byte)size); w.Write((byte)0); w.Write((byte)0);
        w.Write((short)0); w.Write((short)0);
        w.Write(bytes.Length); w.Write(22);
        w.Write(bytes);
        w.Flush();
        cur.Position = 0;
        return new System.Windows.Input.Cursor(cur);
    }
}
