using UnityEngine;

[DefaultExecutionOrder(100)]
public sealed class PlayerNickname : MonoBehaviour
{
    private UnityEngine.UI.Text label;
    private Camera view;
    private Canvas canvas;
    private Collider player;

    public static void Create(Canvas canvas, Collider player, string nickname, Font font)
    {
        if (canvas == null || player == null || string.IsNullOrWhiteSpace(nickname))
            return;

        canvas = canvas.rootCanvas;
        var item = new GameObject("Никнейм игрока", typeof(RectTransform), typeof(UnityEngine.UI.Text),
            typeof(UnityEngine.UI.Outline), typeof(PlayerNickname));
        item.transform.SetParent(canvas.transform, false);
        item.transform.SetAsFirstSibling();
        var nameplate = item.GetComponent<PlayerNickname>();
        nameplate.canvas = canvas;
        nameplate.player = player;
        var text = item.GetComponent<UnityEngine.UI.Text>();
        nameplate.label = text;
        text.rectTransform.sizeDelta = new Vector2(220, 25);
        text.font = font != null ? font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        text.fontSize = 16;
        text.alignment = TextAnchor.MiddleCenter;
        text.color = Color.white;
        text.supportRichText = false;
        text.raycastTarget = false;
        text.text = nickname;
        text.enabled = false;
        var outline = item.GetComponent<UnityEngine.UI.Outline>();
        outline.effectColor = Color.black;
        outline.effectDistance = new Vector2(1f, -1f);
    }

    private void LateUpdate()
    {
        if (view == null)
            view = Camera.main;
        if (!GameSettings.ShowNickname || player == null || view == null)
        {
            label.enabled = false;
            return;
        }

        Bounds bounds = player.bounds;
        Vector3 position = view.WorldToScreenPoint(new Vector3(bounds.center.x, bounds.max.y + .17f, bounds.center.z));
        RectTransform rect = (RectTransform)canvas.transform;
        Camera uiCamera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
        bool onScreen = position.z > 0f && view.pixelRect.Contains(position);
        label.enabled = onScreen;
        if (onScreen && RectTransformUtility.ScreenPointToLocalPointInRectangle(rect, position, uiCamera, out Vector2 local))
            label.rectTransform.localPosition = local;
    }
}
