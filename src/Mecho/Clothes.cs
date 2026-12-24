using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Mecho;

/// <summary>
/// Къде се облича дрехата. Layer е името на слоя в assets/bear (idle_shirt.png…).
/// Ако има Sprite, дрехата е рисунка assets/clothes/&lt;Sprite&gt;_&lt;Id&gt;.png, която се
/// слага на точката от слоя Layer (шапка, очила, шал); иначе слоят е сив шаблон.
/// </summary>
public sealed record Slot(string Id, string Name, string Icon, string Layer, string? Sprite = null, Anchor Anchor = Anchor.Bottom);

/// <summary>Коя точка на рисунката сяда на точката от слоя: долу (шапка), среда (очила), горе (шал).</summary>
public enum Anchor { Bottom, Center, Top }

public enum Pattern { None, Stripes, Dots, Checks }

/// <summary>Пижама: сет от горнище и долнище (скрити дрехи), купува се цяла.</summary>
public sealed record PajamaSet(string Id, string Name, int BasePrice, string Top, string Pants)
{
    /// <summary>Как се пази в купените дрехи (OwnedClothes).</summary>
    public string Key => "pajama_" + Id;

    /// <summary>Цената – по рядкостта от loot_list.</summary>
    public int Price => Loot.PriceFor("pajama:" + Id, BasePrice);
}

/// <summary>
/// Дреха. Шапката е рисунка assets/clothes/hat_&lt;Id&gt;.png, която сяда на точката
/// от &lt;anim&gt;_head.png. Другите дрехи оцветяват сивия шаблон &lt;anim&gt;_&lt;слот&gt;.png
/// с Main (и Alt за шарката). Ако има готова цветна лента &lt;anim&gt;_&lt;слот&gt;_&lt;Id&gt;.png,
/// се ползва тя: така може да се нарисува и уникална дреха.
/// </summary>
public sealed record Garment(string Id, string Name, string SlotId, int BasePrice, Color Main, Color Alt, Pattern Pattern = Pattern.None)
{
    /// <summary>Не се продава и не стои в гардероба (пижамата).</summary>
    public bool Hidden { get; init; }

    /// <summary>Цената – по рядкостта от loot_list (скритите – от кода).</summary>
    public int Price => Hidden ? BasePrice : Loot.PriceFor("cloth:" + Id, BasePrice);

    /// <summary>Блуза с дълъг ръкав: оцветява и ръкавите (иначе – къс ръкав, ръцете се виждат).</summary>
    public bool LongSleeves { get; init; }

    /// <summary>Пухкава плетка (пуловери, плетени ръкавички): мек контур и плетка по плата.</summary>
    public bool Fluffy { get; init; }

    /// <summary>Риза (с яка и копчета): в „Блузи“, но със своя иконка shirt.png.</summary>
    public bool Collar { get; init; }

    /// <summary>
    /// Обща сива иконка (assets/clothes/icons/&lt;Icon&gt;.png), оцветена като дрехата – за
    /// шапки и шалове с един и същ модел в различни цветове (hat, scarf).
    /// </summary>
    public string? Icon { get; init; }

    /// <summary>
    /// Чия рисунка ползва (hat_&lt;Art&gt;.png, icons/hat_&lt;Art&gt;.png, наместването): за
    /// цветни варианти на една сива рисунка (бинита, магьоснически шапки, шалове).
    /// </summary>
    public string? Art { get; init; }
    public string ArtId => Art ?? Id;

    /// <summary>Картинката в гардероба: assets/clothes/icons/&lt;вид&gt;.png.</summary>
    public string Kind => Icon ?? SlotId switch
    {
        "shirt" => Collar ? "shirt" : Fluffy ? "sweater" : LongSleeves ? "blouse" : "tee",
        _ => SlotId,
    };

    public Slot Slot => Clothes.SlotById(SlotId);
}

public static class Clothes
{
    public static readonly Slot Hat = new("hat", "Шапки", "hat", "head", "hat", Anchor.Bottom);
    public static readonly Slot Glasses = new("glasses", "Очила", "glasses", "face", "glasses", Anchor.Center);
    public static readonly Slot Neck = new("neck", "Аксесоари", "scarf", "neck", "neck", Anchor.Top);

    /// <summary>Напитката в лапата, докато пие (не е дреха; рисунка drink_&lt;id&gt;.png на точката _cup).</summary>
    public static readonly Slot Cup = new("cup", "Напитка", "tea", "cup", "drink", Anchor.Bottom);
    /// <summary>Предметът в лапата (четка, лейка) в doing*: рисунка tool_&lt;id&gt;.png, дръжката в средата, на точката _tool.</summary>
    public static readonly Slot Tool = new("tool", "Предмет", "pencil", "tool", "tool", Anchor.Center);

    /// <summary>Предмети в лапата, които са над ръкавите и ръкавиците и при item_below_arm.</summary>
    public static readonly HashSet<string> AboveArm = new() { "wateringcan", "scissors" };
    public static readonly Slot Shirt = new("shirt", "Блузи", "shirt", "shirt");
    public static readonly Slot Pants = new("pants", "Панталони", "pants", "pants");
    public static readonly Slot Shoes = new("shoes", "Обувки", "shoe", "shoes");
    public static readonly Slot Gloves = new("gloves", "Ръкавици", "glove", "gloves");

    /// <summary>В този ред се рисуват (шапката е най-отгоре).</summary>
    public static readonly Slot[] Slots = { Shoes, Pants, Shirt, Gloves, Neck, Glasses, Hat, Cup, Tool };

    /// <summary>В този ред са в гардероба.</summary>
    public static readonly Slot[] Shelves = { Hat, Glasses, Neck, Shirt, Pants, Shoes, Gloves };

    public static Slot SlotById(string id) => Slots.First(s => s.Id == id);

    private static Color C(byte r, byte g, byte b) => Color.FromRgb(r, g, b);

    /// <summary>Всички дрехи: вградените тук и новите от assets/clothes/clothes.json.</summary>
    public static readonly Garment[] All = WithCatalog(new Garment[]
    {
        new("beanie", "Шапка с помпон", "hat", 21, C(232, 59, 59), C(255, 255, 255)) { Icon = "hat" },
        // Сивите рисунки (hat_<id>.png и иконката) се оцветяват с цветовете на дрехата.
        new("beanie_blue", "Синя шапка с помпон", "hat", 21, C(77, 155, 230), C(77, 155, 230)) { Icon = "hat", Art = "beanie" },
        new("beanie_green", "Зелена шапка с помпон", "hat", 21, C(30, 188, 115), C(30, 188, 115)) { Icon = "hat", Art = "beanie" },
        new("beanie_honey", "Медена шапка с помпон", "hat", 24, C(249, 194, 43), C(249, 194, 43)) { Icon = "hat", Art = "beanie" },
        new("beanie_stripes", "Шапка с помпон на райета", "hat", 30, C(232, 59, 59), C(255, 255, 255), Pattern.Stripes) { Icon = "hat", Art = "beanie" },
        new("formal", "Официална шапка", "hat", 45, C(62, 53, 70), C(62, 53, 70)),
        new("formal_brown", "Кафява официална шапка", "hat", 45, C(135, 68, 90), C(135, 68, 90)) { Art = "formal" },
        new("formal_gray", "Сива официална шапка", "hat", 45, C(155, 171, 178), C(155, 171, 178)) { Art = "formal" },
        new("wizard", "Магьосническа шапка", "hat", 60, C(144, 94, 169), C(144, 94, 169)),
        new("wizard_stars", "Звездна магьосническа шапка", "hat", 75, C(77, 101, 180), C(249, 194, 43), Pattern.Dots) { Art = "wizard" },
        new("wizard_night", "Нощна магьосническа шапка", "hat", 75, C(62, 53, 70), C(255, 236, 183), Pattern.Dots) { Art = "wizard" },
        new("wizard_red", "Червена магьосническа шапка", "hat", 68, C(179, 56, 49), C(179, 56, 49)) { Art = "wizard" },
        new("chef", "Готварска шапка", "hat", 52, default, default),
        new("crown", "Корона на дизайнера", "hat", 158, default, default),

        // Тениски (къс ръкав).
        new("tee_red", "Червена тениска", "shirt", 15, C(232, 59, 59), C(232, 59, 59)),
        new("tee_white", "Бяла тениска", "shirt", 18, C(255, 255, 255), C(255, 255, 255)),
        new("tee_stripes", "Тениска на райета", "shirt", 30, C(251, 185, 84), C(255, 244, 230), Pattern.Stripes),
        new("tee_pink", "Розова тениска", "shirt", 21, C(237, 128, 153), C(237, 128, 153)),
        new("tee_green_dots", "Зелена тениска на точки", "shirt", 27, C(30, 188, 115), C(255, 236, 183), Pattern.Dots),

        // Блузи (дълъг тънък ръкав).
        new("sailor", "Моряшка блуза", "shirt", 38, C(255, 255, 255), C(77, 101, 180), Pattern.Stripes) { LongSleeves = true },
        new("hoodie", "Зелен суитшърт", "shirt", 45, C(30, 188, 115), C(30, 188, 115)) { LongSleeves = true },
        new("designer", "Лилава блуза на дизайнер", "shirt", 75, C(168, 132, 243), C(251, 185, 84), Pattern.Stripes) { LongSleeves = true },
        new("sweatshirt_gray", "Сив суитшърт", "shirt", 52, C(155, 171, 178), C(155, 171, 178)) { LongSleeves = true },

        // Ризи (дълъг ръкав, иконка с яка).
        new("plaid_shirt", "Риза каре", "shirt", 52, C(77, 101, 180), C(226, 237, 231), Pattern.Checks) { LongSleeves = true, Collar = true },
        new("shirt_white", "Бяла риза", "shirt", 38, C(255, 255, 255), C(255, 255, 255)) { LongSleeves = true, Collar = true },
        new("shirt_denim", "Дънкова риза", "shirt", 45, C(77, 155, 230), C(77, 155, 230)) { LongSleeves = true, Collar = true },

        // Пуловери (пухкави, дълъг ръкав).
        new("dots", "Жълт пуловер на точки", "shirt", 60, C(251, 185, 84), C(245, 125, 74), Pattern.Dots) { LongSleeves = true, Fluffy = true },
        new("sweater_red", "Червен пуловер", "shirt", 52, C(179, 56, 49), C(179, 56, 49)) { LongSleeves = true, Fluffy = true },
        new("cardigan", "Каре жилетка", "shirt", 68, C(144, 94, 169), C(251, 185, 84), Pattern.Checks) { LongSleeves = true, Fluffy = true },
        new("sweater_cream", "Кремав пухкав пуловер", "shirt", 68, C(255, 244, 230), C(255, 244, 230)) { LongSleeves = true, Fluffy = true },
        new("sweater_honey", "Меден пуловер", "shirt", 68, C(251, 185, 84), C(251, 185, 84)) { LongSleeves = true, Fluffy = true },
        new("sweater_winter", "Зимен пуловер на райета", "shirt", 82, C(179, 56, 49), C(255, 255, 255), Pattern.Stripes) { LongSleeves = true, Fluffy = true },
        new("sweater_lavender", "Лавандулов пуловер", "shirt", 75, C(234, 173, 237), C(234, 173, 237)) { LongSleeves = true, Fluffy = true },
        new("sweater_mint", "Ментов пуловер на точки", "shirt", 75, C(143, 248, 226), C(255, 255, 255), Pattern.Dots) { LongSleeves = true, Fluffy = true },

        new("jeans", "Дънки", "pants", 30, C(77, 101, 180), C(77, 101, 180)),
        new("jeans_blue", "Сини дънки", "pants", 30, C(77, 155, 230), C(77, 155, 230)),
        new("brown", "Кафяви панталонки", "pants", 21, C(76, 62, 36), C(76, 62, 36)),
        new("plaid", "Карирани панталони", "pants", 45, C(179, 56, 49), C(62, 53, 70), Pattern.Checks),
        new("pants_black", "Черни панталони", "pants", 30, C(49, 54, 56), C(49, 54, 56)),
        new("pants_pink_dots", "Розови на точки", "pants", 38, C(237, 128, 153), C(255, 255, 255), Pattern.Dots),
        new("pants_cargo", "Зелени карго", "pants", 38, C(103, 102, 51), C(103, 102, 51)),

        new("sneakers", "Червени гуменки", "shoes", 30, C(232, 59, 59), C(232, 59, 59)),
        new("boots", "Жълти ботуши", "shoes", 38, C(249, 194, 43), C(249, 194, 43)),
        new("slippers", "Розови пантофи", "shoes", 30, C(237, 128, 153), C(255, 255, 255), Pattern.Dots),
        new("sneakers_blue", "Сини гуменки", "shoes", 30, C(77, 101, 180), C(77, 101, 180)),
        new("sneakers_white", "Бели маратонки", "shoes", 38, C(255, 255, 255), C(255, 255, 255)),
        new("shoes_brown", "Кафяви обувки", "shoes", 38, C(76, 62, 36), C(76, 62, 36)),

        new("white", "Бели ръкавички", "gloves", 21, C(255, 255, 255), C(255, 255, 255)),
        new("winter", "Зимни на райета", "gloves", 30, C(77, 155, 230), C(255, 255, 255), Pattern.Stripes) { Fluffy = true },
        new("garden", "Градинарски", "gloves", 30, C(145, 219, 105), C(145, 219, 105)),
        new("gloves_red", "Червени ръкавички", "gloves", 22, C(232, 59, 59), C(232, 59, 59)),
        new("mittens", "Пухкави палчики", "gloves", 38, C(255, 224, 184), C(255, 224, 184)) { Fluffy = true },
        new("gloves_pink_dots", "Розови на точки", "gloves", 30, C(237, 128, 153), C(255, 255, 255), Pattern.Dots),

        // Аксесоари (рисунки на точка): очила при очите, шал/папийонка под брадичката.
        new("round", "Кръгли очила", "glasses", 30, default, default),
        new("sun", "Слънчеви очила", "glasses", 38, default, default),
        new("heart", "Очила сърчица", "glasses", 45, default, default),
        new("artist", "Очила на художник", "glasses", 60, default, default),
        new("gold", "Жълти очила", "glasses", 45, default, default),
        new("scarf_red", "Червен шал", "neck", 30, C(179, 56, 49), C(179, 56, 49)) { Icon = "scarf" },
        new("scarf_blue", "Син шал", "neck", 30, C(77, 155, 230), C(77, 155, 230)) { Icon = "scarf", Art = "scarf_red" },
        new("scarf_green", "Зелен шал", "neck", 30, C(30, 188, 115), C(30, 188, 115)) { Icon = "scarf", Art = "scarf_red" },
        new("scarf_stripes", "Шал на райета", "neck", 38, C(232, 59, 59), C(255, 255, 255), Pattern.Stripes) { Icon = "scarf", Art = "scarf_red" },
        new("bowtie", "Папийонка", "neck", 30, default, default),
        new("nut_necklace", "Колие с лешник", "neck", 68, default, default),

        // Пижамите: облича се сама вечер (виж PetWindow.Furniture.cs). Купуват се като сет
        // (PajamaSets), не поотделно, затова горнището и долнището са скрити.
        new("pj_top", "Пижама", "shirt", 0, C(143, 211, 255), C(255, 255, 255), Pattern.Dots) { Hidden = true, LongSleeves = true },
        new("pj_pants", "Пижама", "pants", 0, C(143, 211, 255), C(255, 255, 255), Pattern.Stripes) { Hidden = true },
        new("pj_pink_top", "Пижама", "shirt", 0, C(237, 128, 153), C(255, 255, 255), Pattern.Dots) { Hidden = true, LongSleeves = true },
        new("pj_pink_pants", "Пижама", "pants", 0, C(237, 128, 153), C(237, 128, 153)) { Hidden = true },
        new("pj_stars_top", "Пижама", "shirt", 0, C(72, 74, 119), C(249, 194, 43), Pattern.Dots) { Hidden = true, LongSleeves = true },
        new("pj_stars_pants", "Пижама", "pants", 0, C(72, 74, 119), C(249, 194, 43), Pattern.Dots) { Hidden = true },
        new("pj_honey_top", "Пижама", "shirt", 0, C(251, 185, 84), C(230, 144, 78), Pattern.Checks) { Hidden = true, LongSleeves = true },
        new("pj_honey_pants", "Пижама", "pants", 0, C(251, 185, 84), C(230, 144, 78), Pattern.Checks) { Hidden = true },
        new("pj_mint_top", "Пижама", "shirt", 0, C(143, 248, 226), C(255, 255, 255), Pattern.Stripes) { Hidden = true, LongSleeves = true },
        new("pj_mint_pants", "Пижама", "pants", 0, C(143, 248, 226), C(255, 255, 255), Pattern.Stripes) { Hidden = true },
        new("pj_cloud_top", "Пижама", "shirt", 0, C(255, 244, 230), C(255, 244, 230)) { Hidden = true, LongSleeves = true, Fluffy = true },
        new("pj_cloud_pants", "Пижама", "pants", 0, C(255, 244, 230), C(255, 244, 230)) { Hidden = true },
        new("pj_forest_top", "Пижама", "shirt", 0, C(35, 144, 99), C(84, 126, 100), Pattern.Checks) { Hidden = true, LongSleeves = true },
        new("pj_forest_pants", "Пижама", "pants", 0, C(35, 144, 99), C(35, 144, 99)) { Hidden = true },
        new("nightcap", "Сънчо шапчица", "hat", 0, C(77, 101, 180), C(77, 101, 180)) { Hidden = true },   // на мечето – в цвета на пижамата

        // Предметите в лапата (виж PetWindow.Drinking.cs).
        new("paintbrush_red", "Червена четка", "tool", 0, default, default) { Hidden = true },
        new("paintbrush_blue", "Синя четка", "tool", 0, default, default) { Hidden = true },
        new("wateringcan", "Лейка", "tool", 0, default, default) { Hidden = true },
        new("shovel", "Лопатка", "tool", 0, default, default) { Hidden = true },
        new("scissors", "Ножица", "tool", 0, default, default) { Hidden = true },
        new("knitting", "Куки с прежда", "tool", 0, default, default) { Hidden = true },
        new("dumbbell", "Гиричка", "tool", 0, default, default) { Hidden = true },
    });

    /// <summary>
    /// Нови дрехи без програмиране: assets/clothes/clothes.json (редактира се и от
    /// GitHub). Дреха със същото id заменя вградената. Шапка, очила и шал искат и
    /// рисунка (hat_&lt;id&gt;.png и т.н.); без нея не се показват.
    /// </summary>
    /// <summary>
    /// Наместване на шапка, очила и аксесоар: [надясно, надолу] в пиксели спрямо обичайното
    /// място (clothes.json → offsets; прави се с tools/clothes_sheet.py wear / import-wear).
    /// </summary>
    public static readonly Dictionary<string, (int X, int Y)> Offsets = LoadOffsets();

    private static Dictionary<string, (int X, int Y)> LoadOffsets()
    {
        var map = new Dictionary<string, (int X, int Y)>();
        try
        {
            string path = System.IO.Path.Combine(AppContext.BaseDirectory, "assets", "clothes", "clothes.json");
            if (!System.IO.File.Exists(path)) return map;
            using var doc = System.Text.Json.JsonDocument.Parse(System.IO.File.ReadAllText(path),
                new System.Text.Json.JsonDocumentOptions { CommentHandling = System.Text.Json.JsonCommentHandling.Skip, AllowTrailingCommas = true });
            if (!doc.RootElement.TryGetProperty("offsets", out var offs)) return map;
            foreach (var o in offs.EnumerateObject())
                if (o.Value.ValueKind == System.Text.Json.JsonValueKind.Array && o.Value.GetArrayLength() == 2)
                    map[o.Name] = (o.Value[0].GetInt32(), o.Value[1].GetInt32());
        }
        catch (Exception ex)
        {
            CrashLog.Write(ex);
        }
        return map;
    }

    private static Garment[] WithCatalog(Garment[] builtIn)
    {
        var all = builtIn.ToList();
        try
        {
            string path = System.IO.Path.Combine(AppContext.BaseDirectory, "assets", "clothes", "clothes.json");
            if (!System.IO.File.Exists(path)) return builtIn;
            using var doc = System.Text.Json.JsonDocument.Parse(System.IO.File.ReadAllText(path),
                new System.Text.Json.JsonDocumentOptions { CommentHandling = System.Text.Json.JsonCommentHandling.Skip, AllowTrailingCommas = true });
            foreach (var e in doc.RootElement.GetProperty("garments").EnumerateArray())
            {
                string Str(string name, string fallback = "") => e.TryGetProperty(name, out var v) && v.ValueKind == System.Text.Json.JsonValueKind.String ? v.GetString()! : fallback;
                string id = Str("id"), slot = Str("slot");
                if (id.Length == 0 || !Slots.Any(x => x.Id == slot)) continue;
                var s = SlotById(slot);
                if (s.Sprite != null && !System.IO.File.Exists(System.IO.Path.Combine(AppContext.BaseDirectory, "assets", "clothes", $"{s.Sprite}_{id}.png"))) continue;
                int price = e.TryGetProperty("price", out var p) && p.TryGetInt32(out int n) ? n : 10;
                var main = Hex(Str("color", "#d64a46"));
                var alt = Hex(Str("color2", Str("color", "#d64a46")));
                var pattern = Str("pattern").ToLowerInvariant() switch
                {
                    "stripes" or "райета" => Pattern.Stripes,
                    "dots" or "точки" => Pattern.Dots,
                    "checks" or "каре" => Pattern.Checks,
                    _ => Pattern.None,
                };
                all.RemoveAll(g => g.Id == id);
                all.Add(new Garment(id, Str("name", id), slot, price, main, alt, pattern)
                {
                    LongSleeves = Str("sleeves").ToLowerInvariant() is "long" or "дълъг",
                    Fluffy = e.TryGetProperty("fluffy", out var fl) && fl.ValueKind == System.Text.Json.JsonValueKind.True,
                });
            }
        }
        catch (Exception ex)
        {
            CrashLog.Write(ex);   // счупен файл: остават вградените
        }
        return all.ToArray();
    }

    private static Color Hex(string hex)
    {
        try { return (Color)ColorConverter.ConvertFromString(hex.StartsWith('#') ? hex : "#" + hex); }
        catch { return C(179, 56, 49); }
    }

    /// <summary>Пижамите (сетове): горнище и долнище, с нощната шапка и пантофите. Нито една не е
    /// отключена от началото – първата (от подарък или магазина) носи и сънчо шапчицата и пижамен ден.</summary>
    public static readonly PajamaSet[] PajamaSets =
    {
        new("classic", "Синя пижама", 30, "pj_top", "pj_pants"),
        new("pink", "Розова на точки", 30, "pj_pink_top", "pj_pink_pants"),
        new("stars", "Звездна пижама", 38, "pj_stars_top", "pj_stars_pants"),
        new("honey", "Медено каре", 38, "pj_honey_top", "pj_honey_pants"),
        new("mint", "Ментова на райе", 30, "pj_mint_top", "pj_mint_pants"),
        new("cloud", "Пухкава облачна", 52, "pj_cloud_top", "pj_cloud_pants"),
        new("forest", "Горска каре", 38, "pj_forest_top", "pj_forest_pants"),
    };

    public static PajamaSet PajamaById(string? id) => PajamaSets.FirstOrDefault(p => p.Id == id) ?? PajamaSets[0];

    public static bool Owns(SaveData save, PajamaSet p) => save.OwnedClothes.Contains(p.Key);

    /// <summary>Има ли поне една пижама (без нея – няма пижама вечер, сънчо шапчица и пижамен ден).</summary>
    public static bool HasPajama(SaveData save) => PajamaSets.Any(p => Owns(save, p));

    /// <summary>Избраната пижама, ако е негова (иначе първата негова; няма – null).</summary>
    public static PajamaSet? CurrentPajama(SaveData save) =>
        PajamaById(save.Pajama) is var p && Owns(save, p) ? p : PajamaSets.FirstOrDefault(x => Owns(save, x));

    /// <summary>Пижамата като дрехи (слот → дреха), които сменят облеклото вечер; със или без сънчо шапчицата.</summary>
    public static Dictionary<string, string> PajamaOutfit(PajamaSet p, bool nightcap = true)
    {
        var outfit = new Dictionary<string, string> { ["shirt"] = p.Top, ["pants"] = p.Pants, ["shoes"] = "slippers" };
        if (nightcap) outfit["hat"] = Nightcap;
        return outfit;
    }

    /// <summary>Сънчо шапчицата: отделен предмет в раздела „Пижами“ (слага се или се маха за нощта).</summary>
    public const string Nightcap = "nightcap";

    /// <summary>Иконката на пижамата: сивата icons/pajama.png, оцветена като горнището.</summary>
    public static Garment PajamaIcon(PajamaSet p) =>
        (Find(p.Top) ?? All[0]) with { Id = p.Key, Name = p.Name, Icon = "pajama" };

    public static Garment? Find(string? id) => id == null ? null : All.FirstOrDefault(g => g.Id == id) ?? GuitarTool(id);

    /// <summary>Китарата в лапите: guitar, guitar_electric… (рисунка tool_&lt;id&gt;.png, по една на скин).</summary>
    private static readonly Dictionary<string, Garment> Guitars = new();

    private static Garment? GuitarTool(string id)
    {
        if (!id.StartsWith("guitar")) return null;
        lock (Guitars)
        {
            if (!Guitars.TryGetValue(id, out var g)) Guitars[id] = g = new Garment(id, "Китара", "tool", 0, default, default) { Hidden = true };
            return g;
        }
    }

    public static bool Owns(SaveData save, Garment g) => save.OwnedClothes.Contains(g.Id);

    public static Garment? Worn(SaveData save, Slot slot) =>
        save.Outfit.TryGetValue(slot.Id, out var id) ? Find(id) : null;

    public static bool IsWorn(SaveData save, Garment g) => Worn(save, g.Slot) == g;
}

/// <summary>
/// Облича кадрите: върху мечока слага оцветените шаблони и шапката.
/// Кадърът е по-висок с HatRoom пиксела отгоре, за да има място за шапката.
/// Готовите кадри се пазят, докато не се смени облеклото.
/// </summary>
public sealed class Dresser
{
    public const int HatRoom = 12;

    /// <summary>Анимации, в които лапите държат нещо пред гърдите: без шал/папийонка/колие.</summary>
    /// <summary>Анимации с предмет в лапата (точката _tool): doing*, knit*, guitar*.</summary>
    public static bool HoldsTool(string anim) => anim.StartsWith("doing") || anim.StartsWith("knit") || anim.StartsWith("guitar");

    public static readonly HashSet<string> HandsBusy = new()
    {
        "knit", "knit_tired", "guitar", "guitar_tired",
        "read", "read_sleep", "game", "game_tired", "write", "write_tired", "write_sit", "write_sit_tired", "dice_sit_boardgame", "dice_sit_boardgame_tired", "focus", "focus_tired", "draw", "draw_tired",
        "focus_write", "doing", "doing_tired", "doing_sit", "doing_sit_tired", "eat", "eat_hold",
        "sit_drinking", "sit_drinking_sip", "sit_drinking_blow", "cook", "cook_tired", "dice", "hold", "hold_walk",
    };

    // Готовите кадри (мечокът с дрехите) – по облекло. Пазим няколко облекла: иначе
    // всяка смяна (чашата в лапата при пиене, пижамата…) изтриваше всичко и
    // следващите кадри се рисуваха наново точно когато трябва да се покажат
    // (накъсване/премигване).
    private readonly Dictionary<string, Dictionary<(string, int), BitmapSource>> _caches = new();
    private readonly List<string> _recent = new();
    private Dictionary<(string, int), BitmapSource> _cache = new();
    private SpriteLibrary? _lib;
    private string _key = "";

    public BitmapSource Frame(SpriteLibrary lib, string anim, int index, IReadOnlyDictionary<string, string> outfit)
    {
        // Ключът за облеклото се прави наново само ако нещо се е сменило (иначе
        // всеки кадър правеше нов низ с LINQ).
        string key = SameOutfit(outfit) ? _lastKey : MakeKey(outfit);
        if (!ReferenceEquals(lib, _lib))
        {
            _previews.Clear();
            _caches.Clear();
            _recent.Clear();
            _lib = lib;
            _key = "";
        }
        if (key != _key)
        {
            if (!_caches.TryGetValue(key, out var c))
            {
                c = new Dictionary<(string, int), BitmapSource>();
                _caches[key] = c;
            }
            _cache = c;
            _key = key;
            _recent.Remove(key);
            _recent.Add(key);
            while (_recent.Count > 6)
            {
                _caches.Remove(_recent[0]);
                _recent.RemoveAt(0);
            }
        }
        if (_cache.TryGetValue((anim, index), out var done)) return done;
        done = Dress(lib, anim, index, outfit, Book);
        // All animations together have ~400 frames; the old limit (400) wiped the whole
        // cache right when it filled up, and every frame was composed again on screen.
        if (_cache.Count > MaxCachedFrames) _cache.Clear();
        _cache[(anim, index)] = done;
        if (WarmAhead) QueueWarm(lib, anim, outfit);
        return done;
    }

    private const int MaxCachedFrames = 1024;

    // ── Warm-up: the rest of an animation is composed ahead, while the app is idle ──

    /// <summary>
    /// Only for the bear's own dresser: when a frame is composed on screen, the other
    /// frames of the same animation (and, after an outfit change, the most common
    /// animations) are composed in idle time – so they are ready before they are shown.
    /// </summary>
    public bool WarmAhead { get; init; }

    /// <summary>Animations the bear shows most; composed first after an outfit change.</summary>
    private static readonly string[] Common = { "idle", "walk", "drag", "happy" };

    private readonly Queue<(string Anim, int Index)> _warm = new();
    private readonly HashSet<string> _warmedAnims = new();
    private string _warmKey = "";
    private IReadOnlyDictionary<string, string>? _warmOutfit;
    private bool _warmScheduled;

    private void QueueWarm(SpriteLibrary lib, string anim, IReadOnlyDictionary<string, string> outfit)
    {
        if (_warmKey != _key)
        {
            // New outfit: whatever was waiting is for the old one.
            _warm.Clear();
            _warmedAnims.Clear();
            _warmKey = _key;
            _warmOutfit = new Dictionary<string, string>(outfit);
            foreach (var common in Common)
                if (lib.Has(common)) Enqueue(lib, common);
        }
        Enqueue(lib, anim);
        if (_warm.Count > 0 && !_warmScheduled)
        {
            _warmScheduled = true;
            System.Windows.Threading.Dispatcher.CurrentDispatcher.BeginInvoke(
                System.Windows.Threading.DispatcherPriority.ApplicationIdle, new Action(WarmStep));
        }
    }

    private void Enqueue(SpriteLibrary lib, string anim)
    {
        if (!_warmedAnims.Add(anim)) return;
        int count = lib.Get(anim).Frames.Length;
        for (int i = 0; i < count; i++)
            if (!_cache.ContainsKey((anim, i))) _warm.Enqueue((anim, i));
    }

    /// <summary>Composes queued frames for at most ~4 ms, then yields until the app is idle again.</summary>
    private void WarmStep()
    {
        _warmScheduled = false;
        if (_lib == null || _warmOutfit == null || _warmKey != _key) return;
        var watch = System.Diagnostics.Stopwatch.StartNew();
        while (_warm.Count > 0 && watch.Elapsed.TotalMilliseconds < 4)
        {
            var (anim, index) = _warm.Dequeue();
            if (_cache.ContainsKey((anim, index))) continue;
            if (_cache.Count > MaxCachedFrames) return;
            _cache[(anim, index)] = Dress(_lib, anim, index, _warmOutfit, Book);
        }
        if (_warm.Count > 0)
        {
            _warmScheduled = true;
            System.Windows.Threading.Dispatcher.CurrentDispatcher.BeginInvoke(
                System.Windows.Threading.DispatcherPriority.ApplicationIdle, new Action(WarmStep));
        }
    }

    private string?[] _lastValues = Array.Empty<string?>();
    private string? _lastBook;
    private string _lastKey = "";

    private bool SameOutfit(IReadOnlyDictionary<string, string> outfit)
    {
        var slots = Clothes.Slots;
        if (_lastValues.Length != slots.Length || _lastBook != Book) return false;
        for (int i = 0; i < slots.Length; i++)
        {
            outfit.TryGetValue(slots[i].Id, out var id);
            if (id != _lastValues[i]) return false;
        }
        return true;
    }

    private string MakeKey(IReadOnlyDictionary<string, string> outfit)
    {
        var slots = Clothes.Slots;
        _lastValues = new string?[slots.Length];
        for (int i = 0; i < slots.Length; i++)
        {
            outfit.TryGetValue(slots[i].Id, out var id);
            _lastValues[i] = id;
        }
        _lastBook = Book;
        _lastKey = string.Join(",", _lastValues.Select(v => v ?? "")) + "|" + Book;
        return _lastKey;
    }

    private readonly Dictionary<string, BitmapSource?> _previews = new();

    /// <summary>
    /// Само дрехата, без мечока (за гардероба): шапката е нейната рисунка, а
    /// другите са оцветеният шаблон от първия кадър на „стои“, изрязан плътно.
    /// </summary>
    public BitmapSource? Preview(SpriteLibrary lib, Garment g)
    {
        if (!ReferenceEquals(lib, _lib))
        {
            _caches.Clear();
            _recent.Clear();
            _cache = new Dictionary<(string, int), BitmapSource>();
            _key = "";
            _previews.Clear();
            _lib = lib;
        }
        if (_previews.TryGetValue(g.Id, out var done)) return done;
        done = MakePreview(lib, g);
        _previews[g.Id] = done;
        return done;
    }

    private static BitmapSource? MakePreview(SpriteLibrary lib, Garment g)
    {
        var slot = g.Slot;
        // Своя цветна иконка: assets/clothes/icons/<слот>_<id>.png (hat_crown.png…).
        // Сива – оцветява се с цветовете на дрехата.
        if (lib.Clothes("icons/" + (slot.Sprite ?? slot.Id) + "_" + g.ArtId) is { } ownIcon) return TintIfGray(ownIcon, g);
        // Рисунките (шапка, очила, шал) без обща иконка – самата рисунка, която облича.
        if (slot.Sprite != null && g.Icon == null) return lib.Clothes(slot.Sprite + "_" + g.ArtId) is { } worn ? TintIfGray(worn, g) : null;
        // Обща сива иконка: assets/clothes/icons/<вид>.png, оцветена като дрехата.
        if (lib.Clothes("icons/" + g.Kind) is { } icon)
        {
            int iw = icon.PixelWidth, ih = icon.PixelHeight;
            var ipx = new uint[iw * (ih + HatRoom)];
            Paint(ipx, iw, Pixels(icon), iw, ih, g);
            var iconFull = BitmapSource.Create(iw, ih + HatRoom, 96, 96, PixelFormats.Bgra32, null, ipx, iw * 4);
            var iconCrop = new CroppedBitmap(iconFull, new System.Windows.Int32Rect(0, HatRoom, iw, ih));
            iconCrop.Freeze();
            return iconCrop;
        }
        if (slot.Sprite != null) return lib.Clothes(slot.Sprite + "_" + g.ArtId) is { } art ? TintIfGray(art, g) : null;
        var own = Pick(lib.Layer("idle", slot.Layer + "_" + g.Id), 0);
        var mask = own ?? Pick(lib.Layer("idle", slot.Layer), 0);
        if (mask == null) return null;
        int w = mask.PixelWidth, h = mask.PixelHeight;
        var px = new uint[w * (h + HatRoom)];
        if (own != null) Blit(px, w, h + HatRoom, Pixels(own), w, h, 0, HatRoom);
        else Paint(px, w, Pixels(mask), w, h, g);

        // Плътно изрязване около дрехата.
        int minX = w, minY = h + HatRoom, maxX = -1, maxY = -1;
        for (int i = 0; i < px.Length; i++)
        {
            if (px[i] >> 24 == 0) continue;
            int x = i % w, y = i / w;
            minX = Math.Min(minX, x);
            maxX = Math.Max(maxX, x);
            minY = Math.Min(minY, y);
            maxY = Math.Max(maxY, y);
        }
        if (maxX < 0) return null;
        var full = BitmapSource.Create(w, h + HatRoom, 96, 96, PixelFormats.Bgra32, null, px, w * 4);
        var crop = new CroppedBitmap(full, new System.Windows.Int32Rect(minX, minY, maxX - minX + 1, maxY - minY + 1));
        crop.Freeze();
        return crop;
    }

    /// <summary>
    /// Книгата, която чете (book_1 … book_6 в assets/clothes): рисува се най-отгоре,
    /// над шала и дрехите, където я има в кадъра (точката &lt;anim&gt;_book.png).
    /// </summary>
    public string? Book { get; set; }

    /// <summary>Слоевете на ръцете и краката (от картата на дрехите), които са над аксесоарите.</summary>
    private static readonly string[] LimbLayers = { "sleeves", "gloves", "shoes", "holes" };

    /// <summary>Ръкавите и ръкавиците – над предмета в лапата, ако анимацията е с item_below_arm.</summary>
    private static readonly string[] ArmLayers = { "sleeves", "gloves" };

    private readonly System.Runtime.CompilerServices.ConditionalWeakTable<BitmapSource, BitmapSource> _arms = new();

    /// <summary>
    /// Само ръкавите и ръкавиците от облечения кадър (останалото прозрачно) – слага се над
    /// това, което държи отделно от кадъра (храна, подарък, саксия), за item_below_arm.
    /// Null, ако в кадъра няма ръце по картата.
    /// </summary>
    public BitmapSource? Arms(SpriteLibrary lib, string anim, int index, BitmapSource dressed)
    {
        if (_arms.TryGetValue(dressed, out var done)) return done;
        int w = dressed.PixelWidth, H = dressed.PixelHeight;
        var src = Pixels(dressed);
        var px = new uint[w * H];
        bool any = false;
        foreach (var layer in ArmLayers)
        {
            if (Pick(lib.Layer(anim, layer), index) is not { } arm) continue;
            var armPx = Pixels(arm);
            int aw = arm.PixelWidth;
            for (int i = 0; i < armPx.Length; i++)
            {
                if (armPx[i] >> 24 == 0) continue;
                int x = i % aw, y = i / aw + HatRoom;
                if (x >= w || y >= H) continue;
                px[y * w + x] = src[y * w + x];
                any = true;
            }
        }
        if (!any) return null;
        var bmp = BitmapSource.Create(w, H, 96, 96, PixelFormats.Bgra32, null, px, w * 4);
        bmp.Freeze();
        _arms.Add(dressed, bmp);
        return bmp;
    }

    private static BitmapSource Dress(SpriteLibrary lib, string anim, int index, IReadOnlyDictionary<string, string> outfit, string? book)
    {
        var frames = lib.Get(anim).Frames;
        var baseFrame = frames[index % frames.Length];
        int w = baseFrame.PixelWidth, h = baseFrame.PixelHeight, H = h + HatRoom;
        var px = new uint[w * H];
        Blit(px, w, H, Pixels(baseFrame), w, h, 0, HatRoom);
        uint[]? under = null;
        bool frontDone = false;

        // Ръцете и краката – над шала, очилата и шапката: това, което картата на дрехите
        // води за ръкав (тъмночервено), ръкавица (зелено) и обувка (жълто) – с дреха или
        // без (само с шал лапата пак е пред него) – и „дупките“ (<anim>_holes.png): неоцветеното
        // или в непознат цвят под врата – книга, лъжица… Сивото „отпред“ не изрязва.
        void RestoreFront()
        {
            if (frontDone) return;
            frontDone = true;
            if (under == null) return;
            foreach (var layer in LimbLayers)
            {
                if (Pick(lib.Layer(anim, layer), index) is not { } limb) continue;
                var limbPx = Pixels(limb);
                int lw = limb.PixelWidth;
                for (int i = 0; i < limbPx.Length; i++)
                {
                    if (limbPx[i] >> 24 == 0) continue;
                    int x = i % lw, y = i / lw;
                    if (x < w && y + HatRoom < H) px[(y + HatRoom) * w + x] = under[(y + HatRoom) * w + x];
                }
            }
        }

        foreach (var slot in Clothes.Slots)
        {
            if (!outfit.TryGetValue(slot.Id, out var id)) continue;
            // Предметът в лапата (карти, китара, четка…) и напитката не са дрехи от гардероба:
            // стига им рисунката (tool_<id>.png, drink_<id>.png). Преди искаха и запис в
            // списъка с дрехите – картите и китарата ги нямаше там и не се показваха.
            var g = Clothes.Find(id);
            bool prop = slot == Clothes.Tool || slot == Clothes.Cup;
            if (!prop && (g == null || g.SlotId != slot.Id)) continue;
            // Лапите държат нещо пред гърдите (книжка, джойстик, молив, чаша, четка,
            // лейка…): шалът, папийонката и колието не се рисуват – иначе са върху предмета.
            if (slot == Clothes.Neck && (HandsBusy.Contains(anim) || lib.Layer(anim, "book") != null)) continue;
            // Чашата е най-отгоре: първо ръцете отпред се връщат над аксесоарите.
            // Предметът в лапите (четка, лейка, китара) също: иначе лапата отпред го покрива.
            if (slot == Clothes.Cup || slot == Clothes.Tool) RestoreFront();
            if (slot.Sprite != null)
            {
                // Рисунка на точка: шапка (долният ѝ ред на точката), очила (средата),
                // шал (горният ред). Без точка в тази анимация (сън) не се слага.
                string artId = g?.ArtId ?? id;
                var art = lib.Clothes(slot.Sprite + "_" + artId);
                // Сива рисунка (шапка с помпон, шал, официална…) – в цветовете на дрехата;
                // сънчо шапчицата – в цвета на горнището на пижамата.
                if (art != null && g != null)
                {
                    var tint = g;
                    if (id == Clothes.Nightcap && outfit.TryGetValue(Clothes.Shirt.Id, out var topId) && Clothes.Find(topId) is { } pjTop)
                        tint = g with { Main = pjTop.Main, Alt = pjTop.Alt, Pattern = pjTop.Pattern };
                    art = TintIfGray(art, tint);
                }
                var point = Pick(lib.Layer(anim, slot.Layer), index);
                if (art == null || point == null) continue;
                var anchor = FirstPixel(Pixels(point), point.PixelWidth, point.PixelHeight);
                if (anchor == null) continue;
                var (ax, ay) = anchor.Value;
                int top = slot.Anchor switch
                {
                    Anchor.Bottom => ay - art.PixelHeight + 1,
                    Anchor.Center => ay - art.PixelHeight / 2,
                    _ => ay,
                };
                if (Clothes.Offsets.TryGetValue(slot.Sprite + "_" + artId, out var nudge)) { ax += nudge.X; top += nudge.Y; }
                // Шал, очила и шапка са под ръцете: лапа пред тялото (слоят
                // <anim>_front.png) остава отгоре. Снимката е от преди първия аксесоар.
                if (slot != Clothes.Cup && slot != Clothes.Tool && !frontDone) under ??= (uint[])px.Clone();
                // item_below_arm (anim.json): предметът е под ръкавите и ръкавиците – там не се рисува.
                if ((slot == Clothes.Tool || slot == Clothes.Cup) && lib.Get(anim).ItemBelowArm && !Clothes.AboveArm.Contains(id))
                {
                    var beforeItem = (uint[])px.Clone();
                    Blit(px, w, H, Pixels(art), art.PixelWidth, art.PixelHeight, ax - art.PixelWidth / 2, top + HatRoom);
                    foreach (var layer in ArmLayers)
                    {
                        if (Pick(lib.Layer(anim, layer), index) is not { } arm) continue;
                        var armPx = Pixels(arm);
                        int aw = arm.PixelWidth;
                        for (int i = 0; i < armPx.Length; i++)
                        {
                            if (armPx[i] >> 24 == 0) continue;
                            int x = i % aw, y = i / aw;
                            if (x < w && y + HatRoom < H) px[(y + HatRoom) * w + x] = beforeItem[(y + HatRoom) * w + x];
                        }
                    }
                    continue;
                }
                Blit(px, w, H, Pixels(art), art.PixelWidth, art.PixelHeight, ax - art.PixelWidth / 2, top + HatRoom);
                continue;
            }

            // Нарисувана дреха (цветна) или сив шаблон, който оцветяваме.
            if (g == null) continue;
            var own = Pick(lib.Layer(anim, slot.Layer + "_" + g.Id), index);
            if (own != null)
            {
                Blit(px, w, H, Pixels(own), own.PixelWidth, own.PixelHeight, 0, HatRoom);
                continue;
            }
            var mask = Pick(lib.Layer(anim, slot.Layer), index);
            if (mask == null) continue;
            var maskPx = (uint[])Pixels(mask).Clone();   // changed below (long sleeves)
            // Дълъг ръкав: и ръкавите (тъмночервеното от картата) са в цвета на блузата.
            if (g.LongSleeves && Pick(lib.Layer(anim, "sleeves"), index) is { } sleeves)
            {
                var sleevePx = Pixels(sleeves);
                for (int i = 0; i < Math.Min(maskPx.Length, sleevePx.Length); i++)
                    if (sleevePx[i] >> 24 != 0) maskPx[i] = sleevePx[i];
            }
            var (refX, refY) = Pick(lib.Layer(anim, "neck"), index) is { } neck && FirstPoint(neck) is var (nx, ny) ? (nx, ny) : (0, 0);
            Paint(px, w, maskPx, mask.PixelWidth, mask.PixelHeight, g, refX, refY, Pixels(baseFrame));
        }

        RestoreFront();

        if (book != null && lib.Clothes(book) is { } bookArt && Pick(lib.Layer(anim, "book"), index) is { } bookPoint
            && FirstPixel(Pixels(bookPoint), bookPoint.PixelWidth, bookPoint.PixelHeight) is var (bx, by))
            Blit(px, w, H, Pixels(bookArt), bookArt.PixelWidth, bookArt.PixelHeight, bx, by + HatRoom);

        var bmp = BitmapSource.Create(w, H, 96, 96, PixelFormats.Bgra32, null, px, w * 4);
        bmp.Freeze();
        return bmp;
    }

    private static BitmapSource? Pick(BitmapSource[]? strip, int index) =>
        strip == null || strip.Length == 0 ? null : strip[index % strip.Length];

    private static readonly Dictionary<(BitmapSource, Color, Color, Pattern, bool), BitmapSource> Tinted = new();

    /// <summary>Сива рисунка (всички пиксели R = G = B) – оцветена като дрехата; цветната остава.</summary>
    internal static BitmapSource TintIfGray(BitmapSource art, Garment g)
    {
        var key = (art, g.Main, g.Alt, g.Pattern, g.Fluffy);
        lock (Tinted)
            if (Tinted.TryGetValue(key, out var hit)) return hit;
        var src = Pixels(art);
        bool gray = true;
        foreach (uint p in src)
        {
            if (p >> 24 == 0) continue;
            byte r = (byte)(p >> 16), gg = (byte)(p >> 8), b = (byte)p;
            if (r != gg || gg != b) { gray = false; break; }
        }
        var result = art;
        if (gray && g.Main.A != 0)
        {
            int w = art.PixelWidth, h = art.PixelHeight;
            var px = new uint[w * h];
            var levels = GrayLevels(src);
            var edge = Edges(src, w, h);
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    uint m = src[y * w + x];
                    if (m >> 24 == 0) continue;
                    int rx = x + 64, ry = y + 64;
                    if (levels[(int)((m >> 16) & 0xFF)] == -4 || (edge[y * w + x] && levels[(int)((m >> 16) & 0xFF)] < 0))
                    {
                        var o = Outline(g, y == 0 || src[(y - 1) * w + x] >> 24 == 0);
                        px[y * w + x] = (m & 0xFF000000u) | ((uint)o.R << 16) | ((uint)o.G << 8) | o.B;
                        continue;
                    }
                    bool alt = IsAlt(g.Pattern, rx, ry);
                    var c = Shade(g, alt ? g.Alt : g.Main, levels[(int)((m >> 16) & 0xFF)], rx, ry);
                    px[y * w + x] = (m & 0xFF000000u) | ((uint)c.R << 16) | ((uint)c.G << 8) | c.B;
                }
            var bmp = BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgra32, null, px, w * 4);
            bmp.Freeze();
            result = bmp;
        }
        lock (Tinted) Tinted[key] = result;
        return result;
    }

    /// <summary>Сивият шаблон става дреха: под 80 контур, до 135 сянка, после цветът, над 200 отблясък.</summary>
    /// <summary>
    /// Оцветява сивия шаблон. Шарката се брои от (refX, refY) – точката на врата
    /// в кадъра: върви с тялото, но не подскача, когато ръката се вдигне или
    /// гърдите мръднат (преди се броеше от най-горния пиксел на дрехата).
    /// </summary>
    private static void Paint(uint[] px, int w, uint[] mask, int mw, int mh, Garment g, int refX = 0, int refY = 0, uint[]? body = null)
    {
        int top = refY;
        var levels = GrayLevels(mask);
        var edge = Edges(mask, mw, mh);
        // Средата на главата (най-левият + най-десният пиксел над врата): райетата се извиват около нея.
        int headSpan = -1;
        if (body != null)
        {
            int minX = int.MaxValue, maxX = -1;
            for (int y = 0; y < Math.Min(refY, mh); y++)
                for (int x = 0; x < mw; x++)
                    if (y * mw + x < body.Length && body[y * mw + x] >> 24 != 0) { minX = Math.Min(minX, x); maxX = Math.Max(maxX, x); }
            if (maxX >= 0) headSpan = minX + maxX;
        }

        for (int y = 0; y < mh; y++)
        {
            for (int x = 0; x < Math.Min(mw, w); x++)
            {
                uint m = mask[y * mw + x];
                if (m >> 24 == 0) continue;
                int gray = (int)((m >> 16) & 0xFF);
                // Облечено: светлото и сянката идват от самото мече под дрехата (козината прозира
                // през плата), а не от сивия шаблон – той казва само къде е дрехата.
                int level = body != null && y * mw + x < body.Length && BodyLevel(body[y * mw + x]) is int bl ? bl : levels[gray];
                bool outlineHere = body != null ? level <= -2 : level == -4 || (edge[y * mw + x] && level < 0);
                if (outlineHere)
                {
                    var outline = body != null ? (level == -2 ? Palette.Ramp(g.Main).Top : Palette.Ramp(g.Main).Deep)
                        : Outline(g, y == 0 || mask[(y - 1) * mw + x] >> 24 == 0);
                    px[(y + HatRoom) * w + x] = 0xFF000000u | ((uint)outline.R << 16) | ((uint)outline.G << 8) | outline.B;
                    continue;
                }
                int ry = y - top + 64, rx = x - refX + 64;   // +64: винаги положително
                // Облечено: райетата са опънати по коремчето – средата е с ред по-ниско от краищата.
                // Средата (8 колони под средата на главата) – с ред по-ниско от краищата.
                int bend = headSpan >= 0 && g.Pattern == Pattern.Stripes && Math.Abs(2 * x - headSpan) >= 9 ? 1 : 0;
                bool alt = IsAlt(g.Pattern, rx, ry + bend);
                var c = Shade(g, alt ? g.Alt : g.Main, level, rx, ry);
                px[(y + HatRoom) * w + x] = 0xFF000000u | ((uint)c.R << 16) | ((uint)c.G << 8) | c.B;
            }
        }
    }

    /// <summary>
    /// Шарката: райета (по два реда), каре и точки – точките са разбъркани (всяка в своето
    /// квадратче 4×4 на различно място), за да не стоят като по линийка.
    /// </summary>
    private static bool IsAlt(Pattern p, int rx, int ry)
    {
        switch (p)
        {
            case Pattern.Stripes: return ry / 2 % 2 == 1;
            case Pattern.Checks: return (rx / 2 + ry / 2) % 2 == 1;
            case Pattern.Dots:
                int cx = rx / 4, cy = ry / 4;
                uint hsh = (uint)(cx * 73856093 ^ cy * 19349663);
                hsh ^= hsh >> 13; hsh *= 0x5bd1e995; hsh ^= hsh >> 15;
                return rx % 4 == (int)(hsh % 3) && ry % 4 == (int)(hsh / 3 % 3);
            default: return false;
        }
    }

    /// <summary>
    /// Нивото на пиксел от мечето под дрехата: козина (и светлото коремче – то е друг цвят
    /// козина, не отблясък) – плат; сянката на козината – сянка; контурите – горен и долен контур.
    /// Друг цвят (муцуна, очи…) – по светлината му. Прозрачно – null (тогава решава шаблонът).
    /// </summary>
    private static int? BodyLevel(uint p)
    {
        if (p >> 24 == 0) return null;
        uint rgb = p & 0xFFFFFF;
        switch (rgb)
        {
            case 0xCD683D: case 0xE6904E: return 0;    // козина, коремче
            case 0x9E4539: return -1;                   // сянка на козината
            case 0x7A3045: return -2;                   // контур
            case 0x57293F: case 0x2E222F: return -4;    // тъмен контур
        }
        int r = (int)(rgb >> 16), g = (int)((rgb >> 8) & 0xFF), b = (int)(rgb & 0xFF);
        int lum = (r * 3 + g * 6 + b) / 10;
        return lum >= 110 ? 0 : lum >= 75 ? -1 : lum >= 50 ? -2 : -4;
    }

    /// <summary>Цветът на пиксел от шаблона: контур, сянка, плат, отблясък; пухкавото – с плетка.</summary>
    /// <summary>
    /// Нивата сиво на шаблона: платът е най-честото светло сиво (от 140 нагоре); всяко по-тъмно
    /// сиво е следващата сянка (-1, -2, -3), а под 80 е контурът (-4, най-тъмното); по-светлите
    /// са отблясъци (+1, +2). Така всеки нюанс от рисунката остава отделен цвят от палитрата.
    /// </summary>
    private static Dictionary<int, int> GrayLevels(uint[] mask)
    {
        var count = new Dictionary<int, int>();
        foreach (uint m in mask)
        {
            if (m >> 24 == 0) continue;
            int gray = (int)((m >> 16) & 0xFF);
            count[gray] = count.GetValueOrDefault(gray) + 1;
        }
        var levels = new Dictionary<int, int>();
        if (count.Count == 0) return levels;
        var light = count.Where(kv => kv.Key >= 140).ToList();
        int baseGray = light.Count > 0 ? light.OrderByDescending(kv => kv.Value).ThenBy(kv => kv.Key).First().Key : count.Keys.Max();
        int n = 0;
        foreach (int gray in count.Keys.Where(k => k < baseGray).OrderByDescending(k => k))
            levels[gray] = gray < 80 ? -4 : -Math.Min(3, ++n);
        n = 0;
        foreach (int gray in count.Keys.Where(k => k > baseGray).OrderBy(k => k))
            levels[gray] = Math.Min(2, ++n);
        levels[baseGray] = 0;
        return levels;
    }

    /// <summary>Цветът на пиксел от сивия шаблон по нивото му (GrayLevels); пухкавото – с плетка.</summary>
    private static Color Shade(Garment g, Color c, int level, int rx, int ry)
    {
        var r = Palette.Ramp(c);
        if (g.Fluffy && level == 0)
        {
            // Пухкаво: платът е на бримки (контурът си остава същият).
            int knit = (rx + 2 * ry) % 4;
            level = knit == 0 ? 1 : knit == 2 ? -1 : 0;
        }
        // Схемата: плат, сянка, горен контур (и дълбоки гънки), долен контур; отблясъците – по-светли стъпала.
        return level switch
        {
            0 => r.Base,
            -1 => r.Shade,
            -2 or -3 => r.Top,
            < -3 => r.Deep,
            _ => Palette.Ladder(r.Base).Light[Math.Min(2, level) - 1],
        };
    }

    /// <summary>Контурът на оцветената дреха (по схемата): отгоре – горният контур, иначе – долният (най-тъмният).</summary>
    private static Color Outline(Garment g, bool top) { var r = Palette.Ramp(g.Main); return top ? r.Top : r.Deep; }

    /// <summary>Ръбът на рисунката (тъмните сенки по ръба стават контур, платът – не): пиксел, до който (горе/долу/ляво/дясно) е прозрачно или краят на картинката.</summary>
    private static bool[] Edges(uint[] px, int w, int h)
    {
        var e = new bool[w * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                if (px[y * w + x] >> 24 == 0) continue;
                bool Clear(int xx, int yy) => xx < 0 || yy < 0 || xx >= w || yy >= h || px[yy * w + xx] >> 24 == 0;
                e[y * w + x] = Clear(x - 1, y) || Clear(x + 1, y) || Clear(x, y - 1) || Clear(x, y + 1);
            }
        return e;
    }

    /// <summary>Първият непрозрачен пиксел на точков слой (шапка, чаша, храна).</summary>
    public static (int X, int Y)? FirstPoint(BitmapSource layer) =>
        FirstPixel(Pixels(layer), layer.PixelWidth, layer.PixelHeight);

    private static (int, int)? FirstPixel(uint[] px, int w, int h)
    {
        for (int i = 0; i < w * h; i++)
            if (px[i] >> 24 != 0) return (i % w, i / w);
        return null;
    }

    /// <summary>Слага рисунката върху кадъра (прозрачното не се рисува).</summary>
    private static void Blit(uint[] dst, int dw, int dh, uint[] src, int sw, int sh, int left, int top)
    {
        for (int y = 0; y < sh; y++)
        {
            int dy = y + top;
            if (dy < 0 || dy >= dh) continue;
            for (int x = 0; x < sw; x++)
            {
                int dx = x + left;
                if (dx < 0 || dx >= dw) continue;
                uint s = src[y * sw + x];
                uint a = s >> 24;
                if (a == 0) continue;
                if (a == 255)
                {
                    dst[dy * dw + dx] = s;
                    continue;
                }
                uint d = dst[dy * dw + dx];
                uint da = d >> 24;
                uint oa = a + da * (255 - a) / 255;
                if (oa == 0) continue;
                uint Ch(int shift) =>
                    (((s >> shift) & 0xFF) * a + ((d >> shift) & 0xFF) * da * (255 - a) / 255) / oa;
                dst[dy * dw + dx] = (oa << 24) | (Ch(16) << 16) | (Ch(8) << 8) | Ch(0);
            }
        }
    }

    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<BitmapSource, uint[]> PixelCache = new();

    /// <summary>
    /// The pixels of a picture (BGRA). Frozen pictures (all layers and frames are) are read
    /// only once and the same array is returned – callers must not change it (clone first).
    /// </summary>
    private static uint[] Pixels(BitmapSource src)
    {
        if (!src.IsFrozen) return ReadPixels(src);
        if (PixelCache.TryGetValue(src, out var cached)) return cached;
        var px = ReadPixels(src);
        PixelCache.AddOrUpdate(src, px);
        return px;
    }

    private static uint[] ReadPixels(BitmapSource src)
    {
        var bgra = src.Format == PixelFormats.Bgra32 ? src : new FormatConvertedBitmap(src, PixelFormats.Bgra32, null, 0);
        var px = new uint[bgra.PixelWidth * bgra.PixelHeight];
        bgra.CopyPixels(px, bgra.PixelWidth * 4, 0);
        return px;
    }
}
