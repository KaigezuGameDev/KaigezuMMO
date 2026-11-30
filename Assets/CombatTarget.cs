using UnityEngine;

[SelectionBase]
[RequireComponent(typeof(Collider))]
public sealed class CombatTarget : MonoBehaviour
{
    private enum Disposition { Neutral, Hostile, Friendly }

    [SerializeField] private Disposition disposition;
    [SerializeField] private GameObject selectionOutline;
    [SerializeField] private UnityEngine.UI.Text worldName;
    [SerializeField, Min(1f)] private float maxHealth = 100f;
    [SerializeField, Min(0f)] private float health = 100f;

    private static readonly int OutlineColor = Shader.PropertyToID("_OutlineColor");
    private Collider targetCollider;

    public bool CanBeAttacked => isActiveAndEnabled && disposition != Disposition.Friendly;
    public Vector3 AimPoint => targetCollider.bounds.center;
    public float HealthFraction => Mathf.Clamp01(health / maxHealth);

    private Color DispositionColor => disposition switch
    {
        Disposition.Hostile => new Color32(255, 69, 62, 255),
        Disposition.Friendly => new Color32(97, 220, 112, 255),
        _ => new Color32(255, 220, 63, 255)
    };

    private void Awake()
    {
        targetCollider = GetComponent<Collider>();
        if (worldName != null)
        {
            worldName.text = gameObject.name;
            worldName.color = DispositionColor;
            worldName.rectTransform.localScale *= GameSettings.InterfaceScale;
        }
    }

    private void LateUpdate()
    {
        Camera camera = Camera.main;
        if (worldName != null && camera != null)
            worldName.transform.rotation = camera.transform.rotation;
    }

    public void SetSelected(bool selected)
    {
        if (selectionOutline == null)
            return;

        if (selected)
        {
            var properties = new MaterialPropertyBlock();
            properties.SetColor(OutlineColor, DispositionColor);
            foreach (Renderer renderer in selectionOutline.GetComponentsInChildren<Renderer>(true))
                renderer.SetPropertyBlock(properties);
        }
        selectionOutline.SetActive(selected);
    }
}
