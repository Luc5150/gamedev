using UnityEngine;

public class EnemyContactDamage : MonoBehaviour
{
    [SerializeField] private int damage = 1;
    [SerializeField] private float reach = 1.6f;
    [SerializeField] private float heightReach = 1.8f;
    [SerializeField] private float cooldown = 1f;

    private EnemyChaser chaser;
    private EnemyHealth health;
    private float cooldownTimer;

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
            return;
        }

        if (cooldownTimer > 0f)
        {
            cooldownTimer -= Time.deltaTime;
            return;
        }

        if (chaser != null && chaser.IsStunned)
        {
            return;
        }

        foreach (PlayerHealth player in PlayerHealth.All)
        {
            if (player.IsDown || player.IsGhost)
            {
                continue;
            }

            Vector3 offset = player.transform.position - transform.position;
            float heightDifference = Mathf.Abs(offset.y);
            offset.y = 0f;
            if (offset.magnitude > reach || heightDifference > heightReach)
            {
                continue;
            }

            if (player.TakeHit(damage))
            {
                MechBody mech = player.GetComponent<MechBody>();
                if (mech != null)
                {
                    mech.ServerHitFrom(transform.position, DevSettings.EnemyShove);
                }

                cooldownTimer = cooldown;
                return;
            }
        }
    }
}
