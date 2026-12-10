using UnityEngine;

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

    private Rigidbody body;
    private float stunTimer;

    public bool IsStunned => stunTimer > 0f;

    private void Awake()
    {
        body = GetComponent<Rigidbody>();
        body.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;
        body.interpolation = RigidbodyInterpolation.Interpolate;
        body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;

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
        if (target == null)
        {
            body.linearVelocity = new Vector3(0f, velocity.y, 0f);
            return;
        }

        Vector3 toTarget = target.transform.position - transform.position;
        toTarget.y = 0f;
        float distance = toTarget.magnitude;
        Vector3 direction = distance > 0.001f ? toTarget / distance : transform.forward;

        Vector3 desired = Vector3.zero;
        if (distance > stopDistance)
        {
            desired = direction * CurrentSpeed(target);
        }

        body.linearVelocity = new Vector3(desired.x, velocity.y, desired.z);

        Quaternion facing = Quaternion.LookRotation(direction, Vector3.up);
        body.MoveRotation(Quaternion.RotateTowards(body.rotation, facing, turnSpeed * deltaTime));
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
