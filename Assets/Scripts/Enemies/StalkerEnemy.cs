using UnityEngine;
using UnityEngine.AI;

public class StalkerEnemy : MonoBehaviour, IEnemyGoal
{
    [SerializeField] private float creepSpeedFraction = 0.55f;
    [SerializeField] private float retreatSpeedFraction = 0.95f;
    [SerializeField] private float viewDistance = 30f;
    [SerializeField] private float viewAngle = 40f;
    [SerializeField] private float stareToRetreat = 1.2f;
    [SerializeField] private float retreatTime = 3.5f;
    [SerializeField] private float retreatDistance = 10f;
    [SerializeField] private float touchDistance = 1.5f;
    [SerializeField] private float playerSpeed = 8f;

    private EnemyChaser chaser;
    private EnemyHealth health;
    private float stareTimer;
    private float retreatTimer;
    private Vector3 retreatGoal;
    private float pounceCooldown;
    private AudioSource breath;

    private void Awake()
    {
        chaser = GetComponent<EnemyChaser>();
        health = GetComponent<EnemyHealth>();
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
    }

    private void Start()
    {
        breath = SynthSounds.Loop(gameObject, "breath", 12f);
    }

    private void Update()
    {
        if (breath == null)
        {
            return;
        }

        bool alive = health == null || !health.IsDead;
        PlayerNetwork local = PlayerNetwork.Local;
        float distance = local != null ? Vector3.Distance(local.transform.position, transform.position) : 99f;
        float wanted = alive && distance < 12f ? Mathf.Lerp(0.55f, 0.05f, distance / 12f) : 0f;
        breath.volume = Mathf.MoveTowards(breath.volume, wanted, Time.deltaTime);
        if (pounceCooldown > 0f)
        {
            pounceCooldown -= Time.deltaTime;
        }
    }

    public bool TryGetGoal(out Vector3 goal, out float speed)
    {
        goal = transform.position;
        speed = 0f;

        if (health != null && health.IsDead)
        {
            return false;
        }

        float deltaTime = Time.deltaTime;
        PlayerMotor watcher = FindWatcher();

        if (retreatTimer > 0f)
        {
            retreatTimer -= deltaTime;
            goal = retreatGoal;
            speed = playerSpeed * retreatSpeedFraction;
            return true;
        }

        if (watcher != null)
        {
            stareTimer += deltaTime;
            if (stareTimer >= stareToRetreat)
            {
                StartRetreat(watcher.transform.position);
                goal = retreatGoal;
                speed = playerSpeed * retreatSpeedFraction;
                return true;
            }

            FaceTowards(watcher.transform.position);
            return false;
        }

        stareTimer = Mathf.Max(0f, stareTimer - deltaTime * 0.5f);

        PlayerMotor target = Stealth.MostIsolated();
        if (target == null && chaser != null)
        {
            target = chaser.FindClosestPlayer();
        }

        if (target == null)
        {
            return false;
        }

        Vector3 offset = target.transform.position - transform.position;
        if (offset.magnitude <= touchDistance + 0.9f && pounceCooldown <= 0f)
        {
            Pounce(target);
            StartRetreat(target.transform.position, 1.5f);
            goal = retreatGoal;
            speed = playerSpeed * retreatSpeedFraction;
            return true;
        }

        goal = target.transform.position;
        speed = playerSpeed * creepSpeedFraction;
        return true;
    }

    private void Pounce(PlayerMotor target)
    {
        pounceCooldown = 6f;
        PlayerHealth victim = target.GetComponent<PlayerHealth>();
        if (victim != null && victim.TakeHit(2))
        {
            MechBody mech = target.GetComponent<MechBody>();
            if (mech != null)
            {
                Vector3 push = target.transform.position - transform.position;
                push.y = 0f;
                mech.ShoveRpc((push.sqrMagnitude > 0.01f ? push.normalized : transform.forward) * 9f + Vector3.up * 3f, true);
            }
        }

        Stealth.MakeNoise(transform.position, 12f);
        if (RunDirector.Instance != null)
        {
            SynthSounds.PlayAt("growl", transform.position + Vector3.up * 1.4f, 1f, 1.4f, 30f);
        }
    }

    private void StartRetreat(Vector3 awayFrom, float delay = 0f)
    {
        stareTimer = 0f;
        retreatTimer = retreatTime + delay;
        Vector3 away = transform.position - awayFrom;
        away.y = 0f;
        if (away.sqrMagnitude < 0.01f)
        {
            away = -transform.forward;
        }

        Vector3 wanted = transform.position + away.normalized * retreatDistance;
        retreatGoal = NavMesh.SamplePosition(wanted, out NavMeshHit hit, retreatDistance, NavMesh.AllAreas) ? hit.position : wanted;
        if (chaser != null)
        {
            chaser.ForceRepath();
        }
    }

    private void FaceTowards(Vector3 point)
    {
        Vector3 look = point - transform.position;
        look.y = 0f;
        if (look.sqrMagnitude > 0.01f)
        {
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(look), 360f * Time.deltaTime);
        }
    }

    private PlayerMotor FindWatcher()
    {
        Vector3 chest = transform.position + Vector3.up * 1.4f;
        foreach (PlayerMotor player in PlayerMotor.All)
        {
            if (player.IsDown || player.IsGhost)
            {
                continue;
            }

            Vector3 eyes = player.transform.position + Vector3.up * 1.7f;
            Vector3 toMe = chest - eyes;
            float distance = toMe.magnitude;
            if (distance > viewDistance || distance < 0.01f)
            {
                continue;
            }

            Vector3 flatToMe = new Vector3(toMe.x, 0f, toMe.z);
            Vector3 flatForward = new Vector3(player.transform.forward.x, 0f, player.transform.forward.z);
            if (flatToMe.sqrMagnitude > 0.01f && Vector3.Angle(flatForward, flatToMe) > viewAngle)
            {
                continue;
            }

            if (HasLineOfSight(eyes, toMe / distance, distance, player.transform))
            {
                return player;
            }
        }

        return null;
    }

    private bool HasLineOfSight(Vector3 from, Vector3 direction, float distance, Transform viewer)
    {
        foreach (RaycastHit hit in Physics.RaycastAll(from, direction, distance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            Transform hitTransform = hit.collider.transform;
            if (hitTransform.IsChildOf(transform) || hitTransform.IsChildOf(viewer))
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
}
