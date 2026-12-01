using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Slot = EquipmentLoadout.Slot;

public sealed class CharacterEquipmentMenu : MonoBehaviour
{
    private const float EdgeInset = 30f;
    private const float PanelScale = 0.84f;
    private static readonly Color32 Frame = new(66, 83, 108, 255);
    private static readonly Color32 Surface = new(24, 31, 45, 255);
    private static readonly Color32 SlotBackground = new(32, 45, 65, 255);
    private static readonly Color32 Muted = new(171, 186, 209, 255);
    private static readonly (Slot type, string label)[] Left =
    {
        (Slot.Helmet, "Шлем"), (Slot.Chest, "Нагрудник"), (Slot.Gloves, "Перчатки"),
        (Slot.Belt, "Пояс"), (Slot.Legs, "Штаны"), (Slot.Boots, "Ботинки")
    };
    private static readonly (Slot type, string label)[] Right =
    {
        (Slot.Necklace, "Ожерелье"), (Slot.Earring, "Серьга"), (Slot.Earring, "Серьга"),
        (Slot.Ring, "Кольцо"), (Slot.Ring, "Кольцо"), (Slot.Bracers, "Наручи")
    };

    private sealed class CellView
    {
        public EquipmentLoadout.Cell Cell;
        public Image Border;
        public Image Icon;
        public Text Badge;
        public Sprite SlotIcon;
        public int InventoryIndex = -1;
    }

    private readonly List<CellView> cells = new();
    private EquipmentLoadout loadout;
    private SwordEquipment sword;
    private ModularArmorVisual armor;
    private RectTransform canvasRect;
    private Transform player;
    private Font font;
    private CharacterPortrait portrait;
    private RectTransform tooltip;
    private Text tooltipName;
    private Text tooltipQuality;
    private RectTransform tooltipTemperingTrack;
    private RectTransform tooltipTemperingFill;
    private Text tooltipTemperingText;
    private RectTransform ghost;
    private EquipmentLoadout.Cell source;
    private EquipmentLoadout.Item draggedItem;
    private RectTransform discardDialog;
    private Text discardName;
    private Text discardDetails;
    private EquipmentLoadout.Cell discardCell;
    private EquipmentLoadout.Item discardItem;
    private System.Func<bool> saveCharacter;
    private RectTransform characterPanel;
    private RectTransform bagPanel;
    private RectTransform bagHeader;
    private Text bagTitle;
    public event System.Action AppearanceChanged;

    public string GrantItem(string name, int count) => loadout.GrantItem(name, count);
    public bool IsDiscardConfirmationOpen => discardDialog != null && discardDialog.gameObject.activeInHierarchy;

    public IEnumerable<EquipmentLoadout.Cell> TemperingCells() =>
        EquipmentCells().Concat(loadout.Inventory.Take(loadout.Capacity));

    public string TemperingLocation(EquipmentLoadout.Cell cell) => cell.Type == Slot.Inventory
        ? $"Сумка · ячейка {cells.Find(view => view.Cell == cell).InventoryIndex + 1}"
        : "Надето";

    public string Temper(EquipmentLoadout.Cell item, EquipmentLoadout.Cell catalyst, System.Func<bool> save, out bool instant)
    {
        string error = loadout.Temper(item, catalyst, save, Random.Range(0, ItemTempering.Complete), out instant);
        if (error == null)
        {
            RefreshCells();
            if (item == loadout.Weapon && sword != null && sword.SetTemperingLevel(item.Content.Level))
            {
                AppearanceChanged?.Invoke();
                if (characterPanel.gameObject.activeInHierarchy)
                    portrait.Rebuild(player);
            }
        }
        return error;
    }

    public bool TryZoomPortrait(Vector2 pointer, float scroll)
    {
        if (scroll == 0f || !characterPanel.gameObject.activeInHierarchy)
            return false;

        var canvas = canvasRect.GetComponent<Canvas>();
        Camera camera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
        if (!RectTransformUtility.RectangleContainsScreenPoint(characterPanel, pointer, camera))
            return false;

        portrait.Zoom(scroll);
        return true;
    }

    public static CharacterEquipmentMenu Create(Canvas canvas, Transform player, SwordEquipment sword, Sprite icon, Font font,
        System.Func<bool> saveCharacter)
    {
        var menuObject = new GameObject("Character Equipment", typeof(RectTransform), typeof(CharacterEquipmentMenu));
        menuObject.transform.SetParent(canvas.rootCanvas.transform, false);
        var menu = menuObject.GetComponent<CharacterEquipmentMenu>();
        menu.canvasRect = (RectTransform)canvas.rootCanvas.transform;
        menu.player = player;
        menu.saveCharacter = saveCharacter;
        menu.sword = sword;
        menu.armor = player.GetComponentInChildren<ModularArmorVisual>();
        menu.font = font != null ? font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        var itemIcon = Resources.Load<Sprite>("EquipmentItems/BerserkerGreatsword");
        menu.loadout = new EquipmentLoadout(itemIcon != null ? itemIcon : icon,
            Resources.Load<Sprite>("EquipmentSlotGlyphs/Bag"), menu.armor != null, ItemTempering.CatalystIcon());
        menu.loadout.Changed += menu.OnLoadoutChanged;
        menu.Build();
        menu.characterPanel.gameObject.SetActive(false);
        menu.bagPanel.gameObject.SetActive(false);
        menuObject.SetActive(false);
        var character = CharacterSession.Active;
        if (character?.equipment != null && character.inventory != null)
            menu.Restore(character);
        else if (character?.id == CharacterSave.TesterId)
            menu.EquipStartingArmor();
        menu.armor?.SetAppearance(character?.appearance);
        menu.OnLoadoutChanged();
        return menu;
    }

    private IEnumerable<EquipmentLoadout.Cell> EquipmentCells() =>
        cells.Where(view => view.Cell.Type != Slot.Inventory).Select(view => view.Cell);

    public void Capture(CharacterSave character)
    {
        character.inventory = loadout.Inventory.Select(cell => cell.Content?.Id ?? "").ToArray();
        character.inventoryStates = loadout.Inventory.Select(cell => cell.Content?.Capture()).ToArray();
        character.equipment = EquipmentCells().Select(cell => new CharacterSave.EquippedItem
        {
            slot = cell.Type,
            itemId = cell.Content?.Id ?? "",
            state = cell.Content?.Capture()
        }).ToArray();
    }

    private void Restore(CharacterSave character)
    {
        var entries = character.equipment.Where(entry => entry != null).ToLookup(entry => entry.slot);
        foreach (var group in EquipmentCells().GroupBy(cell => cell.Type))
        {
            using var saved = entries[group.Key].GetEnumerator();
            foreach (var cell in group)
            {
                var item = saved.MoveNext() ? loadout.FindItem(saved.Current.itemId)?.Create(saved.Current.state) : null;
                cell.Content = cell.Accepts(item) ? item : null;
            }
        }
        loadout.RestoreInventory(character.inventory, character.inventoryStates);
    }

    private void EquipStartingArmor()
    {
        foreach (var view in cells)
        {
            if (view.Cell.Type == Slot.Inventory || view.Cell.Type == Slot.Bag)
                continue;
            foreach (var inventoryCell in loadout.Inventory)
            {
                if (inventoryCell.Content?.Fits != view.Cell.Type)
                    continue;
                loadout.TryTransfer(inventoryCell, view.Cell);
                break;
            }
        }
    }

    public void Toggle(bool inventory)
    {
        var panel = inventory ? bagPanel : characterPanel;
        if (panel.gameObject.activeSelf)
        {
            ClosePanel(panel);
            return;
        }
        transform.SetAsLastSibling();
        panel.gameObject.SetActive(true);
        gameObject.SetActive(true);
        RefreshCells();
        if (!inventory)
            portrait.Rebuild(player);
    }

    public void Close()
    {
        characterPanel.gameObject.SetActive(false);
        bagPanel.gameObject.SetActive(false);
        gameObject.SetActive(false);
    }

    private void ClosePanel(RectTransform panel)
    {
        CancelDiscard();
        panel.gameObject.SetActive(false);
        HideTooltip();
        EndDrag();
        if (panel == characterPanel)
            portrait?.ClearPreview();
        if (!characterPanel.gameObject.activeSelf && !bagPanel.gameObject.activeSelf)
            gameObject.SetActive(false);
    }

    private void Build()
    {
        var layout = (RectTransform)transform;
        layout.anchorMin = Vector2.zero;
        layout.anchorMax = Vector2.one;
        layout.offsetMin = layout.offsetMax = Vector2.zero;
        var panel = Box(layout, "Персонаж", Vector2.zero, new Vector2(574, 576), Surface);
        characterPanel = panel;
        var header = Box(panel, "Шапка", new Vector2(0, 262), new Vector2(574, 52), SlotBackground);
        MakeText(header, "Персонаж", Vector2.zero, 470, 45, 25, TextAnchor.MiddleCenter, Color.white, true);
        var close = Box(header, "Закрыть", new Vector2(259, 0), new Vector2(33, 33), Surface);
        var closeButton = close.gameObject.AddComponent<Button>();
        closeButton.targetGraphic = close.GetComponent<Image>();
        closeButton.navigation = new Navigation { mode = Navigation.Mode.None };
        closeButton.onClick.AddListener(() => ClosePanel(characterPanel));
        MakeText(close, "×", Vector2.zero, 33, 33, 25, TextAnchor.MiddleCenter, Color.white);

        var viewport = Box(panel, "Портрет", new Vector2(0, 19), new Vector2(261, 410), Frame);
        var display = new GameObject("Модель персонажа", typeof(RectTransform), typeof(RawImage));
        display.transform.SetParent(viewport, false);
        Place((RectTransform)display.transform, Vector2.zero, 257, 406);
        var image = display.GetComponent<RawImage>();
        portrait = new CharacterPortrait(image);
        var orbit = display.AddComponent<EventTrigger>();
        AddEvent(orbit, EventTriggerType.Drag, pointer =>
        {
            if (pointer.button == PointerEventData.InputButton.Left)
                portrait.Rotate(-pointer.delta.x * (360f / Mathf.Max(Screen.width, 1)));
        });

        for (int i = 0; i < Left.Length; i++)
        {
            float y = 194 - 68 * i;
            MakeCell(panel, new EquipmentLoadout.Cell(Left[i].type), Left[i].label, -212, y);
            MakeCell(panel, new EquipmentLoadout.Cell(Right[i].type), Right[i].label, 212, y);
        }
        MakeCell(panel, loadout.Weapon, "Оружие", 0, -221);
        MakeCell(panel, loadout.EquippedBag, "Сумка", 212, -221);

        bagPanel = Box(layout, "Содержимое сумки", Vector2.zero, new Vector2(268, 400), Surface);
        bagHeader = Box(bagPanel, "Шапка", Vector2.zero, new Vector2(268, 47), SlotBackground);
        bagTitle = MakeText(bagHeader, "", Vector2.zero, 252, 45, 20, TextAnchor.MiddleCenter, Color.white, true);
        for (int i = 0; i < loadout.Inventory.Count; i++)
            MakeCell(bagPanel, loadout.Inventory[i], "", (i % 4 - 1.5f) * 59f, 0, i);

        tooltip = Box(layout, "Подсказка предмета", Vector2.zero, new Vector2(338, 86), new Color32(16, 23, 36, 250));
        tooltip.GetComponent<Image>().raycastTarget = false;
        tooltipName = MakeText(tooltip, "", new Vector2(0, 20), 310, 24, 17, TextAnchor.MiddleLeft, Color.white, true);
        tooltipName.resizeTextForBestFit = true;
        tooltipName.resizeTextMinSize = 12;
        tooltipName.resizeTextMaxSize = tooltipName.fontSize;
        tooltipQuality = MakeText(tooltip, "", new Vector2(0, -9), 310, 39, 15, TextAnchor.MiddleLeft, Muted);
        tooltipTemperingTrack = Box(tooltip, "Прогресс закалки", new Vector2(0, -32), new Vector2(310, 23), Frame);
        tooltipTemperingTrack.GetComponent<Image>().raycastTarget = false;
        tooltipTemperingFill = Box(tooltipTemperingTrack, "Заполнение", Vector2.zero, Vector2.zero, Color.white);
        tooltipTemperingFill.anchorMin = Vector2.zero;
        tooltipTemperingFill.offsetMin = tooltipTemperingFill.offsetMax = Vector2.zero;
        tooltipTemperingFill.GetComponent<Image>().raycastTarget = false;
        tooltipTemperingText = MakeText(tooltipTemperingTrack, "", Vector2.zero, 304, 23, 14, TextAnchor.MiddleCenter, Color.white, true);
        tooltip.gameObject.SetActive(false);
        BuildDiscardDialog(layout);
    }

    private void BuildDiscardDialog(RectTransform layout)
    {
        discardDialog = Box(layout, "Подтверждение выбрасывания", Vector2.zero, Vector2.zero, new Color32(8, 13, 22, 135));
        discardDialog.anchorMin = Vector2.zero;
        discardDialog.anchorMax = Vector2.one;
        discardDialog.offsetMin = discardDialog.offsetMax = Vector2.zero;
        var panel = Box(discardDialog, "Выбросить предмет", Vector2.zero, new Vector2(414, 226), Surface);
        var header = Box(panel, "Шапка", new Vector2(0, 89), new Vector2(414, 48), SlotBackground);
        MakeText(header, "Выбросить предмет?", Vector2.zero, 390, 48, 23, TextAnchor.MiddleCenter, Color.white, true);
        discardName = MakeText(panel, "", new Vector2(0, 26), 374, 50, 17, TextAnchor.MiddleCenter, Color.white, true);
        discardName.supportRichText = false;
        discardDetails = MakeText(panel, "", new Vector2(0, -23), 374, 38, 15, TextAnchor.MiddleCenter, Muted);
        AddDiscardButton(panel, "Отмена", -89, SlotBackground, CancelDiscard);
        AddDiscardButton(panel, "Выбросить", 89, new Color32(143, 43, 53, 255), ConfirmDiscard);
        discardDialog.gameObject.SetActive(false);
    }

    private void AddDiscardButton(RectTransform panel, string title, float x, Color color, System.Action action)
    {
        var rect = Box(panel, title, new Vector2(x, -77), new Vector2(162, 42), color);
        var button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = rect.GetComponent<Image>();
        button.navigation = new Navigation { mode = Navigation.Mode.None };
        button.onClick.AddListener(() => action());
        MakeText(rect, title, Vector2.zero, 156, 42, 17, TextAnchor.MiddleCenter, Color.white, true);
    }

    private void RequestDiscard(EquipmentLoadout.Cell cell, EquipmentLoadout.Item item)
    {
        discardCell = cell;
        discardItem = item;
        HideTooltip();
        discardName.text = item.Name;
        discardName.color = item.QualityColor;
        discardDetails.text = item.Count > 1 ? $"Будет выброшена вся стопка: {item.Count} шт." : "Предмет исчезнет из сумки.";
        discardDialog.SetAsLastSibling();
        discardDialog.gameObject.SetActive(true);
    }

    public void CancelDiscard()
    {
        discardCell = null;
        discardItem = null;
        if (discardDialog != null)
            discardDialog.gameObject.SetActive(false);
    }

    private void ConfirmDiscard()
    {
        if (!IsDiscardConfirmationOpen)
            return;
        if (loadout.TryDiscard(discardCell, discardItem, saveCharacter))
            CancelDiscard();
        else
            discardDetails.text = "Предмет выбросить не удалось.";
    }

    private void OnRectTransformDimensionsChange()
    {
        if (characterPanel != null && bagPanel != null && gameObject.activeSelf)
            FitPanels();
    }

    private void FitPanels()
    {
        Vector2 size = canvasRect.rect.size;
        float inset = Mathf.Min(EdgeInset, size.x * 0.05f);
        float width = characterPanel.rect.width + bagPanel.rect.width;
        float height = Mathf.Max(characterPanel.rect.height, bagPanel.rect.height);
        float scale = Mathf.Max(0.01f, Mathf.Min(PanelScale, (size.x - 2f * inset - 20f) / width,
            (size.y - 38f) / height));

        characterPanel.localScale = bagPanel.localScale = Vector3.one * scale;
        characterPanel.anchorMin = characterPanel.anchorMax = new Vector2(0f, 0.5f);
        bagPanel.anchorMin = bagPanel.anchorMax = new Vector2(1f, 0.5f);
        characterPanel.anchoredPosition = new Vector2(inset + characterPanel.rect.width * scale / 2f, 8f);
        bagPanel.anchoredPosition = new Vector2(-inset - bagPanel.rect.width * scale / 2f, 8f);
    }

    private void MakeCell(RectTransform panel, EquipmentLoadout.Cell cell, string label, float x, float y, int index = -1)
    {
        var outer = Box(panel, index >= 0 ? $"Ячейка {index + 1}" : label, new Vector2(x, y), new Vector2(49, 49), Frame);
        var inner = Box(outer, "Фон", Vector2.zero, new Vector2(45, 45), SlotBackground);
        inner.GetComponent<Image>().raycastTarget = false;
        var icon = Box(inner, "Иконка", Vector2.zero, new Vector2(39, 39), Color.white).GetComponent<Image>();
        icon.preserveAspect = true;
        icon.raycastTarget = false;
        var badge = MakeText(outer, "", new Vector2(0, 14), 44, 18, 14, TextAnchor.MiddleRight, Color.white, true);
        var outline = badge.gameObject.AddComponent<Outline>();
        outline.effectColor = Color.black;
        if (index < 0)
            MakeText(panel, label, new Vector2(x, y - 33), 140, 18, 13, TextAnchor.MiddleCenter, Muted);
        cells.Add(new CellView
        {
            Cell = cell,
            Border = outer.GetComponent<Image>(),
            Icon = icon,
            Badge = badge,
            SlotIcon = index < 0 ? Resources.Load<Sprite>("EquipmentSlotGlyphs/" + cell.Type) : null,
            InventoryIndex = index
        });

        var trigger = outer.gameObject.AddComponent<EventTrigger>();
        AddEvent(trigger, EventTriggerType.PointerEnter, e => ShowItem(cell, e));
        AddEvent(trigger, EventTriggerType.PointerExit, _ => HideTooltip());
        AddEvent(trigger, EventTriggerType.BeginDrag, e => BeginDrag(cell, e));
        AddEvent(trigger, EventTriggerType.Drag, MoveDrag);
        AddEvent(trigger, EventTriggerType.PointerClick, e =>
        {
            if (e.button == PointerEventData.InputButton.Right)
                QuickTransfer(cell);
        });
        AddEvent(trigger, EventTriggerType.Drop, e =>
        {
            if (e.button == PointerEventData.InputButton.Left)
                loadout.TryTransfer(source, cell);
        });
        AddEvent(trigger, EventTriggerType.EndDrag, FinishDrag);
    }

    private void QuickTransfer(EquipmentLoadout.Cell cell)
    {
        if (cell.Content == null || cell == loadout.EquippedBag)
            return;
        if (cell.Type != Slot.Inventory)
        {
            loadout.TryTransfer(cell, loadout.FirstFreeCell());
            return;
        }

        EquipmentLoadout.Cell fallback = null;
        foreach (var view in cells)
        {
            if (view.Cell.Type != cell.Content.Fits)
                continue;
            fallback ??= view.Cell;
            if (view.Cell.Content == null && loadout.TryTransfer(cell, view.Cell))
                return;
        }
        loadout.TryTransfer(cell, fallback);
    }

    private static void AddEvent(EventTrigger trigger, EventTriggerType type, System.Action<PointerEventData> handler)
    {
        var entry = new EventTrigger.Entry { eventID = type };
        entry.callback.AddListener(data => handler((PointerEventData)data));
        trigger.triggers.Add(entry);
    }

    private void ShowItem(EquipmentLoadout.Cell cell, PointerEventData pointer)
    {
        var item = cell.Content;
        if (item == null || ghost != null)
            return;
        tooltipName.text = item.Name;
        tooltipName.color = item.QualityColor;
        tooltipQuality.text = item.Capacity > 0 ? $"{item.Quality}\nЯчеек: {item.Capacity}" : item.Quality;
        tooltip.sizeDelta = new Vector2(338, item.CanTemper ? 106 : 86);
        tooltipName.rectTransform.anchoredPosition = new Vector2(0, item.CanTemper ? 32 : 20);
        tooltipQuality.rectTransform.anchoredPosition = new Vector2(0, item.CanTemper ? 8 : -9);
        tooltipTemperingTrack.gameObject.SetActive(item.CanTemper);
        if (item.CanTemper)
        {
            int progress = item.Level == ItemTempering.MaxLevel ? ItemTempering.Complete : item.Progress;
            tooltipTemperingFill.anchorMax = new Vector2((float)progress / ItemTempering.Complete, 1f);
            tooltipTemperingFill.offsetMax = Vector2.zero;
            tooltipTemperingFill.GetComponent<Image>().color = Color.Lerp(item.QualityColor, Color.black, .35f);
            tooltipTemperingText.text = $"Закалка  {ItemTempering.Percent(progress)}";
        }
        tooltip.gameObject.SetActive(true);
        MoveTooltip(pointer);
    }

    private void MoveTooltip(PointerEventData pointer)
    {
        if (!tooltip.gameObject.activeSelf || !RectTransformUtility.ScreenPointToLocalPointInRectangle(
            canvasRect, pointer.position, pointer.enterEventCamera, out Vector2 point))
            return;
        Vector2 half = tooltip.rect.size * 0.5f;
        var bounds = canvasRect.rect;
        point += new Vector2(12, 14) + half;
        point.x = Mathf.Clamp(point.x, bounds.xMin + half.x, bounds.xMax - half.x);
        point.y = Mathf.Clamp(point.y, bounds.yMin + half.y, bounds.yMax - half.y);
        tooltip.position = canvasRect.TransformPoint(point);
    }

    private void HideTooltip() => tooltip.gameObject.SetActive(false);

    private void BeginDrag(EquipmentLoadout.Cell cell, PointerEventData pointer)
    {
        if (pointer.button != PointerEventData.InputButton.Left || cell.Content == null || ghost != null)
            return;
        source = cell;
        draggedItem = cell.Content;
        HideTooltip();
        ghost = Box((RectTransform)transform, "Перенос предмета", Vector2.zero, new Vector2(45, 45), Color.white);
        var previewIcon = ghost.GetComponent<Image>();
        previewIcon.sprite = cell.Content.Icon;
        previewIcon.preserveAspect = true;
        previewIcon.raycastTarget = false;
        MoveDrag(pointer);
    }

    private void MoveDrag(PointerEventData pointer)
    {
        if (ghost != null && RectTransformUtility.ScreenPointToWorldPointInRectangle(canvasRect, pointer.position,
            pointer.pressEventCamera, out var point))
            ghost.position = point;
    }

    private void FinishDrag(PointerEventData pointer)
    {
        var target = pointer.pointerCurrentRaycast.gameObject;
        Vector2 position = pointer.position;
        Camera camera = pointer.pressEventCamera;
        if (pointer.button == PointerEventData.InputButton.Left && ghost != null &&
            source?.Type == Slot.Inventory && draggedItem != null && source.Content == draggedItem &&
            new Rect(0, 0, Screen.width, Screen.height).Contains(position) &&
            (target == null || target.GetComponentInParent<Canvas>() == null) &&
            !ContainsPointer(bagPanel, position, camera) && !ContainsPointer(characterPanel, position, camera))
        {
            RequestDiscard(source, draggedItem);
        }
        EndDrag();
    }

    private static bool ContainsPointer(RectTransform panel, Vector2 position, Camera camera) =>
        panel.gameObject.activeInHierarchy && RectTransformUtility.RectangleContainsScreenPoint(panel, position, camera);

    private void EndDrag()
    {
        if (ghost != null)
            Destroy(ghost.gameObject);
        ghost = null;
        source = null;
        draggedItem = null;
    }

    private void RefreshCells()
    {
        int capacity = loadout.Capacity;
        int rows = (capacity + 3) / 4;
        float height = 61 + rows * 59;
        bagPanel.sizeDelta = new Vector2(268, height);
        FitPanels();
        bagHeader.anchoredPosition = new Vector2(0, height / 2 - 23.5f);
        bagTitle.text = loadout.EquippedBag.Content.Name;
        foreach (var view in cells)
        {
            if (view.InventoryIndex >= 0)
            {
                var rect = view.Border.rectTransform;
                bool visible = view.InventoryIndex < capacity;
                rect.gameObject.SetActive(visible);
                if (visible)
                    rect.anchoredPosition = new Vector2(rect.anchoredPosition.x, height / 2 - 77 - 59 * (view.InventoryIndex / 4));
            }
            var item = view.Cell.Content;
            view.Icon.sprite = item?.Icon ?? view.SlotIcon;
            view.Icon.enabled = view.Icon.sprite != null;
            view.Icon.color = item != null ? Color.white : new Color(0.58f, 0.65f, 0.76f, 0.55f);
            view.Badge.text = item == null ? "" : item.Fits == Slot.Catalyst
                ? (item.Count > 999 ? "999+" : item.Count.ToString())
                : item.Level > 0 ? $"+{item.Level}" : "";
            view.Border.color = item?.QualityColor ?? Frame;
        }
    }

    private void OnLoadoutChanged()
    {
        HideTooltip();
        if (sword != null)
        {
            sword.SetEquipped(loadout.Weapon.Content?.Id == loadout.Sword.Id);
            sword.SetTemperingLevel(loadout.Weapon.Content?.Level ?? 0);
        }
        if (armor != null)
            foreach (var view in cells)
                armor.SetEquipped(view.Cell.Type, loadout.IsBerserkerArmorEquipped(view.Cell));
        RefreshCells();
        AppearanceChanged?.Invoke();
        if (characterPanel.gameObject.activeInHierarchy)
            portrait.Rebuild(player);
    }

    private void OnDisable()
    {
        CancelDiscard();
        EndDrag();
        if (tooltip != null)
            HideTooltip();
        portrait?.ClearPreview();
    }

    private void OnDestroy() => portrait?.Dispose();

    private static RectTransform Box(RectTransform parent, string name, Vector2 position, Vector2 size, Color color)
    {
        var image = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        image.transform.SetParent(parent, false);
        Place(image.rectTransform, position, size.x, size.y);
        image.color = color;
        return image.rectTransform;
    }

    private Text MakeText(RectTransform parent, string value, Vector2 position, float width, float height,
        int size, TextAnchor alignment, Color color, bool bold = false)
    {
        var label = new GameObject("Текст", typeof(RectTransform), typeof(Text)).GetComponent<Text>();
        label.transform.SetParent(parent, false);
        Place(label.rectTransform, position, width, height);
        label.font = font;
        label.fontSize = size;
        label.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
        label.alignment = alignment;
        label.color = color;
        label.text = value;
        label.raycastTarget = false;
        return label;
    }

    private static void Place(RectTransform rect, Vector2 position, float width, float height)
    {
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = new Vector2(width, height);
    }
}
