using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

public sealed class TargetSelection : MonoBehaviour
{
    [SerializeField] private Camera viewCamera;
    [SerializeField] private Texture2D attackCursor;
    [SerializeField] private UnityEngine.UI.Text targetName;
    [SerializeField] private RectTransform targetHealthFill;

    private CombatTarget selected;
    private bool swordCursorActive;

    public CombatTarget SelectedTarget => selected != null && selected.CanBeAttacked ? selected : null;
    public bool HasAttackableTarget => SelectedTarget != null;

    private void LateUpdate()
    {
        if (targetName == null || targetHealthFill == null)
            return;

        bool visible = HasAttackableTarget;
        targetName.transform.parent.gameObject.SetActive(visible);
        if (!visible)
            return;

        targetName.text = selected.gameObject.name;
        targetHealthFill.anchorMax = new Vector2(selected.HealthFraction, 1f);
    }

    private void Update()
    {
        Mouse mouse = Mouse.current;
        CombatTarget hovered = GameMenu.IsOpen ? null : GetPointerTarget(mouse);
        if (hovered != null && mouse.leftButton.wasPressedThisFrame)
            Select(hovered);

        if (!GameMenu.IsOpen && GameBindings.Pressed(GameBindings.Action.Target))
            SelectRandomVisibleTarget();

        bool useSword = hovered != null && attackCursor != null;
        if (useSword == swordCursorActive)
            return;

        swordCursorActive = useSword;
        Cursor.SetCursor(useSword ? attackCursor : null, Vector2.zero, CursorMode.Auto);
    }

    public bool IsOverAttackableTarget(Mouse mouse) => GetPointerTarget(mouse) != null;

    public bool ClearSelection()
    {
        bool hadTarget = selected != null;
        Select(null);
        return hadTarget;
    }

    private CombatTarget GetPointerTarget(Mouse mouse)
    {
        if (viewCamera == null || mouse == null || !Application.isFocused ||
            Cursor.lockState == CursorLockMode.Locked ||
            (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject(mouse.deviceId)))
            return null;

        Ray ray = viewCamera.ScreenPointToRay(mouse.position.ReadValue());
        if (!Physics.Raycast(ray, out RaycastHit hit, viewCamera.farClipPlane, Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore))
            return null;

        var target = hit.collider.GetComponentInParent<CombatTarget>();
        return target != null && target.CanBeAttacked ? target : null;
    }

    private void SelectRandomVisibleTarget()
    {
        if (viewCamera == null)
            return;

        CombatTarget choice = null;
        int visibleCount = 0;
        foreach (var target in FindObjectsByType<CombatTarget>())
        {
            if (target == selected || !target.CanBeAttacked || !IsVisible(target))
                continue;

            if (Random.Range(0, ++visibleCount) == 0)
                choice = target;
        }

        if (choice != null)
            Select(choice);
        else if (HasAttackableTarget && !IsVisible(selected))
            Select(null);
    }

    private bool IsVisible(CombatTarget target)
    {
        Vector3 point = target.AimPoint;
        Vector3 viewport = viewCamera.WorldToViewportPoint(point);
        if (viewport.z < viewCamera.nearClipPlane || viewport.z > viewCamera.farClipPlane ||
            viewport.x < 0f || viewport.x > 1f || viewport.y < 0f || viewport.y > 1f ||
            Vector3.Dot(transform.forward, point - transform.position) <= 0f)
            return false;

        Ray ray = viewCamera.ViewportPointToRay(viewport);
        float distance = Vector3.Distance(ray.origin, point);
        return Physics.Raycast(ray, out RaycastHit hit, distance, Physics.DefaultRaycastLayers,
                   QueryTriggerInteraction.Ignore) && hit.collider.GetComponentInParent<CombatTarget>() == target;
    }

    private void Select(CombatTarget target)
    {
        if (selected != null)
            selected.SetSelected(false);
        selected = target;
        if (selected != null)
            selected.SetSelected(true);
    }

    private void OnDisable()
    {
        Select(null);
        if (targetName != null)
            targetName.transform.parent.gameObject.SetActive(false);
        if (swordCursorActive)
            Cursor.SetCursor(null, Vector2.zero, CursorMode.Auto);
        swordCursorActive = false;
    }
}
