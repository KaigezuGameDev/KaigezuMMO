using UnityEngine;
using UnityEngine.UI;

public sealed class TemperingMenu : MonoBehaviour
{
    private const float Range = 2.5f;
    private static readonly Color32 PanelColor = new(24, 31, 45, 255);
    private static readonly Color32 HeaderColor = new(32, 45, 65, 255);
    private static readonly Color32 FrameColor = new(66, 83, 108, 255);
    private static readonly Color32 LabelColor = new(171, 186, 209, 255);

    private RectTransform canvasRect;
    private RectTransform marker;
    private Text markerLabel;
    private Canvas canvas;
    private GameObject overlay;
    private Transform player;
    private GameObject anvil;
    private Renderer anvilRenderer;
    private Font font;

    public bool IsVisible => overlay.activeSelf;
    public bool IsWithinReach => anvil != null && anvil.activeInHierarchy &&
        (player.position - anvil.transform.position).sqrMagnitude <= Range * Range;

    public static TemperingMenu Create(Canvas canvas, GameObject anvil, Transform player, Font font, System.Action onClose)
    {
        var root = new GameObject("Anvil Interaction", typeof(RectTransform), typeof(TemperingMenu));
        root.transform.SetParent(canvas.rootCanvas.transform, false);
        var view = root.GetComponent<TemperingMenu>();
        view.canvasRect = (RectTransform)canvas.rootCanvas.transform;
        view.canvas = canvas.rootCanvas;
        view.anvil = anvil;
        view.anvilRenderer = anvil.GetComponent<Renderer>();
        view.player = player;
        view.font = font != null ? font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        view.Build(onClose);
        return view;
    }

    public void Show()
    {
        transform.SetAsLastSibling();
        marker.gameObject.SetActive(false);
        overlay.SetActive(true);
    }

    public void Hide() => overlay.SetActive(false);

    private void LateUpdate()
    {
        marker.gameObject.SetActive(UpdateMarker());
    }

    private bool UpdateMarker()
    {
        Camera camera = Camera.main;
        if (GameMenu.IsOpen || !IsWithinReach || camera == null)
            return false;

        Bounds bounds = anvilRenderer != null ? anvilRenderer.bounds : new Bounds(anvil.transform.position, Vector3.one);
        Vector3 screen = camera.WorldToScreenPoint(new Vector3(bounds.center.x, bounds.max.y + .24f, bounds.center.z));
        if (screen.z <= 0 || !camera.pixelRect.Contains(screen))
            return false;

        Camera uiCamera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, screen, uiCamera, out var point))
            return false;

        marker.position = canvasRect.TransformPoint(point);
        string label = $"{GameBindings.Label(GameBindings.Action.Interact)}  ·  Закалка снаряжения";
        if (markerLabel.text != label)
            markerLabel.text = label;
        return true;
    }

    private void Build(System.Action onClose)
    {
        var root = (RectTransform)transform;
        marker = Box(root, "Подсказка наковальни", Vector2.zero, new Vector2(240, 30), PanelColor);
        marker.GetComponent<Image>().raycastTarget = false;
        markerLabel = Label(marker, "", Vector2.zero, new Vector2(232, 30), 15, Color.white);
        marker.gameObject.SetActive(false);

        RectTransform background = Box(root, "Окно закалки", Vector2.zero, Vector2.zero, new Color32(8, 13, 22, 122));
        overlay = background.gameObject;
        root.anchorMin = background.anchorMin = Vector2.zero;
        root.anchorMax = background.anchorMax = Vector2.one;
        root.offsetMin = root.offsetMax = background.offsetMin = background.offsetMax = Vector2.zero;
        var panel = Box(background, "Закалка снаряжения", Vector2.zero, new Vector2(380, 348), PanelColor);
        var header = Box(panel, "Шапка", new Vector2(0, 149), new Vector2(380, 50), HeaderColor);
        Label(header, "Закалка снаряжения", Vector2.zero, new Vector2(310, 44), 22, Color.white).fontStyle = FontStyle.Bold;
        var close = Box(header, "Закрыть", new Vector2(162, 0), new Vector2(31, 31), PanelColor);
        var button = close.gameObject.AddComponent<Button>();
        button.targetGraphic = close.GetComponent<Image>();
        button.navigation = new Navigation { mode = Navigation.Mode.None };
        button.onClick.AddListener(() => onClose());
        Label(close, "×", Vector2.zero, new Vector2(31, 31), 24, Color.white);

        MakeSlot(panel, "Снаряжение", 65);
        MakeSlot(panel, "Катализатор", -63);
        overlay.SetActive(false);
    }

    private void MakeSlot(RectTransform panel, string name, float y)
    {
        var border = Box(panel, name, new Vector2(0, y), new Vector2(56, 56), FrameColor);
        Box(border, "Пустой слот", Vector2.zero, new Vector2(52, 52), HeaderColor);
        Label(panel, name, new Vector2(0, y - 45), new Vector2(200, 28), 16, LabelColor);
    }

    private Text Label(RectTransform parent, string value, Vector2 position, Vector2 size, int fontSize, Color color)
    {
        var label = new GameObject("Текст", typeof(RectTransform), typeof(Text)).GetComponent<Text>();
        label.transform.SetParent(parent, false);
        Place(label.rectTransform, position, size);
        label.font = font;
        label.fontSize = fontSize;
        label.alignment = TextAnchor.MiddleCenter;
        label.color = color;
        label.text = value;
        label.raycastTarget = false;
        return label;
    }

    private static RectTransform Box(RectTransform parent, string name, Vector2 position, Vector2 size, Color color)
    {
        var image = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        image.transform.SetParent(parent, false);
        Place(image.rectTransform, position, size);
        image.color = color;
        return image.rectTransform;
    }

    private static void Place(RectTransform rect, Vector2 position, Vector2 size)
    {
        rect.anchorMin = rect.anchorMax = new Vector2(.5f, .5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
    }
}
