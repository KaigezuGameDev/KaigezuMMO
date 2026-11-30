using System;
using UnityEngine;
using UnityEngine.UI;

internal sealed class LocalAdminConsole
{
    private readonly RectTransform panel;
    private readonly InputField input;
    private readonly Text output;
    private readonly Func<string, string> execute;

    public bool IsOpen => panel.gameObject.activeSelf;

    public LocalAdminConsole(Canvas canvas, Font font, Func<string, string> execute)
    {
        this.execute = execute;
        panel = PlayerHud.Panel(canvas.rootCanvas.transform, "Админ-консоль", Vector2.zero, new Vector2(620, 146),
            new Color32(24, 31, 45, 250));
        panel.anchorMin = panel.anchorMax = new Vector2(.5f, 0f);
        panel.pivot = new Vector2(.5f, 0f);
        panel.anchoredPosition = new Vector2(0, 115);
        panel.GetComponent<Image>().raycastTarget = true;
        PlayerHud.Label(panel, font, "Админ-консоль", new Vector2(16, -9), new Vector2(588, 28), 20);
        output = PlayerHud.Label(panel, font, "", new Vector2(16, -43), new Vector2(588, 28), 15);
        var field = PlayerHud.Panel(panel, "Команда", new Vector2(16, -84), new Vector2(588, 44),
            new Color32(32, 54, 82, 255));
        var background = field.GetComponent<Image>();
        background.raycastTarget = true;
        input = field.gameObject.AddComponent<InputField>();
        input.targetGraphic = background;
        input.characterLimit = 160;
        input.textComponent = InputLabel(field, font, "");
        input.placeholder = InputLabel(field, font, "Введите команду и нажмите Enter");
        input.placeholder.color = new Color32(171, 186, 209, 255);
        Hide();
    }

    public void Show()
    {
        panel.SetAsLastSibling();
        panel.gameObject.SetActive(true);
        input.text = "";
        output.text = "/givelvl ник уровень   ·   /giveitem предмет количество";
        Focus();
    }

    public void Submit()
    {
        string command = input.text.Trim();
        if (command.Length > 0)
        {
            output.text = execute(command);
            input.text = "";
        }
        Focus();
    }

    public void Hide() => panel.gameObject.SetActive(false);

    private void Focus()
    {
        input.Select();
        input.ActivateInputField();
    }

    private static Text InputLabel(RectTransform field, Font font, string value)
    {
        var label = PlayerHud.Label(field, font, value, new Vector2(12, 0), new Vector2(564, 44), 17);
        label.alignment = TextAnchor.MiddleLeft;
        label.supportRichText = false;
        return label;
    }
}
