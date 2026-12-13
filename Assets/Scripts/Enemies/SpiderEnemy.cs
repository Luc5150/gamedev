using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;

public class SpiderEnemy : NetworkBehaviour, IEnemyGoal
{
    private enum Mode
    {
        Guard,
        Scavenge,
        Return,
        Stare,
        Rush,
        Carry,
        Rest,
        Roam
    }

    public const float DenRadius = 9f;
    public const float LeashRadius = 30f;

    private static readonly List<SpiderEnemy> all = new List<SpiderEnemy>();

    [SerializeField] private float outsideSight = 26f;

    private EnemyChaser chaser;
    private EnemyHealth health;
    private Mode mode = Mode.Guard;
    private PlayerMotor victim;
    private PlayerCarry victimCarry;
    private Vector3 den;
    private Vector3 guardPoint;
    private float timer;
    private float scavengeTimer;
    private float roamTimer;
    private Vector3 roamPoint;
    private float kidnapCooldown = 12f;
    private float senseTimer;
    private int carriedItem = -1;
    private LootItem targetItem;
    private readonly List<Vector3> trail = new List<Vector3>();
    private Transform visual;
    private Vector3 lastPosition;
    private float walkCycle;
    private GameObject denVisual;
    private readonly NetworkVariable<bool> onCeiling = new NetworkVariable<bool>(false);
    private float lift;
    private float ceilingCheck;
    private float ceilingY = float.NaN;
    private CapsuleCollider capsule;
    private Vector3 capsuleCenter;

    public static IReadOnlyList<SpiderEnemy> All => all;

    private void Awake()
    {
        chaser = GetComponent<EnemyChaser>();
        health = GetComponent<EnemyHealth>();
        visual = transform.Find("Body");
        capsule = GetComponent<CapsuleCollider>();
        if (capsule != null)
        {
            capsuleCenter = capsule.center;
        }
        if (chaser != null)
        {
            chaser.GoalOverride = this;
        }

        EnemyContactDamage contact = GetComponent<EnemyContactDamage>();
        if (contact != null)
        {
            contact.Suppressed = true;
        }
    }

    public override void OnNetworkSpawn()
    {
        all.Add(this);
        den = transform.position;
        guardPoint = den;
        lastPosition = transform.position;
        scavengeTimer = Random.Range(25f, 50f);
        roamTimer = Random.Range(10f, 25f);
        BuildDen();
        if (IsServer && health != null)
        {
            health.Hurt += OnHurt;
        }
    }

    public override void OnNetworkDespawn()
    {
        all.Remove(this);
        if (health != null)
        {
            health.Hurt -= OnHurt;
        }

        if (denVisual != null)
        {
            Destroy(denVisual);
        }
    }

    private void BuildDen()
    {
        denVisual = new GameObject("SpiderDen");
        denVisual.transform.position = den;
        Material silk = RuntimeMaterials.Lit(new Color(0.88f, 0.88f, 0.84f), "Hazard_Web");
        Material glow = RuntimeMaterials.Glow(new Color(0.7f, 0.9f, 0.75f), "Hazard_WebGlow", 0.8f);
        System.Random random = new System.Random(Mathf.RoundToInt(den.x * 31f + den.z * 17f));
        for (int i = 0; i < 7; i++)
        {
            float angle = (float)random.NextDouble() * Mathf.PI * 2f;
            float distance = 2f + (float)random.NextDouble() * (DenRadius - 2f);
            Vector3 point = den + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * distance;
            GameObject blob = Prims.Ball(denVisual.transform, "WebMat", Vector3.zero, new Vector3(2.2f, 0.08f, 1.6f), silk);
            blob.transform.position = point + Vector3.up * 0.05f;
            blob.transform.rotation = Quaternion.Euler(0f, (float)random.NextDouble() * 360f, 0f);
            GameObject strand = Prims.Box(denVisual.transform, "WebStrand", Vector3.zero, new Vector3(0.04f, 7f, 0.04f), glow);
            strand.transform.position = point + Vector3.up * 3.5f;
            strand.transform.rotation = Quaternion.Euler((float)random.NextDouble() * 30f - 15f, 0f, (float)random.NextDouble() * 30f - 15f);
        }

        Prims.SetLayers(denVisual.transform, FacilityGenerator.CaveLightLayer);
    }

    private void Update()
    {
        Vector3 moved = transform.position - lastPosition;
        lastPosition = transform.position;
        walkCycle += moved.magnitude * 3f;
        UpdateCeiling();
        if (visual != null)
        {
            float flip = Mathf.Clamp01(lift / 2.5f);
            visual.localPosition = new Vector3(0f, 0.9f + lift + Mathf.Abs(Mathf.Sin(walkCycle)) * 0.08f * (1f - flip * 2f), 0f);
            visual.localRotation = Quaternion.Euler(0f, 0f, 180f * flip);
        }

        if (capsule != null)
        {
            capsule.center = capsuleCenter + Vector3.up * lift;
        }

        if (moved.sqrMagnitude > 0.04f && Random.value < 0.08f)
        {
            SynthSounds.PlayMonsterAt("chitter", transform.position, 0.5f, Random.Range(1.3f, 1.8f), 24f);
        }
    }

    private void UpdateCeiling()
    {
        if (IsServer && IsSpawned)
        {
            bool wantUp = mode == Mode.Roam || mode == Mode.Return || mode == Mode.Scavenge;
            if (onCeiling.Value != wantUp)
            {
                onCeiling.Value = wantUp;
            }
        }

        ceilingCheck -= Time.deltaTime;
        if (ceilingCheck <= 0f)
        {
            ceilingCheck = 0.25f;
            Vector3 from = transform.position + Vector3.up * 1.2f;
            ceilingY = float.NaN;
            float nearest = float.MaxValue;
            foreach (RaycastHit hit in Physics.RaycastAll(from, Vector3.up, 11f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                if (hit.collider.transform.IsChildOf(transform) || hit.collider.GetComponentInParent<PlayerHealth>() != null || hit.collider.attachedRigidbody != null)
                {
                    continue;
                }

                if (hit.distance < nearest)
                {
                    nearest = hit.distance;
                    ceilingY = hit.point.y;
                }
            }
        }

        float wanted = onCeiling.Value && !float.IsNaN(ceilingY) && (health == null || !health.IsDead) ? Mathf.Max(0f, ceilingY - transform.position.y - 1.8f) : 0f;
        lift = Mathf.MoveTowards(lift, wanted, (wanted > lift ? 7f : 14f) * Time.deltaTime);
    }

    private void OnHurt()
    {
        if (mode == Mode.Carry || mode == Mode.Rush)
        {
            DropVictim(true);
            mode = Mode.Return;
            kidnapCooldown = 20f;
        }
    }

    private void DropVictim(bool knock)
    {
        if (victimCarry != null && victimCarry.TetherKind == PlayerCarry.TetherSpider)
        {
            victimCarry.ServerRelease(Vector3.up * 4f + transform.forward * 2f, knock);
        }

        victim = null;
        victimCarry = null;
    }

    private void DropItem()
    {
        if (carriedItem >= 0 && ItemNet.Instance != null)
        {
            ItemNet.Instance.ServerCreatureDrop(carriedItem, transform.position + Vector3.up * 0.8f);
        }

        carriedItem = -1;
    }

    private bool InDen(Vector3 position)
    {
        Vector3 offset = position - den;
        return new Vector2(offset.x, offset.z).magnitude < DenRadius && Mathf.Abs(offset.y) < 6f;
    }

    public void DevAttack(PlayerMotor player)
    {
        if (!IsServer || player == null)
        {
            return;
        }

        PlayerCarry carry = player.GetComponent<PlayerCarry>();
        if (carry == null || carry.IsTethered)
        {
            return;
        }

        if (Vector3.Distance(player.transform.position, transform.position) > 30f)
        {
            Vector3 offset = Random.insideUnitSphere * 18f;
            offset.y = 0f;
            if (NavMesh.SamplePosition(player.transform.position + offset, out NavMeshHit hit, 8f, NavMesh.AllAreas))
            {
                chaser.ResetAfterRespawn(hit.position, Quaternion.LookRotation(player.transform.position - hit.position));
            }
        }

        DropItem();
        victim = player;
        victimCarry = carry;
        mode = Mode.Stare;
        timer = 0.4f;
        StareRpc();
    }

    public bool TryGetGoal(out Vector3 goal, out float speed)
    {
        goal = transform.position;
        speed = 0f;
        if (health != null && health.IsDead)
        {
            if (victim != null)
            {
                DropVictim(false);
            }

            carriedItem = -1;
            mode = Mode.Guard;
            return false;
        }

        float deltaTime = Time.deltaTime;
        float runSpeed = victim != null ? victim.RunSpeed : DevSettings.WalkSpeed;
        float sprint = victim != null ? victim.SprintSpeed : DevSettings.SprintSpeed;
        float baseSpeed = DevSettings.SprintSpeed * 1.05f;
        timer -= deltaTime;
        kidnapCooldown -= deltaTime;
        senseTimer -= deltaTime;
        bool sense = senseTimer <= 0f;
        if (sense)
        {
            senseTimer = 0.25f;
        }

        switch (mode)
        {
            case Mode.Guard:
            case Mode.Rest:
                if (sense && kidnapCooldown <= 0f && LookForPrey(true))
                {
                    return false;
                }

                scavengeTimer -= deltaTime;
                if (mode == Mode.Guard && scavengeTimer <= 0f && ItemNet.Instance != null)
                {
                    scavengeTimer = Random.Range(40f, 70f);
                    targetItem = ItemNet.Instance.ServerFindLooseLoot(den, LeashRadius - 5f);
                    if (targetItem != null && !InDen(targetItem.transform.position))
                    {
                        mode = Mode.Scavenge;
                        timer = 30f;
                        return false;
                    }
                }

                roamTimer -= deltaTime;
                if (mode == Mode.Guard && roamTimer <= 0f)
                {
                    roamTimer = Random.Range(20f, 40f);
                    if (EnemyRoam.TryPick(den, 12f, out roamPoint, LeashRadius - 5f) && Vector3.Distance(roamPoint, den) < LeashRadius)
                    {
                        mode = Mode.Roam;
                        timer = 35f;
                        return false;
                    }
                }

                if (timer <= 0f || Vector3.Distance(transform.position, guardPoint) < 1.2f)
                {
                    timer = Random.Range(4f, 9f);
                    if (mode == Mode.Rest)
                    {
                        mode = Mode.Guard;
                    }

                    Vector2 offset = Random.insideUnitCircle * (DenRadius - 2f);
                    guardPoint = NavMesh.SamplePosition(den + new Vector3(offset.x, 0f, offset.y), out NavMeshHit spot, 3f, NavMesh.AllAreas) ? spot.position : den;
                }

                goal = guardPoint;
                speed = 2f;
                return true;
            case Mode.Roam:
                if (sense && kidnapCooldown <= 0f && LookForPrey(false))
                {
                    return false;
                }

                if (timer <= 0f || Vector3.Distance(transform.position, roamPoint) < 3f)
                {
                    mode = Mode.Return;
                    return false;
                }

                goal = roamPoint;
                speed = baseSpeed;
                return true;
            case Mode.Scavenge:
                if (sense && kidnapCooldown <= 0f && LookForPrey(false))
                {
                    return false;
                }

                if (targetItem == null || targetItem.IsHeld || targetItem.Stowed || timer <= 0f)
                {
                    targetItem = null;
                    mode = Mode.Return;
                    return false;
                }

                if (Vector3.Distance(transform.position, targetItem.transform.position) < 2.2f)
                {
                    carriedItem = targetItem.Id;
                    ItemNet.Instance.ServerCreatureTake(carriedItem, NetworkObject);
                    targetItem = null;
                    mode = Mode.Return;
                    return false;
                }

                goal = targetItem.transform.position;
                speed = baseSpeed;
                return true;
            case Mode.Return:
                if (sense && kidnapCooldown <= 0f && LookForPrey(false))
                {
                    return false;
                }

                if (InDen(transform.position) && Vector3.Distance(transform.position, den) < DenRadius * 0.5f)
                {
                    DropItem();
                    mode = Mode.Guard;
                    timer = 0f;
                    return false;
                }

                goal = den;
                speed = baseSpeed;
                return true;
            case Mode.Stare:
                if (victim == null || !Stealth.Visible(victim))
                {
                    victim = null;
                    mode = Mode.Return;
                    return false;
                }

                Face(victim.transform.position);
                if (timer <= 0f)
                {
                    mode = Mode.Rush;
                    timer = 10f;
                    SynthSounds.PlayMonsterAt("chitter", transform.position, 1f, 0.8f, 40f);
                    RushRpc();
                }

                return false;
            case Mode.Rush:
                if (victim == null || victimCarry == null || !Stealth.Visible(victim) || victimCarry.IsTethered || timer <= 0f || Vector3.Distance(transform.position, den) > LeashRadius)
                {
                    victim = null;
                    mode = Mode.Return;
                    kidnapCooldown = 6f;
                    return false;
                }

                if (Vector3.Distance(victim.transform.position, transform.position) < 2.3f)
                {
                    Grab();
                    goal = den;
                    speed = runSpeed * 1.3f;
                    return true;
                }

                goal = victim.transform.position;
                speed = sprint * 1.1f;
                return true;
            case Mode.Carry:
                if (victimCarry == null || victimCarry.TetherKind != PlayerCarry.TetherSpider)
                {
                    victim = null;
                    victimCarry = null;
                    mode = Mode.Return;
                    kidnapCooldown = 15f;
                    return false;
                }

                if (trail.Count == 0 || Vector3.Distance(trail[trail.Count - 1], transform.position) > 2.5f)
                {
                    if (trail.Count < 80)
                    {
                        trail.Add(transform.position + Vector3.up * 0.25f);
                    }
                }

                if (Vector3.Distance(transform.position, den) < 3f || timer <= 0f)
                {
                    WebVictim();
                    mode = Mode.Rest;
                    timer = 3f;
                    kidnapCooldown = 30f;
                    return false;
                }

                goal = den;
                speed = runSpeed * 1.3f;
                return true;
        }

        return false;
    }

    private void Face(Vector3 point)
    {
        Vector3 look = point - transform.position;
        look.y = 0f;
        if (look.sqrMagnitude > 0.01f)
        {
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(look), 600f * Time.deltaTime);
        }
    }

    private bool LookForPrey(bool denOnly)
    {
        float perception = Stealth.Perception(transform.position);
        Vector3 eye = transform.position + Vector3.up * 1.2f;
        foreach (PlayerMotor player in PlayerMotor.All)
        {
            if (!Stealth.Visible(player))
            {
                continue;
            }

            if (denOnly && !InDen(player.transform.position))
            {
                continue;
            }

            float distance = Vector3.Distance(player.transform.position, transform.position);
            if (!denOnly && distance > outsideSight * perception)
            {
                continue;
            }

            PlayerCarry carry = player.GetComponent<PlayerCarry>();
            if (carry == null || carry.IsTethered || carry.IsCarryingPlayer)
            {
                continue;
            }

            bool seen = distance < 3f || Stealth.CanSee(eye, transform.forward, denOnly ? 170f : 85f, player, Mathf.Max(perception, denOnly ? 3f : 1f), transform);
            if (!seen)
            {
                continue;
            }

            DropItem();
            victim = player;
            victimCarry = carry;
            mode = Mode.Stare;
            timer = denOnly ? 0.3f : 0.5f;
            StareRpc();
            return true;
        }

        return false;
    }

    private void Grab()
    {
        mode = Mode.Carry;
        timer = 25f;
        trail.Clear();
        trail.Add(victim.transform.position + Vector3.up * 0.25f);
        victimCarry.ServerTether(NetworkObject, new Vector3(0f, 1.1f, -0.2f), PlayerCarry.TetherSpider);
        Stealth.MakeNoise(transform.position, 25f);
        GrabRpc();
    }

    private void WebVictim()
    {
        if (victimCarry == null || HazardNet.Instance == null)
        {
            DropVictim(false);
            return;
        }

        Vector3 origin = transform.position + Vector3.up * 1.5f;
        Vector3 bestPoint = transform.position + Vector3.up * 0.3f;
        Vector3 bestNormal = -transform.forward;
        float bestDistance = 12f;
        for (int i = 0; i < 16; i++)
        {
            Vector3 direction = Quaternion.Euler(0f, i * 22.5f, 0f) * Vector3.forward;
            if (Physics.Raycast(origin, direction, out RaycastHit hit, 12f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) && Mathf.Abs(hit.normal.y) < 0.5f && hit.collider.GetComponentInParent<PlayerMotor>() == null && hit.collider.GetComponentInParent<EnemyHealth>() == null && hit.collider.attachedRigidbody == null && hit.distance < bestDistance)
            {
                bestDistance = hit.distance;
                bestNormal = new Vector3(hit.normal.x, 0f, hit.normal.z).normalized;
                bestPoint = hit.point + Vector3.down * 1.2f;
            }
        }

        trail.Add(bestPoint + bestNormal * 0.7f + Vector3.up * 1f);
        HazardNet.Instance.ServerWebPlayer(victimCarry, bestPoint, bestNormal, trail.ToArray());
        victim = null;
        victimCarry = null;
    }

    [Rpc(SendTo.Everyone)]
    private void StareRpc()
    {
        SynthSounds.PlayMonsterAt("notice", transform.position + Vector3.up, 0.9f, 1.3f, 35f);
    }

    [Rpc(SendTo.Everyone)]
    private void RushRpc()
    {
        SynthSounds.PlayMonsterAt("chitter", transform.position + Vector3.up, 1f, 1.9f, 45f);
    }

    [Rpc(SendTo.Everyone)]
    private void GrabRpc()
    {
        SynthSounds.PlayMonsterAt("chitter", transform.position + Vector3.up, 1f, 0.7f, 50f);
        SynthSounds.PlayMonsterAt("whoosh", transform.position + Vector3.up, 0.8f, 1.2f, 30f);
    }
}
