using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(CharacterController))]
public class PlayerMotor : MonoBehaviour
{
    [SerializeField] private PlayerInputReader input;
    [SerializeField] private float runSpeed = 5.2f;
    [SerializeField] private float sprintSpeed = 7.8f;
    [SerializeField] private float groundAcceleration = 80f;
    [SerializeField] private float airAcceleration = 30f;
    [SerializeField] private float jumpHeight = 1.5f;
    [SerializeField] private float gravity = 28f;
    [SerializeField] private float coyoteTime = 0.12f;
    [SerializeField] private float jumpBufferTime = 0.12f;

    [Header("Sliding")]
    [SerializeField] private float slideTime = 0.8f;
    [SerializeField] private float slideBoost = 1.25f;
    [SerializeField] private float slideCooldown = 0.6f;
    [SerializeField] private float slideHeight = 1f;
    [SerializeField] private float slideCameraHeight = 0.9f;
    [SerializeField] private float crouchHeight = 1.3f;
    [SerializeField] private float crouchCameraHeight = 1.1f;
    [SerializeField] private float crouchSpeedMultiplier = 0.45f;

    [Header("Climbing")]
    [SerializeField] private float climbSpeed = 3f;
    [SerializeField] private float wallReach = 1f;
    [SerializeField] private float maxStamina = 100f;
    [SerializeField] private float climbDrainStill = 6f;
    [SerializeField] private float climbDrainMoving = 14f;
    [SerializeField] private float lungeCost = 25f;
    [SerializeField] private float lungeSpeed = 7f;
    [SerializeField] private float lungeTime = 0.3f;
    [SerializeField] private float staminaRegen = 40f;
    [SerializeField] private float regrabStamina = 15f;
    [SerializeField] private float mantleTime = 0.35f;

    private const float GroundWaitLimit = 5f;
    private const float ChestHeight = 1.1f;
    private const float GetUpTime = 0.4f;
    private const float GroundSkidDrag = 10f;
    private const float AirDrag = 1.5f;
    private const float KnockedCameraHeight = 0.6f;

    private CharacterController controller;
    private float groundWaitTimer;
    private Vector3 horizontalVelocity;
    private float verticalVelocity;
    private float coyoteTimer;
    private float jumpBufferTimer;
    private bool locallyControlled;
    private PlayerHealth health;

    private bool climbing;
    private bool onLadder;
    private Vector3 wallNormal;
    private float stamina;
    private float lungeTimer;
    private bool mantling;
    private float mantleProgress;
    private Vector3 mantleFrom;
    private Vector3 mantleTo;

    private bool sliding;
    private bool crouching;
    private bool wasGrounded = true;
    private float slideTimer;
    private float slideCooldownTimer;
    private Vector3 slideVelocity;
    private float standHeight;
    private Vector3 standCenter;
    private Transform cameraRoot;
    private float standCameraHeight;

    private Vector3 externalVelocity;
    private bool knockedDown;
    private bool gettingUp;
    private float knockTimer;
    private float getUpTimer;
    private Vector3 knockDirection;

    private bool tethered;
    private PlayerGear gear;
    private MechBody mechBody;
    private float gravityFlipTimer;

    private bool pulled;
    private Vector3 pullTarget;
    private float pullSpeed;
    private float pullTimer;

    public static readonly List<PlayerMotor> All = new List<PlayerMotor>();

    public float RunSpeed => runSpeed;
    public float SprintSpeed => sprintSpeed > 0.5f ? sprintSpeed : DevSettings.SprintSpeed;
    public bool GravityFlipped => gravityFlipTimer > 0f;
    public float GravityFlipLeft => gravityFlipTimer;

    public void FlipGravity(float seconds)
    {
        gravityFlipTimer = Mathf.Max(gravityFlipTimer, seconds);
        verticalVelocity = Mathf.Max(verticalVelocity, 3f);
    }

    public void ClearGravityFlip()
    {
        gravityFlipTimer = 0f;
    }
    public Vector3 Velocity => horizontalVelocity + externalVelocity + Vector3.up * verticalVelocity;
    public bool IsKnockedDown => knockedDown;
    public Vector3 KnockDirection => knockedDown ? knockDirection : Vector3.zero;
    public float CameraRoll { get; private set; }
    public float KnockLying { get; private set; }
    public bool IsCrouching => crouching;
    public float? ViewYaw { get; set; }
    public bool IsGrounded => controller.isGrounded;
    public bool IsLocallyControlled => locallyControlled;
    public bool Frozen { get; set; }
    public bool WaitingForGround => groundWaitTimer > 0f;
    public PlayerHealth Health => health;
    public bool IsDown => health != null && health.IsDown;
    public bool IsGhost => health != null && health.IsGhost;
    public bool IsClimbing => climbing || mantling;
    public bool IsBeingPulled => pulled;
    public bool IsSliding => sliding;
    public float Stamina01 => maxStamina > 0f ? stamina / maxStamina : 0f;
    public bool Tethered => tethered;
    public bool Flopped => flopped;
    public bool Gripping => gripping;

    private bool flopped;
    private bool gripping;
    private Vector3 gripPoint;

    public void SetFlop(bool on)
    {
        if (on == flopped)
        {
            return;
        }

        if (on)
        {
            if (!locallyControlled || tethered || IsDown || !controller.enabled || mantling)
            {
                return;
            }

            flopped = true;
            climbing = false;
            if (sliding)
            {
                EndSlide();
            }

            if (!knockedDown)
            {
                StartKnockdown(-transform.forward);
            }
        }
        else
        {
            flopped = false;
            gripping = false;
            ForceGetUp();
        }
    }

    public float LoadAcceleration { get; set; } = 1f;
    public float CarryPitch { get; set; }
    public float CarryRoll { get; set; }
    public float LookScale { get; set; } = 1f;

    public void Tug(Vector3 velocityChange)
    {
        if (!locallyControlled || IsGhost || mantling || tethered || climbing || knockedDown || !controller.enabled)
        {
            return;
        }

        externalVelocity += new Vector3(velocityChange.x, 0f, velocityChange.z);
    }

    public void Haul(Vector3 impulse)
    {
        flopped = false;
        gripping = false;
        externalVelocity += new Vector3(impulse.x, 0f, impulse.z);
        verticalVelocity = Mathf.Max(verticalVelocity, impulse.y);
        ForceGetUp();
    }

    private bool CanGripHere()
    {
        Collider[] near = Physics.OverlapSphere(transform.position + Vector3.up * 0.4f, 1.15f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        foreach (Collider other in near)
        {
            if (other == controller || other.transform.IsChildOf(transform))
            {
                continue;
            }

            if (other.GetComponentInParent<EnemyHealth>() != null)
            {
                continue;
            }

            return true;
        }

        return false;
    }
    public PlayerGear Gear => gear;
    public event System.Action<float> Landed;

    private void Awake()
    {
        controller = GetComponent<CharacterController>();
        health = GetComponent<PlayerHealth>();
        gear = GetComponent<PlayerGear>();
        mechBody = GetComponent<MechBody>();
        if (GetComponent<MechAnimator>() == null)
        {
            gameObject.AddComponent<MechAnimator>();
        }

        if (GetComponent<MechFootsteps>() == null)
        {
            gameObject.AddComponent<MechFootsteps>();
        }

        if (GetComponent<EyeWalk>() == null)
        {
            gameObject.AddComponent<EyeWalk>();
        }

        stamina = maxStamina;
        standHeight = controller.height;
        standCenter = controller.center;
        cameraRoot = transform.Find("CameraRoot");
        standCameraHeight = cameraRoot != null ? cameraRoot.localPosition.y : 1.7f;
        if (input == null)
        {
            input = GetComponent<PlayerInputReader>();
        }
    }

    private void OnEnable()
    {
        All.Add(this);
    }

    private void OnDisable()
    {
        All.Remove(this);
    }

    private void Update()
    {
        if (!locallyControlled)
        {
            return;
        }

        if (IsGhost)
        {
            StepFly(input != null && input.enabled ? input.Current : default, Time.deltaTime);
            return;
        }

        if (tethered)
        {
            return;
        }

        if (!controller.enabled)
        {
            controller.enabled = true;
            Physics.SyncTransforms();
            horizontalVelocity = Vector3.zero;
            verticalVelocity = 0f;
        }

        if (groundWaitTimer > 0f)
        {
            groundWaitTimer = HasGroundBelow() ? 0f : groundWaitTimer - Time.deltaTime;
            return;
        }

        PlayerInputState state = input != null && input.enabled && !Frozen ? input.Current : default;
        Simulate(state, Time.deltaTime);
    }

    private void StepFly(PlayerInputState state, float deltaTime)
    {
        if (controller.enabled)
        {
            EndMantle();
            climbing = false;
            pulled = false;
            ClearKnockdown();
            if (sliding)
            {
                EndSlide();
            }

            controller.enabled = false;
        }

        groundWaitTimer = 0f;
        Transform view = cameraRoot != null ? cameraRoot : transform;
        Vector3 move = view.forward * state.Move.y + view.right * state.Move.x;
        if (state.JumpHeld)
        {
            move += Vector3.up;
        }

        if (state.SlideHeld)
        {
            move += Vector3.down;
        }

        float speed = state.Sprint ? 36f : 12f;
        transform.position += Vector3.ClampMagnitude(move, 1f) * speed * deltaTime;
    }

    public void SetTethered(bool value)
    {
        if (tethered == value)
        {
            return;
        }

        tethered = value;
        EndMantle();
        climbing = false;
        pulled = false;
        if (sliding)
        {
            EndSlide();
        }

        horizontalVelocity = Vector3.zero;
        verticalVelocity = 0f;
        externalVelocity = Vector3.zero;
        knockedDown = false;
        gettingUp = false;
        CameraRoll = 0f;
        KnockLying = 0f;
        groundWaitTimer = 0f;
        if (!IsGhost)
        {
            controller.enabled = !value;
        }

        Physics.SyncTransforms();
    }

    public void MoveTetheredLinear(Vector3 position, float speed)
    {
        if (!tethered)
        {
            return;
        }

        transform.position = Vector3.MoveTowards(transform.position, position, speed * Time.deltaTime);
    }

    public void MoveTethered(Vector3 position, float sharpness)
    {
        if (!tethered)
        {
            return;
        }

        float blend = sharpness <= 0f ? 1f : 1f - Mathf.Exp(-sharpness * Time.deltaTime);
        transform.position = Vector3.Lerp(transform.position, position, blend);
    }

    public void SetLocallyControlled(bool value)
    {
        locallyControlled = value;
        horizontalVelocity = Vector3.zero;
        verticalVelocity = 0f;
        ClearKnockdown();
    }

    public void AddImpulse(Vector3 impulse, bool knockDown)
    {
        if (!locallyControlled || IsGhost || mantling || tethered || !controller.enabled)
        {
            return;
        }

        if (climbing && !knockDown)
        {
            return;
        }

        if (knockDown && !IsDown)
        {
            EndMantle();
            climbing = false;
            pulled = false;
            if (sliding)
            {
                EndSlide();
            }

            StartKnockdown(new Vector3(impulse.x, 0f, impulse.z));
        }

        externalVelocity += new Vector3(impulse.x, 0f, impulse.z);
        if (impulse.y > 0f)
        {
            verticalVelocity = Mathf.Max(verticalVelocity, 0f) + impulse.y;
        }
    }

    public void ForceGetUp()
    {
        if (knockedDown && !gettingUp)
        {
            gettingUp = true;
            getUpTimer = 0f;
        }
    }

    private void StartKnockdown(Vector3 direction)
    {
        if (direction.sqrMagnitude < 0.01f)
        {
            direction = -transform.forward;
        }

        knockDirection = direction.normalized;
        externalVelocity += horizontalVelocity;
        horizontalVelocity = Vector3.zero;
        knockedDown = true;
        gettingUp = false;
        knockTimer = 0f;
        getUpTimer = 0f;
    }

    private void ClearKnockdown()
    {
        flopped = false;
        gripping = false;
        knockedDown = false;
        gettingUp = false;
        externalVelocity = Vector3.zero;
        CameraRoll = 0f;
        KnockLying = 0f;
    }

    private void StepKnockedDown(PlayerInputState state, float deltaTime)
    {
        knockTimer += deltaTime;
        bool grounded = controller.isGrounded;
        float knockSeconds = DevSettings.KnockdownSeconds;
        if (flopped)
        {
            if (state.Jump && knockTimer > 0.3f)
            {
                SetFlop(false);
            }
            else if (state.Climb && (gripping || CanGripHere()))
            {
                if (!gripping)
                {
                    gripping = true;
                    gripPoint = transform.position;
                    SynthSounds.PlayAt("click", transform.position + Vector3.up, 0.5f, 0.7f, 12f);
                }

                externalVelocity = Vector3.zero;
                verticalVelocity = 0f;
                transform.position = gripPoint;
                KnockLying = 1f;
                UpdateCamera(deltaTime);
                return;
            }
            else
            {
                gripping = false;
            }

            knockTimer = Mathf.Min(knockTimer, knockSeconds * 0.5f);
        }

        if (!gettingUp && grounded && (knockTimer >= knockSeconds || (state.Jump && knockTimer >= knockSeconds * 0.4f)))
        {
            gettingUp = true;
            getUpTimer = 0f;
        }

        if (gettingUp)
        {
            getUpTimer += deltaTime;
            if (getUpTimer >= GetUpTime)
            {
                knockedDown = false;
                gettingUp = false;
            }
        }

        float lying = gettingUp ? 1f - Mathf.Clamp01(getUpTimer / GetUpTime) : Mathf.Clamp01(knockTimer / 0.25f);
        KnockLying = knockedDown && (mechBody == null || !mechBody.IsPancaked) ? lying : 0f;
        UpdateCamera(deltaTime);

        if (grounded && verticalVelocity < 0f)
        {
            verticalVelocity = -2f;
        }

        verticalVelocity -= gravity * deltaTime;
        StepExternal(grounded, deltaTime);
        CollisionFlags flags = controller.Move((externalVelocity + Vector3.up * verticalVelocity) * deltaTime);
        DampOnWall(flags);
    }

    private void StepExternal(bool grounded, float deltaTime)
    {
        float drag = grounded ? GroundSkidDrag : AirDrag;
        externalVelocity = Vector3.MoveTowards(externalVelocity, Vector3.zero, (drag + externalVelocity.magnitude * 1.5f) * deltaTime);
    }

    private void DampOnWall(CollisionFlags flags)
    {
        if ((flags & CollisionFlags.Sides) != 0)
        {
            externalVelocity *= 0.5f;
        }

        if ((flags & CollisionFlags.Above) != 0 && verticalVelocity > 0f)
        {
            verticalVelocity = 0f;
        }
    }

    public void Teleport(Vector3 position, float yaw)
    {
        tethered = false;
        EndMantle();
        climbing = false;
        pulled = false;
        stamina = maxStamina;
        sliding = false;
        crouching = false;
        ClearKnockdown();
        SetCrouched(false);
        controller.enabled = false;
        transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
        controller.enabled = true;
        Physics.SyncTransforms();
        horizontalVelocity = Vector3.zero;
        verticalVelocity = 0f;
        groundWaitTimer = GroundWaitLimit;
        PlayerLook look = GetComponent<PlayerLook>();
        if (look != null)
        {
            look.ResetView();
        }
    }

    public void PullTowards(Vector3 target, float speed, float maxTime)
    {
        if (!locallyControlled || IsDown)
        {
            return;
        }

        EndMantle();
        if (sliding)
        {
            EndSlide();
        }

        ClearKnockdown();
        climbing = false;
        pulled = true;
        pullTarget = target;
        pullSpeed = speed;
        pullTimer = maxTime;
    }

    public void StopPull()
    {
        if (!pulled)
        {
            return;
        }

        pulled = false;
        Vector3 carried = (pullTarget - transform.position).normalized * pullSpeed;
        horizontalVelocity = new Vector3(carried.x, 0f, carried.z) * 0.5f;
        verticalVelocity = Mathf.Max(0f, carried.y) * 0.6f;
    }

    private bool HasGroundBelow()
    {
        Physics.SyncTransforms();
        RaycastHit[] hits = Physics.RaycastAll(transform.position + Vector3.up, Vector3.down, 4f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        foreach (RaycastHit hit in hits)
        {
            if (hit.collider != controller && !hit.collider.transform.IsChildOf(transform))
            {
                return true;
            }
        }

        return false;
    }

    public void Simulate(PlayerInputState state, float deltaTime)
    {
        float legs = mechBody != null ? mechBody.LegSpeedMultiplier : 1f;
        runSpeed = DevSettings.WalkSpeed * (gear != null ? gear.SpeedMultiplier : 1f) * legs;
        sprintSpeed = runSpeed * (legs < 0.5f ? 1f : DevSettings.SprintMultiplier);
        float gravityScale = gear != null ? gear.GravityMultiplier : 1f;
        float fallScale = LowGravityZone.ScaleAt(transform.position);
        if (gravityFlipTimer > 0f)
        {
            gravityFlipTimer -= deltaTime;
            fallScale = IsDown ? 1f : -0.6f;
        }
        if (mantling)
        {
            StepMantle(deltaTime);
            return;
        }

        if (knockedDown && IsDown)
        {
            ClearKnockdown();
        }

        if (knockedDown)
        {
            StepKnockedDown(state, deltaTime);
            return;
        }

        CameraRoll = 0f;
        KnockLying = 0f;
        if (pulled)
        {
            StepPull(state, deltaTime);
            return;
        }

        if (climbing)
        {
            StepClimb(state, deltaTime);
            return;
        }

        UpdateCamera(deltaTime);
        if (slideCooldownTimer > 0f)
        {
            slideCooldownTimer -= deltaTime;
        }

        if (sliding)
        {
            StepSlide(state, deltaTime);
            return;
        }

        bool grounded = controller.isGrounded;
        bool justLanded = grounded && !wasGrounded;
        wasGrounded = grounded;
        Vector3 flatVelocity = new Vector3(horizontalVelocity.x, 0f, horizontalVelocity.z);
        bool wantsSlide = state.Slide || (justLanded && state.SlideHeld);
        if (wantsSlide && grounded && !crouching && slideCooldownTimer <= 0f && flatVelocity.magnitude > runSpeed * 0.75f)
        {
            StartSlide(flatVelocity);
            return;
        }

        if (state.SlideHeld && grounded && !crouching)
        {
            StartCrouch();
        }
        else if (crouching && !state.SlideHeld && HasHeadroom())
        {
            StopCrouch();
        }

        if (crouching && state.Jump && HasHeadroom())
        {
            StopCrouch();
        }

        if (justLanded && verticalVelocity < -6f)
        {
            Landed?.Invoke(-verticalVelocity);
        }

        float fallKnockSpeed = DevSettings.FallKnockdownSpeed;
        if (justLanded && fallKnockSpeed > 0f && verticalVelocity < -fallKnockSpeed && !IsDown)
        {
            StartKnockdown(flatVelocity.sqrMagnitude > 0.5f ? flatVelocity : transform.forward);
            verticalVelocity = -2f;
            return;
        }

        if (grounded)
        {
            coyoteTimer = coyoteTime;
            stamina = Mathf.Min(maxStamina, stamina + staminaRegen * deltaTime);
            if (verticalVelocity < 0f)
            {
                verticalVelocity = -2f;
            }
        }
        else
        {
            coyoteTimer -= deltaTime;
        }

        if (state.Jump)
        {
            jumpBufferTimer = jumpBufferTime;
        }
        else
        {
            jumpBufferTimer -= deltaTime;
        }

        float slow = SlimeGoo.SpeedMultiplierAt(transform.position);
        Quaternion basis = ViewYaw.HasValue ? Quaternion.Euler(0f, ViewYaw.Value, 0f) : transform.rotation;
        Vector3 wishDirection = basis * Vector3.right * state.Move.x + basis * Vector3.forward * state.Move.y;
        float speed = (crouching ? runSpeed * crouchSpeedMultiplier : state.Sprint ? sprintSpeed : runSpeed) * slow;
        Vector3 targetVelocity = wishDirection * speed;
        bool onGround = grounded || coyoteTimer > 0f;
        float acceleration = airAcceleration;
        if (onGround)
        {
            bool stopping = targetVelocity.sqrMagnitude < 0.01f;
            bool turning = !stopping && horizontalVelocity.sqrMagnitude > 0.25f && Vector3.Angle(targetVelocity, horizontalVelocity) > 25f;
            bool slowingDown = !stopping && targetVelocity.magnitude < horizontalVelocity.magnitude - 0.1f;
            acceleration = stopping || turning || slowingDown ? DevSettings.GroundDeceleration : DevSettings.GroundAcceleration;
            acceleration *= Mathf.Max(1f, Mathf.Max(targetVelocity.magnitude, horizontalVelocity.magnitude) / Mathf.Max(0.1f, runSpeed));
            acceleration *= stopping || turning || slowingDown ? Mathf.Lerp(1f, LoadAcceleration, 0.6f) : LoadAcceleration;
        }

        if (onGround && targetVelocity.sqrMagnitude >= 0.01f)
        {
            Vector3 direction = targetVelocity.normalized;
            float carried = Mathf.Max(0f, Vector3.Dot(horizontalVelocity, direction));
            float newSpeed = Mathf.MoveTowards(carried, targetVelocity.magnitude, acceleration * deltaTime);
            horizontalVelocity = direction * newSpeed;
        }
        else
        {
            horizontalVelocity = Vector3.MoveTowards(horizontalVelocity, targetVelocity, acceleration * deltaTime);
        }

        if (jumpBufferTimer > 0f && coyoteTimer > 0f && !crouching && (mechBody == null || mechBody.CanJump) && fallScale > 0f)
        {
            verticalVelocity = Mathf.Sqrt(2f * jumpHeight * gravity * gravityScale) * Mathf.Lerp(0.6f, 1f, slow);
            jumpBufferTimer = 0f;
            coyoteTimer = 0f;
        }

        verticalVelocity -= gravity * gravityScale * fallScale * deltaTime;
        if (fallScale < 0f)
        {
            verticalVelocity = Mathf.Min(verticalVelocity, 9f);
        }

        StepExternal(grounded, deltaTime);
        CollisionFlags flags = controller.Move((horizontalVelocity + externalVelocity + Vector3.up * verticalVelocity) * deltaTime);
        DampOnWall(flags);

        if (state.Climb && TryFindWall(transform.forward, out Vector3 normal) && (onLadder || stamina >= regrabStamina))
        {
            StartClimb(normal);
        }
    }

    private void StartSlide(Vector3 flatVelocity)
    {
        sliding = true;
        slideTimer = slideTime;
        slideVelocity = flatVelocity.normalized * Mathf.Max(flatVelocity.magnitude, sprintSpeed) * slideBoost;
        SetCrouched(true);
    }

    private void StepSlide(PlayerInputState state, float deltaTime)
    {
        slideTimer -= deltaTime;
        float t = 1f - Mathf.Clamp01(slideTimer / slideTime);
        Vector3 velocity = Vector3.Lerp(slideVelocity, slideVelocity.normalized * runSpeed * 0.5f, t) * SlimeGoo.SpeedMultiplierAt(transform.position);

        bool grounded = controller.isGrounded;
        if (grounded)
        {
            coyoteTimer = coyoteTime;
            if (verticalVelocity < 0f)
            {
                verticalVelocity = -Mathf.Max(2f, velocity.magnitude);
            }
        }
        else
        {
            coyoteTimer -= deltaTime;
        }

        if (state.Jump)
        {
            jumpBufferTimer = jumpBufferTime;
        }
        else
        {
            jumpBufferTimer -= deltaTime;
        }

        if (jumpBufferTimer > 0f && coyoteTimer > 0f && HasHeadroom() && (mechBody == null || mechBody.CanJump))
        {
            EndSlide();
            verticalVelocity = Mathf.Sqrt(2f * jumpHeight * gravity);
            jumpBufferTimer = 0f;
            coyoteTimer = 0f;
            controller.Move(Vector3.up * verticalVelocity * deltaTime);
            return;
        }

        verticalVelocity -= gravity * deltaTime;
        controller.Move((velocity + Vector3.up * verticalVelocity) * deltaTime);
        horizontalVelocity = velocity;

        if (slideTimer <= 0f && (state.SlideHeld || !HasHeadroom()))
        {
            EndSlide();
            StartCrouch();
            return;
        }

        if (slideTimer <= 0f && HasHeadroom())
        {
            EndSlide();
        }
    }

    private void StartCrouch()
    {
        crouching = true;
        float height = OnFoot ? EyeHeight * 0.75f : crouchHeight;
        controller.height = height;
        controller.center = new Vector3(standCenter.x, height * 0.5f, standCenter.z);
    }

    private void StopCrouch()
    {
        crouching = false;
        SetCrouched(false);
    }

    private void EndSlide()
    {
        sliding = false;
        wasGrounded = controller.isGrounded;
        slideCooldownTimer = slideCooldown;
        SetCrouched(false);
    }

    public const float EyeHeight = 0.85f;
    private const float EyeCameraHeight = 0.42f;

    public bool OnFoot { get; private set; }

    public void SetOnFoot(bool value)
    {
        if (OnFoot == value)
        {
            return;
        }

        OnFoot = value;
        crouching = false;
        if (sliding)
        {
            EndSlide();
        }

        climbing = false;
        EndMantle();
        SetCrouched(false);
    }

    private float StandHeightNow => OnFoot ? EyeHeight : standHeight;

    private void SetCrouched(bool crouched)
    {
        float height = OnFoot ? EyeHeight : crouched ? slideHeight : standHeight;
        controller.height = height;
        controller.center = new Vector3(standCenter.x, crouched || OnFoot ? height * 0.5f : standCenter.y, standCenter.z);
    }

    private bool HasHeadroom()
    {
        Vector3 bottom = transform.position + Vector3.up * (controller.radius + 0.05f);
        Vector3 top = transform.position + Vector3.up * (StandHeightNow - controller.radius);
        foreach (Collider other in Physics.OverlapCapsule(bottom, top, controller.radius * 0.9f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            if (other != controller && !other.transform.IsChildOf(transform))
            {
                return false;
            }
        }

        return true;
    }

    private void UpdateCamera(float deltaTime)
    {
        if (cameraRoot == null)
        {
            return;
        }

        Vector3 local = cameraRoot.localPosition;
        float wanted = mechBody != null && mechBody.IsPancaked ? 0.35f : knockedDown && !gettingUp ? KnockedCameraHeight : sliding ? slideCameraHeight : crouching ? crouchCameraHeight : standCameraHeight;
        if (OnFoot)
        {
            wanted = Mathf.Min(wanted, crouching ? EyeCameraHeight * 0.7f : EyeCameraHeight);
        }

        local.y = Mathf.MoveTowards(local.y, wanted, (knockedDown ? 8f : 6f) * deltaTime);
        cameraRoot.localPosition = local;
    }

    private void StartClimb(Vector3 normal)
    {
        climbing = true;
        wallNormal = normal;
        lungeTimer = 0f;
        horizontalVelocity = Vector3.zero;
        verticalVelocity = 0f;
    }

    private void StopClimb()
    {
        climbing = false;
        lungeTimer = 0f;
        verticalVelocity = Mathf.Min(verticalVelocity, 0f);
    }

    private void StepClimb(PlayerInputState state, float deltaTime)
    {
        if (!state.Climb || (stamina <= 0f && !onLadder) || IsDown)
        {
            StopClimb();
            return;
        }

        if (state.Jump && lungeTimer <= 0f && stamina >= lungeCost)
        {
            stamina -= lungeCost;
            lungeTimer = lungeTime;
        }

        Vector3 wallUp = Vector3.ProjectOnPlane(Vector3.up, wallNormal).normalized;
        Vector3 wallRight = Vector3.Cross(Vector3.up, -wallNormal).normalized;
        float slow = SlimeGoo.SpeedMultiplierAt(transform.position);
        Vector3 move = (wallUp * state.Move.y + wallRight * state.Move.x) * climbSpeed * slow * (onLadder ? 1.5f : 1f);
        bool moving = state.Move.sqrMagnitude > 0.01f;

        if (lungeTimer > 0f)
        {
            lungeTimer -= deltaTime;
            move += wallUp * lungeSpeed;
        }

        if (!onLadder)
        {
            stamina -= (moving ? climbDrainMoving : climbDrainStill) * deltaTime;
        }

        CollisionFlags flags = controller.Move((move - wallNormal * 0.5f) * deltaTime);
        if ((flags & CollisionFlags.Below) != 0 && state.Move.y < 0f)
        {
            StopClimb();
            return;
        }

        if (TryFindWall(-wallNormal, out Vector3 normal))
        {
            wallNormal = normal;
            return;
        }

        if (state.Move.y >= 0f && TryFindLedge(out Vector3 top))
        {
            StartMantle(top);
            return;
        }

        StopClimb();
    }

    private bool TryFindWall(Vector3 direction, out Vector3 normal)
    {
        normal = Vector3.zero;
        direction.y = 0f;
        if (direction.sqrMagnitude < 0.001f)
        {
            return false;
        }

        Vector3 origin = transform.position + Vector3.up * ChestHeight;
        RaycastHit[] hits = Physics.RaycastAll(origin, direction.normalized, controller.radius + wallReach, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        float best = float.MaxValue;
        bool ladder = false;
        foreach (RaycastHit hit in hits)
        {
            if (!IsClimbable(hit.collider) || Mathf.Abs(hit.normal.y) > 0.45f || hit.distance >= best)
            {
                continue;
            }

            best = hit.distance;
            normal = new Vector3(hit.normal.x, 0f, hit.normal.z).normalized;
            ladder = hit.collider.GetComponent<Ladder>() != null;
        }

        if (best < float.MaxValue)
        {
            onLadder = ladder;
        }

        return best < float.MaxValue;
    }

    private bool TryFindLedge(out Vector3 top)
    {
        top = Vector3.zero;
        Vector3 start = transform.position + Vector3.up * (ChestHeight + 1.2f) - wallNormal * (controller.radius + 0.6f);
        if (!Physics.Raycast(start, Vector3.down, out RaycastHit hit, 2.4f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            return false;
        }

        if (hit.normal.y < 0.7f || !IsClimbable(hit.collider))
        {
            return false;
        }

        Vector3 bottom = hit.point + Vector3.up * (controller.radius + 0.05f);
        Vector3 topSphere = hit.point + Vector3.up * (controller.height - controller.radius);
        if (Physics.CheckCapsule(bottom, topSphere, controller.radius * 0.9f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            return false;
        }

        top = hit.point + Vector3.up * 0.02f;
        return true;
    }

    private bool IsClimbable(Collider other)
    {
        if (other == controller || other.transform.IsChildOf(transform))
        {
            return false;
        }

        return other.GetComponent<NoClimb>() == null && other.GetComponentInParent<PlayerMotor>() == null && other.GetComponentInParent<EnemyHealth>() == null;
    }

    private void StartMantle(Vector3 top)
    {
        climbing = false;
        mantling = true;
        mantleProgress = 0f;
        mantleFrom = transform.position;
        mantleTo = top;
        controller.enabled = false;
    }

    private void StepMantle(float deltaTime)
    {
        mantleProgress += deltaTime / mantleTime;
        float t = Mathf.Clamp01(mantleProgress);
        Vector3 upFirst = new Vector3(mantleFrom.x, Mathf.Lerp(mantleFrom.y, mantleTo.y, Mathf.Clamp01(t * 1.6f)), mantleFrom.z);
        Vector3 position = Vector3.Lerp(upFirst, mantleTo, Mathf.Clamp01((t - 0.4f) / 0.6f));
        transform.position = position;
        if (t >= 1f)
        {
            EndMantle();
        }
    }

    private void EndMantle()
    {
        if (!mantling)
        {
            return;
        }

        mantling = false;
        controller.enabled = true;
        horizontalVelocity = Vector3.zero;
        verticalVelocity = 0f;
    }

    private void StepPull(PlayerInputState state, float deltaTime)
    {
        pullTimer -= deltaTime;
        Vector3 toTarget = pullTarget - transform.position;
        if (pullTimer <= 0f || toTarget.magnitude < 1.2f || IsDown)
        {
            StopPull();
            return;
        }

        if (state.Jump)
        {
            StopPull();
            verticalVelocity = Mathf.Max(verticalVelocity, Mathf.Sqrt(2f * jumpHeight * gravity));
            return;
        }

        Vector3 step = toTarget.normalized * pullSpeed * deltaTime;
        Vector3 before = transform.position;
        controller.Move(step);
        if ((transform.position - before).sqrMagnitude < step.sqrMagnitude * 0.05f)
        {
            StopPull();
            if (state.Climb && TryFindWall(toTarget, out Vector3 normal))
            {
                StartClimb(normal);
            }
        }
    }
}
