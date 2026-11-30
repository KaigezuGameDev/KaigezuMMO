using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using BindingAction = GameBindings.Action;

[RequireComponent(typeof(Rigidbody), typeof(BoxCollider))]
public sealed class CubeMovement : MonoBehaviour
{
    [SerializeField, Min(0f)] private float moveSpeed = 4f;
    [SerializeField, Min(1f)] private float sprintMultiplier = 1.6f;
    [SerializeField, Min(0f)] private float jumpSpeed = 5f;
    [SerializeField] private Transform orbitCamera;
    [SerializeField, Min(0f)] private float mouseSensitivity = 0.2f;
    [SerializeField] private Animator characterAnimator;
    [SerializeField] private RectTransform staminaFill;
    [SerializeField] private GameObject staminaLabel;

    private const float MaxSprintSeconds = 5f;
    private const float StaminaDisplayDelay = 2f;
    private const float StaminaFadeDuration = 0.6f;
    private const float DashStaminaCost = 0.5f;
    private const float DashDuration = 0.18f;
    private const float DashCooldown = 0.25f;
    private const float DashSpeedMultiplier = 3f;
    private const float TargetDashDuration = 0.24f;
    private const float TargetDashSpeed = 32f;
    private const float TargetDashStopDistance = 1.2f;
    private const float MinCameraDistance = 2.5f;
    private const float MaxCameraDistance = 8f;
    private const float CameraZoomStep = 0.65f;

    private static readonly Vector3 CameraPivotOffset = Vector3.up * 0.25f;
    private static readonly int MoveX = Animator.StringToHash("MoveX");
    private static readonly int MoveY = Animator.StringToHash("MoveY");
    private static readonly int Grounded = Animator.StringToHash("Grounded");
    private static readonly int Sprint = Animator.StringToHash("Sprint");
    private static readonly int Dashing = Animator.StringToHash("Dashing");

    private Rigidbody body;
    private TargetSelection targetSelection;
    private GameMenu gameMenu;
    private BoxCollider box;
    private Vector2 direction;
    private bool jumpRequested;
    private bool dashRequested;
    private bool sprintEnabled;
    private Vector2 dashDirection;
    private double dashEndsAt;
    private double nextDashAt;
    private CombatTarget targetDashTarget;
    private double targetDashEndsAt;
    private float stamina = MaxSprintSeconds;
    private double staminaFadeEndsAt;
    private CanvasGroup staminaTrackGroup;
    private CanvasGroup staminaLabelGroup;
    private float facingYaw;
    private float cameraYaw;
    private float cameraPitch;
    private float cameraDistance;
    private bool steering;
    private bool mouseCaptured;
    private bool leftPressBlocksOrbit;
    private bool rightPressBlocksSteering;
    private bool cursorWasVisible;
    private CursorLockMode previousCursorLock;

    public bool IsTargetDashing => Time.timeAsDouble < targetDashEndsAt;
    public float Stamina => stamina;

    public void RestoreCharacter(CharacterSave character)
    {
        if (character.stamina >= 0f)
            stamina = Mathf.Clamp(character.stamina, 0f, MaxSprintSeconds);
        if (!character.hasPosition || character.scene != gameObject.scene.name)
            return;

        transform.SetPositionAndRotation(character.position, character.rotation);
        body.position = character.position;
        body.rotation = character.rotation;
        facingYaw = cameraYaw = transform.eulerAngles.y;
    }

    public bool TryTargetDash(CombatTarget target)
    {
        if (!isActiveAndEnabled || IsTargetDashing || target == null || !target.CanBeAttacked)
            return false;

        targetDashTarget = target;
        targetDashEndsAt = Time.timeAsDouble + TargetDashDuration;
        dashEndsAt = 0d;
        return true;
    }

    private void Awake()
    {
        body = GetComponent<Rigidbody>();
        targetSelection = GetComponent<TargetSelection>();
        gameMenu = GetComponent<GameMenu>();
        box = GetComponent<BoxCollider>();
        staminaTrackGroup = CreateStaminaGroup(staminaFill != null ? staminaFill.parent.gameObject : null);
        staminaLabelGroup = CreateStaminaGroup(staminaLabel);
        facingYaw = transform.eulerAngles.y;
        if (orbitCamera != null)
        {
            Vector3 angles = orbitCamera.eulerAngles;
            cameraYaw = angles.y;
            cameraPitch = Mathf.DeltaAngle(0f, angles.x);
            cameraDistance = Mathf.Clamp(
                Vector3.Distance(orbitCamera.position, transform.position + CameraPivotOffset),
                MinCameraDistance, MaxCameraDistance);
        }
    }

    private void Update()
    {
        Keyboard keyboard = Keyboard.current;
        if (GameMenu.IsOpen || keyboard == null)
        {
            ReleaseMouse();
            direction = Vector2.zero;
            jumpRequested = false;
            dashRequested = false;
            sprintEnabled = false;
            return;
        }

        bool mouseForward = ReadMouse();
        float horizontal = (GameBindings.Held(BindingAction.Right) ? 1f : 0f) -
            (GameBindings.Held(BindingAction.Left) ? 1f : 0f);
        float forward = mouseForward ? 1f :
            (GameBindings.Held(BindingAction.Forward) ? 1f : 0f) -
            (GameBindings.Held(BindingAction.Backward) ? 1f : 0f);
        direction = Vector2.ClampMagnitude(new Vector2(horizontal, forward), 1f);
        jumpRequested |= GameBindings.Pressed(BindingAction.Jump);
        if (GameBindings.Pressed(BindingAction.Sprint))
        {
            Mouse mouse = Mouse.current;
            dashRequested |= mouse == null || EventSystem.current == null ||
                !EventSystem.current.IsPointerOverGameObject(mouse.deviceId);
        }
    }

    private void FixedUpdate()
    {
        double now = Time.fixedTimeAsDouble;
        bool targetDashing = now < targetDashEndsAt;
        if (!targetDashing)
            targetDashTarget = null;
        if (direction.y < 0f)
            dashEndsAt = 0d;

        if (!targetDashing && dashRequested && direction.y >= 0f && now >= nextDashAt && stamina >= DashStaminaCost)
        {
            stamina -= DashStaminaCost;
            dashDirection = direction == Vector2.zero ? Vector2.up : direction;
            dashEndsAt = now + DashDuration;
            nextDashAt = dashEndsAt + DashCooldown;
            sprintEnabled = true;
        }
        dashRequested = false;

        bool dashing = now < dashEndsAt;
        if (direction.y < 0f || (!dashing && (direction == Vector2.zero || stamina <= 0f)))
            sprintEnabled = false;

        Vector2 travel = targetDashing ? Vector2.up : dashing ? dashDirection : direction;
        float speed = moveSpeed;
        if (dashing)
            speed *= DashSpeedMultiplier;
        else if (sprintEnabled)
            speed *= sprintMultiplier;
        Vector3 movement;
        if (targetDashing)
        {
            movement = GetTargetDashVelocity();
        }
        else
        {
            Quaternion facing = Quaternion.Euler(0f, facingYaw, 0f);
            movement = facing * new Vector3(travel.x, 0f, travel.y) * speed;
        }
        body.MoveRotation(Quaternion.Euler(0f, facingYaw, 0f));
        Vector3 velocity = body.linearVelocity;
        velocity.x = movement.x;
        velocity.z = movement.z;

        bool grounded = velocity.y <= 0.1f && (jumpRequested || characterAnimator != null) && IsGrounded();
        if (!targetDashing && jumpRequested && grounded)
        {
            velocity.y = jumpSpeed;
            grounded = false;
        }

        body.linearVelocity = velocity;
        jumpRequested = false;

        if (!dashing)
        {
            float staminaChange = sprintEnabled ? -Time.fixedDeltaTime : Time.fixedDeltaTime;
            stamina = Mathf.Clamp(stamina + staminaChange, 0f, MaxSprintSeconds);
        }

        if (staminaFill != null)
            staminaFill.anchorMax = new Vector2(stamina / MaxSprintSeconds, 1f);

        if (dashing || targetDashing || sprintEnabled)
            staminaFadeEndsAt = now + Time.fixedDeltaTime + StaminaDisplayDelay + StaminaFadeDuration;

        if (characterAnimator != null)
        {
            float blendTime = dashing || targetDashing ? 0f : 0.08f;
            characterAnimator.SetFloat(MoveX, travel.x, blendTime, Time.fixedDeltaTime);
            characterAnimator.SetFloat(MoveY, travel.y, blendTime, Time.fixedDeltaTime);
            characterAnimator.SetBool(Grounded, grounded);
            characterAnimator.SetFloat(Sprint, sprintEnabled ? 1f : 0f);
            characterAnimator.SetBool(Dashing, dashing || targetDashing);
        }
    }

    private static CanvasGroup CreateStaminaGroup(GameObject element)
    {
        if (element == null)
            return null;
        var group = element.GetComponent<CanvasGroup>();
        if (group == null)
            group = element.AddComponent<CanvasGroup>();
        group.alpha = 0f;
        group.blocksRaycasts = false;
        return group;
    }

    private Vector3 GetTargetDashVelocity()
    {
        if (targetDashTarget == null || !targetDashTarget.CanBeAttacked)
            return Vector3.zero;

        Vector3 offset = targetDashTarget.AimPoint - body.position;
        offset.y = 0f;
        float distance = offset.magnitude;
        if (distance < 0.001f)
            return Vector3.zero;

        Vector3 heading = offset / distance;
        facingYaw = Mathf.Atan2(heading.x, heading.z) * Mathf.Rad2Deg;
        float step = Mathf.Min(Mathf.Max(0f, distance - TargetDashStopDistance), TargetDashSpeed * Time.fixedDeltaTime);
        if (step > 0f && body.SweepTest(heading, out RaycastHit hit, step, QueryTriggerInteraction.Ignore))
            step = Mathf.Max(0f, hit.distance - 0.02f);

        return heading * (step / Time.fixedDeltaTime);
    }

    private bool ReadMouse()
    {
        Mouse mouse = Mouse.current;
        if (orbitCamera == null || mouse == null || !Application.isFocused)
        {
            ReleaseMouse();
            return false;
        }

        bool portraitZoom = gameMenu != null &&
            gameMenu.TryZoomCharacterPortrait(mouse.position.ReadValue(), mouse.scroll.ReadValue().y);
        bool zoomIn = GameBindings.Pressed(BindingAction.ZoomIn) &&
            (!portraitZoom || GameBindings.Get(BindingAction.ZoomIn).wheel == 0);
        bool zoomOut = GameBindings.Pressed(BindingAction.ZoomOut) &&
            (!portraitZoom || GameBindings.Get(BindingAction.ZoomOut).wheel == 0);
        int zoom = (zoomIn ? 1 : 0) - (zoomOut ? 1 : 0);
        cameraDistance = Mathf.Clamp(cameraDistance - zoom * CameraZoomStep,
            MinCameraDistance, MaxCameraDistance);

        if (mouse.leftButton.wasPressedThisFrame)
            leftPressBlocksOrbit = (EventSystem.current != null &&
                EventSystem.current.IsPointerOverGameObject(mouse.deviceId)) ||
                (targetSelection != null && targetSelection.IsOverAttackableTarget(mouse));

        bool orbiting = mouse.leftButton.isPressed && !leftPressBlocksOrbit;
        if (mouse.rightButton.wasPressedThisFrame)
            rightPressBlocksSteering = (Keyboard.current?.shiftKey.isPressed == true ||
                (gameMenu != null && gameMenu.IsCharacterEquipmentOpen)) &&
                EventSystem.current != null && EventSystem.current.IsPointerOverGameObject(mouse.deviceId);

        bool turning = mouse.rightButton.isPressed && !rightPressBlocksSteering;
        if (!orbiting && !turning)
        {
            ReleaseMouse();
            return false;
        }

        if (!mouseCaptured)
        {
            previousCursorLock = Cursor.lockState;
            cursorWasVisible = Cursor.visible;
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
            mouseCaptured = true;
        }

        Vector2 delta = mouse.delta.ReadValue() * mouseSensitivity;
        cameraYaw = Mathf.Repeat(cameraYaw + delta.x, 360f);
        cameraPitch = Mathf.Clamp(cameraPitch - delta.y, 0f, 75f);

        steering = turning;
        if (steering && !IsTargetDashing && !Mathf.Approximately(facingYaw, cameraYaw))
        {
            facingYaw = cameraYaw;
            Quaternion facing = Quaternion.Euler(0f, facingYaw, 0f);
            // Snap both the physics body and the rendered cube before the camera updates.
            body.rotation = facing;
            transform.rotation = facing;
        }

        return orbiting && turning;
    }

    private void LateUpdate()
    {
        float staminaAlpha = Mathf.Clamp01((float)((staminaFadeEndsAt - Time.timeAsDouble) / StaminaFadeDuration));
        if (staminaTrackGroup != null)
            staminaTrackGroup.alpha = staminaAlpha;
        if (staminaLabelGroup != null)
            staminaLabelGroup.alpha = staminaAlpha;

        if (orbitCamera == null)
            return;

        float viewYaw = steering ? transform.eulerAngles.y : cameraYaw;
        Quaternion rotation = Quaternion.Euler(cameraPitch, viewYaw, 0f);
        Vector3 pivot = transform.position + CameraPivotOffset;
        orbitCamera.SetPositionAndRotation(pivot - rotation * Vector3.forward * cameraDistance, rotation);
    }

    private void OnApplicationFocus(bool hasFocus)
    {
        if (!hasFocus)
            ReleaseMouse();
    }

    private void OnDisable()
    {
        ReleaseMouse();
    }

    private void ReleaseMouse()
    {
        steering = false;
        if (!mouseCaptured)
            return;

        Cursor.lockState = previousCursorLock;
        Cursor.visible = cursorWasVisible;
        mouseCaptured = false;
    }

    private bool IsGrounded()
    {
        Bounds bounds = box.bounds;
        return Physics.Raycast(bounds.center, Vector3.down, out RaycastHit hit,
            bounds.extents.y + 0.08f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
            && hit.normal.y > 0.5f;
    }
}
