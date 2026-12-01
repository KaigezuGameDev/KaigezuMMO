using UnityEngine;

public sealed class SwordEquipment : MonoBehaviour
{
    private const string LayerName = "Sword Equipment";
    private static readonly int DrawState = Animator.StringToHash(LayerName + ".Draw");
    private static readonly int SheatheState = Animator.StringToHash(LayerName + ".Sheathe");
    private static readonly int AttackState = Animator.StringToHash(LayerName + ".Basic Attack");

    [SerializeField] private Animator animator;
    [SerializeField] private Transform sword;
    [SerializeField] private Transform handMount;
    [SerializeField, Range(0.1f, 0.9f)] private float drawTransferTime = 0.35f;
    [SerializeField, Range(0.1f, 0.9f)] private float sheatheTransferTime = 0.7f;

    private Transform backMount;
    private Vector3 backPosition;
    private Quaternion backRotation;
    private int equipmentLayer;
    private int pendingState;
    private bool drawn;
    private bool attackAfterDraw;
    private bool equipped = true;
    public bool IsBusy => pendingState != 0;
    public bool IsDrawn => drawn;

    public bool SetTemperingLevel(int level) => TemperedBladeEffect.Apply(sword, level);

    public void RestoreDrawn(bool value)
    {
        if (equipped && backMount != null)
            AttachSword(value);
    }

    public void SetEquipped(bool value)
    {
        if (sword == null || backMount == null || equipped == value)
            return;

        equipped = value;
        pendingState = 0;
        attackAfterDraw = false;
        animator.SetLayerWeight(equipmentLayer, 0f);
        AttachSword(false);
        sword.gameObject.SetActive(value);
    }

    private void Awake()
    {
        equipmentLayer = animator != null ? animator.GetLayerIndex(LayerName) : -1;
        if (equipmentLayer < 0 || sword == null || handMount == null)
        {
            enabled = false;
            return;
        }

        backMount = sword.parent;
        backPosition = sword.localPosition;
        backRotation = sword.localRotation;
    }

    private void Update()
    {
        if (!equipped || GameMenu.IsOpen || pendingState != 0 || !GameBindings.Pressed(GameBindings.Action.Sword))
            return;

        Play(drawn ? SheatheState : DrawState);
    }

    public bool TryBasicAttack()
    {
        if (!equipped || !isActiveAndEnabled || pendingState != 0 || !animator.HasState(equipmentLayer, AttackState))
            return false;

        attackAfterDraw = !drawn;
        Play(drawn ? AttackState : DrawState);
        return true;
    }

    private void Play(int state)
    {
        pendingState = state;
        animator.Play(state, equipmentLayer, 0f);
    }

    private void LateUpdate()
    {
        if (pendingState == 0)
            return;

        AnimatorStateInfo state = animator.GetCurrentAnimatorStateInfo(equipmentLayer);
        if (state.fullPathHash != pendingState)
            return;

        float progress = state.normalizedTime;
        float weight = Mathf.Min(Mathf.Clamp01(progress / 0.12f), Mathf.Clamp01((1f - progress) / 0.15f));
        animator.SetLayerWeight(equipmentLayer, weight);

        if (pendingState == DrawState && !drawn && progress >= drawTransferTime)
            AttachSword(true);
        else if (pendingState == SheatheState && drawn && progress >= sheatheTransferTime)
            AttachSword(false);

        if (progress < 1f)
            return;

        pendingState = 0;
        if (attackAfterDraw)
        {
            attackAfterDraw = false;
            Play(AttackState);
        }
    }

    private void AttachSword(bool toHand)
    {
        drawn = toHand;
        sword.SetParent(toHand ? handMount : backMount, false);
        sword.SetLocalPositionAndRotation(toHand ? Vector3.zero : backPosition,
            toHand ? Quaternion.identity : backRotation);
    }

    private void OnDisable()
    {
        if (equipmentLayer >= 0 && animator != null && backMount != null)
        {
            animator.SetLayerWeight(equipmentLayer, 0f);
            pendingState = 0;
            attackAfterDraw = false;
        }
    }
}
