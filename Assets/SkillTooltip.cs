using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public sealed class SkillTooltip : MonoBehaviour, IPointerEnterHandler, IPointerMoveHandler, IPointerExitHandler
{
    private static readonly Vector2 CursorOffset = new Vector2(12f, 16f);

    [SerializeField] private GameObject tooltip;

    private RectTransform canvasRect;
    private RectTransform tooltipRect;

    private void Awake()
    {
        if (tooltip != null)
        {
            tooltipRect = tooltip.GetComponent<RectTransform>();
            AddCooldownLabel();
        }
        Canvas canvas = GetComponentInParent<Canvas>();
        if (canvas != null)
            canvasRect = (RectTransform)canvas.rootCanvas.transform;
    }

    private void AddCooldownLabel()
    {
        var slot = GetComponent<SkillBarSlot>();
        var style = tooltip.GetComponentInChildren<Text>(true);
        if (slot == null || style == null)
            return;

        float seconds = PlayerSkills.CooldownDuration(slot.AssignedSkill);
        if (seconds <= 0)
            return;

        var label = new GameObject("Cooldown Duration", typeof(RectTransform), typeof(Text)).GetComponent<Text>();
        label.transform.SetParent(tooltipRect, false);
        label.font = style.font;
        label.fontSize = 14;
        label.alignment = TextAnchor.MiddleRight;
        label.color = new Color32(209, 220, 237, 255);
        label.raycastTarget = false;
        label.text = $"Восстановление: {seconds:0.#} сек.";
        label.rectTransform.anchorMin = Vector2.one;
        label.rectTransform.anchorMax = Vector2.one;
        label.rectTransform.pivot = Vector2.one;
        label.rectTransform.anchoredPosition = new Vector2(-14f, -11f);
        label.rectTransform.sizeDelta = new Vector2(155f, 23f);
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        PositionTooltip(eventData);
        SetVisible(true);
    }

    public void OnPointerMove(PointerEventData eventData) => PositionTooltip(eventData);

    public void OnPointerExit(PointerEventData eventData) => SetVisible(false);

    private void OnDisable() => SetVisible(false);

    private void PositionTooltip(PointerEventData eventData)
    {
        if (canvasRect == null || tooltipRect == null ||
            !RectTransformUtility.ScreenPointToLocalPointInRectangle(
                canvasRect, eventData.position, eventData.enterEventCamera, out Vector2 pointer))
            return;

        Rect bounds = canvasRect.rect;
        Vector2 size = tooltipRect.rect.size;
        Vector2 position = pointer + CursorOffset;
        if (position.x + size.x > bounds.xMax)
            position.x = pointer.x - CursorOffset.x - size.x;
        if (position.y + size.y > bounds.yMax)
            position.y = pointer.y - CursorOffset.y - size.y;

        position.x = Mathf.Clamp(position.x, bounds.xMin, Mathf.Max(bounds.xMin, bounds.xMax - size.x));
        position.y = Mathf.Clamp(position.y, bounds.yMin, Mathf.Max(bounds.yMin, bounds.yMax - size.y));
        tooltipRect.position = canvasRect.TransformPoint(position + Vector2.Scale(size, tooltipRect.pivot));
    }

    private void SetVisible(bool visible)
    {
        if (tooltip != null)
            tooltip.SetActive(visible);
    }
}
