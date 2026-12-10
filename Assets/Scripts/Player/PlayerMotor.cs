using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(CharacterController))]
public class PlayerMotor : MonoBehaviour
{
    [SerializeField] private PlayerInputReader input;
    [SerializeField] private float runSpeed = 8f;
    [SerializeField] private float sprintSpeed = 12f;
    [SerializeField] private float groundAcceleration = 80f;
    [SerializeField] private float airAcceleration = 30f;
    [SerializeField] private float jumpHeight = 1.5f;
    [SerializeField] private float gravity = 28f;
    [SerializeField] private float coyoteTime = 0.12f;
    [SerializeField] private float jumpBufferTime = 0.12f;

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

    private CharacterController controller;
    private float groundWaitTimer;
    private Vector3 horizontalVelocity;
    private float verticalVelocity;
    private float coyoteTimer;
    private float jumpBufferTimer;
    private bool locallyControlled;
    private PlayerHealth health;

    private bool climbing;
    private Vector3 wallNormal;
    private float stamina;
    private float lungeTimer;
    private bool mantling;
    private float mantleProgress;
    private Vector3 mantleFrom;
    private Vector3 mantleTo;

    private bool pulled;
    private Vector3 pullTarget;
    private float pullSpeed;
    private float pullTimer;

    public static readonly List<PlayerMotor> All = new List<PlayerMotor>();

    public float RunSpeed => runSpeed;
    public Vector3 Velocity => horizontalVelocity + Vector3.up * verticalVelocity;
    public bool IsGrounded => controller.isGrounded;
    public bool IsLocallyControlled => locallyControlled;
    public bool Frozen { get; set; }
    public bool WaitingForGround => groundWaitTimer > 0f;
    public PlayerHealth Health => health;
    public bool IsDown => health != null && health.IsDown;
    public bool IsClimbing => climbing || mantling;
    public bool IsBeingPulled => pulled;
    public float Stamina01 => maxStamina > 0f ? stamina / maxStamina : 0f;

    private void Awake()
    {
        controller = GetComponent<CharacterController>();
        health = GetComponent<PlayerHealth>();
        stamina = maxStamina;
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

        if (groundWaitTimer > 0f)
        {
            groundWaitTimer = HasGroundBelow() ? 0f : groundWaitTimer - Time.deltaTime;
            return;
        }

        PlayerInputState state = input != null && input.enabled && !Frozen ? input.Current : default;
        Simulate(state, Time.deltaTime);
    }

    public void SetLocallyControlled(bool value)
    {
        locallyControlled = value;
        horizontalVelocity = Vector3.zero;
        verticalVelocity = 0f;
    }

    public void Teleport(Vector3 position, float yaw)
    {
        EndMantle();
        climbing = false;
        pulled = false;
        stamina = maxStamina;
        controller.enabled = false;
        transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
        controller.enabled = true;
        Physics.SyncTransforms();
        horizontalVelocity = Vector3.zero;
        verticalVelocity = 0f;
        groundWaitTimer = GroundWaitLimit;
    }

    public void PullTowards(Vector3 target, float speed, float maxTime)
    {
        if (!locallyControlled || IsDown)
        {
            return;
        }

        EndMantle();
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
        if (mantling)
        {
            StepMantle(deltaTime);
            return;
        }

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

        bool grounded = controller.isGrounded;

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
        Vector3 wishDirection = transform.right * state.Move.x + transform.forward * state.Move.y;
        float speed = (state.Sprint ? sprintSpeed : runSpeed) * slow;
        Vector3 targetVelocity = wishDirection * speed;
        float acceleration = grounded ? groundAcceleration : airAcceleration;
        horizontalVelocity = Vector3.MoveTowards(horizontalVelocity, targetVelocity, acceleration * deltaTime);

        if (jumpBufferTimer > 0f && coyoteTimer > 0f)
        {
            verticalVelocity = Mathf.Sqrt(2f * jumpHeight * gravity) * Mathf.Lerp(0.6f, 1f, slow);
            jumpBufferTimer = 0f;
            coyoteTimer = 0f;
        }

        verticalVelocity -= gravity * deltaTime;

        CollisionFlags flags = controller.Move((horizontalVelocity + Vector3.up * verticalVelocity) * deltaTime);

        if ((flags & CollisionFlags.Above) != 0 && verticalVelocity > 0f)
        {
            verticalVelocity = 0f;
        }

        if (state.Climb && stamina >= regrabStamina && TryFindWall(transform.forward, out Vector3 normal))
        {
            StartClimb(normal);
        }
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
        if (!state.Climb || stamina <= 0f || IsDown)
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
        Vector3 move = (wallUp * state.Move.y + wallRight * state.Move.x) * climbSpeed * slow;
        bool moving = state.Move.sqrMagnitude > 0.01f;

        if (lungeTimer > 0f)
        {
            lungeTimer -= deltaTime;
            move += wallUp * lungeSpeed;
        }

        stamina -= (moving ? climbDrainMoving : climbDrainStill) * deltaTime;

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
        foreach (RaycastHit hit in hits)
        {
            if (!IsClimbable(hit.collider) || Mathf.Abs(hit.normal.y) > 0.45f || hit.distance >= best)
            {
                continue;
            }

            best = hit.distance;
            normal = new Vector3(hit.normal.x, 0f, hit.normal.z).normalized;
        }

        return best < float.MaxValue;
    }

    private bool TryFindLedge(out Vector3 top)
    {
        top = Vector3.zero;
        Vector3 start = transform.position + Vector3.up * (ChestHeight + 1.2f) - wallNormal * (controller.radius + 0.6f);
        if (!Physics.Raycast(start, Vector3.down, out RaycastHit hit, 1.6f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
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

        return other.GetComponentInParent<PlayerMotor>() == null && other.GetComponentInParent<EnemyHealth>() == null;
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
