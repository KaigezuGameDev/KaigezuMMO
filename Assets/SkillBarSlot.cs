using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public sealed class SkillBarSlot : MonoBehaviour, IPointerDownHandler, IPointerClickHandler,
    IBeginDragHandler, IDragHandler, IEndDragHandler
{
    public enum Skill { Empty, BasicAttack, Dash }

    [SerializeField] private PlayerSkills skillBar;
    [SerializeField] private Skill skill;
    [SerializeField] private UnityEngine.UI.Text bindingLabel;
    [SerializeField] private UnityEngine.UI.Image icon;

    private PointerEventData.InputButton? dragButton;
    private RectTransform dragIcon;
    private Text cooldownLabel;
    private int cooldownTenths;

    public Skill AssignedSkill => skill;
    public Sprite Icon => icon != null ? icon.sprite : null;
    public int SlotNumber { get; private set; }

    public void SetCooldown(float seconds)
    {
        int tenths = Mathf.CeilToInt(seconds * 10f);
        if (tenths == cooldownTenths)
            return;
        cooldownTenths = tenths;
        if (cooldownLabel == null)
        {
            var label = new GameObject("Cooldown Countdown", typeof(RectTransform), typeof(Text), typeof(Outline));
            label.transform.SetParent(transform, false);
            cooldownLabel = label.GetComponent<Text>();
            cooldownLabel.font = bindingLabel.font;
            cooldownLabel.fontSize = 22;
            cooldownLabel.fontStyle = FontStyle.Bold;
            cooldownLabel.alignment = TextAnchor.MiddleCenter;
            cooldownLabel.color = Color.white;
            cooldownLabel.raycastTarget = false;
            cooldownLabel.rectTransform.anchorMin = Vector2.zero;
            cooldownLabel.rectTransform.anchorMax = Vector2.one;
            cooldownLabel.rectTransform.offsetMin = Vector2.zero;
            cooldownLabel.rectTransform.offsetMax = Vector2.zero;
            label.GetComponent<Outline>().effectColor = Color.black;
        }

        cooldownLabel.enabled = tenths > 0;
        if (tenths > 0)
            cooldownLabel.text = tenths >= 10 ? ((tenths + 9) / 10).ToString() : $"0,{tenths}";
    }

    public void SetSlotNumber(int number)
    {
        SlotNumber = number;
        UpdateBindingLabel();
    }

    private void OnEnable()
    {
        GameBindings.Changed += UpdateBindingLabel;
        UpdateBindingLabel();
    }

    private void UpdateBindingLabel()
    {
        if (SlotNumber <= 0 || bindingLabel == null)
            return;

        string key = GameBindings.Label(GameBindings.Slot(SlotNumber - 1));
        bindingLabel.text = key;
        bindingLabel.alignment = TextAnchor.MiddleLeft;
        bindingLabel.rectTransform.anchoredPosition = new Vector2(30f, -10f);
        bindingLabel.rectTransform.sizeDelta = new Vector2(48f, 16f);
        bindingLabel.resizeTextForBestFit = true;
        bindingLabel.resizeTextMinSize = 7;
        bindingLabel.resizeTextMaxSize = bindingLabel.fontSize;
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        if (dragIcon != null || eventData.button == PointerEventData.InputButton.Middle)
            return;
        dragButton = Keyboard.current?.shiftKey.isPressed == true ? eventData.button : null;
        if (dragButton.HasValue)
            GameBindings.ConsumeShift();
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (eventData.button == PointerEventData.InputButton.Left && dragButton != eventData.button && skillBar != null)
            skillBar.UseSlot(SlotNumber);
    }

    public void OnBeginDrag(PointerEventData eventData)
    {
        if (GameMenu.IsOpen || eventData.button != dragButton || dragIcon != null ||
            skill == Skill.Empty || icon == null)
            return;

        Canvas canvas = GetComponentInParent<Canvas>().rootCanvas;
        var preview = new GameObject("Dragged Skill Icon", typeof(RectTransform), typeof(UnityEngine.UI.Image));
        dragIcon = (RectTransform)preview.transform;
        dragIcon.SetParent(canvas.transform, false);
        dragIcon.sizeDelta = icon.rectTransform.rect.size;
        var image = preview.GetComponent<UnityEngine.UI.Image>();
        image.sprite = icon.sprite;
        image.color = icon.color;
        image.preserveAspect = true;
        image.raycastTarget = false;
        eventData.eligibleForClick = false;
        OnDrag(eventData);
    }

    public void OnDrag(PointerEventData eventData)
    {
        if (dragIcon != null && eventData.button == dragButton && RectTransformUtility.ScreenPointToWorldPointInRectangle(
                (RectTransform)dragIcon.parent, eventData.position, eventData.pressEventCamera, out Vector3 point))
            dragIcon.position = point;
    }

    public void OnEndDrag(PointerEventData eventData)
    {
        if (dragIcon == null || eventData.button != dragButton)
            return;

        var hit = eventData.pointerCurrentRaycast.gameObject;
        var destination = hit != null ? hit.GetComponentInParent<SkillBarSlot>() : null;
        if (!GameMenu.IsOpen && skillBar != null && destination != null)
            skillBar.SwapSlots(this, destination);

        RemoveDragIcon();
    }

    private void OnDisable()
    {
        GameBindings.Changed -= UpdateBindingLabel;
        RemoveDragIcon();
    }

    private void RemoveDragIcon()
    {
        if (dragIcon != null)
            Destroy(dragIcon.gameObject);
        dragIcon = null;
        dragButton = null;
    }
}
