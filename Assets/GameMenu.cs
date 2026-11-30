using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

[DefaultExecutionOrder(-100)]
public sealed class GameMenu : MonoBehaviour
{
    [SerializeField] private TargetSelection targetSelection;
    [SerializeField] private GameObject menu;
    [SerializeField] private UnityEngine.UI.RawImage background;
    [SerializeField] private GameObject menuContent;
    [SerializeField] private Button bindingsButton;
    [SerializeField] private GameObject anvil;

    private Coroutine capture;
    private RenderTexture blurredFrame;
    private float previousTimeScale;
    private BindingsMenu bindings;
    private SettingsMenu settings;
    private CharacterEquipmentMenu characterEquipment;
    private TemperingMenu tempering;
    private Coroutine returnToCharacters;
    private Text returnLabel;
    private CubeMovement movement;
    private PlayerSkills playerSkills;
    private SwordEquipment sword;
    private bool characterReady;
    private float autosaveAt;

    public static bool IsOpen { get; private set; }
    public bool IsCharacterEquipmentOpen => characterEquipment != null && characterEquipment.gameObject.activeSelf;

    private void Awake()
    {
        if (bindingsButton != null)
        {
            AddPauseAction("Настройки", -52f, OpenSettings);
            returnLabel = AddPauseAction("Выбрать персонажа", -104f, BeginCharacterReturn);
            AddPauseAction("Выйти из игры", -156f, Quit);
            bindingsButton.onClick.AddListener(OpenBindings);
        }
        var canvas = menu != null ? menu.GetComponentInParent<Canvas>(true) : null;
        if (canvas != null && canvas.rootCanvas.TryGetComponent<CanvasScaler>(out var scaler))
            scaler.referenceResolution /= GameSettings.InterfaceScale;
        if (anvil != null && canvas != null)
        {
            var label = bindingsButton != null ? bindingsButton.GetComponentInChildren<Text>(true) : null;
            tempering = TemperingMenu.Create(canvas, anvil, transform, label != null ? label.font : null, Resume);
        }
    }

    private void Start()
    {
        var character = CharacterSession.Active;
        var canvas = menu != null ? menu.GetComponentInParent<Canvas>(true) : null;
        var label = bindingsButton != null ? bindingsButton.GetComponentInChildren<Text>(true) : null;
        PlayerNickname.Create(canvas, GetComponent<Collider>(), character?.name ?? "KaigezuDev", label?.font);
        if (character == null)
            return;
        EnsureCharacterEquipment();
        movement = GetComponent<CubeMovement>();
        playerSkills = GetComponent<PlayerSkills>();
        sword = GetComponent<SwordEquipment>();
        movement?.RestoreCharacter(character);
        playerSkills?.RestoreLayout(character.skillBar);
        sword?.RestoreDrawn(character.swordDrawn);
        characterReady = characterEquipment != null;
        SaveCharacter();
    }

    private bool SaveCharacter()
    {
        var character = CharacterSession.Active;
        if (character == null || !characterReady)
            return true;
        autosaveAt = Time.unscaledTime + 30f;
        characterEquipment.Capture(character);
        character.scene = gameObject.scene.name;
        character.hasPosition = true;
        character.position = transform.position;
        character.rotation = transform.rotation;
        character.skillBar = playerSkills?.CaptureLayout();
        character.swordDrawn = sword != null && sword.IsDrawn;
        if (movement != null)
            character.stamina = movement.Stamina;
        return CharacterSaveStore.Save(character);
    }

    private void Quit()
    {
        if (SaveCharacter())
            CharacterSession.Quit();
    }

#if UNITY_EDITOR
    private void OnEnable() => UnityEditor.EditorApplication.playModeStateChanged += SaveBeforePlayModeStops;

    private void SaveBeforePlayModeStops(UnityEditor.PlayModeStateChange state)
    {
        if (state == UnityEditor.PlayModeStateChange.ExitingPlayMode)
            SaveCharacter();
    }
#else
    private void OnApplicationQuit() => SaveCharacter();
#endif

    private void OnApplicationPause(bool paused)
    {
        if (paused)
            SaveCharacter();
    }

    private Text AddPauseAction(string title, float offset, System.Action click)
    {
        var button = Instantiate(bindingsButton, bindingsButton.transform.parent);
        button.name = title;
        var rect = (RectTransform)button.transform;
        rect.anchoredPosition += Vector2.up * offset;
        button.onClick = new Button.ButtonClickedEvent();
        button.onClick.AddListener(() => click());
        var label = button.GetComponentInChildren<Text>(true);
        label.text = title;
        return label;
    }

    private void Update()
    {
        if (characterReady && Time.unscaledTime >= autosaveAt)
            SaveCharacter();
        GameBindings.RefreshInput();
        if (tempering != null && tempering.IsVisible)
        {
            if (Keyboard.current?.escapeKey.wasPressedThisFrame == true)
                Resume();
            return;
        }

        if (!IsOpen && tempering != null && tempering.IsWithinReach && GameBindings.Pressed(GameBindings.Action.Interact))
        {
            PauseGameplay();
            tempering.Show();
            return;
        }

        if (!IsOpen && GameBindings.Pressed(GameBindings.Action.Character))
            ToggleCharacterEquipment(false);
        if (!IsOpen && GameBindings.Pressed(GameBindings.Action.Inventory))
            ToggleCharacterEquipment(true);

        if (Keyboard.current?.escapeKey.wasPressedThisFrame != true)
            return;

        if (returnToCharacters != null)
        {
            CancelCharacterReturn();
            return;
        }

        if (IsOpen)
        {
            if (settings?.IsOpen == true)
            {
                if (!settings.CloseLists())
                    CloseSettings();
            }
            else if (bindings != null && bindings.gameObject.activeSelf)
            {
                if (!bindings.CancelCapture())
                    CloseBindings();
            }
            else
                Resume();
        }
        else if (menu != null && (targetSelection == null || !targetSelection.ClearSelection()))
            Open();
    }

    private void ToggleCharacterEquipment(bool inventory)
    {
        EnsureCharacterEquipment();
        if (characterEquipment != null)
            characterEquipment.Toggle(inventory);
    }

    private void EnsureCharacterEquipment()
    {
        if (characterEquipment == null)
        {
            var canvas = menu != null ? menu.GetComponentInParent<Canvas>(true) : null;
            if (canvas == null)
                return;

            var skills = GetComponent<PlayerSkills>();
            var label = bindingsButton != null ? bindingsButton.GetComponentInChildren<Text>(true) : null;
            characterEquipment = CharacterEquipmentMenu.Create(canvas, transform, GetComponent<SwordEquipment>(),
                skills != null ? skills.BasicAttackIcon : null, label != null ? label.font : null);
        }
    }

    private void OpenBindings()
    {
        CancelCharacterReturn();
        if (bindings == null)
        {
            var panel = new GameObject("Панель биндов", typeof(RectTransform), typeof(BindingsMenu));
            panel.transform.SetParent(menu.transform, false);
            bindings = panel.GetComponent<BindingsMenu>();
            bindings.Build(bindingsButton.GetComponentInChildren<Text>().font, CloseBindings);
        }
        menuContent.SetActive(false);
        bindings.Show();
    }

    private void OpenSettings()
    {
        CancelCharacterReturn();
        settings ??= new SettingsMenu(menu.transform, bindingsButton.GetComponentInChildren<Text>(true).font, CloseSettings);
        menuContent.SetActive(false);
        settings.Show();
    }

    private void CloseSettings()
    {
        settings.Hide();
        menuContent.SetActive(true);
    }

    private void BeginCharacterReturn()
    {
        if (returnToCharacters == null && IsOpen)
            returnToCharacters = StartCoroutine(ReturnCountdown());
    }

    private IEnumerator ReturnCountdown()
    {
        for (int seconds = 3; seconds > 0; seconds--)
        {
            returnLabel.text = $"Возврат через {seconds}…";
            yield return new WaitForSecondsRealtime(1f);
        }
        returnToCharacters = null;
        returnLabel.text = "Выбрать персонажа";
        if (!SaveCharacter())
            yield break;
        Resume();
        CharacterSession.ReturnToSelection();
    }

    private void CancelCharacterReturn()
    {
        if (returnToCharacters != null)
        {
            StopCoroutine(returnToCharacters);
            returnToCharacters = null;
        }
        if (returnLabel != null)
            returnLabel.text = "Выбрать персонажа";
    }

    private void CloseBindings()
    {
        bindings.gameObject.SetActive(false);
        menuContent.SetActive(true);
    }

    private void Open()
    {
        PauseGameplay();
        capture = StartCoroutine(CaptureBackground());
    }

    private void PauseGameplay()
    {
        if (characterEquipment != null)
            characterEquipment.Close();
        IsOpen = true;
        previousTimeScale = Time.timeScale;
        Time.timeScale = 0f;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    private IEnumerator CaptureBackground()
    {
        yield return new WaitForEndOfFrame();

        if (background != null && Screen.width > 0 && Screen.height > 0)
        {
            RenderTexture frame = RenderTexture.GetTemporary(Screen.width, Screen.height);
            try
            {
                ScreenCapture.CaptureScreenshotIntoRenderTexture(frame);
                for (int i = 0; i < 4; i++)
                {
                    frame.filterMode = FilterMode.Bilinear;
                    var smaller = RenderTexture.GetTemporary(Mathf.Max(1, frame.width / 2),
                        Mathf.Max(1, frame.height / 2));
                    Graphics.Blit(frame, smaller);
                    RenderTexture.ReleaseTemporary(frame);
                    frame = smaller;
                }

                blurredFrame = frame;
                blurredFrame.filterMode = FilterMode.Bilinear;
                background.texture = blurredFrame;
                background.uvRect = SystemInfo.graphicsUVStartsAtTop
                    ? new Rect(0f, 1f, 1f, -1f)
                    : new Rect(0f, 0f, 1f, 1f);
                background.enabled = true;
                frame = null;
            }
            finally
            {
                if (frame != null)
                    RenderTexture.ReleaseTemporary(frame);
            }
        }

        capture = null;
        menu.SetActive(true);
    }

    public void Resume()
    {
        if (!IsOpen)
            return;

        IsOpen = false;
        if (settings?.IsOpen == true)
            CloseSettings();
        CancelCharacterReturn();
        Time.timeScale = previousTimeScale;
        if (tempering != null)
            tempering.Hide();
        if (capture != null)
        {
            StopCoroutine(capture);
            capture = null;
        }
        if (menu != null)
            menu.SetActive(false);
        if (background != null)
        {
            background.enabled = false;
            background.texture = null;
        }
        if (blurredFrame != null)
        {
            RenderTexture.ReleaseTemporary(blurredFrame);
            blurredFrame = null;
        }
    }

    private void OnDisable()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.playModeStateChanged -= SaveBeforePlayModeStops;
#endif
        if (characterEquipment != null)
            characterEquipment.Close();
        Resume();
    }

    private void OnDestroy()
    {
        if (tempering != null)
            Destroy(tempering.gameObject);
    }
}
