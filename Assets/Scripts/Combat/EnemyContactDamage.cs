using UnityEngine;

public class EnemyContactDamage : MonoBehaviour
{
    [SerializeField] private int damage = 1;
    [SerializeField] private float reach = 1.6f;
    [SerializeField] private float heightReach = 1.8f;
    [SerializeField] private float cooldown = 1f;
    [SerializeField] private float windUpTime = 0.5f;
    [SerializeField] private float recoverTime = 0.45f;

    private EnemyChaser chaser;
    private EnemyHealth health;
    private float cooldownTimer;
    private float windUpTimer;
    private float recoverTimer;

    public bool Suppressed { get; set; }
    public int Damage { get => damage; set => damage = value; }
    public float Reach { get => reach; set => reach = value; }

    private void Awake()
    {
        chaser = GetComponent<EnemyChaser>();
        health = GetComponent<EnemyHealth>();
    }

    private void Update()
    {
        if (!Net.IsServer || Suppressed || (health != null && health.IsDead))
        {
            ResetSwing();
            return;
        }

        if (chaser != null && chaser.IsStunned)
        {
            ResetSwing();
            return;
        }

        if (recoverTimer > 0f)
        {
            recoverTimer -= Time.deltaTime;
            if (recoverTimer <= 0f && chaser != null)
            {
                chaser.AttackSlow = 1f;
            }
        }

        if (windUpTimer > 0f)
        {
            windUpTimer -= Time.deltaTime;
            if (windUpTimer <= 0f)
            {
                Strike(reach * 1.2f);
                recoverTimer = recoverTime;
                chaser.AttackSlow = 0.35f;
            }

            return;
        }

        if (cooldownTimer > 0f)
        {
            cooldownTimer -= Time.deltaTime;
            return;
        }

        if (chaser == null)
        {
            Strike(reach);
            return;
        }

        if (FindVictim(reach + 0.8f) != null)
        {
            windUpTimer = windUpTime;
            chaser.AttackSlow = 0.2f;
            chaser.CueRpc(EnemyChaser.CueWindUp);
        }
    }

    private void ResetSwing()
    {
        windUpTimer = 0f;
        recoverTimer = 0f;
        if (chaser != null)
        {
            chaser.AttackSlow = 1f;
        }
    }

    private PlayerHealth FindVictim(float range)
    {
        foreach (PlayerHealth player in PlayerHealth.All)
        {
            if (player.IsDown || player.IsGhost)
            {
                continue;
            }

            Vector3 offset = player.transform.position - transform.position;
            float heightDifference = Mathf.Abs(offset.y);
            offset.y = 0f;
            if (offset.magnitude <= range && heightDifference <= heightReach)
            {
                return player;
            }
        }

        return null;
    }

    private void Strike(float range)
    {
        PlayerHealth player = FindVictim(range);
        if (player == null)
        {
            cooldownTimer = chaser != null ? 0.3f : 0f;
            return;
        }

        if (player.TakeHit(damage))
        {
            MechBody mech = player.GetComponent<MechBody>();
            if (mech != null)
            {
                mech.ServerHitFrom(transform.position, DevSettings.EnemyShove);
            }
        }

        cooldownTimer = cooldown;
    }
}
