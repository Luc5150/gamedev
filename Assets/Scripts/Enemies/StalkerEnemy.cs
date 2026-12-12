using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;

public class StalkerEnemy : MonoBehaviour, IEnemyGoal
{
    private enum Mode
    {
        Shadow,
        Bolt,
        Approach,
        WindUp,
        Drag,
        Rest
    }

    private static readonly List<StalkerEnemy> all = new List<StalkerEnemy>();

    [SerializeField] private float playerSpeed = 8f;
    [SerializeField] private float shadowSpeedFraction = 0.6f;
    [SerializeField] private float catchUpSpeedFraction = 1.1f;
    [SerializeField] private float boltSpeedFraction = 3.4f;
    [SerializeField] private float approachSpeedFraction = 1.5f;
    [SerializeField] private float dragSpeedFraction = 0.85f;
    [SerializeField] private float shadowDistance = 20f;
    [SerializeField] private float viewDistance = 70f;
    [SerializeField] private float viewAngle = 38f;
    [SerializeField] private float spottedToBolt = 0.08f;
    [SerializeField] private float windUpTime = 0.7f;
    [SerializeField] private float dragDistance = 28f;
    [SerializeField] private float dragTimeLimit = 14f;

    private EnemyChaser chaser;
    private EnemyHealth health;
    private NetworkObject networkObject;
    private Mode mode;
    private float timer;
    private float spottedTimer;
    private float shadowClock;
    private float strikeAfter;
    private PlayerMotor target;
    private PlayerCarry dragged;
    private Vector3 goalPoint;
    private float pickTimer;
    private float lurkTimer;
    private Vector3 lurkSpot;
    private bool hasLurkSpot;
    private AudioSource breath;

    public static IReadOnlyList<StalkerEnemy> All => all;
    public bool Alive => health == null || !health.IsDead;

    private void Awake()
    {
        chaser = GetComponent<EnemyChaser>();
        health = GetComponent<EnemyHealth>();
        networkObject = GetComponent<NetworkObject>();
        if (chaser != null)
        {
            chaser.GoalOverride = this;
            chaser.IdleSound = string.Empty;
        }

        EnemyContactDamage contact = GetComponent<EnemyContactDamage>();
        if (contact != null)
        {
            contact.Suppressed = true;
        }

        strikeAfter = Random.Range(150f, 300f);
    }

    private void OnEnable()
    {
        all.Add(this);
        if (health != null)
        {
            health.Hurt += OnHurt;
        }
    }

    private void OnDisable()
    {
        all.Remove(this);
        ReleaseDragged();
        if (health != null)
        {
            health.Hurt -= OnHurt;
        }
    }

    private void Start()
    {
        breath = SynthSounds.Loop(gameObject, "breath", 10f);
    }

    private void Update()
    {
        if (breath == null)
        {
            return;
        }

        PlayerNetwork local = PlayerNetwork.Local;
        float distance = local != null ? Vector3.Distance(local.transform.position, transform.position) : 99f;
        float wanted = Alive && distance < 9f ? Mathf.Lerp(0.4f, 0.03f, distance / 9f) : 0f;
        breath.volume = Mathf.MoveTowards(breath.volume, wanted * SoundSettings.MonsterScale, Time.deltaTime);
    }

    private void OnHurt()
    {
        if (mode == Mode.Drag || mode == Mode.WindUp || mode == Mode.Approach)
        {
            ReleaseDragged();
            StartBolt(target != null ? target.transform.position : transform.position - transform.forward);
        }
    }

    public void DevStrike(PlayerMotor player)
    {
        if (player == null || !Alive || dragged != null)
        {
            return;
        }

        if (Vector3.Distance(player.transform.position, transform.position) > 25f && chaser != null)
        {
            Vector3 behind = player.transform.position - player.transform.forward * 9f;
            if (NavMesh.SamplePosition(behind, out NavMeshHit hit, 8f, NavMesh.AllAreas))
            {
                chaser.ResetAfterRespawn(hit.position, Quaternion.LookRotation(player.transform.position - hit.position));
            }
        }

        target = player;
        mode = Mode.Approach;
        timer = 8f;
    }

    public bool TryGetGoal(out Vector3 goal, out float speed)
    {
        goal = transform.position;
        speed = 0f;
        if (!Alive)
        {
            ReleaseDragged();
            return false;
        }

        float deltaTime = Time.deltaTime;
        switch (mode)
        {
            case Mode.Bolt:
                timer -= deltaTime;
                if (timer <= 0f || Flat(transform.position - goalPoint) < 1.5f)
                {
                    if (Watcher() != null)
                    {
                        StartBolt(Watcher().transform.position);
                        goal = goalPoint;
                        speed = playerSpeed * boltSpeedFraction;
                        return true;
                    }

                    mode = Mode.Rest;
                    timer = Random.Range(3f, 6f);
                }

                goal = goalPoint;
                speed = playerSpeed * boltSpeedFraction;
                return true;

            case Mode.Rest:
                timer -= deltaTime;
                if (timer <= 0f)
                {
                    mode = Mode.Shadow;
                }

                if (Watcher() != null)
                {
                    StartBolt(Watcher().transform.position);
                    goal = goalPoint;
                    speed = playerSpeed * boltSpeedFraction;
                    return true;
                }

                return false;

            case Mode.Approach:
                return Approach(deltaTime, out goal, out speed);

            case Mode.WindUp:
                timer -= deltaTime;
                if (target == null || target.IsDown || target.IsGhost)
                {
                    mode = Mode.Shadow;
                    return false;
                }

                PlayerMotor spotter = Watcher();
                if (spotter != null && spotter != target)
                {
                    StartBolt(spotter.transform.position);
                    goal = goalPoint;
                    speed = playerSpeed * boltSpeedFraction;
                    return true;
                }

                Face(target.transform.position);
                if (timer <= 0f)
                {
                    Strike();
                }

                return false;

            case Mode.Drag:
                return Drag(deltaTime, out goal, out speed);
        }

        return Shadow(deltaTime, out goal, out speed);
    }

    private bool Shadow(float deltaTime, out Vector3 goal, out float speed)
    {
        goal = transform.position;
        speed = 0f;
        PlayerMotor watcher = Watcher();
        if (watcher != null)
        {
            spottedTimer += deltaTime;
            if (spottedTimer >= spottedToBolt)
            {
                StartBolt(watcher.transform.position);
                goal = goalPoint;
                speed = playerSpeed * boltSpeedFraction;
                return true;
            }

            return false;
        }

        spottedTimer = Mathf.Max(0f, spottedTimer - deltaTime);
        pickTimer -= deltaTime;
        if (target == null || target.IsDown || target.IsGhost || pickTimer <= 0f)
        {
            pickTimer = 6f;
            PlayerMotor next = Stealth.MostIsolated();
            if (next != target)
            {
                target = next;
                shadowClock = Mathf.Min(shadowClock, strikeAfter * 0.5f);
            }
        }

        if (target == null)
        {
            return false;
        }

        shadowClock += deltaTime;
        if (shadowClock >= strikeAfter && CanStrike(target))
        {
            mode = Mode.Approach;
            timer = 8f;
            return Approach(deltaTime, out goal, out speed);
        }

        lurkTimer -= deltaTime;
        float distance = Flat(transform.position - target.transform.position);
        bool hiddenHere = !SeenByAnyone(transform.position + Vector3.up * 1.4f);
        vanishTimer -= deltaTime;
        if (hiddenHere && vanishTimer <= 0f && (distance > 30f || vanishTimer < -RandomVanishSeconds))
        {
            if (TryVanish(target))
            {
                vanishTimer = Random.Range(10f, 16f);
                return false;
            }
        }
        if (hiddenHere && distance > 10f && distance < 32f && (!hasLurkSpot || Flat(transform.position - lurkSpot) < 2f))
        {
            return false;
        }

        if (!hasLurkSpot || lurkTimer <= 0f || Flat(lurkSpot - target.transform.position) > 34f || SeenByAnyone(lurkSpot + Vector3.up * 1.4f))
        {
            lurkTimer = 2f;
            hasLurkSpot = PickLurkSpot(target, out lurkSpot);
        }

        if (!hasLurkSpot)
        {
            return false;
        }

        goal = lurkSpot;
        speed = playerSpeed * (distance > 32f ? catchUpSpeedFraction : shadowSpeedFraction);
        return true;
    }

    private const float RandomVanishSeconds = 30f;
    private float vanishTimer = 12f;

    private bool TryVanish(PlayerMotor around)
    {
        if (chaser == null || chaser.Scripted)
        {
            return false;
        }

        for (int attempt = 0; attempt < 3; attempt++)
        {
            if (!PickLurkSpot(around, out Vector3 spot) || SeenByAnyone(spot + Vector3.up * 1.4f))
            {
                continue;
            }

            if (Flat(spot - transform.position) < 8f)
            {
                return false;
            }

            Vector3 face = around.transform.position - spot;
            face.y = 0f;
            chaser.ResetAfterRespawn(spot, Quaternion.LookRotation(face.sqrMagnitude > 0.01f ? face.normalized : Vector3.forward));
            lurkSpot = spot;
            hasLurkSpot = true;
            lurkTimer = 4f;
            return true;
        }

        return false;
    }

    private bool PickLurkSpot(PlayerMotor around, out Vector3 spot)
    {
        spot = transform.position;
        Vector3 back = -around.transform.forward;
        back.y = 0f;
        back = back.sqrMagnitude > 0.01f ? back.normalized : Vector3.back;
        float bestScore = float.MinValue;
        bool found = false;
        for (int i = 0; i < 14; i++)
        {
            Vector3 direction = Quaternion.Euler(0f, Random.Range(-120f, 120f), 0f) * back;
            Vector3 wanted = around.transform.position + direction * Random.Range(shadowDistance * 0.7f, shadowDistance * 1.4f);
            if (!NavMesh.SamplePosition(wanted, out NavMeshHit hit, 5f, NavMesh.AllAreas))
            {
                continue;
            }

            Vector3 head = hit.position + Vector3.up * 1.4f;
            if (SeenByAnyone(head))
            {
                continue;
            }

            float score = Vector3.Dot((hit.position - around.transform.position).normalized, back) * 5f - Vector3.Distance(hit.position, transform.position) * 0.2f;
            if (!Sees(around, head, 180f, viewDistance))
            {
                score += 10f;
            }

            if (score > bestScore)
            {
                bestScore = score;
                spot = hit.position;
                found = true;
            }
        }

        return found;
    }

    private bool Approach(float deltaTime, out Vector3 goal, out float speed)
    {
        goal = transform.position;
        speed = 0f;
        timer -= deltaTime;
        if (target == null || target.IsDown || target.IsGhost || timer <= 0f)
        {
            mode = Mode.Shadow;
            return false;
        }

        PlayerMotor watcher = Watcher();
        if (watcher != null)
        {
            StartBolt(watcher.transform.position);
            goal = goalPoint;
            speed = playerSpeed * boltSpeedFraction;
            return true;
        }

        if (Vector3.Distance(transform.position, target.transform.position) < 2.2f)
        {
            mode = Mode.WindUp;
            timer = windUpTime;
            Sound("growl", 0.9f, 0.45f);
            return false;
        }

        goal = target.transform.position - target.transform.forward * 1.2f;
        speed = playerSpeed * approachSpeedFraction;
        return true;
    }

    private void Strike()
    {
        PlayerHealth victim = target != null ? target.GetComponent<PlayerHealth>() : null;
        PlayerCarry carry = target != null ? target.GetComponent<PlayerCarry>() : null;
        Sound("thud", 1f, 0.5f);
        Stealth.MakeNoise(transform.position, 10f);
        if (victim == null || carry == null || networkObject == null)
        {
            mode = Mode.Shadow;
            return;
        }

        victim.Kill();
        if (carry.IsTethered)
        {
            carry.ServerRelease(Vector3.zero, false);
        }

        carry.ServerTether(networkObject, new Vector3(0f, 0.3f, -1.1f), PlayerCarry.TetherStalker);
        dragged = carry;
        goalPoint = PickDragPoint();
        mode = Mode.Drag;
        timer = dragTimeLimit;
        shadowClock = 0f;
        strikeAfter = Random.Range(240f, 420f);
    }

    private bool Drag(float deltaTime, out Vector3 goal, out float speed)
    {
        goal = goalPoint;
        speed = playerSpeed * dragSpeedFraction;
        timer -= deltaTime;
        if (dragged == null || dragged.TetherKind != PlayerCarry.TetherStalker)
        {
            dragged = null;
            StartBolt(transform.position - transform.forward);
            goal = goalPoint;
            speed = playerSpeed * boltSpeedFraction;
            return true;
        }

        if (timer <= 0f || Flat(transform.position - goalPoint) < 1.5f)
        {
            ReleaseDragged();
            StartBolt(transform.position - transform.forward * 3f);
            goal = goalPoint;
            speed = playerSpeed * boltSpeedFraction;
        }

        return true;
    }

    private void ReleaseDragged()
    {
        if (dragged != null && dragged.TetherKind == PlayerCarry.TetherStalker)
        {
            dragged.ServerRelease(Vector3.zero, false);
        }

        dragged = null;
    }

    private Vector3 PickDragPoint()
    {
        Vector3 group = Vector3.zero;
        int count = 0;
        foreach (PlayerMotor player in PlayerMotor.All)
        {
            if (player != null && player != target && !player.IsDown && !player.IsGhost)
            {
                group += player.transform.position;
                count++;
            }
        }

        Vector3 away = count > 0 ? transform.position - group / count : -transform.forward;
        away.y = 0f;
        away = away.sqrMagnitude > 0.01f ? away.normalized : Vector3.forward;
        for (int attempt = 0; attempt < 8; attempt++)
        {
            Vector3 direction = Quaternion.Euler(0f, Random.Range(-50f, 50f), 0f) * away;
            if (NavMesh.SamplePosition(transform.position + direction * dragDistance, out NavMeshHit hit, 8f, NavMesh.AllAreas))
            {
                return hit.position;
            }
        }

        return transform.position + away * 6f;
    }

    private void StartBolt(Vector3 awayFrom)
    {
        mode = Mode.Bolt;
        timer = 3f;
        spottedTimer = 0f;
        Vector3 away = transform.position - awayFrom;
        away.y = 0f;
        away = away.sqrMagnitude > 0.01f ? away.normalized : -transform.forward;
        Vector3 best = transform.position + away * 10f;
        float bestScore = float.MinValue;
        for (int i = 0; i < 24; i++)
        {
            Vector3 direction = Quaternion.Euler(0f, Random.Range(-160f, 160f), 0f) * away;
            Vector3 wanted = transform.position + direction * Random.Range(6f, 30f);
            if (!NavMesh.SamplePosition(wanted, out NavMeshHit hit, 5f, NavMesh.AllAreas))
            {
                continue;
            }

            float score = Vector3.Distance(hit.position, awayFrom) - Vector3.Distance(hit.position, transform.position) * 0.5f;
            if (!SeenByAnyone(hit.position + Vector3.up * 1.4f))
            {
                score += 200f;
            }

            if (score > bestScore)
            {
                bestScore = score;
                best = hit.position;
            }
        }

        goalPoint = best;
        Sound("whoosh", 0.8f, 0.7f);
        if (chaser != null)
        {
            chaser.ForceRepath();
        }
    }

    private bool CanStrike(PlayerMotor victim)
    {
        if (victim == null || victim.IsDown || victim.IsGhost)
        {
            return false;
        }

        PlayerCarry carry = victim.GetComponent<PlayerCarry>();
        if (carry != null && carry.IsTethered)
        {
            return false;
        }

        int teammates = 0;
        foreach (PlayerMotor other in PlayerMotor.All)
        {
            if (other == null || other == victim || other.IsDown || other.IsGhost)
            {
                continue;
            }

            teammates++;
            if (Vector3.Distance(other.transform.position, victim.transform.position) < 10f)
            {
                return false;
            }

            if (Sees(other, victim.transform.position + Vector3.up * 1.2f, 60f, 40f))
            {
                return false;
            }
        }

        return teammates > 0 || shadowClock >= strikeAfter * 2f;
    }

    private PlayerMotor Watcher()
    {
        Vector3 chest = transform.position + Vector3.up * 1.4f;
        foreach (PlayerMotor player in PlayerMotor.All)
        {
            if (player != null && !player.IsDown && !player.IsGhost && Sees(player, chest, viewAngle, viewDistance))
            {
                return player;
            }
        }

        return null;
    }

    private bool SeenByAnyone(Vector3 point)
    {
        foreach (PlayerMotor player in PlayerMotor.All)
        {
            if (player != null && !player.IsDown && !player.IsGhost && Sees(player, point, 75f, viewDistance))
            {
                return true;
            }
        }

        return false;
    }

    private bool Sees(PlayerMotor viewer, Vector3 point, float angle, float range)
    {
        Vector3 eyes = viewer.transform.position + Vector3.up * 1.7f;
        Vector3 toPoint = point - eyes;
        float distance = toPoint.magnitude;
        if (distance > range || distance < 0.01f)
        {
            return false;
        }

        Vector3 flatTo = new Vector3(toPoint.x, 0f, toPoint.z);
        Vector3 flatForward = new Vector3(viewer.transform.forward.x, 0f, viewer.transform.forward.z);
        if (flatTo.sqrMagnitude > 0.01f && Vector3.Angle(flatForward, flatTo) > angle)
        {
            return false;
        }

        foreach (RaycastHit hit in Physics.RaycastAll(eyes, toPoint / distance, distance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            Transform hitTransform = hit.collider.transform;
            if (hitTransform.IsChildOf(transform) || hitTransform.IsChildOf(viewer.transform))
            {
                continue;
            }

            if (hit.collider.GetComponentInParent<PlayerMotor>() != null || hit.collider.GetComponentInParent<EnemyHealth>() != null)
            {
                continue;
            }

            return false;
        }

        return true;
    }

    private void Face(Vector3 point)
    {
        Vector3 look = point - transform.position;
        look.y = 0f;
        if (look.sqrMagnitude > 0.01f)
        {
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(look), 540f * Time.deltaTime);
        }
    }

    private void Sound(string sound, float volume, float pitch)
    {
        if (HazardNet.Instance != null)
        {
            HazardNet.Instance.ServerSound(sound, transform.position + Vector3.up * 1.4f, volume, pitch, 30f);
        }
    }

    private static float Flat(Vector3 offset)
    {
        return new Vector2(offset.x, offset.z).magnitude;
    }
}
