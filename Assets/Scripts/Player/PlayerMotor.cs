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

    private const float GroundWaitLimit = 5f;

    private CharacterController controller;
    private float groundWaitTimer;
    private Vector3 horizontalVelocity;
    private float verticalVelocity;
    private float coyoteTimer;
    private float jumpBufferTimer;
    private bool locallyControlled;
    private PlayerHealth health;

    public static readonly List<PlayerMotor> All = new List<PlayerMotor>();

    public float RunSpeed => runSpeed;
    public Vector3 Velocity => horizontalVelocity + Vector3.up * verticalVelocity;
    public bool IsGrounded => controller.isGrounded;
    public bool IsLocallyControlled => locallyControlled;
    public bool Frozen { get; set; }
    public bool WaitingForGround => groundWaitTimer > 0f;
    public PlayerHealth Health => health;
    public bool IsDown => health != null && health.IsDown;

    private void Awake()
    {
        controller = GetComponent<CharacterController>();
        health = GetComponent<PlayerHealth>();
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
        controller.enabled = false;
        transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
        controller.enabled = true;
        Physics.SyncTransforms();
        horizontalVelocity = Vector3.zero;
        verticalVelocity = 0f;
        groundWaitTimer = GroundWaitLimit;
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
        bool grounded = controller.isGrounded;

        if (grounded)
        {
            coyoteTimer = coyoteTime;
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

        Vector3 wishDirection = transform.right * state.Move.x + transform.forward * state.Move.y;
        float speed = state.Sprint ? sprintSpeed : runSpeed;
        Vector3 targetVelocity = wishDirection * speed;
        float acceleration = grounded ? groundAcceleration : airAcceleration;
        horizontalVelocity = Vector3.MoveTowards(horizontalVelocity, targetVelocity, acceleration * deltaTime);

        if (jumpBufferTimer > 0f && coyoteTimer > 0f)
        {
            verticalVelocity = Mathf.Sqrt(2f * jumpHeight * gravity);
            jumpBufferTimer = 0f;
            coyoteTimer = 0f;
        }

        verticalVelocity -= gravity * deltaTime;

        CollisionFlags flags = controller.Move((horizontalVelocity + Vector3.up * verticalVelocity) * deltaTime);

        if ((flags & CollisionFlags.Above) != 0 && verticalVelocity > 0f)
        {
            verticalVelocity = 0f;
        }
    }
}
