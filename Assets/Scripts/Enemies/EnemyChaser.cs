using UnityEngine;
using UnityEngine.AI;

[RequireComponent(typeof(Rigidbody))]
public class EnemyChaser : MonoBehaviour
{
    [SerializeField] private float normalSpeedFraction = 0.5f;
    [SerializeField] private float alertSpeedFraction = 1f;
    [SerializeField] private float fallbackPlayerSpeed = 8f;
    [SerializeField] private float stopDistance = 1f;
    [SerializeField] private float turnSpeed = 720f;
    [SerializeField] private float knockbackStunTime = 0.6f;
    [SerializeField] private float knockbackSlowdown = 18f;
    [SerializeField] private float repathInterval = 0.25f;
    [SerializeField] private float cornerReachedDistance = 0.75f;
    [SerializeField] private float groundCheckDistance = 0.6f;

    private Rigidbody body;
    private float stunTimer;
    private NavMeshPath path;
    private float repathTimer;
    private bool hasPath;
    private int cornerIndex;

    public bool IsStunned => stunTimer > 0f;

    private void Awake()
    {
        body = GetComponent<Rigidbody>();
        body.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;
        body.interpolation = RigidbodyInterpolation.Interpolate;
        body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        path = new NavMeshPath();

        PhysicsMaterial slippery = new PhysicsMaterial("EnemySlippery");
        slippery.dynamicFriction = 0f;
        slippery.staticFriction = 0f;
        slippery.frictionCombine = PhysicsMaterialCombine.Minimum;
        foreach (Collider enemyCollider in GetComponentsInChildren<Collider>())
        {
            enemyCollider.sharedMaterial = slippery;
        }
    }

    private void FixedUpdate()
    {
        float deltaTime = Time.fixedDeltaTime;
        Vector3 velocity = body.linearVelocity;
        Vector3 horizontal = new Vector3(velocity.x, 0f, velocity.z);

        if (stunTimer > 0f)
        {
            stunTimer -= deltaTime;
            horizontal = Vector3.MoveTowards(horizontal, Vector3.zero, knockbackSlowdown * deltaTime);
            body.linearVelocity = new Vector3(horizontal.x, velocity.y, horizontal.z);
            return;
        }

        PlayerMotor target = FindClosestPlayer();
        if (target != null)
        {
            Vector3 point = NextPoint(target.transform.position, deltaTime);
            MoveTowards(point, CurrentSpeed(target), velocity);
            return;
        }

        body.linearVelocity = new Vector3(0f, velocity.y, 0f);
    }

    private void MoveTowards(Vector3 point, float speed, Vector3 velocity)
    {
        Vector3 toPoint = point - transform.position;
        toPoint.y = 0f;
        float distance = toPoint.magnitude;

        if (distance <= stopDistance)
        {
            body.linearVelocity = new Vector3(0f, velocity.y, 0f);
            return;
        }

        Vector3 direction = toPoint / distance;
        Vector3 desired = direction * speed;
        if (Physics.Raycast(transform.position + Vector3.up * 0.3f, Vector3.down, out RaycastHit ground, groundCheckDistance, ~0, QueryTriggerInteraction.Ignore) && velocity.y < 1f)
        {
            body.linearVelocity = Vector3.ProjectOnPlane(desired, ground.normal).normalized * speed;
        }
        else
        {
            body.linearVelocity = new Vector3(desired.x, velocity.y, desired.z);
        }

        Quaternion facing = Quaternion.LookRotation(direction, Vector3.up);
        body.MoveRotation(Quaternion.RotateTowards(body.rotation, facing, turnSpeed * Time.fixedDeltaTime));
    }

    private Vector3 NextPoint(Vector3 targetPosition, float deltaTime)
    {
        repathTimer -= deltaTime;
        if (repathTimer <= 0f)
        {
            repathTimer = repathInterval;
            hasPath = TryBuildPath(targetPosition);
            cornerIndex = 1;
        }

        if (!hasPath)
        {
            return RoomNavigator.NextPoint(transform.position, targetPosition);
        }

        Vector3[] corners = path.corners;
        while (cornerIndex < corners.Length)
        {
            Vector3 offset = corners[cornerIndex] - transform.position;
            offset.y = 0f;
            if (offset.magnitude > cornerReachedDistance)
            {
                return corners[cornerIndex];
            }

            cornerIndex++;
        }

        return targetPosition;
    }

    private bool TryBuildPath(Vector3 targetPosition)
    {
        if (!NavMesh.SamplePosition(transform.position, out NavMeshHit start, 2f, NavMesh.AllAreas))
        {
            return false;
        }

        if (!NavMesh.SamplePosition(targetPosition, out NavMeshHit end, 3f, NavMesh.AllAreas))
        {
            return false;
        }

        return NavMesh.CalculatePath(start.position, end.position, NavMesh.AllAreas, path) && path.status != NavMeshPathStatus.PathInvalid && path.corners.Length > 0;
    }

    public void Knockback(Vector3 launchVelocity)
    {
        body.linearVelocity = launchVelocity;
        stunTimer = knockbackStunTime;
    }

    private float CurrentSpeed(PlayerMotor target)
    {
        float playerSpeed = target != null ? target.RunSpeed : fallbackPlayerSpeed;
        bool alert = MissionState.Instance != null && MissionState.Instance.PartCollected;
        return playerSpeed * (alert ? alertSpeedFraction : normalSpeedFraction);
    }

    private PlayerMotor FindClosestPlayer()
    {
        PlayerMotor closest = null;
        float closestDistance = float.MaxValue;

        foreach (PlayerMotor player in PlayerMotor.All)
        {
            float distance = (player.transform.position - transform.position).sqrMagnitude;
            if (distance < closestDistance)
            {
                closestDistance = distance;
                closest = player;
            }
        }

        return closest;
    }
}
