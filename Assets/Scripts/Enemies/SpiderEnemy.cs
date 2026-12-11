using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;

public class SpiderEnemy : NetworkBehaviour, IEnemyGoal
{
    private enum Mode
    {
        Lurk,
        Stare,
        Rush,
        Carry,
        Flee
    }

    [SerializeField] private float rushFraction = 1.35f;
    [SerializeField] private float carryFraction = 1.1f;
    [SerializeField] private float huntRange = 26f;
    [SerializeField] private float cooldownAfterWeb = 35f;

    private EnemyChaser chaser;
    private EnemyHealth health;
    private Mode mode = Mode.Lurk;
    private PlayerMotor victim;
    private PlayerCarry victimCarry;
    private Vector3 home;
    private Vector3 destination;
    private Vector3 lurkPoint;
    private float timer;
    private float cooldown = 20f;
    private float senseTimer;
    private readonly List<Vector3> trail = new List<Vector3>();
    private Transform visual;
    private Vector3 lastPosition;
    private float walkCycle;

    private void Awake()
    {
        chaser = GetComponent<EnemyChaser>();
        health = GetComponent<EnemyHealth>();
        visual = transform.Find("Body");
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
        home = transform.position;
        lurkPoint = home;
        lastPosition = transform.position;
        if (IsServer && health != null)
        {
            health.Hurt += OnHurt;
        }
    }

    public override void OnNetworkDespawn()
    {
        if (health != null)
        {
            health.Hurt -= OnHurt;
        }
    }

    private void Update()
    {
        Vector3 moved = transform.position - lastPosition;
        lastPosition = transform.position;
        walkCycle += moved.magnitude * 3f;
        if (visual != null)
        {
            visual.localPosition = new Vector3(0f, 0.9f + Mathf.Abs(Mathf.Sin(walkCycle)) * 0.08f, 0f);
        }

        if (moved.sqrMagnitude > 0.01f && Random.value < 0.02f)
        {
            SynthSounds.PlayAt("chitter", transform.position, 0.5f, Random.Range(1.2f, 1.6f), 22f);
        }
    }

    private void OnHurt()
    {
        if (mode == Mode.Carry || mode == Mode.Rush)
        {
            DropVictim(true);
            StartFlee();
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

    private void StartFlee()
    {
        mode = Mode.Flee;
        timer = 6f;
        cooldown = cooldownAfterWeb;
        Vector2 random = Random.insideUnitCircle.normalized * 20f;
        Vector3 wanted = transform.position + new Vector3(random.x, 0f, random.y);
        destination = NavMesh.SamplePosition(wanted, out NavMeshHit hit, 8f, NavMesh.AllAreas) ? hit.position : home;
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

            mode = Mode.Lurk;
            return false;
        }

        float deltaTime = Time.deltaTime;
        float runSpeed = victim != null ? victim.RunSpeed : 8f;
        timer -= deltaTime;
        cooldown -= deltaTime;
        switch (mode)
        {
            case Mode.Lurk:
                senseTimer -= deltaTime;
                if (senseTimer <= 0f && cooldown <= 0f)
                {
                    senseTimer = 0.3f;
                    PlayerMotor prey = FindPrey();
                    if (prey != null)
                    {
                        victim = prey;
                        victimCarry = prey.GetComponent<PlayerCarry>();
                        mode = Mode.Stare;
                        timer = 0.8f / Mathf.Max(0.6f, Stealth.Perception(transform.position));
                        StareRpc();
                        return false;
                    }
                }

                if (timer <= 0f || Vector3.Distance(transform.position, lurkPoint) < 1.5f)
                {
                    timer = Random.Range(5f, 10f);
                    Vector2 offset = Random.insideUnitCircle * 10f;
                    lurkPoint = NavMesh.SamplePosition(home + new Vector3(offset.x, 0f, offset.y), out NavMeshHit spot, 4f, NavMesh.AllAreas) ? spot.position : home;
                }

                goal = lurkPoint;
                speed = 2.2f;
                return true;
            case Mode.Stare:
                if (victim == null || !Stealth.Visible(victim))
                {
                    mode = Mode.Lurk;
                    return false;
                }

                Face(victim.transform.position);
                if (timer <= 0f)
                {
                    mode = Mode.Rush;
                    timer = 9f;
                    SynthSounds.PlayAt("chitter", transform.position, 1f, 0.8f, 40f);
                }

                return false;
            case Mode.Rush:
                if (victim == null || victimCarry == null || !Stealth.Visible(victim) || victimCarry.IsTethered || timer <= 0f)
                {
                    victim = null;
                    mode = Mode.Lurk;
                    cooldown = 8f;
                    return false;
                }

                if (Vector3.Distance(victim.transform.position, transform.position) < 2f)
                {
                    Grab();
                    goal = destination;
                    speed = runSpeed * carryFraction;
                    return true;
                }

                goal = victim.transform.position;
                speed = runSpeed * rushFraction;
                return true;
            case Mode.Carry:
                if (victimCarry == null || victimCarry.TetherKind != PlayerCarry.TetherSpider)
                {
                    victim = null;
                    victimCarry = null;
                    StartFlee();
                    return false;
                }

                if (trail.Count == 0 || Vector3.Distance(trail[trail.Count - 1], transform.position) > 2.5f)
                {
                    if (trail.Count < 60)
                    {
                        trail.Add(transform.position + Vector3.up * 0.25f);
                    }
                }

                if (Vector3.Distance(transform.position, destination) < 2.5f || timer <= 0f)
                {
                    WebVictim();
                    StartFlee();
                    return false;
                }

                goal = destination;
                speed = runSpeed * carryFraction;
                return true;
            default:
                if (timer <= 0f)
                {
                    mode = Mode.Lurk;
                }

                goal = destination;
                speed = 7f;
                return true;
        }
    }

    private void Face(Vector3 point)
    {
        Vector3 look = point - transform.position;
        look.y = 0f;
        if (look.sqrMagnitude > 0.01f)
        {
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(look), 400f * Time.deltaTime);
        }
    }

    private PlayerMotor FindPrey()
    {
        PlayerMotor lonely = Stealth.MostIsolated();
        float perception = Stealth.Perception(transform.position);
        Vector3 eye = transform.position + Vector3.up * 1.2f;
        foreach (PlayerMotor player in PlayerMotor.All)
        {
            if (!Stealth.Visible(player) || Vector3.Distance(player.transform.position, transform.position) > huntRange * perception)
            {
                continue;
            }

            if (PlayerMotor.All.Count > 1 && player != lonely)
            {
                continue;
            }

            PlayerCarry carry = player.GetComponent<PlayerCarry>();
            if (carry == null || carry.IsTethered || carry.IsCarryingPlayer)
            {
                continue;
            }

            if (Stealth.CanSee(eye, transform.forward, 80f, player, perception, transform))
            {
                return player;
            }
        }

        return null;
    }

    private void Grab()
    {
        mode = Mode.Carry;
        timer = 22f;
        trail.Clear();
        trail.Add(victim.transform.position + Vector3.up * 0.25f);
        victimCarry.ServerTether(NetworkObject, new Vector3(0f, 1.1f, -0.2f), PlayerCarry.TetherSpider);
        Stealth.MakeNoise(transform.position, 25f);
        GrabRpc();
        destination = transform.position;
        FacilityGenerator generator = FacilityGenerator.Instance;
        if (generator == null || generator.Layout == null)
        {
            return;
        }

        bool deep = generator.Layout.IsDeep(transform.position);
        System.Random random = new System.Random(Random.Range(1, int.MaxValue));
        float best = -1f;
        for (int i = 0; i < 8; i++)
        {
            Vector3 point = generator.RandomFloorPoint(deep, random);
            float distance = Vector3.Distance(point, transform.position);
            if (point != Vector3.zero && distance > best && distance < 70f && NavMesh.SamplePosition(point, out NavMeshHit hit, 3f, NavMesh.AllAreas))
            {
                best = distance;
                destination = hit.position;
                if (distance > 28f)
                {
                    break;
                }
            }
        }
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
        float bestDistance = 9f;
        for (int i = 0; i < 12; i++)
        {
            Vector3 direction = Quaternion.Euler(0f, i * 30f, 0f) * Vector3.forward;
            if (Physics.Raycast(origin, direction, out RaycastHit hit, 9f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) && Mathf.Abs(hit.normal.y) < 0.5f && hit.collider.GetComponentInParent<PlayerMotor>() == null && hit.collider.GetComponentInParent<EnemyHealth>() == null && hit.collider.attachedRigidbody == null && hit.distance < bestDistance)
            {
                bestDistance = hit.distance;
                Vector3 flat = new Vector3(hit.normal.x, 0f, hit.normal.z).normalized;
                bestNormal = flat;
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
        SynthSounds.PlayAt("notice", transform.position + Vector3.up, 0.9f, 1.3f, 35f);
    }

    [Rpc(SendTo.Everyone)]
    private void GrabRpc()
    {
        SynthSounds.PlayAt("chitter", transform.position + Vector3.up, 1f, 0.7f, 50f);
        SynthSounds.PlayAt("whoosh", transform.position + Vector3.up, 0.8f, 1.2f, 30f);
    }
}
