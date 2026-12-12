using System.Collections;
using Unity.Netcode;
using UnityEngine;

public class BruteEnemy : NetworkBehaviour
{
    [SerializeField] private float swingRange = 3.4f;
    [SerializeField] private float windUp = 0.8f;
    [SerializeField] private float recover = 0.7f;
    [SerializeField] private float launch = 19f;
    [SerializeField] private float lungeRange = 10f;
    [SerializeField] private float lungeStep = 2.4f;
    [SerializeField] private float lungeStepTime = 0.11f;
    [SerializeField] private float lungePause = 0.07f;

    private EnemyChaser chaser;
    private EnemyHealth health;
    private Transform clubPivot;
    private bool swinging;
    private float cooldown;
    private float lungeCooldown;

    private void Awake()
    {
        chaser = GetComponent<EnemyChaser>();
        health = GetComponent<EnemyHealth>();
        clubPivot = transform.Find("ClubPivot");
        EnemyContactDamage contact = GetComponent<EnemyContactDamage>();
        if (contact != null)
        {
            contact.Suppressed = true;
        }

        if (chaser != null)
        {
            chaser.IdleSound = "growl";
            chaser.IdlePitch = 0.6f;
            chaser.ConfigureSenses(50f, 0.8f, 1.3f);
            chaser.SetSpeedFractions(0.8f, 1.05f);
            chaser.SetHuntFraction(0.8f);
        }
    }

    private void Update()
    {
        if (!IsServer || swinging || chaser == null || (health != null && health.IsDead))
        {
            return;
        }

        lungeCooldown -= Time.deltaTime;
        if (cooldown > 0f)
        {
            cooldown -= Time.deltaTime;
            return;
        }

        PlayerMotor target = chaser.Target;
        if (!chaser.Chasing || target == null)
        {
            return;
        }

        Vector3 offset = target.transform.position - transform.position;
        offset.y = 0f;
        float distance = offset.magnitude;
        if (distance <= swingRange)
        {
            StartCoroutine(Swing(target));
        }
        else if (lungeCooldown <= 0f && distance <= lungeRange && Mathf.Abs(target.transform.position.y - transform.position.y) < 2.5f)
        {
            StartCoroutine(Lunge(target));
        }
    }

    private IEnumerator Lunge(PlayerMotor target)
    {
        swinging = true;
        lungeCooldown = 3.5f;
        chaser.BeginScripted();
        for (int step = 0; step < 3; step++)
        {
            if (target == null || (health != null && health.IsDead))
            {
                break;
            }

            Vector3 toTarget = target.transform.position - transform.position;
            toTarget.y = 0f;
            float remaining = toTarget.magnitude - swingRange * 0.6f;
            if (remaining <= 0.2f)
            {
                break;
            }

            Vector3 direction = toTarget.normalized;
            transform.rotation = Quaternion.LookRotation(direction);
            float stepLength = Mathf.Min(lungeStep, remaining);
            if (Physics.SphereCast(transform.position + Vector3.up * 1.6f, 0.8f, direction, out RaycastHit wall, stepLength + 0.6f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) && wall.collider.GetComponentInParent<PlayerHealth>() == null && !wall.collider.transform.IsChildOf(transform))
            {
                stepLength = Mathf.Max(0f, wall.distance - 0.6f);
            }

            StompRpc(step);
            Vector3 from = transform.position;
            Vector3 to = from + direction * stepLength;
            if (Physics.Raycast(to + Vector3.up * 2f, Vector3.down, out RaycastHit ground, 5f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                to.y = ground.point.y;
            }
            else
            {
                break;
            }

            float timer = 0f;
            while (timer < lungeStepTime)
            {
                timer += Time.deltaTime;
                float t = Mathf.Clamp01(timer / lungeStepTime);
                transform.position = Vector3.Lerp(from, to, t) + Vector3.up * Mathf.Sin(t * Mathf.PI) * 0.35f;
                yield return null;
            }

            transform.position = to;
            Stealth.MakeNoise(transform.position, 14f);
            yield return new WaitForSeconds(lungePause);
        }

        chaser.EndScripted();
        if (health == null || !health.IsDead)
        {
            yield return Swing(target);
        }
        else
        {
            swinging = false;
        }
    }

    [Rpc(SendTo.Everyone)]
    private void StompRpc(int step)
    {
        SynthSounds.PlayMonsterAt("thud", transform.position, 0.9f, 0.55f + step * 0.08f, 35f);
        if (PlayerNetwork.Local != null && Vector3.Distance(PlayerNetwork.Local.transform.position, transform.position) < 14f)
        {
            HazardFx.Shake(0.35f, 0.12f);
        }
    }

    private IEnumerator Swing(PlayerMotor target)
    {
        swinging = true;
        chaser.Paused = true;
        SwingRpc(windUp);
        float timer = windUp;
        while (timer > 0f)
        {
            timer -= Time.deltaTime;
            if (target != null)
            {
                Vector3 look = target.transform.position - transform.position;
                look.y = 0f;
                if (look.sqrMagnitude > 0.01f)
                {
                    transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(look), 160f * Time.deltaTime);
                }
            }

            yield return null;
        }

        if (health == null || !health.IsDead)
        {
            Strike();
        }

        yield return new WaitForSeconds(recover);
        chaser.Paused = false;
        swinging = false;
        cooldown = 0.6f;
    }

    private void Strike()
    {
        Stealth.MakeNoise(transform.position, 20f);
        foreach (PlayerHealth player in PlayerHealth.All)
        {
            if (player == null || player.IsGhost || player.IsDown)
            {
                continue;
            }

            Vector3 offset = player.transform.position - transform.position;
            float height = Mathf.Abs(offset.y);
            offset.y = 0f;
            if (offset.magnitude > swingRange + 0.4f || height > 2.5f || Vector3.Angle(transform.forward, offset) > 70f)
            {
                continue;
            }

            player.TakeHit(2);
            MechBody mech = player.GetComponent<MechBody>();
            if (mech != null)
            {
                Vector3 away = offset.sqrMagnitude > 0.01f ? offset.normalized : transform.forward;
                mech.PancakeRpc(2.5f);
                mech.ShoveRpc(away * launch * 0.25f, true);
                float side = Vector3.Dot(transform.right, away);
                if (Random.value < 0.4f)
                {
                    mech.ServerBreakLeg(side > 0f ? MechBody.LeftLeg : MechBody.RightLeg);
                }
                else
                {
                    mech.ServerBreakArm(side > 0f ? MechBody.LeftArm : MechBody.RightArm);
                }
            }
        }
    }

    [Rpc(SendTo.Everyone)]
    private void SwingRpc(float seconds)
    {
        SynthSounds.PlayMonsterAt("growl", transform.position + Vector3.up * 2.5f, 1f, 0.5f, 35f);
        if (clubPivot != null)
        {
            StartCoroutine(AnimateClub(seconds));
        }
    }

    private IEnumerator AnimateClub(float seconds)
    {
        float timer = 0f;
        while (timer < seconds)
        {
            timer += Time.deltaTime;
            float lift = Mathf.SmoothStep(0f, 1f, timer / seconds);
            clubPivot.localRotation = Quaternion.Euler(-150f * Mathf.Min(1f, lift * 3f) + Mathf.Sin(timer * 40f) * 2f * lift, 0f, 0f);
            yield return null;
        }

        SynthSounds.PlayMonsterAt("whoosh", transform.position + Vector3.up * 2f, 1f, 0.6f, 25f);
        timer = 0f;
        while (timer < 0.05f)
        {
            timer += Time.deltaTime;
            clubPivot.localRotation = Quaternion.Euler(Mathf.Lerp(-150f, 35f, timer / 0.05f), 0f, 0f);
            yield return null;
        }

        SynthSounds.PlayMonsterAt("thud", transform.position + transform.forward * 2.5f, 1f, 0.5f, 40f);
        yield return new WaitForSeconds(0.35f);
        timer = 0f;
        while (timer < 0.3f)
        {
            timer += Time.deltaTime;
            clubPivot.localRotation = Quaternion.Euler(Mathf.Lerp(35f, 0f, timer / 0.3f), 0f, 0f);
            yield return null;
        }
    }
}
