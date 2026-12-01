using System;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public sealed class TemperingMenu : MonoBehaviour
{
    private const float Range = 2.5f;
    private const float AttemptInterval = 1f;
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
    private CharacterEquipmentMenu equipmentMenu;
    private Func<bool> save;
    private EquipmentLoadout.Cell equipment;
    private EquipmentLoadout.Cell catalyst;
    private Image equipmentIcon;
    private Image catalystIcon;
    private Text equipmentName;
    private Text catalystName;
    private Text progress;
    private Text instantChance;
    private Text feedback;
    private RectTransform progressFill;
    private Button temperButton;
    private Button batchButton;
    private double nextAttemptAt;
    private RectTransform tooltip;
    private Text tooltipName;
    private Text tooltipDetails;
    private RectTransform tooltipTrack;
    private RectTransform tooltipFill;
    private Text tooltipProgress;
    private CanvasGroup notice;
    private GameObject controls;
    private RectTransform picker;
    private RectTransform pickerRows;
    private Text pickerTitle;
    private Image noticeIcon;
    private Text noticeText;
    private double noticeStartedAt;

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

    public void Show(CharacterEquipmentMenu inventory, Func<bool> saveCharacter)
    {
        equipmentMenu = inventory;
        save = saveCharacter;
        equipment = Candidates(true).FirstOrDefault();
        SelectMatchingCatalyst();
        feedback.text = "";
        transform.SetAsLastSibling();
        marker.gameObject.SetActive(false);
        overlay.SetActive(true);
        ClosePicker();
        CloseResult();
        Refresh();
    }

    public void Hide()
    {
        tooltip.gameObject.SetActive(false);
        overlay.SetActive(false);
    }

    private EquipmentLoadout.Cell[] Candidates(bool gear) => equipmentMenu.TemperingCells()
        .Where(cell => gear
            ? cell.Type != EquipmentLoadout.Slot.Inventory && cell.Content?.CanTemper == true
            : cell.Type == EquipmentLoadout.Slot.Inventory && cell.Content?.Fits == EquipmentLoadout.Slot.Catalyst).ToArray();

    private void SelectMatchingCatalyst()
    {
        catalyst = Candidates(false).FirstOrDefault(cell => cell.Content.Grade == equipment?.Content?.Grade);
    }

    private void OpenPicker(bool gear)
    {
        tooltip.gameObject.SetActive(false);
        controls.SetActive(false);
        picker.gameObject.SetActive(true);
        pickerTitle.text = gear ? "Выбери надетый предмет" : "Выбери катализатор";
        foreach (Transform child in pickerRows)
        {
            child.gameObject.SetActive(false);
            Destroy(child.gameObject);
        }
        var choices = Candidates(gear);
        if (gear)
        {
            if (choices.Length == 0)
                Label(pickerRows, "Нет надетых вещей для закалки", new Vector2(0, 126), new Vector2(390, 40), 16, LabelColor);
            for (int i = 0; i < choices.Length; i++)
            {
                var cell = choices[i];
                AddPickerRow(i, cell.Content.Name, cell.Content.Icon, cell.Content.QualityColor, cell, true);
            }
        }
        else
        {
            foreach (ItemQuality grade in Enum.GetValues(typeof(ItemQuality)))
            {
                var matching = choices.Where(cell => cell.Content.Grade == grade).ToArray();
                long total = matching.Sum(cell => (long)cell.Content.Count);
                AddPickerRow((int)grade, $"{ItemTempering.CatalystName(grade)} · {total} шт.",
                    ItemTempering.CatalystIcon(), ItemTempering.Color(grade), matching.FirstOrDefault(), false);
            }
        }
    }

    private void AddPickerRow(int index, string title, Sprite sprite, Color color, EquipmentLoadout.Cell cell, bool gear)
    {
        var row = MakeButton(pickerRows, title, new Vector2(0, 126 - index * 43), new Vector2(398, 39), () =>
        {
            if (cell?.Content == null)
                return;
            if (gear)
            {
                equipment = cell;
                SelectMatchingCatalyst();
            }
            else
                catalyst = cell;
            feedback.text = "";
            ClosePicker();
            Refresh();
        });
        row.interactable = cell != null;
        var label = row.GetComponentInChildren<Text>();
        label.rectTransform.anchoredPosition = new Vector2(20, 0);
        label.rectTransform.sizeDelta = new Vector2(334, 39);
        label.fontSize = 16;
        label.alignment = TextAnchor.MiddleLeft;
        label.color = cell != null ? color : LabelColor;
        var icon = Box((RectTransform)row.transform, "Иконка", new Vector2(-177, 0), new Vector2(31, 31), Color.white).GetComponent<Image>();
        icon.sprite = sprite;
        icon.enabled = sprite != null;
        icon.preserveAspect = true;
        icon.raycastTarget = false;
        if (cell == null)
            Box((RectTransform)row.transform, "Недоступно", Vector2.zero, new Vector2(398, 39),
                new Color32(80, 84, 92, 170)).GetComponent<Image>().raycastTarget = false;
    }

    public bool ClosePicker()
    {
        bool wasOpen = picker.gameObject.activeSelf;
        picker.gameObject.SetActive(false);
        if (wasOpen)
            controls.SetActive(true);
        return wasOpen;
    }

    private bool CanTemperSelected =>
        equipment?.Content is { CanTemper: true } item && item.Level < ItemTempering.MaxLevel &&
        catalyst?.Content is { Fits: EquipmentLoadout.Slot.Catalyst } reagent && reagent.Grade == item.Grade;

    private void StartAttempts(int count)
    {
        if (!IsVisible || !IsWithinReach || !CanTemperSelected ||
            notice.gameObject.activeSelf || picker.gameObject.activeSelf ||
            Time.unscaledTimeAsDouble < nextAttemptAt)
            return;
        nextAttemptAt = Time.unscaledTimeAsDouble + AttemptInterval;
        var item = equipment.Content;
        int initialLevel = item.Level;
        int completed = 0;
        string error = null;
        for (int attempt = 1; attempt <= count && CanTemperSelected; attempt++)
        {
            int previousLevel = item.Level;
            string previousName = item.Name;
            error = equipmentMenu.Temper(equipment, catalyst, save, out bool instant);
            if (error != null)
                break;

            completed++;
            if (instant)
            {
                string text = $"Предмет «{previousName}» мгновенно улучшен до +{item.Level}!";
                if (count > 1)
                    text += $"\nПопытка {attempt} из {count}";
                SelectMatchingCatalyst();
                ShowResult(item, text);
                break;
            }
            if (catalyst?.Content == null || item.Level != previousLevel)
                SelectMatchingCatalyst();
        }
        feedback.text = error ?? (count == 1
            ? item.Level > initialLevel ? $"Уровень закалки повышен до +{item.Level}." : "Катализатор использован."
            : $"Выполнено попыток: {completed} из {count}  ·  Закалка +{item.Level}");
        Refresh();
    }

    private void Refresh()
    {
        tooltip.gameObject.SetActive(false);
        var item = equipment?.Content;
        var reagent = catalyst?.Content;
        UpdateIcon(equipmentIcon, item);
        UpdateIcon(catalystIcon, reagent);
        equipmentName.text = item == null ? "Нет снаряжения" : $"{item.Name}\n{equipmentMenu.TemperingLocation(equipment)}";
        equipmentName.color = item?.QualityColor ?? Color.white;
        catalystName.text = reagent != null ? $"{reagent.Name} · {reagent.Count} шт."
            : item != null ? $"{ItemTempering.CatalystName(item.Grade)} · 0 шт." : "Выбери катализатор";
        catalystName.color = reagent?.QualityColor ?? Color.white;
        bool canLevel = item != null && item.Level < ItemTempering.MaxLevel;
        int value = item == null ? 0 : canLevel ? item.Progress : ItemTempering.Complete;
        progressFill.anchorMax = new Vector2((float)value / ItemTempering.Complete, 1f);
        progress.text = canLevel
            ? $"{ItemTempering.Percent(value)}   ·   +{ItemTempering.Percent(ItemTempering.Step(item.Grade))} за шаг"
            : item == null ? "Прогресс закалки" : "Максимальный уровень +25";
        instantChance.text = canLevel
            ? $"Шанс мгновенной закалки: {ItemTempering.Percent(ItemTempering.InstantChance(item.Grade))}"
            : "";
        UpdateButtons();
        if (feedback.text.Length == 0 && canLevel && !CanTemperSelected)
            feedback.text = $"Нужен катализатор качества «{item.Quality}».";
    }

    private void UpdateButtons()
    {
        bool ready = Time.unscaledTimeAsDouble >= nextAttemptAt && CanTemperSelected && IsWithinReach;
        temperButton.interactable = batchButton.interactable = ready;
    }

    private static void UpdateIcon(Image image, EquipmentLoadout.Item item)
    {
        image.sprite = item?.Icon;
        image.color = item == null ? Color.clear : Color.white;
        image.transform.parent.parent.GetComponent<Image>().color = item?.QualityColor ?? FrameColor;
    }

    private void ShowTooltip(EquipmentLoadout.Item item, PointerEventData pointer)
    {
        if (item == null || !RectTransformUtility.ScreenPointToLocalPointInRectangle(
                canvasRect, pointer.position, pointer.enterEventCamera, out Vector2 position))
            return;

        tooltipName.text = item.Name;
        tooltipName.color = item.QualityColor;
        tooltip.sizeDelta = new Vector2(318, item.CanTemper ? 90 : 64);
        tooltipName.rectTransform.anchoredPosition = new Vector2(0, item.CanTemper ? 25 : 12);
        tooltipDetails.rectTransform.anchoredPosition = new Vector2(0, item.CanTemper ? 3 : -11);
        tooltipDetails.text = item.CanTemper ? item.Quality : $"{item.Quality}  ·  {item.Count} шт.";
        tooltipTrack.gameObject.SetActive(item.CanTemper);
        if (item.CanTemper)
        {
            int amount = item.Level == ItemTempering.MaxLevel ? ItemTempering.Complete : item.Progress;
            tooltipFill.anchorMax = new Vector2((float)amount / ItemTempering.Complete, 1f);
            tooltipFill.offsetMax = Vector2.zero;
            tooltipFill.GetComponent<Image>().color = Color.Lerp(item.QualityColor, Color.black, .35f);
            tooltipProgress.text = $"Закалка  {ItemTempering.Percent(amount)}";
        }
        var half = tooltip.rect.size * .5f;
        position += half + new Vector2(18, -8);
        position.x = Mathf.Clamp(position.x, canvasRect.rect.xMin + half.x, canvasRect.rect.xMax - half.x);
        position.y = Mathf.Clamp(position.y, canvasRect.rect.yMin + half.y, canvasRect.rect.yMax - half.y);
        tooltip.position = canvasRect.TransformPoint(position);
        tooltip.gameObject.SetActive(true);
    }

    private void LateUpdate()
    {
        marker.gameObject.SetActive(UpdateMarker());
        if (IsVisible)
            UpdateButtons();
        UpdateNotice();
    }

    private void UpdateNotice()
    {
        if (!notice.gameObject.activeInHierarchy)
            return;
        float elapsed = (float)(Time.unscaledTimeAsDouble - noticeStartedAt);
        notice.alpha = Mathf.Clamp01(elapsed / .18f);
        float pop = Mathf.Clamp01(elapsed / .28f);
        noticeIcon.rectTransform.localScale = Vector3.one * Mathf.Lerp(.65f, 1f, 1f - (1f - pop) * (1f - pop));
    }

    private void ShowResult(EquipmentLoadout.Item item, string text)
    {
        controls.SetActive(false);
        noticeIcon.sprite = item.Icon;
        noticeIcon.enabled = item.Icon != null;
        noticeText.color = item.QualityColor;
        noticeText.text = text;
        noticeStartedAt = Time.unscaledTimeAsDouble;
        notice.alpha = 0f;
        notice.gameObject.SetActive(true);
    }

    private void CloseResult()
    {
        notice.gameObject.SetActive(false);
        controls.SetActive(true);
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
        var panel = Box(background, "Закалка снаряжения", Vector2.zero, new Vector2(460, 466), PanelColor);
        var header = Box(panel, "Шапка", new Vector2(0, 208), new Vector2(460, 50), HeaderColor);
        Label(header, "Закалка снаряжения", Vector2.zero, new Vector2(310, 44), 22, Color.white).fontStyle = FontStyle.Bold;
        var close = Box(header, "Закрыть", new Vector2(202, 0), new Vector2(31, 31), PanelColor);
        var button = close.gameObject.AddComponent<Button>();
        button.targetGraphic = close.GetComponent<Image>();
        button.navigation = new Navigation { mode = Navigation.Mode.None };
        button.onClick.AddListener(() => onClose());
        Label(close, "×", Vector2.zero, new Vector2(31, 31), 24, Color.white);

        var window = panel;
        panel = Box(window, "Управление закалкой", Vector2.zero, new Vector2(460, 466), Color.clear);
        panel.GetComponent<Image>().raycastTarget = false;
        controls = panel.gameObject;
        equipmentIcon = MakeSlot(panel, "Снаряжение", 114, true);
        equipmentName = Label(panel, "", new Vector2(0, 62), new Vector2(422, 40), 16, LabelColor);
        catalystIcon = MakeSlot(panel, "Катализатор", -20, false);
        catalystName = Label(panel, "", new Vector2(0, -59), new Vector2(414, 27), 16, LabelColor);
        var track = Box(panel, "Прогресс закалки", new Vector2(0, -101), new Vector2(340, 32), FrameColor);
        progressFill = Box(track, "Заполнение", Vector2.zero, Vector2.zero, new Color32(54, 113, 165, 255));
        progressFill.anchorMin = Vector2.zero;
        progressFill.anchorMax = Vector2.up;
        progressFill.offsetMin = progressFill.offsetMax = Vector2.zero;
        progress = Label(track, "", Vector2.zero, new Vector2(334, 32), 16, Color.white);
        instantChance = Label(panel, "", new Vector2(0, -130), new Vector2(425, 22), 15, LabelColor);
        feedback = Label(panel, "", new Vector2(0, -153), new Vector2(425, 22), 15, LabelColor);
        temperButton = MakeButton(panel, "Закалить", new Vector2(-88, -192), new Vector2(166, 42), () => StartAttempts(1));
        batchButton = MakeButton(panel, "Закалить ×10", new Vector2(88, -192), new Vector2(166, 42), () => StartAttempts(10));
        var instantColors = temperButton.colors;
        instantColors.fadeDuration = 0;
        temperButton.colors = batchButton.colors = instantColors;
        tooltip = Box(background, "Подсказка предмета", Vector2.zero, new Vector2(318, 64), PanelColor);
        tooltip.GetComponent<Image>().raycastTarget = false;
        tooltipName = Label(tooltip, "", new Vector2(0, 12), new Vector2(294, 24), 16, Color.white);
        tooltipName.resizeTextForBestFit = true;
        tooltipName.resizeTextMinSize = 12;
        tooltipName.resizeTextMaxSize = tooltipName.fontSize;
        tooltipName.fontStyle = FontStyle.Bold;
        tooltipName.alignment = TextAnchor.MiddleLeft;
        tooltipDetails = Label(tooltip, "", new Vector2(0, -11), new Vector2(294, 22), 14, LabelColor);
        tooltipDetails.alignment = TextAnchor.MiddleLeft;
        tooltipTrack = Box(tooltip, "Прогресс закалки", new Vector2(0, -24), new Vector2(294, 22), FrameColor);
        tooltipTrack.GetComponent<Image>().raycastTarget = false;
        tooltipFill = Box(tooltipTrack, "Заполнение", Vector2.zero, Vector2.zero, Color.white);
        tooltipFill.anchorMin = Vector2.zero;
        tooltipFill.offsetMin = tooltipFill.offsetMax = Vector2.zero;
        tooltipFill.GetComponent<Image>().raycastTarget = false;
        tooltipProgress = Label(tooltipTrack, "", Vector2.zero, new Vector2(294, 22), 14, Color.white);
        tooltip.gameObject.SetActive(false);
        var noticePanel = Box(window, "Результат закалки", new Vector2(0, -25), new Vector2(460, 416), PanelColor);
        notice = noticePanel.gameObject.AddComponent<CanvasGroup>();
        Label(noticePanel, "Мгновенная закалка", new Vector2(0, 153), new Vector2(390, 40), 26, Color.white).fontStyle = FontStyle.Bold;
        noticeIcon = Box(noticePanel, "Предмет", new Vector2(0, 54), new Vector2(106, 106), Color.white).GetComponent<Image>();
        noticeIcon.preserveAspect = true;
        noticeText = Label(noticePanel, "", new Vector2(0, -64), new Vector2(400, 100), 20, Color.white);
        noticeText.fontStyle = FontStyle.Bold;
        MakeButton(noticePanel, "Продолжить", new Vector2(0, -166), new Vector2(218, 42), CloseResult);
        noticePanel.gameObject.SetActive(false);
        picker = Box(window, "Список выбора", new Vector2(0, -25), new Vector2(460, 416), PanelColor);
        pickerTitle = Label(picker, "", new Vector2(0, 170), new Vector2(420, 40), 20, Color.white);
        pickerTitle.fontStyle = FontStyle.Bold;
        pickerRows = Box(picker, "Варианты", Vector2.zero, new Vector2(430, 300), Color.clear);
        pickerRows.GetComponent<Image>().raycastTarget = false;
        MakeButton(picker, "Назад", new Vector2(0, -171), new Vector2(180, 39), () => ClosePicker());
        picker.gameObject.SetActive(false);
        overlay.SetActive(false);
    }

    private Image MakeSlot(RectTransform panel, string name, float y, bool gear)
    {
        Label(panel, name, new Vector2(0, y + 46), new Vector2(200, 26), 16, LabelColor);
        var border = Box(panel, name, new Vector2(0, y), new Vector2(56, 56), FrameColor);
        var button = border.gameObject.AddComponent<Button>();
        button.targetGraphic = border.GetComponent<Image>();
        button.navigation = new Navigation { mode = Navigation.Mode.None };
        button.onClick.AddListener(() => OpenPicker(gear));
        var slot = Box(border, "Слот", Vector2.zero, new Vector2(52, 52), HeaderColor);
        var icon = Box(slot, "Иконка", Vector2.zero, new Vector2(44, 44), Color.clear).GetComponent<Image>();
        icon.preserveAspect = true;
        icon.raycastTarget = false;
        slot.GetComponent<Image>().raycastTarget = false;
        var events = border.gameObject.AddComponent<EventTrigger>();
        var enter = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
        enter.callback.AddListener(data => ShowTooltip((gear ? equipment : catalyst)?.Content, (PointerEventData)data));
        events.triggers.Add(enter);
        var exit = new EventTrigger.Entry { eventID = EventTriggerType.PointerExit };
        exit.callback.AddListener(_ => tooltip.gameObject.SetActive(false));
        events.triggers.Add(exit);
        return icon;
    }

    private Button MakeButton(RectTransform parent, string name, Vector2 position, Vector2 size, Action click)
    {
        var rect = Box(parent, name, position, size, HeaderColor);
        var button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = rect.GetComponent<Image>();
        button.navigation = new Navigation { mode = Navigation.Mode.None };
        button.onClick.AddListener(() => click());
        Label(rect, name, Vector2.zero, size, 19, Color.white);
        return button;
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
