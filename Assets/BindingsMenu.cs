using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using BindingAction = GameBindings.Action;

public sealed class BindingsMenu : MonoBehaviour
{
    private static readonly string[] ActionNames =
    {
        "Движение вперёд", "Движение назад", "Движение влево", "Движение вправо",
        "Прыжок", "Короткий рывок и спринт", "Достать / убрать меч", "Выбрать цель",
        "Приблизить камеру", "Отдалить камеру",
        "Ячейка навыка 1", "Ячейка навыка 2", "Ячейка навыка 3", "Ячейка навыка 4",
        "Ячейка навыка 5", "Ячейка навыка 6", "Ячейка навыка 7", "Ячейка навыка 8",
        "Окно персонажа", "Сумка", "Взаимодействие"
    };

    private const string CaptureHint = "Нажмите клавишу или сочетание с Shift, Ctrl или Alt.";
    private static readonly Color Muted = new Color32(171, 186, 209, 255);
    private static readonly Color Active = new Color32(32, 54, 82, 255);
    private static readonly Color Surface = new Color32(24, 31, 45, 255);

    private readonly Text[] labels = new Text[ActionNames.Length];
    private Font font;
    private Text status;
    private ScrollRect scroll;
    private BindingAction? listening;

    public void Build(Font menuFont, System.Action goBack)
    {
        font = menuFont != null ? menuFont : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        var panel = (RectTransform)transform;
        Bounds(panel, new Vector2(0.5f, 0.09f), new Vector2(0.5f, 0.91f),
            new Vector2(-292, 0), new Vector2(292, 0));
        panel.gameObject.AddComponent<Image>().color = Surface;

        Text heading = MakeText(panel, "Бинды", 30, TextAnchor.MiddleCenter, Color.white);
        Bounds(heading.rectTransform, new Vector2(0, 1), Vector2.one, new Vector2(16, -55), new Vector2(-16, -7));
        heading.fontStyle = FontStyle.Bold;
        var back = MakeButton(panel, "Назад", goBack);
        Bounds((RectTransform)back.transform, new Vector2(0, 1), new Vector2(0, 1),
            new Vector2(16, -48), new Vector2(100, -14));

        status = MakeText(panel, "", 15, TextAnchor.MiddleCenter, Muted);
        Bounds(status.rectTransform, new Vector2(0, 1), Vector2.one, new Vector2(16, -82), new Vector2(-16, -54));

        var reset = MakeButton(panel, "Вернуть стандартные настройки", ResetBindings);
        Bounds((RectTransform)reset.transform, Vector2.zero, new Vector2(1, 0),
            new Vector2(16, 14), new Vector2(-16, 60));

        RectTransform area = NewRect(panel, "Список биндов");
        Bounds(area, Vector2.zero, Vector2.one, new Vector2(16, 72), new Vector2(-16, -88));
        scroll = area.gameObject.AddComponent<ScrollRect>();
        scroll.horizontal = false;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 24;

        RectTransform viewport = NewRect(area, "Viewport");
        Bounds(viewport, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(-14, 0));
        viewport.gameObject.AddComponent<Image>();
        viewport.gameObject.AddComponent<Mask>().showMaskGraphic = false;

        RectTransform content = NewRect(viewport, "Content");
        Bounds(content, new Vector2(0, 1), Vector2.one, Vector2.zero, Vector2.zero);
        content.pivot = new Vector2(0.5f, 1);
        var layout = content.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.spacing = 4;
        layout.childControlWidth = layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;
        content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        scroll.viewport = viewport;
        scroll.content = content;
        AddScrollbar(area);

        for (int i = 0; i < ActionNames.Length; i++)
        {
            var action = (BindingAction)i;
            RectTransform row = MakeRow(content, ActionNames[i]);
            Button button = MakeButton(row, "", () => StartCapture(action));
            labels[i] = button.GetComponentInChildren<Text>();
            PlaceKeyColumn((RectTransform)button.transform);
        }
    }

    public void Show()
    {
        gameObject.SetActive(true);
        listening = null;
        status.text = "Выберите клавишу, которую хотите изменить.";
        RefreshLabels();
        Canvas.ForceUpdateCanvases();
        scroll.verticalNormalizedPosition = 1f;
    }

    public bool CancelCapture()
    {
        if (!listening.HasValue)
            return false;
        listening = null;
        status.text = "Изменение отменено.";
        RefreshLabels();
        return true;
    }

    private void Update()
    {
        if (!listening.HasValue || !GameBindings.TryReadNewBinding(out var binding))
            return;

        if (!GameBindings.TrySet(listening.Value, binding))
        {
            status.text = "Клавиша уже занята или недоступна. Выберите другую.";
            return;
        }

        listening = null;
        status.text = "Клавиша сохранена.";
        RefreshLabels();
    }

    private void StartCapture(BindingAction action)
    {
        listening = action;
        EventSystem.current?.SetSelectedGameObject(null);
        status.text = CaptureHint;
        RefreshLabels();
    }

    private void ResetBindings()
    {
        listening = null;
        GameBindings.Reset();
        status.text = "Стандартные настройки восстановлены.";
        RefreshLabels();
    }

    private void RefreshLabels()
    {
        for (int i = 0; i < labels.Length; i++)
            labels[i].text = listening == (BindingAction)i ? "" : GameBindings.Label((BindingAction)i);
    }

    private void AddScrollbar(RectTransform area)
    {
        RectTransform track = NewRect(area, "Полоса прокрутки");
        Bounds(track, new Vector2(1, 0), Vector2.one, new Vector2(-9, 0), Vector2.zero);
        track.gameObject.AddComponent<Image>().color = Active;
        RectTransform slidingArea = NewRect(track, "Sliding Area");
        Bounds(slidingArea, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        RectTransform handle = NewRect(slidingArea, "Handle");
        Bounds(handle, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        var graphic = handle.gameObject.AddComponent<Image>();
        graphic.color = Muted;
        var bar = track.gameObject.AddComponent<Scrollbar>();
        bar.navigation = new Navigation { mode = Navigation.Mode.None };
        bar.direction = Scrollbar.Direction.BottomToTop;
        bar.handleRect = handle;
        bar.targetGraphic = graphic;
        scroll.verticalScrollbar = bar;
    }

    private RectTransform MakeRow(RectTransform content, string action)
    {
        RectTransform row = NewRect(content, action);
        row.gameObject.AddComponent<LayoutElement>().preferredHeight = 37;
        var label = MakeText(row, action, 17, TextAnchor.MiddleLeft, Color.white);
        Bounds(label.rectTransform, Vector2.zero, new Vector2(0.62f, 1), new Vector2(12, 0), Vector2.zero);
        return row;
    }

    private static void PlaceKeyColumn(RectTransform rect) =>
        Bounds(rect, new Vector2(0.62f, 0), Vector2.one, Vector2.zero, new Vector2(-4, 0));

    private Button MakeButton(RectTransform parent, string title, System.Action click)
    {
        RectTransform rect = NewRect(parent, title.Length == 0 ? "Клавиша" : title);
        rect.gameObject.AddComponent<Image>().color = Active;
        var button = rect.gameObject.AddComponent<Button>();
        button.navigation = new Navigation { mode = Navigation.Mode.None };
        button.onClick.AddListener(() => click());
        Text label = MakeText(rect, title, 17, TextAnchor.MiddleCenter, Color.white);
        Bounds(label.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        return button;
    }

    private Text MakeText(RectTransform parent, string title, int size, TextAnchor alignment, Color color)
    {
        Text label = NewRect(parent, "Текст").gameObject.AddComponent<Text>();
        label.font = font;
        label.fontSize = size;
        label.alignment = alignment;
        label.color = color;
        label.raycastTarget = false;
        label.text = title;
        return label;
    }

    private static RectTransform NewRect(Transform parent, string name)
    {
        var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
        rect.SetParent(parent, false);
        return rect;
    }

    private static void Bounds(RectTransform rect, Vector2 min, Vector2 max, Vector2 insetMin, Vector2 insetMax)
    {
        rect.anchorMin = min;
        rect.anchorMax = max;
        rect.offsetMin = insetMin;
        rect.offsetMax = insetMax;
    }
}
