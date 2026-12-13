using System;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

public class PlayerMelee : NetworkBehaviour
{
    [Serializable]
    public struct MeleeTier
    {
        public string name;
        public int damage;
        public float knockbackSpeed;
        public float knockbackLift;
    }

    [SerializeField] private PlayerInputReader input;
    [SerializeField] private Transform aimOrigin;
    [SerializeField] private Transform weaponPivot;
    [SerializeField] private float cooldown = 0.45f;
    [SerializeField] private float reach = 2.3f;
    [SerializeField] private float hitRadius = 1.2f;
    [SerializeField] private MeleeTier[] tiers =
    {
        new MeleeTier { name = "Bat", damage = 2, knockbackSpeed = 16f, knockbackLift = 5f },
        new MeleeTier { name = "Club", damage = 5, knockbackSpeed = 26f, knockbackLift = 7f },
        new MeleeTier { name = "Hammer", damage = 10, knockbackSpeed = 30f, knockbackLift = 8f }
    };
    [SerializeField] private GameObject[] tierVisuals;
    [SerializeField] private float swingDuration = 0.25f;
    [SerializeField] private Vector3 restAngles = new Vector3(-40f, -15f, 0f);
    [SerializeField] private Vector3 swingAngles = new Vector3(50f, -70f, 0f);

    private const string ChosenKey = "ChosenWeapon";

    private readonly NetworkVariable<int> chosenTier = new NetworkVariable<int>(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
    private readonly HashSet<EnemyChaser> enemiesHit = new HashSet<EnemyChaser>();
    private float cooldownTimer;
    private float lastServerSwingTime = -10f;
    private PlayerHealth health;
    private PlayerMotor motor;
    private MechBody mech;
    private readonly HashSet<MechBody> mechsHit = new HashSet<MechBody>();
    private float swingTimer;
    private int shownTier = -1;

    public int CurrentTier
    {
        get
        {
            int delivered = MissionState.Instance != null ? MissionState.Instance.PartsDelivered : 0;
            return Mathf.Clamp(chosenTier.Value + delivered, 0, tiers.Length - 1);
        }
    }

    public static PlayerMelee Local { get; private set; }
    public int ChosenTier => chosenTier.Value;
    public int TierCount => tiers.Length;

    public string TierName(int tier)
    {
        return tiers[Mathf.Clamp(tier, 0, tiers.Length - 1)].name;
    }

    public int TierDamage(int tier)
    {
        return tiers[Mathf.Clamp(tier, 0, tiers.Length - 1)].damage;
    }

    public override void OnNetworkSpawn()
    {
        if (IsOwner)
        {
            Local = this;
            chosenTier.Value = Mathf.Clamp(PlayerPrefs.GetInt(ChosenKey, 0), 0, tiers.Length - 1);
            if (weaponPivot != null)
            {
                Prims.SetLayers(weaponPivot, Prims.ViewLayer);
                weaponPivot.localPosition = new Vector3(0.55f, -0.5f, 0.5f);
                restAngles = new Vector3(-30f, 12f, 0f);
            }

            for (int i = 0; tierVisuals != null && i < tierVisuals.Length; i++)
            {
                if (tierVisuals[i] != null)
                {
                    tierVisuals[i].transform.localScale = Vector3.one * (i == 0 ? 0.55f : 0.5f);
                }
            }
        }
    }

    public override void OnNetworkDespawn()
    {
        if (Local == this)
        {
            Local = null;
        }
    }

    public void Choose(int tier)
    {
        if (!IsOwner)
        {
            return;
        }

        tier = Mathf.Clamp(tier, 0, tiers.Length - 1);
        chosenTier.Value = tier;
        PlayerPrefs.SetInt(ChosenKey, tier);
        PlayerPrefs.Save();
    }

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

        health = GetComponent<PlayerHealth>();
        motor = GetComponent<PlayerMotor>();
        mech = GetComponent<MechBody>();
    }

    private bool ArmReady => (mech == null || !mech.RightArmMissing) && (motor == null || !motor.IsKnockedDown);

    private void Update()
    {
        cooldownTimer -= Time.deltaTime;
        ShowTier(CurrentTier);

        PlayerCarry holding = GetComponent<PlayerCarry>();
        bool showWeapon = (mech == null || !mech.RightArmMissing) && (holding == null || (!holding.HandsBusy && !holding.EmptyHanded));
        if (weaponPivot != null && weaponPivot.gameObject.activeSelf != showWeapon)
        {
            weaponPivot.gameObject.SetActive(showWeapon);
        }

        PlayerCarry hands = GetComponent<PlayerCarry>();
        bool canAttack = IsOwner && input != null && input.enabled && (health == null || !health.IsDown) && ArmReady && (hands == null || (!hands.HandsBusy && !hands.IsTethered && !hands.EmptyHanded));
        if (canAttack && input.Current.Attack && cooldownTimer <= 0f)
        {
            cooldownTimer = cooldown;
            swingTimer = swingDuration;
            SwingRpc(aimOrigin.position, aimOrigin.forward);
        }

        AnimateWeapon();
    }

    private void ShowTier(int tier)
    {
        if (tier == shownTier || tierVisuals == null)
        {
            return;
        }

        shownTier = tier;
        for (int i = 0; i < tierVisuals.Length; i++)
        {
            if (tierVisuals[i] != null)
            {
                tierVisuals[i].SetActive(i == tier);
            }
        }
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
    private void SwingRpc(Vector3 origin, Vector3 forward)
    {
        if (Time.time - lastServerSwingTime < cooldown * 0.8f || (health != null && health.IsDown) || (mech != null && mech.RightArmMissing))
        {
            return;
        }

        lastServerSwingTime = Time.time;
        if ((origin - aimOrigin.position).sqrMagnitude > 9f)
        {
            origin = aimOrigin.position;
        }

        if (forward.sqrMagnitude < 0.01f)
        {
            forward = transform.forward;
        }

        ApplyHits(origin, forward.normalized);
        SwingVisualRpc();
    }

    [Rpc(SendTo.NotOwner)]
    private void SwingVisualRpc()
    {
        swingTimer = swingDuration;
    }

    private void ApplyHits(Vector3 origin, Vector3 forward)
    {
        MeleeTier tier = tiers[CurrentTier];
        Vector3 center = origin + forward * reach;
        Collider[] hits = Physics.OverlapSphere(center, hitRadius, ~0, QueryTriggerInteraction.Ignore);

        enemiesHit.Clear();
        mechsHit.Clear();
        foreach (Collider hit in hits)
        {
            MechBody teammate = hit.GetComponentInParent<MechBody>();
            if (teammate != null)
            {
                if (teammate != mech && mechsHit.Add(teammate))
                {
                    Vector3 shove = teammate.transform.position - transform.position;
                    shove.y = 0f;
                    shove = shove.sqrMagnitude > 0.001f ? shove.normalized : transform.forward;
                    teammate.ServerShove(shove * tier.knockbackSpeed * 0.45f + Vector3.up * 3f, CurrentTier >= tiers.Length - 1);
                }

                continue;
            }

            Turret turret = hit.GetComponentInParent<Turret>();
            if (turret != null)
            {
                turret.KnockOffline();
                continue;
            }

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

            EnemyHealth enemyHealth = enemy.GetComponent<EnemyHealth>();
            if (enemyHealth != null && enemyHealth.TakeDamage(tier.damage))
            {
                PlayerStats stats = GetComponent<PlayerStats>();
                if (stats != null)
                {
                    stats.Kills++;
                }

                continue;
            }

            Vector3 launch = direction.normalized * tier.knockbackSpeed + Vector3.up * tier.knockbackLift;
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
