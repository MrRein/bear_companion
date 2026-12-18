using System.Linq;

namespace Mecho;

/// <summary>Фон за портрета на мечока в менюто (assets/backgrounds/bg_&lt;Id&gt;.png, 50 x 50).</summary>
public sealed record Backdrop(string Id, string Name, int BasePrice)
{
    /// <summary>Цената – по рядкостта от loot_list.</summary>
    public int Price => Loot.PriceFor("bg:" + Id, BasePrice);
}

public static class Backdrops
{
    public const string Default = "meadow";

    public static readonly Backdrop[] All =
    {
        new(Default, "Ливада", 0),
    };

    public static Backdrop Find(string? id) => All.FirstOrDefault(b => b.Id == id) ?? All[0];

    public static bool Owns(SaveData save, Backdrop b) => b.Price == 0 || save.Owned.Contains("bg_" + b.Id);
}
