using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

public sealed class CharacterSelectionMenu : MonoBehaviour
{
    private const int PageSize = 6;
    [SerializeField] private ModularArmorVisual preview;
    [SerializeField] private GameObject previewSword;
    private static readonly Color32 Surface = new(24, 31, 45, 250);
    private static readonly Color32 ButtonColor = new(32, 54, 82, 255);
    private static readonly Color32 Accent = new(255, 215, 142, 255);
    private static readonly Color32 Muted = new(171, 186, 209, 255);
    private static readonly Color32 DeleteColor = new(143, 43, 53, 255);
    private Font font;
    private RectTransform root;
    private GameObject selection;
    private GameObject creation;
    private BindingsMenu bindings;
    private bool transitioning;
    private List<CharacterSave> characters;
    private CharacterSave selected;
    private RectTransform list;
    private Text selectedName;
    private Button playButton;
    private Button deleteButton;
    private GameObject deleteDialog;
    private CharacterSave pendingDeletion;
    private InputField deleteNameInput;
    private Text deletePrompt;
    private Text deleteStatus;
    private Button confirmDeleteButton;
    private int page;
    private InputField nameInput;
    private Text creationStatus;
    private Text appearanceLabel;
    private bool shaved;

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
        scaler.referenceResolution = new Vector2(1280, 720) / GameSettings.InterfaceScale;
        scaler.matchWidthOrHeight = 1f;
        root = (RectTransform)ui.transform;
        if (EventSystem.current == null)
        {
            var events = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            events.transform.SetParent(transform, false);
        }
        characters = CharacterSaveStore.LoadAll();
        selected = characters.Find(character => character.id == CharacterSession.LastSelectedId) ??
            characters.Find(character => character.id == CharacterSave.TesterId) ?? characters.Find(_ => true);
        page = selected == null ? 0 : characters.IndexOf(selected) / PageSize;
        BuildPreviewDragArea();
        BuildSelection();
        RefreshList();
        ShowPreview(selected);
    }

    private void Update()
    {
        GameBindings.RefreshInput();
        if (Keyboard.current?.escapeKey.wasPressedThisFrame != true)
            return;
        if (pendingDeletion != null)
        {
            CloseDeleteDialog();
            return;
        }
        if (bindings != null && bindings.gameObject.activeSelf && bindings.CancelCapture())
            return;
        if (!selection.activeSelf)
            ShowSelection();
    }

    private void BuildPreviewDragArea()
    {
        var area = Panel(root, "Вращение персонажа", Vector2.zero, Vector2.zero, Vector2.zero, Color.clear);
        area.anchorMin = new Vector2(.19f, .15f);
        area.anchorMax = new Vector2(.73f, .91f);
        var trigger = area.gameObject.AddComponent<EventTrigger>();
        var drag = new EventTrigger.Entry { eventID = EventTriggerType.Drag };
        drag.callback.AddListener(data =>
        {
            if (preview != null && preview.gameObject.activeSelf &&
                data is PointerEventData pointer && pointer.button == PointerEventData.InputButton.Left &&
                pendingDeletion == null &&
                (bindings == null || !bindings.gameObject.activeSelf))
                preview.transform.Rotate(Vector3.up, -pointer.delta.x * (360f / Mathf.Max(Screen.width, 1)), Space.World);
        });
        trigger.triggers.Add(drag);
    }

    private void ShowPreview(CharacterSave character)
    {
        if (preview == null)
            return;
        preview.gameObject.SetActive(character != null);
        if (character == null)
            return;
        preview.SetAppearance(character.appearance);
        foreach (EquipmentLoadout.Slot slot in Enum.GetValues(typeof(EquipmentLoadout.Slot)))
            preview.SetEquipped(slot, character.IsEquipped(slot));
        if (previewSword != null)
        {
            previewSword.SetActive(character.IsEquipped(EquipmentLoadout.Slot.Weapon));
            var weapon = character.equipment == null ? null : Array.Find(character.equipment,
                item => item?.slot == EquipmentLoadout.Slot.Weapon && item.itemId == "berserker-greatsword");
            TemperedBladeEffect.Apply(previewSword.transform, weapon?.state?.level ?? 0);
        }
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
        list = Rect(side, "Персонажи", new Vector2(.5f, 1), Vector2.zero, Vector2.zero);
        var footer = new Vector2(.5f, 0);
        Button(side, "Создать персонажа", footer, new Vector2(0, 94), new Vector2(246, 44), ShowCreation);
        deleteButton = Button(side, "Удалить персонажа", footer, new Vector2(0, 43), new Vector2(246, 44), ShowDeleteDialog, DeleteColor);

        var action = Panel(layer, "Выбранный персонаж", new Vector2(.5f, 0), new Vector2(-82, 82), new Vector2(292, 110), Surface);
        selectedName = Label(Rect(action, "Имя", new Vector2(.5f, 1), new Vector2(0, -24), new Vector2(270, 40)),
            "", 24, Accent, true);
        playButton = Button(action, "Играть", new Vector2(.5f, 0), new Vector2(0, 32), new Vector2(256, 46), Play);
        Button(layer, "Бинды", Vector2.zero, new Vector2(110, 88), new Vector2(170, 39), ShowBindings);
        Button(layer, "Выйти из игры", Vector2.zero, new Vector2(110, 42), new Vector2(170, 39), CharacterSession.Quit);
    }

    private void RefreshList()
    {
        foreach (Transform child in list)
        {
            child.gameObject.SetActive(false);
            Destroy(child.gameObject);
        }
        int first = page * PageSize;
        for (int i = first; i < Mathf.Min(first + PageSize, characters.Count); i++)
        {
            var character = characters[i];
            var row = Button(list, character.name, Vector2.one * .5f, new Vector2(0, -95 - (i - first) * 60),
                new Vector2(246, 55), () => Select(character));
            if (character == selected)
                row.GetComponentInChildren<Text>().color = Accent;
        }
        if (characters.Count > PageSize)
        {
            Button(list, "‹", Vector2.one * .5f, new Vector2(-100, -471), new Vector2(46, 36),
                () => ChangePage(-1)).interactable = page > 0;
            Button(list, "›", Vector2.one * .5f, new Vector2(100, -471), new Vector2(46, 36),
                () => ChangePage(1)).interactable = first + PageSize < characters.Count;
            Label(Rect(list, "Страница", Vector2.one * .5f, new Vector2(0, -471), new Vector2(130, 36)),
                $"{page + 1} / {(characters.Count + PageSize - 1) / PageSize}", 16, Muted);
        }
        selectedName.text = selected == null ? "Нет персонажей" : $"{selected.name} · Воин";
        selectedName.resizeTextForBestFit = true;
        selectedName.resizeTextMaxSize = 24;
        playButton.interactable = selected != null;
        deleteButton.interactable = selected != null;
    }

    private void ChangePage(int step)
    {
        page += step;
        RefreshList();
    }

    private void Select(CharacterSave character)
    {
        selected = character;
        ShowPreview(character);
        RefreshList();
    }

    private void Play()
    {
        if (transitioning || selected == null)
            return;
        transitioning = true;
        CharacterSession.Play(selected);
    }

    private void ShowDeleteDialog()
    {
        if (selected == null || transitioning || pendingDeletion != null)
            return;

        if (deleteDialog == null)
        {
            var center = new Vector2(.5f, .5f);
            var overlay = Panel(root, "Подтверждение удаления", center, Vector2.zero, Vector2.zero, new Color(0, 0, 0, .55f));
            overlay.anchorMin = Vector2.zero;
            overlay.anchorMax = Vector2.one;
            deleteDialog = overlay.gameObject;
            var panel = Panel(overlay, "Удаление персонажа", center, Vector2.zero, new Vector2(408, 244), Surface);
            Label(Rect(panel, "Заголовок", center, new Vector2(0, 87), new Vector2(370, 37)),
                "Удалить персонажа?", 24, Color.white, true);
            deletePrompt = Label(Rect(panel, "Имя для подтверждения", center, new Vector2(0, 47), new Vector2(378, 40)),
                "", 17, Accent);
            deleteNameInput = NameField(panel, "Введите никнейм", center, new Vector2(0, 2), new Vector2(350, 42));
            deleteStatus = Label(Rect(panel, "Статус", center, new Vector2(0, -35), new Vector2(378, 28)), "", 15, Accent);
            Button(panel, "Отмена", center, new Vector2(-92, -82), new Vector2(166, 41), CloseDeleteDialog);
            confirmDeleteButton = Button(panel, "Подтвердить", center, new Vector2(92, -82), new Vector2(166, 41), ConfirmDeletion, DeleteColor);
            deleteNameInput.onValueChanged.AddListener(value =>
                confirmDeleteButton.interactable = value == pendingDeletion?.name);
        }

        pendingDeletion = selected;
        deletePrompt.text = $"Введите никнейм «{selected.name}»";
        deleteNameInput.text = "";
        deleteStatus.text = "";
        confirmDeleteButton.interactable = false;
        deleteDialog.transform.SetAsLastSibling();
        deleteDialog.SetActive(true);
        deleteNameInput.Select();
        deleteNameInput.ActivateInputField();
    }

    private void CloseDeleteDialog()
    {
        pendingDeletion = null;
        deleteDialog.SetActive(false);
    }

    private void ConfirmDeletion()
    {
        if (pendingDeletion == null || deleteNameInput.text != pendingDeletion.name)
            return;

        if (!CharacterSaveStore.Delete(pendingDeletion))
        {
            deleteStatus.text = "Не удалось удалить персонажа";
            return;
        }

        int index = characters.IndexOf(pendingDeletion);
        characters.RemoveAt(index);
        CloseDeleteDialog();
        index = Mathf.Min(index, characters.Count - 1);
        page = index < 0 ? 0 : index / PageSize;
        Select(index < 0 ? null : characters[index]);
    }

    private void ShowCreation()
    {
        if (creation == null)
        {
            var panel = Panel(root, "Создание персонажа", new Vector2(1, .5f), new Vector2(-201, 0),
                new Vector2(354, 338), Surface);
            creation = panel.gameObject;
            Label(Rect(panel, "Заголовок", new Vector2(.5f, 1), new Vector2(0, -34), new Vector2(330, 48)),
                "Создание персонажа", 26, Accent, true);
            Label(Rect(panel, "Класс", new Vector2(.5f, 1), new Vector2(0, -75), new Vector2(330, 36)),
                "Воин", 19, Muted);
            nameInput = NameField(panel, "Имя персонажа", new Vector2(.5f, 1), new Vector2(0, -124), new Vector2(294, 44));
            nameInput.characterLimit = 20;
            var appearance = Button(panel, "Причёска", new Vector2(.5f, 1), new Vector2(0, -177), new Vector2(294, 44),
                () => UpdateAppearance(!shaved));
            appearanceLabel = appearance.GetComponentInChildren<Text>();
            creationStatus = Label(Rect(panel, "Ошибка", new Vector2(.5f, 0), new Vector2(0, 97), new Vector2(310, 34)),
                "", 15, Accent);
            Button(panel, "Назад", new Vector2(.5f, 0), new Vector2(-76, 44), new Vector2(136, 44), ShowSelection);
            Button(panel, "Создать", new Vector2(.5f, 0), new Vector2(76, 44), new Vector2(136, 44), CreateCharacter);
        }
        selection.SetActive(false);
        creation.SetActive(true);
        nameInput.text = "";
        creationStatus.text = "";
        UpdateAppearance(false);
        nameInput.Select();
        nameInput.ActivateInputField();
    }

    private void UpdateAppearance(bool value)
    {
        shaved = value;
        appearanceLabel.text = shaved ? "Причёска · без волос" : "Причёска · стандартная";
        ShowPreview(new CharacterSave { appearance = shaved ? "shaved" : "default" });
    }

    private void CreateCharacter()
    {
        string name = nameInput.text.Trim();
        if (name.Length < 2 || !char.IsLetter(name[0]) ||
            !Array.TrueForAll(name.ToCharArray(), c => char.IsLetterOrDigit(c) || c == '-'))
        {
            creationStatus.text = "Имя: от 2 до 20 букв, цифр или дефисов";
            return;
        }
        if (characters.Exists(character => string.Equals(character.name, name, StringComparison.OrdinalIgnoreCase)))
        {
            creationStatus.text = "Это имя уже занято";
            return;
        }
        var characterData = new CharacterSave
        {
            id = Guid.NewGuid().ToString("N"),
            name = name,
            appearance = shaved ? "shaved" : "default"
        };
        if (!CharacterSaveStore.Save(characterData))
        {
            creationStatus.text = "Не удалось сохранить персонажа";
            return;
        }
        characters.Add(characterData);
        characters.Sort((a, b) => StringComparer.OrdinalIgnoreCase.Compare(a.name, b.name));
        page = characters.IndexOf(characterData) / PageSize;
        Select(characterData);
        ShowSelection();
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
        ShowPreview(selected);
    }

    private InputField NameField(RectTransform parent, string hint, Vector2 anchor, Vector2 position, Vector2 size)
    {
        var field = Panel(parent, hint, anchor, position, size, ButtonColor);
        var input = field.gameObject.AddComponent<InputField>();
        input.targetGraphic = field.GetComponent<Image>();
        input.textComponent = Label(field, "", 20, Color.white);
        input.placeholder = Label(field, hint, 18, Muted);
        return input;
    }

    private Button Button(RectTransform parent, string title, Vector2 anchor, Vector2 position, Vector2 size, Action onClick, Color? color = null)
    {
        var rect = Panel(parent, title, anchor, position, size, color ?? ButtonColor);
        var button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = rect.GetComponent<Image>();
        button.navigation = new Navigation { mode = Navigation.Mode.None };
        button.onClick.AddListener(() => onClick());
        Label(rect, title, 18, Color.white, true);
        return button;
    }

    private Text Label(RectTransform parent, string title, int size, Color color, bool bold = false)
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
        return label;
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
