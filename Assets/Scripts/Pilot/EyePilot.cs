using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

public class EyePilot : MonoBehaviour
{
    public const float EyeSize = 0.42f;
    private const float PickInterval = 0.25f;
    private const float MaxTurn = 75f;

    private static readonly List<EnemyHealth> enemies = new List<EnemyHealth>();
    private static float enemyRefresh;

    private PlayerHealth health;
    private Transform mech;
    private Transform pilot;
    private Transform root;
    private Transform gaze;
    private Transform lid;
    private Vector3 lookPoint;
    private bool hasPoint;
    private float pickTimer;
    private float blinkTimer = 3f;
    private float blinkPhase = -1f;
    private float idleSwing;
    private bool built;
    private bool shown = true;
    private Transform pupil;
    private Vector3 pupilScale;
    private Transform focusTarget;
    private float focusTimer;
    private float focusAmount;

    public Transform Gaze => gaze;
    public bool HasInterest => hasPoint;
    public Vector3 Interest => lookPoint;

    public void Focus(Transform target, float seconds)
    {
        focusTarget = target;
        focusTimer = seconds;
    }

    private void Awake()
    {
        health = GetComponent<PlayerHealth>();
    }

    private void Start()
    {
        Build();
    }

    public static Transform BuildEyeball(Transform parent, string name, Material white, Material iris, Material pupil, bool limbs, Material limb, out Transform gazePivot, out Transform eyelid)
    {
        GameObject holder = new GameObject(name);
        holder.transform.SetParent(parent, false);
        Transform t = holder.transform;
        Prims.Ball(t, "EyeWhite", Vector3.zero, Vector3.one * EyeSize, white);
        GameObject pivot = new GameObject("Gaze");
        pivot.transform.SetParent(t, false);
        gazePivot = pivot.transform;
        Prims.Ball(gazePivot, "Iris", new Vector3(0f, 0f, EyeSize * 0.42f), new Vector3(EyeSize * 0.5f, EyeSize * 0.5f, EyeSize * 0.14f), iris);
        Prims.Ball(gazePivot, "Pupil", new Vector3(0f, 0f, EyeSize * 0.47f), new Vector3(EyeSize * 0.24f, EyeSize * 0.24f, EyeSize * 0.08f), pupil);
        GameObject lidObject = Prims.Ball(t, "Eyelid", Vector3.zero, new Vector3(EyeSize * 1.04f, EyeSize * 0.02f, EyeSize * 1.04f), white);
        lidObject.SetActive(false);
        eyelid = lidObject.transform;
        if (limbs)
        {
            foreach (float side in new[] { -1f, 1f })
            {
                GameObject arm = Prims.Box(t, "LittleArm", new Vector3(side * EyeSize * 0.55f, -EyeSize * 0.12f, EyeSize * 0.1f), new Vector3(0.05f, 0.05f, 0.18f), limb);
                arm.transform.localRotation = Quaternion.Euler(25f, side * -20f, 0f);
                Prims.Ball(t, "LittleHand", new Vector3(side * EyeSize * 0.6f, -EyeSize * 0.22f, EyeSize * 0.32f), Vector3.one * 0.07f, limb);
                GameObject leg = Prims.Box(t, "LittleLeg", new Vector3(side * EyeSize * 0.2f, -EyeSize * 0.62f, 0f), new Vector3(0.05f, 0.16f, 0.05f), limb);
                leg.transform.localRotation = Quaternion.Euler(10f, 0f, side * 8f);
                Prims.Box(t, "LittleFoot", new Vector3(side * EyeSize * 0.22f, -EyeSize * 0.84f, 0.03f), new Vector3(0.07f, 0.035f, 0.1f), limb);
            }
        }

        return t;
    }

    private void Build()
    {
        if (built)
        {
            return;
        }

        mech = transform.Find("Mech");
        pilot = mech != null ? mech.Find("Pilot") : null;
        if (pilot == null)
        {
            return;
        }

        built = true;
        foreach (string part in new[] { "EyeL", "EyeR" })
        {
            Transform old = mech.Find(part);
            if (old != null && old.TryGetComponent(out Renderer renderer))
            {
                renderer.enabled = false;
            }
        }

        if (pilot.TryGetComponent(out Renderer pilotRenderer))
        {
            pilotRenderer.enabled = false;
        }

        Material white = RuntimeMaterials.Lit(new Color(0.96f, 0.95f, 0.92f), "Pilot_EyeWhite");
        Material iris = RuntimeMaterials.Glow(new Color(0.35f, 0.85f, 0.45f), "Pilot_EyeIris", 0.4f);
        Material pupil = RuntimeMaterials.Lit(new Color(0.03f, 0.03f, 0.04f), "Pilot_EyePupil");
        Material limb = RuntimeMaterials.Lit(new Color(0.45f, 0.9f, 0.35f), "AlienGreenLimb");
        GameObject holder = new GameObject("EyePilot");
        holder.transform.SetParent(pilot, false);
        Vector3 scale = pilot.localScale;
        holder.transform.localScale = new Vector3(1f / Mathf.Max(0.01f, scale.x), 1f / Mathf.Max(0.01f, scale.y), 1f / Mathf.Max(0.01f, scale.z));
        holder.transform.localPosition = new Vector3(0f, 0.25f, 0f);
        root = BuildEyeball(holder.transform, "Eyeball", white, iris, pupil, true, limb, out gaze, out lid);
        this.pupil = gaze.Find("Pupil");
        if (this.pupil != null)
        {
            pupilScale = this.pupil.localScale;
        }
        bool owner = health != null && health.IsOwner;
        foreach (Renderer renderer in holder.GetComponentsInChildren<Renderer>(true))
        {
            renderer.shadowCastingMode = owner ? ShadowCastingMode.ShadowsOnly : ShadowCastingMode.On;
        }
    }

    private void Update()
    {
        if (!built)
        {
            Build();
            if (!built)
            {
                return;
            }
        }

        bool wanted = health == null || !health.IsDown;
        if (wanted != shown)
        {
            shown = wanted;
            root.gameObject.SetActive(shown);
        }

        if (!shown)
        {
            return;
        }

        float deltaTime = Time.deltaTime;
        pickTimer -= deltaTime;
        if (focusTimer > 0f && focusTarget != null)
        {
            focusTimer -= deltaTime;
            lookPoint = focusTarget.position;
            hasPoint = true;
        }
        else if (pickTimer <= 0f)
        {
            focusTimer = 0f;
            pickTimer = PickInterval;
            hasPoint = PickInterest(out lookPoint);
        }

        focusAmount = Mathf.MoveTowards(focusAmount, focusTimer > 0f ? 1f : 0f, deltaTime * 5f);
        if (pupil != null)
        {
            float squeeze = Mathf.Lerp(1f, 0.55f, focusAmount);
            pupil.localScale = new Vector3(pupilScale.x * squeeze, pupilScale.y * squeeze, pupilScale.z);
        }

        Vector3 forward = mech.forward;
        Vector3 wantedDirection;
        if (hasPoint)
        {
            wantedDirection = lookPoint - root.position;
        }
        else
        {
            idleSwing += deltaTime * 0.6f;
            wantedDirection = Quaternion.AngleAxis(Mathf.Sin(idleSwing) * 25f, Vector3.up) * Quaternion.AngleAxis(Mathf.Sin(idleSwing * 0.7f) * 8f, mech.right) * forward;
        }

        if (wantedDirection.sqrMagnitude < 0.0001f)
        {
            wantedDirection = forward;
        }

        Vector3 clamped = Vector3.RotateTowards(forward, wantedDirection.normalized, MaxTurn * Mathf.Deg2Rad, 0f);
        Quaternion target = Quaternion.LookRotation(clamped, mech.up);
        gaze.rotation = Quaternion.Slerp(gaze.rotation, target, Mathf.Min(1f, deltaTime * 9f));
        Blink(deltaTime);
    }

    private void Blink(float deltaTime)
    {
        if (blinkPhase < 0f)
        {
            blinkTimer -= deltaTime;
            if (blinkTimer <= 0f)
            {
                blinkPhase = 0f;
                lid.gameObject.SetActive(true);
            }

            return;
        }

        blinkPhase += deltaTime / 0.16f;
        float closed = 1f - Mathf.Abs(blinkPhase * 2f - 1f);
        lid.localScale = new Vector3(EyeSize * 1.04f, EyeSize * Mathf.Max(0.02f, closed) * 1.04f, EyeSize * 1.04f);
        if (blinkPhase >= 1f)
        {
            blinkPhase = -1f;
            blinkTimer = Random.Range(2.5f, 6f);
            lid.gameObject.SetActive(false);
        }
    }

    private bool PickInterest(out Vector3 point)
    {
        point = Vector3.zero;
        Vector3 eye = root.position;
        Vector3 forward = mech.forward;
        float best = 0f;

        foreach (PlayerNetwork player in PlayerNetwork.All)
        {
            if (player == null)
            {
                continue;
            }

            PlayerCarry carry = player.GetComponent<PlayerCarry>();
            if (carry != null && carry.LaserShown)
            {
                Consider(carry.LaserPoint, 30f, 10f, eye, forward, ref best, ref point);
            }

            if (player.gameObject == gameObject)
            {
                continue;
            }

            PlayerVoice voice = player.GetComponent<PlayerVoice>();
            PlayerHealth other = player.GetComponent<PlayerHealth>();
            if (voice != null && voice.Speaking && other != null && !other.IsDown)
            {
                Consider(player.transform.position + Vector3.up * 2f, 16f, 6f, eye, forward, ref best, ref point);
            }
        }

        enemyRefresh -= PickInterval * 0.25f;
        if (enemyRefresh <= 0f)
        {
            enemyRefresh = 1f;
            enemies.Clear();
            enemies.AddRange(FindObjectsByType<EnemyHealth>(FindObjectsSortMode.None));
        }

        foreach (EnemyHealth enemy in enemies)
        {
            if (enemy != null && !enemy.IsDead)
            {
                Consider(enemy.transform.position + Vector3.up * 1.2f, 18f, 5f, eye, forward, ref best, ref point);
            }
        }

        if (ItemNet.Instance != null)
        {
            foreach (LootItem item in ItemNet.Instance.Items)
            {
                if (item != null && !item.IsHeld && !item.Stowed && item.Def.Loot)
                {
                    Consider(item.transform.position, 8f, item.Kind == ItemKind.GravityPearl ? 3.5f : 2f, eye, forward, ref best, ref point);
                }
            }
        }

        return best > 0f;
    }

    private static void Consider(Vector3 target, float range, float weight, Vector3 eye, Vector3 forward, ref float best, ref Vector3 point)
    {
        Vector3 offset = target - eye;
        float distance = offset.magnitude;
        if (distance > range || distance < 0.4f)
        {
            return;
        }

        float facing = Vector3.Dot(forward, offset / distance);
        if (facing < -0.2f)
        {
            return;
        }

        float score = weight * (1f - distance / range) * (0.6f + 0.4f * facing);
        if (score > best)
        {
            best = score;
            point = target;
        }
    }
}
