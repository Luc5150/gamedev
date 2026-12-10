using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEngine;
using UnityEngine.AI;

[RequireComponent(typeof(Rigidbody))]
public class EnemyChaser : NetworkBehaviour
{
    [SerializeField] private float normalSpeedFraction = 0.5f;
    [SerializeField] private float alertSpeedFraction = 1f;
    [SerializeField] private float fallbackPlayerSpeed = 8f;
    [SerializeField] private float stopDistance = 1f;
    [SerializeField] private float turnSpeed = 720f;
    [SerializeField] private float knockbackStunTime = 0.6f;
    [SerializeField] private float knockbackSlowdown = 18f;
    [SerializeField] private float repathInterval = 0.2f;
    [SerializeField] private float agentAcceleration = 60f;
    [SerializeField] private float navMeshSearchDistance = 3f;

    private Rigidbody body;
    private NavMeshAgent agent;
    private EnemyHealth health;
    private NetworkTransform networkTransform;
    private float stunTimer;
    private float repathTimer;
    private bool useAgent;

    public bool IsStunned => stunTimer > 0f;
    public IEnemyGoal GoalOverride { get; set; }

    public void SetSpeedFractions(float normal, float alert)
    {
        normalSpeedFraction = normal;
        alertSpeedFraction = alert;
    }

    private void Awake()
    {
        body = GetComponent<Rigidbody>();
        health = GetComponent<EnemyHealth>();
        networkTransform = GetComponent<NetworkTransform>();
        body.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;
        body.interpolation = RigidbodyInterpolation.Interpolate;
        body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;

        PhysicsMaterial slippery = new PhysicsMaterial("EnemySlippery");
        slippery.dynamicFriction = 0f;
        slippery.staticFriction = 0f;
        slippery.frictionCombine = PhysicsMaterialCombine.Minimum;
        foreach (Collider enemyCollider in GetComponentsInChildren<Collider>())
        {
            enemyCollider.sharedMaterial = slippery;
        }
    }

    public override void OnNetworkSpawn()
    {
        if (!IsServer)
        {
            body.isKinematic = true;
            body.interpolation = RigidbodyInterpolation.None;
        }
    }

    private bool IsAlive => health == null || !health.IsDead;

    private void Start()
    {
        if (!Net.IsServer)
        {
            return;
        }

        if (!NavMesh.SamplePosition(transform.position, out NavMeshHit hit, navMeshSearchDistance, NavMesh.AllAreas))
        {
            return;
        }

        agent = GetComponent<NavMeshAgent>();
        if (agent == null)
        {
            agent = gameObject.AddComponent<NavMeshAgent>();
        }

        agent.radius = 0.55f;
        agent.avoidancePriority = Random.Range(30, 70);
        agent.height = 2f;
        agent.baseOffset = 0f;
        agent.acceleration = agentAcceleration;
        agent.angularSpeed = turnSpeed;
        agent.stoppingDistance = stopDistance;
        agent.autoBraking = false;
        agent.obstacleAvoidanceType = ObstacleAvoidanceType.HighQualityObstacleAvoidance;
        agent.Warp(hit.position);
        useAgent = true;
        EnterAgentMode();
    }

    private void Update()
    {
        if (!IsServer || !IsAlive || !useAgent || stunTimer > 0f || !agent.enabled || !agent.isOnNavMesh)
        {
            return;
        }

        if (GoalOverride != null)
        {
            if (!GoalOverride.TryGetGoal(out Vector3 goal, out float goalSpeed))
            {
                agent.isStopped = true;
                agent.velocity = Vector3.zero;
                return;
            }

            agent.isStopped = false;
            agent.speed = goalSpeed;
            repathTimer -= Time.deltaTime;
            if (repathTimer <= 0f)
            {
                repathTimer = repathInterval;
                agent.SetDestination(goal);
            }

            return;
        }

        PlayerMotor target = FindClosestPlayer();
        if (target == null)
        {
            agent.isStopped = true;
            return;
        }

        agent.isStopped = false;
        agent.speed = CurrentSpeed(target);

        repathTimer -= Time.deltaTime;
        if (repathTimer <= 0f)
        {
            repathTimer = repathInterval;
            agent.SetDestination(target.transform.position);
        }
    }

    private void FixedUpdate()
    {
        if (!IsServer || !IsAlive)
        {
            return;
        }

        float deltaTime = Time.fixedDeltaTime;
        Vector3 velocity = body.linearVelocity;
        Vector3 horizontal = new Vector3(velocity.x, 0f, velocity.z);

        if (stunTimer > 0f)
        {
            stunTimer -= deltaTime;
            horizontal = Vector3.MoveTowards(horizontal, Vector3.zero, knockbackSlowdown * deltaTime);
            body.linearVelocity = new Vector3(horizontal.x, velocity.y, horizontal.z);
            if (stunTimer <= 0f && useAgent && Mathf.Abs(velocity.y) > 1f)
            {
                stunTimer = deltaTime;
            }
            else if (stunTimer <= 0f && useAgent)
            {
                EnterAgentMode();
            }

            return;
        }

        if (useAgent)
        {
            return;
        }

        PlayerMotor target = FindClosestPlayer();
        if (target != null)
        {
            MoveTowards(target.transform.position, CurrentSpeed(target), velocity);
            return;
        }

        body.linearVelocity = new Vector3(0f, velocity.y, 0f);
    }

    private void EnterAgentMode()
    {
        body.linearVelocity = Vector3.zero;
        body.angularVelocity = Vector3.zero;
        body.isKinematic = true;
        body.interpolation = RigidbodyInterpolation.None;

        if (NavMesh.SamplePosition(transform.position, out NavMeshHit hit, navMeshSearchDistance, NavMesh.AllAreas))
        {
            agent.enabled = true;
            agent.Warp(hit.position);
            repathTimer = 0f;
            return;
        }

        stunTimer = 0.2f;
        body.isKinematic = false;
        body.interpolation = RigidbodyInterpolation.Interpolate;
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
        body.linearVelocity = new Vector3(desired.x, velocity.y, desired.z);

        Quaternion facing = Quaternion.LookRotation(direction, Vector3.up);
        body.MoveRotation(Quaternion.RotateTowards(body.rotation, facing, turnSpeed * Time.fixedDeltaTime));
    }

    public void Knockback(Vector3 launchVelocity)
    {
        if (!IsServer || !IsAlive)
        {
            return;
        }

        if (useAgent)
        {
            agent.enabled = false;
            body.isKinematic = false;
            body.interpolation = RigidbodyInterpolation.Interpolate;
        }

        body.linearVelocity = launchVelocity;
        stunTimer = knockbackStunTime;
    }

    public void StopForDeath()
    {
        stunTimer = 0f;
        if (agent != null)
        {
            agent.enabled = false;
        }

        if (!body.isKinematic)
        {
            body.linearVelocity = Vector3.zero;
        }

        body.isKinematic = true;
    }

    public void ResetAfterRespawn(Vector3 position, Quaternion rotation)
    {
        stunTimer = 0f;
        repathTimer = 0f;

        if (agent != null)
        {
            agent.enabled = false;
        }

        body.isKinematic = true;
        transform.SetPositionAndRotation(position, rotation);
        if (networkTransform != null && networkTransform.IsSpawned)
        {
            networkTransform.Teleport(position, rotation, transform.localScale);
        }

        if (!useAgent)
        {
            body.isKinematic = false;
            return;
        }

        EnterAgentMode();
    }

    private float CurrentSpeed(PlayerMotor target)
    {
        float playerSpeed = target != null ? target.RunSpeed : fallbackPlayerSpeed;
        bool alert = MissionState.Instance != null && MissionState.Instance.PartCollected;
        return playerSpeed * (alert ? alertSpeedFraction : normalSpeedFraction);
    }

    public void ForceRepath()
    {
        repathTimer = 0f;
    }

    public PlayerMotor FindClosestPlayer()
    {
        PlayerMotor closest = null;
        float closestDistance = float.MaxValue;

        foreach (PlayerMotor player in PlayerMotor.All)
        {
            if (player.IsDown)
            {
                continue;
            }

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
