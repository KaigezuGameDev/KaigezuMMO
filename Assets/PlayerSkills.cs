using System;
using UnityEngine;

public sealed class PlayerSkills : MonoBehaviour
{
    private const float GlobalCooldown = 0.1f;
    private const float AttackCooldown = 1f;
    private const float DashCooldown = 5f;
    private const float DashRange = 7f;
    private const float WarningDuration = 2f;
    private const float WarningFadeTime = 0.6f;

    [SerializeField] private SwordEquipment swordEquipment;
    [SerializeField] private RectTransform basicAttackCooldown;
    [SerializeField] private TargetSelection targetSelection;
    [SerializeField] private CubeMovement movement;
    [SerializeField] private RectTransform dashCooldown;
    [SerializeField] private CanvasGroup targetWarning;
    [SerializeField] private CanvasGroup rangeWarning;
    [SerializeField] private SkillBarSlot[] slots = System.Array.Empty<SkillBarSlot>();

    private double nextSkillAt;
    private double nextAttackAt;
    private double nextDashAt;
    private double hideTargetWarningAt;
    private double hideRangeWarningAt;

    public Sprite BasicAttackIcon
    {
        get
        {
            foreach (var slot in slots)
                if (slot.AssignedSkill == SkillBarSlot.Skill.BasicAttack)
                    return slot.Icon;
            return null;
        }
    }

    public static float CooldownDuration(SkillBarSlot.Skill skill) => skill switch
    {
        SkillBarSlot.Skill.BasicAttack => AttackCooldown,
        SkillBarSlot.Skill.Dash => DashCooldown,
        _ => 0f
    };

    private void Awake()
    {
        for (int i = 0; i < slots.Length; i++)
            slots[i].SetSlotNumber(i + 1);
    }

    public SkillBarSlot.Skill[] CaptureLayout() => Array.ConvertAll(slots, slot => slot.AssignedSkill);

    public void RestoreLayout(SkillBarSlot.Skill[] layout)
    {
        if (layout?.Length != slots.Length)
            return;
        for (int i = 0; i < slots.Length; i++)
        {
            int match = Array.FindIndex(slots, i, slot => slot.AssignedSkill == layout[i]);
            if (match >= 0)
                SwapSlots(slots[match], slots[i]);
        }
    }

    public void SwapSlots(SkillBarSlot source, SkillBarSlot destination)
    {
        int from = source.SlotNumber - 1;
        int to = destination.SlotNumber - 1;
        if (from == to || from < 0 || to < 0 || from >= slots.Length || to >= slots.Length ||
            slots[from] != source || slots[to] != destination)
            return;

        var fromRect = (RectTransform)source.transform;
        var toRect = (RectTransform)destination.transform;
        (fromRect.anchoredPosition, toRect.anchoredPosition) = (toRect.anchoredPosition, fromRect.anchoredPosition);
        (slots[from], slots[to]) = (destination, source);
        destination.SetSlotNumber(from + 1);
        source.SetSlotNumber(to + 1);
    }

    private void LateUpdate()
    {
        double now = Time.timeAsDouble;
        float globalRemaining = Mathf.Clamp01((float)((nextSkillAt - now) / GlobalCooldown));
        float attackRemaining = Mathf.Max(0f, (float)(nextAttackAt - now));
        float dashRemaining = Mathf.Max(0f, (float)(nextDashAt - now));
        if (basicAttackCooldown != null)
            basicAttackCooldown.anchorMin = new Vector2(0f, 1f - Mathf.Max(globalRemaining, attackRemaining / AttackCooldown));
        if (dashCooldown != null)
            dashCooldown.anchorMin = new Vector2(0f, 1f - Mathf.Max(globalRemaining, dashRemaining / DashCooldown));

        foreach (var slot in slots)
        {
            if (slot.AssignedSkill == SkillBarSlot.Skill.BasicAttack)
                slot.SetCooldown(attackRemaining);
            else if (slot.AssignedSkill == SkillBarSlot.Skill.Dash)
                slot.SetCooldown(dashRemaining);
        }
    }

    private void Update()
    {
        UpdateWarning(targetWarning, hideTargetWarningAt);
        UpdateWarning(rangeWarning, hideRangeWarningAt);

        if (GameMenu.IsOpen)
            return;

        for (int slot = 1; slot <= slots.Length; slot++)
        {
            if (GameBindings.Pressed(GameBindings.Slot(slot - 1)))
                UseSlot(slot);
        }
    }

    public void UseSlot(int slot)
    {
        if (GameMenu.IsOpen || !isActiveAndEnabled || slot <= 0 || slot > slots.Length)
            return;

        SkillBarSlot.Skill skill = slots[slot - 1].AssignedSkill;
        if (skill == SkillBarSlot.Skill.Empty)
            return;

        bool isDash = skill == SkillBarSlot.Skill.Dash;
        double now = Time.timeAsDouble;
        if (now < nextSkillAt || now < (isDash ? nextDashAt : nextAttackAt))
            return;

        CombatTarget target = targetSelection != null ? targetSelection.SelectedTarget : null;
        if (target == null)
        {
            ShowWarning(targetWarning, ref hideTargetWarningAt);
            return;
        }

        if (isDash && (target.AimPoint - (transform.position + Vector3.up * 0.4f)).sqrMagnitude > DashRange * DashRange)
        {
            ShowWarning(rangeWarning, ref hideRangeWarningAt);
            return;
        }

        bool started;
        if (isDash)
        {
            started = movement != null && (swordEquipment == null || !swordEquipment.IsBusy) &&
                movement.TryTargetDash(target);
            if (started)
                nextDashAt = now + DashCooldown;
        }
        else
        {
            started = (movement == null || !movement.IsTargetDashing) &&
                swordEquipment != null && swordEquipment.TryBasicAttack();
            if (started)
                nextAttackAt = now + AttackCooldown;
        }

        if (started)
            nextSkillAt = now + GlobalCooldown;
    }

    private static void ShowWarning(CanvasGroup warning, ref double hideAt)
    {
        if (warning == null)
            return;

        hideAt = Time.unscaledTimeAsDouble + WarningDuration;
        warning.alpha = 1f;
        warning.gameObject.SetActive(true);
    }

    private static void UpdateWarning(CanvasGroup warning, double hideAt)
    {
        if (warning == null || !warning.gameObject.activeSelf)
            return;

        float remaining = (float)(hideAt - Time.unscaledTimeAsDouble);
        warning.alpha = Mathf.Clamp01(remaining / WarningFadeTime);
        if (remaining <= 0f)
            warning.gameObject.SetActive(false);
    }
}
