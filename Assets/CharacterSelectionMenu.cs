using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

public sealed class CharacterSelectionMenu : MonoBehaviour
{
    private static readonly Color32 Surface = new(24, 31, 45, 250);
    private static readonly Color32 ButtonColor = new(32, 54, 82, 255);
    private static readonly Color32 Accent = new(255, 215, 142, 255);
    private static readonly Color32 Muted = new(171, 186, 209, 255);
    private Font font;
    private RectTransform root;
    private GameObject selection;
    private GameObject creation;
    private BindingsMenu bindings;
    private bool transitioning;

    private void Awake()
    {
        Time.timeScale = 1f;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        var ui = new GameObject("Меню выбора", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        ui.transform.SetParent(transform, false);
        ui.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
        var scaler = ui.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1280, 720);
        scaler.matchWidthOrHeight = 1f;
        root = (RectTransform)ui.transform;
        if (EventSystem.current == null)
        {
            var events = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            events.transform.SetParent(transform, false);
        }
        BuildSelection();
    }

    private void Update()
    {
        GameBindings.RefreshInput();
        if (Keyboard.current?.escapeKey.wasPressedThisFrame != true)
            return;
        if (bindings != null && bindings.gameObject.activeSelf && bindings.CancelCapture())
            return;
        if (!selection.activeSelf)
            ShowSelection();
    }

    private void BuildSelection()
    {
        var layer = Rect(root, "Выбор персонажа", new Vector2(.5f, .5f), Vector2.zero, Vector2.zero);
        layer.anchorMin = Vector2.zero;
        layer.anchorMax = Vector2.one;
        layer.offsetMin = layer.offsetMax = Vector2.zero;
        selection = layer.gameObject;

        var title = Panel(layer, "Название игры", new Vector2(0, 1), new Vector2(165, -63), new Vector2(278, 74), Surface);
        Label(title, "KaigezuMMO", 35, Accent, true);
        var side = Panel(layer, "Список персонажей", new Vector2(1, .5f), new Vector2(-166, 0), new Vector2(284, 620), Surface);
        var header = Panel(side, "Шапка", new Vector2(.5f, 1), new Vector2(0, -29), new Vector2(284, 58), ButtonColor);
        Label(header, "Выбор персонажа", 22, Color.white, true);
        var card = Panel(side, "KaigezuDev", new Vector2(.5f, 1), new Vector2(0, -105), new Vector2(246, 56), ButtonColor);
        Panel(card, "Выбран", new Vector2(0, .5f), new Vector2(2, 0), new Vector2(4, 56), Accent);
        Label(card, CharacterSession.Name, 20, Accent, true);
        Button(side, "Создать персонажа", new Vector2(.5f, 0), new Vector2(0, 46), new Vector2(246, 46), ShowCreation);

        var action = Panel(layer, "Выбранный персонаж", new Vector2(.5f, 0), new Vector2(-82, 82), new Vector2(292, 110), Surface);
        Label(Rect(action, "Имя", new Vector2(.5f, 1), new Vector2(0, -24), new Vector2(270, 40)),
            CharacterSession.Name, 24, Accent, true);
        Button(action, "Играть", new Vector2(.5f, 0), new Vector2(0, 32), new Vector2(256, 46), Play);
        Button(layer, "Бинды", Vector2.zero, new Vector2(110, 88), new Vector2(170, 39), ShowBindings);
        Button(layer, "Выйти из игры", Vector2.zero, new Vector2(110, 42), new Vector2(170, 39), CharacterSession.Quit);
    }

    private void Play()
    {
        if (transitioning)
            return;
        transitioning = true;
        CharacterSession.Play();
    }

    private void ShowCreation()
    {
        if (creation == null)
        {
            var panel = Panel(root, "Создание персонажа", new Vector2(.5f, .5f), Vector2.zero, new Vector2(464, 238), Surface);
            creation = panel.gameObject;
            Label(Rect(panel, "Заголовок", new Vector2(.5f, 1), new Vector2(0, -40), new Vector2(430, 48)),
                "Создание персонажа", 26, Accent, true);
            Label(Rect(panel, "Статус", new Vector2(.5f, .5f), Vector2.zero, new Vector2(424, 54)),
                "Редактор персонажа в разработке", 18, Muted);
            Button(panel, "Назад", new Vector2(.5f, 0), new Vector2(0, 42), new Vector2(240, 44), ShowSelection);
        }
        selection.SetActive(false);
        creation.SetActive(true);
    }

    private void ShowBindings()
    {
        if (bindings == null)
        {
            var panel = new GameObject("Бинды", typeof(RectTransform), typeof(BindingsMenu));
            panel.transform.SetParent(root, false);
            bindings = panel.GetComponent<BindingsMenu>();
            bindings.Build(font, ShowSelection);
        }
        selection.SetActive(false);
        bindings.Show();
    }

    private void ShowSelection()
    {
        if (creation != null)
            creation.SetActive(false);
        if (bindings != null)
            bindings.gameObject.SetActive(false);
        selection.SetActive(true);
    }

    private void Button(RectTransform parent, string title, Vector2 anchor, Vector2 position, Vector2 size, System.Action onClick)
    {
        var rect = Panel(parent, title, anchor, position, size, ButtonColor);
        var button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = rect.GetComponent<Image>();
        button.navigation = new Navigation { mode = Navigation.Mode.None };
        button.onClick.AddListener(() => onClick());
        Label(rect, title, 18, Color.white, true);
    }

    private void Label(RectTransform parent, string title, int size, Color color, bool bold = false)
    {
        var label = new GameObject("Текст", typeof(RectTransform), typeof(Text)).GetComponent<Text>();
        label.transform.SetParent(parent, false);
        label.rectTransform.anchorMin = Vector2.zero;
        label.rectTransform.anchorMax = Vector2.one;
        label.rectTransform.offsetMin = label.rectTransform.offsetMax = Vector2.zero;
        label.font = font;
        label.fontSize = size;
        label.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
        label.alignment = TextAnchor.MiddleCenter;
        label.color = color;
        label.text = title;
        label.raycastTarget = false;
    }

    private static RectTransform Panel(RectTransform parent, string name, Vector2 anchor, Vector2 position, Vector2 size, Color color)
    {
        var rect = Rect(parent, name, anchor, position, size);
        rect.gameObject.AddComponent<Image>().color = color;
        return rect;
    }

    private static RectTransform Rect(RectTransform parent, string name, Vector2 anchor, Vector2 position, Vector2 size)
    {
        var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = anchor;
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        return rect;
    }
}
