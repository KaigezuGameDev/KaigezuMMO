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
        public Sprite SlotIcon;
        public int InventoryIndex = -1;
    }

    private readonly List<CellView> cells = new();
    private readonly List<Mesh> bakedMeshes = new();
    private EquipmentLoadout loadout;
    private SwordEquipment sword;
    private ModularArmorVisual armor;
    private RectTransform canvasRect;
    private Transform player;
    private Font font;
    private GameObject preview;
    private RawImage portrait;
    private RenderTexture portraitTexture;
    private RectTransform tooltip;
    private Text tooltipName;
    private Text tooltipQuality;
    private RectTransform ghost;
    private EquipmentLoadout.Cell source;
    private RectTransform characterPanel;
    private RectTransform bagPanel;
    private RectTransform bagHeader;
    private Text bagTitle;

    public static CharacterEquipmentMenu Create(Canvas canvas, Transform player, SwordEquipment sword, Sprite icon, Font font)
    {
        var menuObject = new GameObject("Character Equipment", typeof(RectTransform), typeof(CharacterEquipmentMenu));
        menuObject.transform.SetParent(canvas.rootCanvas.transform, false);
        var menu = menuObject.GetComponent<CharacterEquipmentMenu>();
        menu.canvasRect = (RectTransform)canvas.rootCanvas.transform;
        menu.player = player;
        menu.sword = sword;
        menu.armor = player.GetComponentInChildren<ModularArmorVisual>();
        menu.font = font != null ? font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        var itemIcon = Resources.Load<Sprite>("EquipmentItems/BerserkerGreatsword");
        menu.loadout = new EquipmentLoadout(itemIcon != null ? itemIcon : icon,
            Resources.Load<Sprite>("EquipmentSlotGlyphs/Bag"), menu.armor != null);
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
        character.equipment = EquipmentCells().Select(cell => new CharacterSave.EquippedItem
        {
            slot = cell.Type,
            itemId = cell.Content?.Id ?? ""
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
                var item = saved.MoveNext() ? loadout.FindItem(saved.Current.itemId) : null;
                cell.Content = cell.Accepts(item) ? item : null;
            }
        }
        loadout.RestoreInventory(character.inventory);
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
            RebuildPreview();
    }

    public void Close()
    {
        characterPanel.gameObject.SetActive(false);
        bagPanel.gameObject.SetActive(false);
        gameObject.SetActive(false);
    }

    private void ClosePanel(RectTransform panel)
    {
        panel.gameObject.SetActive(false);
        HideTooltip();
        EndDrag();
        if (panel == characterPanel)
            ClearPreview();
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
        portrait = display.GetComponent<RawImage>();
        portrait.raycastTarget = false;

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
        tooltipQuality = MakeText(tooltip, "", new Vector2(0, -9), 310, 39, 15, TextAnchor.MiddleLeft, Muted);
        tooltip.gameObject.SetActive(false);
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
        if (index < 0)
            MakeText(panel, label, new Vector2(x, y - 33), 140, 18, 13, TextAnchor.MiddleCenter, Muted);
        cells.Add(new CellView
        {
            Cell = cell,
            Border = outer.GetComponent<Image>(),
            Icon = icon,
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
        AddEvent(trigger, EventTriggerType.EndDrag, _ => EndDrag());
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

    private void EndDrag()
    {
        if (ghost != null)
            Destroy(ghost.gameObject);
        ghost = null;
        source = null;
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
            view.Border.color = item?.QualityColor ?? Frame;
        }
    }

    private void OnLoadoutChanged()
    {
        HideTooltip();
        if (sword != null)
            sword.SetEquipped(loadout.Weapon.Content == loadout.Sword);
        if (armor != null)
            foreach (var view in cells)
                armor.SetEquipped(view.Cell.Type, loadout.IsBerserkerArmorEquipped(view.Cell));
        RefreshCells();
        if (characterPanel.gameObject.activeInHierarchy)
            RebuildPreview();
    }

    private void RebuildPreview()
    {
        ClearPreview();
        // Render a snapshot of the visible meshes, without duplicating the player or its scripts.
        preview = new GameObject("Character Portrait Stage");
        preview.transform.position = new Vector3(0, 500, 0);
        const int previewLayer = 30;
        var bounds = new Bounds();
        bool hasBounds = false;
        foreach (var renderer in player.GetComponentsInChildren<Renderer>())
        {
            if (!renderer.enabled)
                continue;
            Mesh mesh;
            if (renderer is SkinnedMeshRenderer skinned)
            {
                mesh = new Mesh();
                skinned.BakeMesh(mesh);
                bakedMeshes.Add(mesh);
            }
            else if (renderer.TryGetComponent<MeshFilter>(out var filter))
                mesh = filter.sharedMesh;
            else
                continue;
            if (mesh == null)
                continue;

            var model = new GameObject(renderer.name, typeof(MeshFilter), typeof(MeshRenderer));
            model.layer = previewLayer;
            model.transform.SetParent(preview.transform, false);
            model.transform.localPosition = player.InverseTransformPoint(renderer.transform.position);
            model.transform.localRotation = Quaternion.Inverse(player.rotation) * renderer.transform.rotation;
            var playerScale = player.lossyScale;
            var scale = renderer.transform.lossyScale;
            model.transform.localScale = new Vector3(scale.x / playerScale.x, scale.y / playerScale.y, scale.z / playerScale.z);
            model.GetComponent<MeshFilter>().sharedMesh = mesh;
            var portraitRenderer = model.GetComponent<MeshRenderer>();
            portraitRenderer.sharedMaterials = renderer.sharedMaterials;
            portraitRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Bounds part = portraitRenderer.bounds;
            if (hasBounds) bounds.Encapsulate(part);
            else { bounds = part; hasBounds = true; }
        }

        var cameraObject = new GameObject("Character Portrait Camera", typeof(Camera));
        cameraObject.transform.SetParent(preview.transform, false);
        var camera = cameraObject.GetComponent<Camera>();
        Vector3 center = hasBounds ? bounds.center : preview.transform.position;
        camera.transform.position = center + new Vector3(1.9f, 0.25f, 5f);
        camera.transform.LookAt(center);
        camera.orthographic = true;
        camera.orthographicSize = Mathf.Max(0.7f, bounds.extents.y * 1.18f, bounds.extents.x * 1.65f);
        camera.nearClipPlane = 0.1f;
        camera.farClipPlane = 12f;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color32(22, 34, 51, 255);
        camera.cullingMask = 1 << previewLayer;
        if (portraitTexture == null)
        {
            portraitTexture = new RenderTexture(384, 608, 24);
            portrait.texture = portraitTexture;
        }
        camera.targetTexture = portraitTexture;
    }

    private void ClearPreview()
    {
        if (preview != null)
        {
            preview.SetActive(false);
            Destroy(preview);
            preview = null;
        }
        foreach (var mesh in bakedMeshes)
            Destroy(mesh);
        bakedMeshes.Clear();
    }

    private void OnDisable()
    {
        EndDrag();
        if (tooltip != null)
            HideTooltip();
        ClearPreview();
    }

    private void OnDestroy()
    {
        if (portraitTexture != null)
        {
            portraitTexture.Release();
            Destroy(portraitTexture);
        }
    }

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
