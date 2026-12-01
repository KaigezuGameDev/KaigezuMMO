using UnityEngine;

public enum ItemQuality { Fine, Uncommon, Rare, Mythic, Legendary }

public static class ItemTempering
{
    public const int MaxLevel = 25;
    public const int Complete = 10000;
    private static readonly string[] Names = { "Добротное", "Необычное", "Редкое", "Мифическое", "Легендарное" };
    private static readonly Color32[] Colors =
    {
        new(119, 220, 129, 255), new(105, 170, 255, 255), new(255, 123, 186, 255),
        new(181, 133, 255, 255), new(255, 164, 64, 255)
    };
    private static readonly int[] Steps = { 1000, 500, 200, 100, 25 };
    private static readonly int[] InstantChances = { 500, 200, 100, 50, 25 };
    private static Sprite catalystIcon;

    public static ItemQuality Quality(int level) => (ItemQuality)Mathf.Clamp((level - 1) / 5, 0, 4);
    public static string Name(ItemQuality quality) => Names[(int)quality];
    public static Color Color(ItemQuality quality) => Colors[(int)quality];
    public static int Step(ItemQuality quality) => Steps[(int)quality];
    public static int InstantChance(ItemQuality quality) => InstantChances[(int)quality];
    public static string Percent(int progress) => (progress / 100m).ToString("0.##", System.Globalization.CultureInfo.GetCultureInfo("ru-RU")) + "%";

    private static readonly string[] CatalystNames =
    {
        "Добротный Катализатор", "Необычный Катализатор", "Редкий Катализатор",
        "Мифический Катализатор", "Легендарный Катализатор"
    };

    public static string CatalystName(ItemQuality quality) => CatalystNames[(int)quality];

    public static Sprite CatalystIcon()
    {
        if (catalystIcon != null)
            return catalystIcon;
        var texture = Resources.Load<Texture2D>("EquipmentItems/Catalyst");
        if (texture != null)
            catalystIcon = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), Vector2.one * .5f);
        return catalystIcon;
    }
}
