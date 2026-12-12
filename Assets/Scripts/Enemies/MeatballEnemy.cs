using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;

public class MeatballEnemy : NetworkBehaviour
{
    private enum Mode
    {
        Idle,
        WindUp,
        Roll,
        Dazed
    }

    [SerializeField] private float lockRange = 22f;
    [SerializeField] private float windUpTime = 1.3f;
    [SerializeField] private float rollSpeed = 21f;
    [SerializeField] private float rollRadius = 0.85f;
    [SerializeField] private float maxRoll = 45f;

    private readonly NetworkVariable<byte> phase = new NetworkVariable<byte>(0);
    private EnemyChaser chaser;
    private EnemyHealth health;
    private Transform ball;
    private Mode mode = Mode.Idle;
    private PlayerMotor locked;
    private Vector3 rollDirection;
    private float rolled;
    private float timer;
    private float senseTimer;
    private AudioSource drone;
    private Vector3 lastPosition;

    private void Awake()
    {
        chaser = GetComponent<EnemyChaser>();
        health = GetComponent<EnemyHealth>();
        ball = transform.Find("Ball");
        rollSpeed = Mathf.Max(rollSpeed, 21f);
        EnemyContactDamage contact = GetComponent<EnemyContactDamage>();
        if (contact != null)
        {
            contact.Suppressed = true;
        }

        if (chaser != null)
        {
            chaser.IdleSound = "drip";
            chaser.IdlePitch = 0.7f;
            chaser.SpeedScale = 0.6f;
        }
    }

    public override void OnNetworkSpawn()
    {
        drone = SynthSounds.Loop(gameObject, "drone", 22f);
        lastPosition = transform.position;
    }

    private void Update()
    {
        if (ball != null)
        {
            Vector3 moved = transform.position - lastPosition;
            moved.y = 0f;
            if (phase.Value == 1)
            {
                ball.localRotation = Quaternion.Euler(Mathf.Sin(Time.time * 40f) * 6f, Time.time * 720f, 0f);
            }
            else if (moved.sqrMagnitude > 0.0001f)
            {
                Vector3 axis = Vector3.Cross(Vector3.up, moved.normalized);
                ball.Rotate(transform.InverseTransformDirection(axis), moved.magnitude / rollRadius * Mathf.Rad2Deg, Space.Self);
            }
        }

        lastPosition = transform.position;
        if (drone != null)
        {
            bool alive = health == null || !health.IsDead;
            float wanted = !alive ? 0f : phase.Value == 1 ? 0.8f : phase.Value == 2 ? 0.6f : 0.12f;
            drone.volume = Mathf.MoveTowards(drone.volume, wanted * SoundSettings.MonsterScale, Time.deltaTime * 2f);
            drone.pitch = phase.Value == 1 ? 0.8f + Mathf.Clamp01(1f - timer / windUpTime) * 0.8f : 0.8f;
        }

        if (!IsServer || chaser == null)
        {
            return;
        }

        if (health != null && health.IsDead)
        {
            if (mode != Mode.Idle)
            {
                EndRoll(0f);
            }

            return;
        }

        float deltaTime = Time.deltaTime;
        timer -= deltaTime;
        chaser.SpeedScale = chaser.Chasing || chaser.State == EnemyChaser.StateSearch ? 1.25f : 0.6f;
        switch (mode)
        {
            case Mode.Idle:
                senseTimer -= deltaTime;
                if (senseTimer > 0f)
                {
                    return;
                }

                senseTimer = 0.25f;
                PlayerMotor prey = FindPrey();
                if (prey != null)
                {
                    locked = prey;
                    mode = Mode.WindUp;
                    timer = windUpTime;
                    chaser.Paused = true;
                    phase.Value = 1;
                    NoticeRpc();
                }

                break;
            case Mode.WindUp:
                if (locked != null)
                {
                    Vector3 look = locked.transform.position - transform.position;
                    look.y = 0f;
                    if (look.sqrMagnitude > 0.01f)
                    {
                        transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(look), 300f * deltaTime);
                        rollDirection = look.normalized;
                    }
                }

                if (timer <= 0f)
                {
                    mode = Mode.Roll;
                    rolled = 0f;
                    chaser.BeginScripted();
                    phase.Value = 2;
                    Stealth.MakeNoise(transform.position, 18f);
                }

                break;
            case Mode.Roll:
                Roll(deltaTime);
                break;
            case Mode.Dazed:
                if (timer <= 0f)
                {
                    mode = Mode.Idle;
                    chaser.Paused = false;
                    senseTimer = 1.5f;
                }

                break;
        }
    }

    private PlayerMotor FindPrey()
    {
        float perception = Stealth.Perception(transform.position);
        Vector3 eye = transform.position + Vector3.up * 1f;
        PlayerMotor best = null;
        float bestDistance = lockRange * perception;
        foreach (PlayerMotor player in PlayerMotor.All)
        {
            float distance = Vector3.Distance(player.transform.position, transform.position);
            if (distance < bestDistance && distance > 2.5f && Stealth.CanSee(eye, transform.forward, 70f, player, perception, transform))
            {
                best = player;
                bestDistance = distance;
            }
        }

        return best;
    }

    private void Roll(float deltaTime)
    {
        float step = rollSpeed * deltaTime;
        Vector3 center = transform.position + Vector3.up * rollRadius;
        RaycastHit[] hits = Physics.SphereCastAll(center, rollRadius * 0.9f, rollDirection, step + 0.05f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        foreach (RaycastHit hit in hits)
        {
            if (hit.collider.transform.IsChildOf(transform))
            {
                continue;
            }

            PlayerHealth player = hit.collider.GetComponentInParent<PlayerHealth>();
            if (player != null)
            {
                if (!player.IsGhost && !player.IsDown)
                {
                    player.TakeHit(2);
                    MechBody mech = player.GetComponent<MechBody>();
                    if (mech != null)
                    {
                        mech.ShoveRpc(rollDirection * 16f + Vector3.up * 7f, true);
                        mech.ServerBreakLeg(Random.value < 0.5f ? MechBody.LeftLeg : MechBody.RightLeg);
                    }

                    ImpactRpc(transform.position, true);
                    EndRoll(1.2f);
                    return;
                }

                continue;
            }

            if (hit.collider.GetComponentInParent<EnemyHealth>() != null || hit.collider.GetComponentInParent<LootItem>() != null)
            {
                continue;
            }

            if (Vector3.Dot(hit.normal, Vector3.up) > 0.6f)
            {
                continue;
            }

            ImpactRpc(transform.position, false);
            Stealth.MakeNoise(transform.position, 20f);
            EndRoll(2.5f);
            return;
        }

        Vector3 next = transform.position + rollDirection * step;
        if (Physics.Raycast(next + Vector3.up * 1.5f, Vector3.down, out RaycastHit ground, 4f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            next.y = ground.point.y;
        }
        else
        {
            EndRoll(2f);
            return;
        }

        transform.position = next;
        rolled += step;
        if (rolled >= maxRoll)
        {
            EndRoll(1.5f);
        }
    }

    private void EndRoll(float daze)
    {
        mode = daze > 0f ? Mode.Dazed : Mode.Idle;
        timer = daze;
        phase.Value = 0;
        if (NavMesh.SamplePosition(transform.position, out NavMeshHit hit, 3f, NavMesh.AllAreas))
        {
            transform.position = hit.position;
        }

        chaser.EndScripted();
        chaser.Paused = daze > 0f;
        if (daze <= 0f)
        {
            chaser.Paused = false;
        }
    }

    [Rpc(SendTo.Everyone)]
    private void NoticeRpc()
    {
        SynthSounds.PlayMonsterAt("notice", transform.position + Vector3.up, 0.9f, 0.7f, 35f);
    }

    [Rpc(SendTo.Everyone)]
    private void ImpactRpc(Vector3 at, bool player)
    {
        SynthSounds.PlayMonsterAt(player ? "boom" : "thud", at + Vector3.up, player ? 0.6f : 1f, player ? 1.4f : 0.7f, 40f);
        if (PlayerNetwork.Local != null && Vector3.Distance(PlayerNetwork.Local.transform.position, at) < 12f)
        {
            HazardFx.Shake(0.7f, 0.25f);
        }
    }
}
