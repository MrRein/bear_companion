using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Mecho;

/// <summary>
/// Скин на менюто и бутоните: цветовете на рамката (дървото), хартията, бутоните
/// и избраното. Засега има само класическия (дъб и мед); другите се добавят тук,
/// с frame_<id>.png – и тогава се купуват и сменят в гардероба → „Меню“.
/// </summary>
public sealed record UiTheme(
    string Id, string Name, int BasePrice,
    Color Ink, Color Wood, Color WoodDark, Color WoodLight,
    Color Paper, Color PaperDark, Color Tile, Color TileArt,
    Color Hover, Color Honey, Color Cream, Color Muted, Color Empty)
{
    /// <summary>Как се пази в купените неща (Owned).</summary>
    public string Key => "ui_" + Id;

    /// <summary>Цената – по рядкостта от loot_list.</summary>
    public int Price => Loot.PriceFor("theme:" + Id, BasePrice);
}

public static class UiThemes
{
    private static Color C(byte r, byte g, byte b) => Color.FromRgb(r, g, b);

    public static readonly UiTheme[] All =
    {
        // Цветовете – от палитрата и от рисуваните рамки (wood, ink, honey, tile).
        new("classic", "Дъб и мед", 0,
            C(46, 34, 47), C(135, 68, 90), C(87, 41, 63), C(230, 144, 78),
            C(255, 244, 230), C(255, 224, 184), C(255, 244, 230), C(255, 224, 184),
            C(255, 236, 183), C(249, 194, 43), C(255, 244, 230), C(150, 108, 108), C(253, 203, 176)),
    };

    public static UiTheme Find(string? id) => All.FirstOrDefault(t => t.Id == id) ?? All[0];

    public static bool Owns(SaveData save, UiTheme t) => t.Price == 0 || save.Owned.Contains(t.Key);

    /// <summary>Сложеният скин, ако е купен (иначе класическият).</summary>
    public static UiTheme Current(SaveData save) => Find(save.UiTheme) is var t && Owns(save, t) ? t : All[0];

    /// <summary>Малка картинка на скина: дървена рамка, хартия и меден бутон (за плочката).</summary>
    public static BitmapSource Preview(UiTheme t)
    {
        const int w = 30, h = 22;
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            void Box(Color c, double x, double y, double bw, double bh) => dc.DrawRectangle(new SolidColorBrush(c), null, new Rect(x, y, bw, bh));
            Box(t.Ink, 0, 0, w, h);
            Box(t.Wood, 1, 1, w - 2, h - 2);
            Box(t.WoodLight, 3, 2, 8, 1);
            Box(t.WoodDark, 16, 3, 9, 1);
            Box(t.Ink, 3, 4, w - 6, h - 7);
            Box(t.Paper, 4, 5, w - 8, h - 9);
            Box(t.PaperDark, 5, 6, 1, 1);
            Box(t.PaperDark, 10, 10, 1, 1);
            Box(t.Ink, 7, 8, 16, 7);           // бутонът
            Box(t.Honey, 8, 9, 14, 4);
            Box(t.Muted, 10, 11, 10, 1);
        }
        var bmp = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
        bmp.Render(visual);
        bmp.Freeze();
        return bmp;
    }
}
