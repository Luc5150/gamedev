using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;

public class SlimeEnemy : NetworkBehaviour, IEnemyGoal
{
    [SerializeField] private Transform visual;
    [SerializeField] private float gooInterval = 0.3f;
    [SerializeField] private float gooSpacing = 1.8f;
    [SerializeField] private float gooLifetime = 20f;
    [SerializeField] private int maxPuddles = 3;
    [SerializeField] private float smallScale = 0.55f;
    [SerializeField] private float wobbleSpeed = 5f;
    [SerializeField] private float wobbleAmount = 0.08f;
    [SerializeField] private float patrolSpeed = 2.8f;
    [SerializeField] private float alertPatrolSpeed = 4.5f;
    [SerializeField] private float waypointReach = 3f;
    [SerializeField] private float stuckTime = 2.5f;

    private readonly NetworkVariable<bool> isSmall = new NetworkVariable<bool>(false);
    private EnemyHealth health;
    private float gooTimer;
    private Vector3 lastGoo = Vector3.one * 99999f;
    private readonly Queue<SlimeGoo> puddles = new Queue<SlimeGoo>();
    private Vector3 visualBaseScale;
    private Vector3 visualBasePosition;
    private List<Vector3> patrol;
    private int patrolIndex;
    private float stuckTimer;
    private Vector3 stuckCheckPosition;

    public bool IsSmall => isSmall.Value;

    private void Awake()
    {
        health = GetComponent<EnemyHealth>();
        patrolSpeed = Mathf.Max(patrolSpeed, 4.6f);
        alertPatrolSpeed = Mathf.Max(alertPatrolSpeed, 6.8f);
        EnemyChaser chaser = GetComponent<EnemyChaser>();
        if (chaser != null)
        {
            chaser.GoalOverride = this;
        }

        if (visual != null)
        {
            visualBaseScale = visual.localScale;
            visualBasePosition = visual.localPosition;
        }
    }

    public void MakeSmall()
    {
        isSmall.Value = true;
    }

    public override void OnNetworkSpawn()
    {
        isSmall.OnValueChanged += OnSizeChanged;
        ApplySize();
        if (IsServer && health != null)
        {
            health.Died += OnDied;
        }
    }

    public override void OnNetworkDespawn()
    {
        isSmall.OnValueChanged -= OnSizeChanged;
        if (health != null)
        {
            health.Died -= OnDied;
        }
    }

    public bool TryGetGoal(out Vector3 goal, out float speed)
    {
        goal = transform.position;
        bool alert = MissionState.Instance != null && MissionState.Instance.PartCollected;
        speed = (alert ? alertPatrolSpeed : patrolSpeed) * (isSmall.Value ? 1.3f : 1f);

        if (patrol == null || patrol.Count == 0)
        {
            patrol = EnemyRoam.Tour(transform.position, 6);
            if (patrol.Count == 0 && FacilityGenerator.Instance != null)
            {
                patrol = FacilityGenerator.Instance.PatrolLoop(transform.position.y);
            }

            if (patrol == null || patrol.Count == 0)
            {
                return false;
            }

            for (int i = 0; i < patrol.Count; i++)
            {
                if (NavMesh.SamplePosition(patrol[i], out NavMeshHit hit, 6f, NavMesh.AllAreas))
                {
                    patrol[i] = hit.position;
                }
            }

            patrolIndex = 0;
            stuckCheckPosition = transform.position;
            stuckTimer = 0f;
        }

        Vector3 offset = patrol[patrolIndex] - transform.position;
        offset.y = 0f;
        stuckTimer += Time.deltaTime;
        if (stuckTimer >= stuckTime)
        {
            bool barelyMoved = (transform.position - stuckCheckPosition).magnitude < 1f;
            stuckTimer = 0f;
            stuckCheckPosition = transform.position;
            if (barelyMoved)
            {
                patrolIndex = (patrolIndex + 1) % patrol.Count;
            }

            if (barelyMoved && patrolIndex == 0)
            {
                patrol = null;
                return false;
            }
        }

        if (offset.magnitude <= waypointReach)
        {
            patrolIndex++;
            if (patrolIndex >= patrol.Count)
            {
                patrol = null;
                return false;
            }
        }

        goal = patrol[patrolIndex];
        return true;
    }

    private int ClosestPoint()
    {
        int best = 0;
        for (int i = 1; i < patrol.Count; i++)
        {
            if ((patrol[i] - transform.position).sqrMagnitude < (patrol[best] - transform.position).sqrMagnitude)
            {
                best = i;
            }
        }

        return best;
    }

    private void OnSizeChanged(bool previous, bool current)
    {
        ApplySize();
    }

    private void ApplySize()
    {
        transform.localScale = Vector3.one * (isSmall.Value ? smallScale : 1f);
    }

    private void Update()
    {
        if (visual != null)
        {
            float wobble = Mathf.Sin(Time.time * wobbleSpeed + NetworkObjectId) * wobbleAmount;
            visual.localScale = new Vector3(visualBaseScale.x * (1f + wobble), visualBaseScale.y * (1f - wobble), visualBaseScale.z * (1f + wobble));
            visual.localPosition = visualBasePosition + Vector3.up * (visualBaseScale.y * -wobble * 0.5f);
        }

        if (!IsServer || !IsSpawned || (health != null && health.IsDead))
        {
            return;
        }

        ServerAbsorb(Time.deltaTime);
        gooTimer -= Time.deltaTime;
        if (gooTimer > 0f)
        {
            return;
        }

        gooTimer = gooInterval;
        Vector3 here = transform.position;
        if ((here - lastGoo).sqrMagnitude < gooSpacing * gooSpacing)
        {
            return;
        }

        lastGoo = here;
        DropGooRpc(here);
    }

    [Rpc(SendTo.Everyone)]
    private void DropGooRpc(Vector3 position)
    {
        puddles.Enqueue(SlimeGoo.Create(position, gooLifetime, null));
        while (puddles.Count > maxPuddles)
        {
            SlimeGoo oldest = puddles.Dequeue();
            if (oldest != null)
            {
                oldest.FadeOut();
            }
        }
    }

    private const float PullRange = 3.6f;
    private const float AbsorbRange = 1.3f;
    private const float DigestSeconds = 2.5f;
    private PlayerCarry absorbed;
    private float pullTimer;
    private float digestTimer;
    private float absorbCooldown;

    private void ServerAbsorb(float deltaTime)
    {
        EnemyContactDamage contact = GetComponent<EnemyContactDamage>();
        if (absorbed != null)
        {
            if (absorbed.TetherKind != PlayerCarry.TetherSlime || absorbed.Motor == null || absorbed.Motor.IsDown)
            {
                if (absorbed.TetherKind == PlayerCarry.TetherSlime)
                {
                    absorbed.ServerRelease(Vector3.up * 3f, false);
                }

                absorbed = null;
                absorbCooldown = 4f;
                if (contact != null)
                {
                    contact.Suppressed = false;
                }

                return;
            }

            digestTimer -= deltaTime;
            if (digestTimer <= 0f)
            {
                digestTimer = DigestSeconds;
                PlayerHealth victim = absorbed.GetComponent<PlayerHealth>();
                if (victim != null)
                {
                    victim.TakeHit(1);
                }

                GurgleRpc();
            }

            return;
        }

        if (absorbCooldown > 0f)
        {
            absorbCooldown -= deltaTime;
            return;
        }

        pullTimer -= deltaTime;
        if (pullTimer > 0f)
        {
            return;
        }

        pullTimer = 0.4f;
        float scale = isSmall.Value ? smallScale : 1f;
        foreach (PlayerHealth player in PlayerHealth.All)
        {
            if (player == null || player.IsDown || player.IsGhost)
            {
                continue;
            }

            PlayerCarry carry = player.GetComponent<PlayerCarry>();
            if (carry == null || carry.IsTethered)
            {
                continue;
            }

            Vector3 offset = transform.position - player.transform.position;
            float height = Mathf.Abs(offset.y);
            offset.y = 0f;
            float distance = offset.magnitude;
            if (distance > PullRange * scale + 0.6f || height > 2f)
            {
                continue;
            }

            if (distance < AbsorbRange * scale + 0.4f && !isSmall.Value)
            {
                absorbed = carry;
                digestTimer = DigestSeconds;
                carry.ServerTether(NetworkObject, new Vector3(0f, 0.1f, 0f), PlayerCarry.TetherSlime);
                if (contact != null)
                {
                    contact.Suppressed = true;
                }

                GurgleRpc();
                return;
            }

            MechBody mech = player.GetComponent<MechBody>();
            if (mech != null && distance > 0.1f)
            {
                mech.ShoveRpc(offset.normalized * 2.2f, false);
            }
        }
    }

    [Rpc(SendTo.Everyone)]
    private void GurgleRpc()
    {
        SynthSounds.PlayMonsterAt("drip", transform.position + Vector3.up, 0.9f, 0.5f, 25f);
        SynthSounds.PlayMonsterAt("growl", transform.position + Vector3.up, 0.4f, 2.2f, 20f);
    }

    private void OnDied()
    {
        if (absorbed != null)
        {
            if (absorbed.TetherKind == PlayerCarry.TetherSlime)
            {
                absorbed.ServerRelease(Vector3.up * 4f, false);
            }

            absorbed = null;
            EnemyContactDamage contact = GetComponent<EnemyContactDamage>();
            if (contact != null)
            {
                contact.Suppressed = false;
            }
        }

        if (isSmall.Value || FacilityGenerator.Instance == null)
        {
            return;
        }

        Vector3 side = transform.right * 1.2f;
        FacilityGenerator.Instance.SpawnSmallSlime(transform.position + side, transform.rotation);
        FacilityGenerator.Instance.SpawnSmallSlime(transform.position - side, transform.rotation);
    }
}
