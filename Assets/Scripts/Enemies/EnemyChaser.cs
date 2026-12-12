using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEngine;
using UnityEngine.AI;

[RequireComponent(typeof(Rigidbody))]
public class EnemyChaser : NetworkBehaviour
{
    [SerializeField] private float normalSpeedFraction = 0.5f;
    [SerializeField] private float alertSpeedFraction = 1f;
    [SerializeField] private float huntFraction = 0.95f;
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

    public const byte StateWander = 0;
    public const byte StateInvestigate = 1;
    public const byte StateNotice = 2;
    public const byte StateChase = 3;
    public const byte StateSearch = 4;

    [SerializeField] private float viewHalfAngle = 60f;
    [SerializeField] private float hearing = 1f;
    [SerializeField] private float stareTime = 0.9f;
    [SerializeField] private float wanderRadius = 14f;
    [SerializeField] private string idleSound = "growl";
    [SerializeField] private float idlePitch = 1f;

    private readonly NetworkVariable<byte> aiState = new NetworkVariable<byte>(StateWander);
    private PlayerMotor target;
    private Vector3 home;
    private Vector3 interestPoint;
    private float stateTimer;
    private float senseTimer;
    private float lostSightTimer;
    private float lastHeardCheck;
    private float idleSoundTimer;
    private bool homeSet;
    private int localHops;
    private bool roamingLeg;

    public bool Roams { get; set; } = true;

    public byte State => aiState.Value;
    public PlayerMotor Target => target;
    public bool Chasing => aiState.Value == StateChase;
    public bool Paused { get; set; }
    public float SpeedScale { get; set; } = 1f;
    public float AttackSlow { get; set; } = 1f;
    public const byte CueWake = 0;
    public const byte CueWindUp = 1;
    public string IdleSound { get => idleSound; set => idleSound = value; }
    public float IdlePitch { get => idlePitch; set => idlePitch = value; }

    public void ConfigureSenses(float halfAngle, float hearingScale, float stare)
    {
        viewHalfAngle = halfAngle;
        hearing = hearingScale;
        stareTime = stare;
    }

    public bool IsStunned => stunTimer > 0f;
    public bool Scripted => scripted;
    public Rigidbody Body => body;
    private bool scripted;

    public void BeginScripted()
    {
        if (!IsServer)
        {
            return;
        }

        scripted = true;
        stunTimer = 0f;
        if (agent != null)
        {
            agent.enabled = false;
        }

        body.isKinematic = true;
        body.interpolation = RigidbodyInterpolation.None;
    }

    public void EndScripted()
    {
        if (!IsServer || !scripted)
        {
            return;
        }

        scripted = false;
        if (useAgent)
        {
            EnterAgentMode();
        }
        else
        {
            body.isKinematic = false;
        }
    }
    public IEnemyGoal GoalOverride { get; set; }

    public void SetHuntFraction(float fraction)
    {
        huntFraction = fraction;
    }

    [Rpc(SendTo.Everyone)]
    public void CueRpc(byte cue)
    {
        if (cue == CueWake)
        {
            SynthSounds.PlayMonsterAt("rumble", transform.position, 0.7f, 0.6f, 90f);
            SynthSounds.PlayMonsterAt(idleSound, transform.position, 0.8f, idlePitch * 0.8f, 70f);
            return;
        }

        SynthSounds.PlayMonsterAt(idleSound, transform.position, 1f, idlePitch * 1.35f, 30f);
    }

    public void SetSpeedFractions(float normal, float alert)
    {
        normalSpeedFraction = normal;
        alertSpeedFraction = alert;
    }

    private void Awake()
    {
        body = GetComponent<Rigidbody>();
        health = GetComponent<EnemyHealth>();
        if (GetComponent<EnemyWalkAnim>() == null)
        {
            gameObject.AddComponent<EnemyWalkAnim>();
        }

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
        aiState.OnValueChanged += OnStateChanged;
        idleSoundTimer = Random.Range(3f, 9f);
        if (!IsServer)
        {
            body.isKinematic = true;
            body.interpolation = RigidbodyInterpolation.None;
        }
    }

    public override void OnNetworkDespawn()
    {
        aiState.OnValueChanged -= OnStateChanged;
    }

    private void OnStateChanged(byte previous, byte current)
    {
        if (!IsAlive)
        {
            return;
        }

        if (current == StateNotice)
        {
            SynthSounds.PlayMonsterAt("notice", transform.position + Vector3.up * 1.5f, 0.8f, Random.Range(0.9f, 1.1f) * idlePitch, 30f);
        }
        else if (current == StateChase && previous != StateChase)
        {
            SynthSounds.PlayMonsterAt(idleSound, transform.position + Vector3.up * 1.5f, 0.9f, 1.15f * idlePitch, 35f);
        }
    }

    private void PlayIdleSounds()
    {
        idleSoundTimer -= Time.deltaTime;
        if (idleSoundTimer > 0f)
        {
            return;
        }

        idleSoundTimer = Random.Range(5f, 11f);
        if (IsAlive && !string.IsNullOrEmpty(idleSound))
        {
            SynthSounds.PlayMonsterAt(idleSound, transform.position + Vector3.up * 1.4f, aiState.Value == StateChase ? 0.6f : 0.3f, Random.Range(0.85f, 1.1f) * idlePitch, 24f);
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

        agent.radius = 0.5f;
        agent.height = 2f;
        agent.baseOffset = 0f;
        agent.acceleration = agentAcceleration;
        agent.angularSpeed = turnSpeed;
        agent.stoppingDistance = stopDistance;
        agent.autoBraking = false;
        agent.obstacleAvoidanceType = ObstacleAvoidanceType.LowQualityObstacleAvoidance;
        agent.Warp(hit.position);
        useAgent = true;
        EnterAgentMode();
    }

    private void Update()
    {
        if (IsSpawned)
        {
            PlayIdleSounds();
        }

        if (!IsServer || !IsAlive || scripted || !useAgent || stunTimer > 0f || !agent.enabled || !agent.isOnNavMesh)
        {
            return;
        }

        if (Paused)
        {
            agent.isStopped = true;
            agent.velocity = Vector3.zero;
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
            agent.speed = goalSpeed * AttackSlow;
            repathTimer -= Time.deltaTime;
            if (repathTimer <= 0f)
            {
                repathTimer = repathInterval;
                agent.SetDestination(goal);
            }

            return;
        }

        Think(Time.deltaTime);
    }

    private void SetState(byte state, float timer)
    {
        stateTimer = timer;
        if (aiState.Value != state)
        {
            aiState.Value = state;
            repathTimer = 0f;
        }
    }

    private void GoTo(Vector3 point, float speed)
    {
        agent.updateRotation = true;
        agent.isStopped = false;
        agent.speed = speed * SpeedScale * AttackSlow;
        repathTimer -= Time.deltaTime;
        if (repathTimer <= 0f)
        {
            repathTimer = repathInterval;
            agent.SetDestination(point);
        }
    }

    private void HoldStill(Vector3 lookAt)
    {
        agent.isStopped = true;
        agent.velocity = Vector3.zero;
        agent.updateRotation = false;
        Vector3 look = lookAt - transform.position;
        look.y = 0f;
        if (look.sqrMagnitude > 0.01f)
        {
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(look), 420f * Time.deltaTime);
        }
    }

    public void Alert(PlayerMotor player)
    {
        if (!IsServer || player == null || aiState.Value == StateChase)
        {
            return;
        }

        target = player;
        SetState(StateNotice, stareTime * 0.6f);
    }

    public void Investigate(Vector3 point)
    {
        if (!IsServer || aiState.Value == StateChase || aiState.Value == StateNotice)
        {
            return;
        }

        interestPoint = point;
        SetState(StateInvestigate, 12f);
    }

    private PlayerMotor LookForPlayer(float perception)
    {
        Vector3 eye = transform.position + Vector3.up * 1.6f;
        PlayerMotor best = null;
        float bestDistance = float.MaxValue;
        foreach (PlayerMotor player in PlayerMotor.All)
        {
            if (!Stealth.Visible(player))
            {
                continue;
            }

            float distance = Vector3.Distance(player.transform.position, transform.position);
            bool touching = distance < 2.2f;
            if ((touching || Stealth.CanSee(eye, transform.forward, viewHalfAngle, player, perception, transform)) && distance < bestDistance)
            {
                best = player;
                bestDistance = distance;
            }
        }

        return best;
    }

    private void Think(float deltaTime)
    {
        if (!homeSet)
        {
            homeSet = true;
            home = transform.position;
        }

        float perception = Stealth.Perception(transform.position);
        stateTimer -= deltaTime;
        senseTimer -= deltaTime;
        PlayerMotor seen = null;
        bool sensed = senseTimer <= 0f;
        if (sensed)
        {
            senseTimer = 0.2f;
            seen = LookForPlayer(perception);
        }

        byte state = aiState.Value;
        if (state != StateChase && state != StateNotice && sensed)
        {
            if (seen != null)
            {
                target = seen;
                SetState(StateNotice, stareTime / Mathf.Max(0.5f, perception));
                state = StateNotice;
            }
            else if (Stealth.TryGetDistraction(transform.position, 20f * perception, out Vector3 lure))
            {
                interestPoint = lure;
                SetState(StateInvestigate, 12f);
                state = StateInvestigate;
            }
            else if (Stealth.TryHear(transform.position, hearing * perception, Time.time - lastHeardCheck + 0.05f, out Vector3 heard, out _))
            {
                interestPoint = heard;
                SetState(StateInvestigate, 12f);
                state = StateInvestigate;
            }
        }

        if (sensed)
        {
            lastHeardCheck = Time.time;
        }

        switch (state)
        {
            case StateNotice:
                if (target == null || !Stealth.Visible(target))
                {
                    SetState(StateWander, 2f);
                    break;
                }

                HoldStill(target.transform.position);
                if (stateTimer <= 0f)
                {
                    bool stillThere = LookForPlayer(perception) == target || Vector3.Distance(target.transform.position, transform.position) < 9f * perception;
                    if (stillThere)
                    {
                        lostSightTimer = 0f;
                        SetState(StateChase, 0f);
                    }
                    else
                    {
                        interestPoint = target.transform.position;
                        SetState(StateInvestigate, 10f);
                    }
                }

                break;
            case StateChase:
                if (target == null || !Stealth.Visible(target))
                {
                    target = null;
                    SetState(StateSearch, 5f);
                    break;
                }

                if (sensed)
                {
                    if (seen == target)
                    {
                        lostSightTimer = 0f;
                        interestPoint = target.transform.position;
                    }
                    else if (seen != null && Vector3.Distance(seen.transform.position, transform.position) < Vector3.Distance(target.transform.position, transform.position) - 4f)
                    {
                        target = seen;
                        lostSightTimer = 0f;
                    }
                    else
                    {
                        lostSightTimer += 0.2f;
                    }

                    if (Stealth.TryGetDistraction(transform.position, 14f, out Vector3 decoy) && Random.value < 0.15f)
                    {
                        interestPoint = decoy;
                        SetState(StateInvestigate, 10f);
                        break;
                    }
                }

                if (lostSightTimer > 3.5f / Mathf.Max(0.6f, perception))
                {
                    interestPoint = target.transform.position;
                    target = null;
                    SetState(StateSearch, 6f);
                    break;
                }

                GoTo(lostSightTimer > 0.4f ? interestPoint : target.transform.position, CurrentSpeed(target));
                break;
            case StateInvestigate:
            case StateSearch:
                if (Vector3.Distance(transform.position, interestPoint) < 2.5f)
                {
                    HoldStill(interestPoint + transform.right * Mathf.Sin(Time.time * 1.3f) * 4f + transform.forward);
                    if (stateTimer > 3f)
                    {
                        stateTimer = 3f;
                    }
                }
                else
                {
                    GoTo(interestPoint, CurrentSpeed(null) * (state == StateSearch ? 0.85f : 0.65f));
                }

                if (stateTimer <= 0f)
                {
                    SetState(StateWander, Random.Range(2f, 5f));
                }

                break;
            default:
                if (stateTimer <= 0f || (agent.hasPath && !agent.pathPending && agent.remainingDistance < 1.6f))
                {
                    localHops--;
                    if (Roams && localHops <= 0 && EnemyRoam.TryPick(transform.position, 30f, out Vector3 far))
                    {
                        interestPoint = far;
                        home = far;
                        localHops = Random.Range(1, 3);
                        stateTimer = 45f;
                        roamingLeg = true;
                        repathTimer = 0f;
                    }
                    else
                    {
                        roamingLeg = false;
                        stateTimer = Random.Range(4f, 9f);
                        Vector2 offset = Random.insideUnitCircle * wanderRadius;
                        if (NavMesh.SamplePosition(home + new Vector3(offset.x, 0f, offset.y), out NavMeshHit spot, 4f, NavMesh.AllAreas))
                        {
                            interestPoint = spot.position;
                            repathTimer = 0f;
                        }
                    }
                }

                if (interestPoint == Vector3.zero)
                {
                    interestPoint = home;
                }

                GoTo(interestPoint, CurrentSpeed(null) * (roamingLeg ? 0.55f : 0.4f));
                break;
        }
    }

    private void FixedUpdate()
    {
        if (!IsServer || !IsAlive || scripted)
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

        PlayerMotor fallbackTarget = target != null ? target : FindClosestPlayer();
        if (fallbackTarget != null && !Paused && Vector3.Distance(fallbackTarget.transform.position, transform.position) < 20f)
        {
            MoveTowards(fallbackTarget.transform.position, CurrentSpeed(fallbackTarget) * SpeedScale * AttackSlow, velocity);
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
        if (!IsServer || !IsAlive || scripted)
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
        target = null;
        scripted = false;
        Paused = false;
        AttackSlow = 1f;
        if (IsServer)
        {
            aiState.Value = StateWander;
        }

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
        if (target != null)
        {
            return target.SprintSpeed * huntFraction;
        }

        bool alert = MissionState.Instance != null && MissionState.Instance.PartCollected;
        return DevSettings.WalkSpeed * 1.23f * (alert ? alertSpeedFraction : normalSpeedFraction);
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
            if (player.IsDown || player.IsGhost)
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
