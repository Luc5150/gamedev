using System.Collections.Generic;
using UnityEngine;

public class Turret : MonoBehaviour
{
    private enum TurretState
    {
        Idle,
        Warning,
        Reloading,
        Offline
    }

    private static readonly Color IdleColor = new Color(0.2f, 1f, 0.3f);
    private static readonly Color WarningColor = new Color(1f, 0.1f, 0.05f);
    private static readonly Color OfflineColor = new Color(0.1f, 0.1f, 0.1f);

    [SerializeField] private float range = 18f;
    [SerializeField] private float warningTime = 1f;
    [SerializeField] private float reloadTime = 2.5f;
    [SerializeField] private int burstShots = 3;
    [SerializeField] private float burstInterval = 0.125f;
    [SerializeField] private float baseSpread = 1.5f;
    [SerializeField] private float bloomPerShot = 3.5f;
    [SerializeField] private float ignoreAfterHit = 15f;
    private readonly Dictionary<ulong, float> ignoreUntil = new Dictionary<ulong, float>();
    private int burstLeft;
    private int volley;
    private float burstTimer;
    [SerializeField] private float offlineTime = 8f;
    [SerializeField] private float turnSpeed = 90f;
    [SerializeField] private float idleSweepAngle = 60f;
    [SerializeField] private float idleSweepSpeed = 0.5f;
    [SerializeField] private float projectileSpeed = 38f;
    [SerializeField] private int damage = 1;
    [SerializeField] private float loseSightGrace = 0.4f;
    [SerializeField] private float aimHeight = 1.1f;

    private Transform head;
    private Transform muzzle;
    private Renderer lampRenderer;
    private Light lampLight;
    private AudioSource audioSource;
    private Material idleMaterial;
    private Material warningMaterial;
    private Material offlineMaterial;

    private TurretState state;
    private float stateTimer;
    private float unseenTimer;
    private float sweepClock;
    private PlayerHealth target;

    public bool IsOffline => state == TurretState.Offline;
    public int Index { get; private set; }

    public static Turret Create(Vector3 position, Quaternion facing, Transform parent, Material bodyMaterial, int index)
    {
        GameObject root = new GameObject("RivetGun");
        Material yellow = RuntimeMaterials.Lit(new Color(1f, 0.78f, 0.1f), "RivetGunYellow");
        Material dark = RuntimeMaterials.Lit(new Color(0.12f, 0.12f, 0.13f), "RivetGunDark");
        root.transform.SetParent(parent, false);
        root.transform.SetPositionAndRotation(position, facing);

        GameObject stand = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        stand.name = "Stand";
        stand.transform.SetParent(root.transform, false);
        stand.transform.localPosition = new Vector3(0f, 0.5f, 0f);
        stand.transform.localScale = new Vector3(0.9f, 0.5f, 0.9f);
        Paint(stand, bodyMaterial);

        Transform pivot = new GameObject("Head").transform;
        pivot.SetParent(root.transform, false);
        pivot.localPosition = new Vector3(0f, 1.3f, 0f);

        GameObject body = GameObject.CreatePrimitive(PrimitiveType.Cube);
        body.name = "HeadBody";
        body.transform.SetParent(pivot, false);
        body.transform.localScale = new Vector3(0.8f, 0.6f, 1.1f);
        Paint(body, yellow);

        for (int stripe = 0; stripe < 3; stripe++)
        {
            GameObject band = GameObject.CreatePrimitive(PrimitiveType.Cube);
            band.name = "HazardStripe";
            band.transform.SetParent(pivot, false);
            band.transform.localPosition = new Vector3(0f, 0f, -0.35f + stripe * 0.35f);
            band.transform.localScale = new Vector3(0.82f, 0.62f, 0.1f);
            Object.Destroy(band.GetComponent<Collider>());
            Paint(band, dark);
        }

        GameObject drum = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        drum.name = "RivetDrum";
        drum.transform.SetParent(pivot, false);
        drum.transform.localPosition = new Vector3(0f, 0.45f, -0.15f);
        drum.transform.localScale = new Vector3(0.55f, 0.15f, 0.55f);
        Paint(drum, dark);

        GameObject barrel = GameObject.CreatePrimitive(PrimitiveType.Cube);
        barrel.name = "Barrel";
        barrel.transform.SetParent(pivot, false);
        barrel.transform.localPosition = new Vector3(0f, -0.05f, 0.85f);
        barrel.transform.localScale = new Vector3(0.32f, 0.32f, 0.7f);
        Paint(barrel, dark);

        Transform muzzlePoint = new GameObject("Muzzle").transform;
        muzzlePoint.SetParent(pivot, false);
        muzzlePoint.localPosition = new Vector3(0f, 0f, 1.35f);

        GameObject lamp = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        lamp.name = "WarningLight";
        lamp.transform.SetParent(pivot, false);
        lamp.transform.localPosition = new Vector3(0f, 0.62f, -0.15f);
        lamp.transform.localScale = Vector3.one * 0.3f;
        Object.Destroy(lamp.GetComponent<Collider>());

        Light light = new GameObject("Glow").AddComponent<Light>();
        light.transform.SetParent(pivot, false);
        light.transform.localPosition = new Vector3(0f, 0.8f, 0f);
        light.type = LightType.Point;
        light.range = 7f;
        light.intensity = 3f;
        light.shadows = LightShadows.None;

        AudioSource source = pivot.gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = 1f;
        source.rolloffMode = AudioRolloffMode.Linear;
        source.minDistance = 3f;
        source.maxDistance = 30f;

        Turret turret = root.AddComponent<Turret>();
        turret.Index = index;
        turret.head = pivot;
        turret.muzzle = muzzlePoint;
        turret.lampRenderer = lamp.GetComponent<Renderer>();
        turret.lampLight = light;
        turret.audioSource = source;
        turret.idleMaterial = MakeLampMaterial(bodyMaterial, IdleColor, "TurretLampGreen");
        turret.warningMaterial = MakeLampMaterial(bodyMaterial, WarningColor, "TurretLampRed");
        turret.offlineMaterial = MakeLampMaterial(bodyMaterial, OfflineColor, "TurretLampOff");
        turret.sweepClock = index * 2.3f;
        turret.SetState(TurretState.Idle, false);
        return turret;
    }

    private static void Paint(GameObject part, Material material)
    {
        if (material != null)
        {
            part.GetComponent<Renderer>().sharedMaterial = material;
        }
    }

    private static Material MakeLampMaterial(Material template, Color color, string materialName)
    {
        Material material = template != null ? new Material(template) : new Material(RuntimeMaterials.Lit(color, materialName));
        material.name = materialName;
        material.color = color;
        material.EnableKeyword("_EMISSION");
        material.SetColor("_EmissionColor", color * 2f);
        return material;
    }

    private void Update()
    {
        if (!Net.IsServer)
        {
            PuppetUpdate();
            return;
        }

        if (state == TurretState.Offline)
        {
            stateTimer -= Time.deltaTime;
            Droop();
            if (stateTimer <= 0f)
            {
                SetState(TurretState.Idle);
            }

            return;
        }

        PlayerHealth seen = FindVisiblePlayer();

        if (state == TurretState.Idle)
        {
            Sweep();
            if (seen != null)
            {
                target = seen;
                SetState(TurretState.Warning);
            }

            return;
        }

        if (target != null && IsIgnoring(target))
        {
            target = null;
        }

        if (state == TurretState.Reloading && burstLeft > 0)
        {
            if (seen != null)
            {
                target = seen;
            }

            if (target != null)
            {
                TrackTarget();
            }

            burstTimer -= Time.deltaTime;
            if (burstTimer <= 0f)
            {
                burstTimer = burstInterval;
                burstLeft--;
                Fire();
            }

            return;
        }

        if (seen != null)
        {
            target = seen;
            unseenTimer = 0f;
        }
        else
        {
            unseenTimer += Time.deltaTime;
        }

        if (target != null)
        {
            TrackTarget();
        }

        if (unseenTimer > loseSightGrace || target == null || target.IsDown || target.IsGhost)
        {
            target = null;
            SetState(TurretState.Idle);
            return;
        }

        stateTimer -= Time.deltaTime;
        if (stateTimer > 0f)
        {
            return;
        }

        if (state == TurretState.Warning)
        {
            SetState(TurretState.Reloading);
            volley++;
            burstLeft = burstShots - 1;
            burstTimer = burstInterval;
            Fire();
        }
        else
        {
            SetState(TurretState.Warning);
        }
    }

    private void PuppetUpdate()
    {
        switch (state)
        {
            case TurretState.Offline:
                Droop();
                break;
            case TurretState.Idle:
                Sweep();
                break;
            default:
                if (target != null)
                {
                    TrackTarget();
                }

                break;
        }
    }

    private void Droop()
    {
        head.localRotation = Quaternion.RotateTowards(head.localRotation, Quaternion.Euler(35f, head.localEulerAngles.y, 0f), 90f * Time.deltaTime);
    }

    public void ApplyRemoteState(int remoteState, ulong targetId)
    {
        target = targetId == ulong.MaxValue ? null : Net.FindSpawned<PlayerHealth>(targetId);
        SetState((TurretState)remoteState, false);
    }

    public void ApplyRemoteShot(Vector3 position, Vector3 velocity)
    {
        TurretProjectile.Launch(position, velocity, transform, 0, warningMaterial);
        audioSource.PlayOneShot(TurretSounds.Shot);
    }

    public bool KnockOffline()
    {
        if (!Net.IsServer || state == TurretState.Offline)
        {
            return false;
        }

        target = null;
        SetState(TurretState.Offline);
        return true;
    }

    private void SetState(TurretState next)
    {
        SetState(next, true);
    }

    private void SetState(TurretState next, bool relay)
    {
        state = next;
        unseenTimer = 0f;

        if (relay && RunDirector.Instance != null)
        {
            ulong targetId = target != null ? target.NetworkObjectId : ulong.MaxValue;
            RunDirector.Instance.ReportTurretState(Index, (int)next, targetId);
        }

        switch (next)
        {
            case TurretState.Idle:
                stateTimer = 0f;
                ShowLamp(idleMaterial, IdleColor, 1.5f);
                audioSource.Stop();
                break;
            case TurretState.Warning:
                stateTimer = warningTime;
                ShowLamp(warningMaterial, WarningColor, 3f);
                audioSource.Stop();
                break;
            case TurretState.Reloading:
                stateTimer = reloadTime;
                ShowLamp(warningMaterial, WarningColor, 1f);
                break;
            case TurretState.Offline:
                stateTimer = offlineTime;
                ShowLamp(offlineMaterial, OfflineColor, 0f);
                audioSource.Stop();
                audioSource.PlayOneShot(TurretSounds.PowerDown);
                Debug.Log(name + " knocked offline for " + offlineTime + " seconds.");
                break;
        }
    }

    private void ShowLamp(Material material, Color color, float intensity)
    {
        lampRenderer.sharedMaterial = material;
        lampLight.color = color;
        lampLight.intensity = intensity;
        lampLight.enabled = intensity > 0f;
    }

    private void Sweep()
    {
        sweepClock += Time.deltaTime * idleSweepSpeed;
        Quaternion goal = Quaternion.Euler(0f, Mathf.Sin(sweepClock) * idleSweepAngle, 0f);
        head.localRotation = Quaternion.RotateTowards(head.localRotation, goal, turnSpeed * 0.5f * Time.deltaTime);
    }

    private void TrackTarget()
    {
        Vector3 toTarget = AimPoint(target) - head.position;
        if (toTarget.sqrMagnitude < 0.01f)
        {
            return;
        }

        Quaternion goal = Quaternion.LookRotation(toTarget);
        head.rotation = Quaternion.RotateTowards(head.rotation, goal, turnSpeed * Time.deltaTime);
    }

    private void Fire()
    {
        Vector3 direction = target != null ? AimPoint(target) - muzzle.position : head.forward;
        if (direction.sqrMagnitude < 0.01f)
        {
            direction = head.forward;
        }

        direction = Vector3.Slerp(head.forward, direction.normalized, 0.35f);
        int shotInBurst = Mathf.Clamp(burstShots - 1 - burstLeft, 0, burstShots);
        float spread = baseSpread + bloomPerShot * shotInBurst;
        Vector2 cone = Random.insideUnitCircle * spread;
        direction = Quaternion.AngleAxis(cone.x, head.up) * Quaternion.AngleAxis(cone.y, head.right) * direction;
        Vector3 velocity = direction.normalized * projectileSpeed;
        Stealth.MakeNoise(muzzle.position, 16f);
        TurretProjectile.Launch(muzzle.position, velocity, transform, damage, warningMaterial, Index * 100000 + volley);
        audioSource.PlayOneShot(TurretSounds.Shot);
        if (RunDirector.Instance != null)
        {
            RunDirector.Instance.ReportTurretShot(Index, muzzle.position, velocity);
        }
    }

    public void IgnorePlayer(PlayerHealth player)
    {
        if (player != null)
        {
            ignoreUntil[player.NetworkObjectId] = Time.time + ignoreAfterHit;
        }
    }

    private bool IsIgnoring(PlayerHealth player)
    {
        return ignoreUntil.TryGetValue(player.NetworkObjectId, out float until) && Time.time < until;
    }

    private Vector3 AimPoint(PlayerHealth player)
    {
        return player.transform.position + Vector3.up * aimHeight;
    }

    private PlayerHealth FindVisiblePlayer()
    {
        PlayerHealth best = null;
        float bestDistance = float.MaxValue;
        IReadOnlyList<PlayerHealth> players = PlayerHealth.All;

        for (int i = 0; i < players.Count; i++)
        {
            PlayerHealth player = players[i];
            if (player == null || player.IsDown || player.IsGhost || IsIgnoring(player))
            {
                continue;
            }

            float distance = Vector3.Distance(head.position, AimPoint(player));
            if (distance > range || distance >= bestDistance || !HasLineOfSight(player, distance))
            {
                continue;
            }

            best = player;
            bestDistance = distance;
        }

        return best;
    }

    private bool HasLineOfSight(PlayerHealth player, float distance)
    {
        Vector3 direction = (AimPoint(player) - head.position) / distance;
        RaycastHit[] hits = Physics.RaycastAll(head.position, direction, distance, ~0, QueryTriggerInteraction.Ignore);
        RaycastHit? nearest = null;

        foreach (RaycastHit hit in hits)
        {
            if (hit.collider.transform.IsChildOf(transform))
            {
                continue;
            }

            if (nearest == null || hit.distance < nearest.Value.distance)
            {
                nearest = hit;
            }
        }

        return nearest == null || nearest.Value.collider.GetComponentInParent<PlayerHealth>() == player;
    }
}
