using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public sealed class SettingsMenu
{
    private static readonly Color32 Surface = new(24, 31, 45, 255);
    private static readonly Color32 Active = new(32, 54, 82, 255);
    private static readonly Color32 Accent = new(255, 215, 142, 255);
    private static readonly Color32 Muted = new(171, 186, 209, 255);
    private static readonly (FullScreenMode mode, string title)[] Modes =
    {
        (FullScreenMode.ExclusiveFullScreen, "Полный экран"),
        (FullScreenMode.FullScreenWindow, "Окно без рамки"),
        (FullScreenMode.Windowed, "Окно с рамкой")
    };

    private readonly RectTransform panel;
    private readonly Font font;
    private readonly RectTransform graphicsPage;
    private readonly RectTransform gameplayPage;
    private readonly Text graphicsTab;
    private readonly Text gameplayTab;
    private readonly Text resolutionText;
    private readonly Text modeText;
    private readonly Text nicknameText;
    private readonly GameObject resolutions;
    private readonly GameObject modes;

    public bool IsOpen => panel.gameObject.activeSelf;

    public SettingsMenu(Transform parent, Font font, Action close)
    {
        this.font = font;
        panel = Panel(parent, "Панель настроек", 0, 0, 790, 474, Surface);
        Label(panel, "Настройки", 0, 199, 690, 42, 27, Color.white);
        graphicsTab = Button(panel, "Настройки графики", -269, 132, 204, 48, () => ShowPage(true));
        gameplayTab = Button(panel, "Геймплей", -269, 76, 204, 48, () => ShowPage(false));
        Button(panel, "Назад", 307, -193, 128, 44, close);
        Button(panel, "Вернуть стандартные настройки", -199, -193, 342, 44, () =>
        {
            GameSettings.Reset();
            CloseLists();
            Refresh();
        });

        graphicsPage = Panel(panel, "Настройки графики", 111, 0, 526, 336, new Color32(21, 27, 40, 255));
        RowLabel(graphicsPage, "Разрешение экрана", 128);
        RowLabel(graphicsPage, "Режим отображения", 65);
        resolutionText = Button(graphicsPage, "Выбрать разрешение", 101, 128, 294, 42, () => Toggle(resolutions));
        modeText = Button(graphicsPage, "Выбрать режим", 101, 65, 294, 42, () => Toggle(modes));

        var resolutionOptions = new List<(string label, Action apply)>();
        foreach (var size in GameSettings.ResolutionOptions())
            resolutionOptions.Add((ResolutionLabel(size), () => GameSettings.SetResolution(size)));
        resolutions = List(graphicsPage, "Разрешения экрана", 107, resolutionOptions);

        var modeOptions = new List<(string label, Action apply)>();
        foreach (var option in Modes)
            modeOptions.Add((option.title, () => GameSettings.SetMode(option.mode)));
        modes = List(graphicsPage, "Режимы отображения", 44, modeOptions);

        gameplayPage = Panel(panel, "Геймплей", 111, 0, 526, 336, new Color32(21, 27, 40, 255));
        RowLabel(gameplayPage, "Отображать никнейм", 128);
        nicknameText = Button(gameplayPage, "Переключить никнейм", 101, 128, 294, 42, () =>
        {
            GameSettings.ToggleNickname();
            Refresh();
        });
        Hide();
    }

    public void Show()
    {
        panel.gameObject.SetActive(true);
        ShowPage(true);
        Refresh();
    }

    public void Hide()
    {
        CloseLists();
        panel.gameObject.SetActive(false);
    }

    public bool CloseLists()
    {
        bool wasOpen = resolutions.activeSelf || modes.activeSelf;
        resolutions.SetActive(false);
        modes.SetActive(false);
        return wasOpen;
    }

    private void ShowPage(bool graphics)
    {
        CloseLists();
        graphicsPage.gameObject.SetActive(graphics);
        gameplayPage.gameObject.SetActive(!graphics);
        graphicsTab.color = graphics ? Accent : Color.white;
        gameplayTab.color = graphics ? Color.white : Accent;
    }

    private void Toggle(GameObject options)
    {
        bool show = !options.activeSelf;
        CloseLists();
        if (show)
        {
            options.transform.SetAsLastSibling();
            options.SetActive(true);
        }
    }

    private void Refresh()
    {
        resolutionText.text = ResolutionLabel(GameSettings.Resolution) + "  ▾";
        modeText.text = (Array.Find(Modes, option => option.mode == GameSettings.Mode).title ?? Modes[0].title) + "  ▾";
        nicknameText.text = GameSettings.ShowNickname ? "Включено" : "Выключено";
        nicknameText.color = GameSettings.ShowNickname ? Accent : Muted;
    }

    private static string ResolutionLabel(Vector2Int size)
    {
        string label = size.y switch { 2160 when size.x == 3840 => "4K", 1440 when size.x == 2560 => "QHD",
            1080 when size.x == 1920 => "Full HD", 720 when size.x == 1280 => "HD", _ => "" };
        string recommended = size == GameSettings.DesktopResolution ? " · рекоменд." : "";
        return (label.Length > 0 ? label + " · " : "") + $"{size.x} × {size.y}" + recommended;
    }

    private GameObject List(RectTransform parent, string name, float top, List<(string label, Action apply)> options)
    {
        const int rowHeight = 38;
        int height = rowHeight * options.Count;
        var list = Panel(parent, name, 101, top - height * .5f, 294, height, Surface);
        for (int i = 0; i < options.Count; i++)
        {
            var option = options[i];
            Button(list, option.label, 0, height * .5f - (i + .5f) * rowHeight, 294, rowHeight - 2, () =>
            {
                option.apply();
                CloseLists();
                Refresh();
            });
        }
        return list.gameObject;
    }

    private void RowLabel(RectTransform parent, string text, float y)
    {
        var label = Label(parent, text, -150, y, 190, 42, 17, Color.white);
        label.alignment = TextAnchor.MiddleLeft;
    }

    private Text Button(Transform parent, string title, float x, float y, float width, float height, Action action)
    {
        var rect = Panel(parent, title, x, y, width, height, Active);
        var button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = rect.GetComponent<Image>();
        button.navigation = new Navigation { mode = Navigation.Mode.None };
        button.onClick.AddListener(() => action());
        return Label(rect, title, 0, 0, width - 12, height, 16, Color.white);
    }

    private Text Label(Transform parent, string value, float x, float y, float width, float height, int size, Color color)
    {
        var text = Rect(parent, "Текст", x, y, width, height).gameObject.AddComponent<Text>();
        text.font = font;
        text.text = value;
        text.fontSize = size;
        text.color = color;
        text.alignment = TextAnchor.MiddleCenter;
        text.raycastTarget = false;
        return text;
    }

    private static RectTransform Panel(Transform parent, string name, float x, float y, float width, float height, Color color)
    {
        var rect = Rect(parent, name, x, y, width, height);
        rect.gameObject.AddComponent<Image>().color = color;
        return rect;
    }

    private static RectTransform Rect(Transform parent, string name, float x, float y, float width, float height)
    {
        var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = new Vector2(.5f, .5f);
        rect.anchoredPosition = new Vector2(x, y);
        rect.sizeDelta = new Vector2(width, height);
        return rect;
    }
}
