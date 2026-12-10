using System.Collections.Generic;
using UnityEngine;

public class PlayerMelee : MonoBehaviour
{
    [SerializeField] private PlayerInputReader input;
    [SerializeField] private Transform aimOrigin;
    [SerializeField] private Transform weaponPivot;
    [SerializeField] private float cooldown = 0.45f;
    [SerializeField] private float reach = 1.6f;
    [SerializeField] private float hitRadius = 1f;
    [SerializeField] private float knockbackSpeed = 16f;
    [SerializeField] private float knockbackLift = 5f;
    [SerializeField] private float swingDuration = 0.25f;
    [SerializeField] private Vector3 restAngles = new Vector3(-40f, -15f, 0f);
    [SerializeField] private Vector3 swingAngles = new Vector3(50f, -70f, 0f);

    private readonly HashSet<EnemyChaser> enemiesHit = new HashSet<EnemyChaser>();
    private float cooldownTimer;
    private float swingTimer;

    private void Awake()
    {
        if (input == null)
        {
            input = GetComponent<PlayerInputReader>();
        }

        if (aimOrigin == null)
        {
            aimOrigin = transform;
        }
    }

    private void Update()
    {
        cooldownTimer -= Time.deltaTime;

        if (input != null && input.Current.Attack && cooldownTimer <= 0f)
        {
            cooldownTimer = cooldown;
            swingTimer = swingDuration;
            Swing();
        }

        AnimateWeapon();
    }

    private void Swing()
    {
        Vector3 center = aimOrigin.position + aimOrigin.forward * reach;
        Collider[] hits = Physics.OverlapSphere(center, hitRadius, ~0, QueryTriggerInteraction.Ignore);

        enemiesHit.Clear();
        foreach (Collider hit in hits)
        {
            EnemyChaser enemy = hit.GetComponentInParent<EnemyChaser>();
            if (enemy == null || !enemiesHit.Add(enemy))
            {
                continue;
            }

            Vector3 direction = enemy.transform.position - transform.position;
            direction.y = 0f;
            if (direction.sqrMagnitude < 0.001f)
            {
                direction = transform.forward;
            }

            Vector3 launch = direction.normalized * knockbackSpeed + Vector3.up * knockbackLift;
            enemy.Knockback(launch);
        }
    }

    private void AnimateWeapon()
    {
        if (weaponPivot == null)
        {
            return;
        }

        float amount = 0f;
        if (swingTimer > 0f)
        {
            swingTimer -= Time.deltaTime;
            float progress = 1f - Mathf.Clamp01(swingTimer / swingDuration);
            amount = progress < 0.35f ? progress / 0.35f : 1f - (progress - 0.35f) / 0.65f;
        }

        weaponPivot.localRotation = Quaternion.Slerp(Quaternion.Euler(restAngles), Quaternion.Euler(swingAngles), amount);
    }
}
