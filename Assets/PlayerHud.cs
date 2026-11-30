using System;
using UnityEngine;
using UnityEngine.UI;

internal sealed class PlayerHud : IDisposable
{
    private static readonly Color32 Surface = new(24, 31, 45, 245);
    private static readonly Color32 Frame = new(66, 83, 108, 255);
    private static readonly Color32 Gold = new(255, 215, 142, 255);
    private readonly CharacterSave character;
    private readonly Transform player;
    private readonly CharacterPortrait portrait;
    private readonly Sprite circle;
    private readonly RectTransform healthFill;
    private readonly RectTransform madnessFill;
    private readonly Text level;
    private readonly Text health;
    private readonly Text madness;
    private int displayedLevel = -1;
    private int displayedHealth = -1;
    private int displayedMadness = -1;

    public PlayerHud(Canvas canvas, Font font, Transform player, CharacterSave character)
    {
        this.player = player;
        this.character = character;
        var root = Rect(canvas.rootCanvas.transform, "Панель героя", new Vector2(16, -16), new Vector2(300, 103));
        root.anchorMin = root.anchorMax = Vector2.up;
        root.pivot = Vector2.up;
        root.anchoredPosition = new Vector2(16, -16);
        root.SetAsFirstSibling();
        circle = CreateCircle();

        var details = Panel(root, "Показатели", new Vector2(76, -6), new Vector2(222, 92), Surface);
        var nickname = Label(details, font, character.name, new Vector2(24, -5), new Vector2(190, 25), 18);
        nickname.alignment = TextAnchor.MiddleLeft;
        nickname.supportRichText = false;
        nickname.resizeTextForBestFit = true;
        nickname.resizeTextMaxSize = 18;
        (healthFill, health) = Bar(details, font, "Здоровье", -35, new Color32(54, 158, 88, 255));
        (madnessFill, madness) = Bar(details, font, "Безумие", -62, new Color32(202, 106, 44, 255));

        var ring = Panel(root, "Рамка портрета", Vector2.zero, new Vector2(92, 92), Frame, circle);
        var mask = Panel(ring, "Маска портрета", new Vector2(3, -3), new Vector2(86, 86), Color.white, circle);
        mask.gameObject.AddComponent<Mask>().showMaskGraphic = false;
        var image = Rect(mask, "Портрет героя", Vector2.zero, new Vector2(86, 86)).gameObject.AddComponent<RawImage>();
        image.raycastTarget = false;
        portrait = new CharacterPortrait(image, headOnly: true);

        var badge = Panel(root, "Уровень", new Vector2(65, -65), new Vector2(34, 34), Frame, circle);
        var badgeCenter = Panel(badge, "Фон", new Vector2(2, -2), new Vector2(30, 30), Surface, circle);
        level = Label(badgeCenter, font, "", Vector2.zero, new Vector2(30, 30), 17);
        level.color = Gold;
        RefreshPortrait();
        RefreshStats();
    }

    public void RefreshPortrait() => portrait.Rebuild(player);

    public void RefreshStats()
    {
        int hp = Mathf.Clamp(character.health, 0, CharacterSave.MaxHealth);
        int resource = Mathf.Clamp(character.madness, 0, CharacterSave.MaxMadness);
        if (displayedLevel == character.level && displayedHealth == hp && displayedMadness == resource)
            return;
        displayedLevel = character.level;
        displayedHealth = hp;
        displayedMadness = resource;
        level.text = character.level.ToString();
        health.text = $"Здоровье  {hp}/{CharacterSave.MaxHealth}";
        madness.text = $"Безумие  {resource}/{CharacterSave.MaxMadness}";
        healthFill.sizeDelta = new Vector2(188f * hp / CharacterSave.MaxHealth, 20f);
        madnessFill.sizeDelta = new Vector2(188f * resource / CharacterSave.MaxMadness, 20f);
    }

    public void Dispose()
    {
        portrait.Dispose();
        UnityEngine.Object.Destroy(circle.texture);
        UnityEngine.Object.Destroy(circle);
    }

    private static (RectTransform fill, Text label) Bar(RectTransform parent, Font font, string title, float y, Color color)
    {
        var track = Panel(parent, title, new Vector2(24, y), new Vector2(190, 22), color * new Color(.30f, .30f, .30f, 1));
        var fill = Panel(track, "Заполнение", new Vector2(1, -1), new Vector2(188, 20), color);
        var label = Label(track, font, "", Vector2.zero, new Vector2(190, 22), 13);
        return (fill, label);
    }

    private static Sprite CreateCircle()
    {
        const int size = 96;
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        var pixels = new Color32[size * size];
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float radius = new Vector2(x + .5f - size * .5f, y + .5f - size * .5f).magnitude;
            pixels[y * size + x] = new Color32(255, 255, 255, (byte)(255 * Mathf.Clamp01(size * .5f - radius)));
        }
        texture.SetPixels32(pixels);
        texture.Apply();
        return Sprite.Create(texture, new Rect(0, 0, size, size), Vector2.one * .5f);
    }

    internal static RectTransform Rect(Transform parent, string name, Vector2 position, Vector2 size)
    {
        var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.up;
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        return rect;
    }

    internal static RectTransform Panel(Transform parent, string name, Vector2 position, Vector2 size, Color color, Sprite sprite = null)
    {
        var rect = Rect(parent, name, position, size);
        var image = rect.gameObject.AddComponent<Image>();
        image.color = color;
        image.sprite = sprite;
        image.raycastTarget = false;
        return rect;
    }

    internal static Text Label(Transform parent, Font font, string value, Vector2 position, Vector2 size, int fontSize)
    {
        var text = Rect(parent, value, position, size).gameObject.AddComponent<Text>();
        text.font = font;
        text.fontSize = fontSize;
        text.fontStyle = FontStyle.Bold;
        text.text = value;
        text.alignment = TextAnchor.MiddleCenter;
        text.color = Color.white;
        text.raycastTarget = false;
        return text;
    }
}
