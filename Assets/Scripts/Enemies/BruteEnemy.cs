using System.Collections;
using Unity.Netcode;
using UnityEngine;

public class BruteEnemy : NetworkBehaviour
{
    [SerializeField] private float swingRange = 3.4f;
    [SerializeField] private float windUp = 0.8f;
    [SerializeField] private float recover = 0.7f;
    [SerializeField] private float launch = 19f;

    private EnemyChaser chaser;
    private EnemyHealth health;
    private Transform clubPivot;
    private bool swinging;
    private float cooldown;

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
        }
    }

    private void Update()
    {
        if (!IsServer || swinging || chaser == null || (health != null && health.IsDead))
        {
            return;
        }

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
        if (offset.magnitude <= swingRange)
        {
            StartCoroutine(Swing(target));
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
