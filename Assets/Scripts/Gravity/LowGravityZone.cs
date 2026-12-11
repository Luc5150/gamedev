using System.Collections.Generic;
using UnityEngine;

public class LowGravityZone : MonoBehaviour
{
    public const float FallScale = 0.33f;

    private static readonly List<LowGravityZone> zones = new List<LowGravityZone>();
    private static readonly List<Vector3> highSpots = new List<Vector3>();
    private static readonly Collider[] overlap = new Collider[64];

    private readonly List<Transform> motes = new List<Transform>();
    private readonly List<Vector3> moteHomes = new List<Vector3>();
    private Vector3 center;
    private float radius;
    private float bottom;
    private float top;
    private bool localInside;
    private GUIStyle style;

    public static IReadOnlyList<Vector3> HighSpots => highSpots;

    public static float ScaleAt(Vector3 point)
    {
        for (int i = 0; i < zones.Count; i++)
        {
            if (zones[i] != null && zones[i].Contains(point))
            {
                return FallScale;
            }
        }

        return 1f;
    }

    public static void Build(FacilityGenerator generator, CavernLayout layout, System.Random random, Transform parent)
    {
        highSpots.Clear();
        if (!GameFeatures.GravityFeatures)
        {
            return;
        }

        Transform root = new GameObject("GravityFeatures").transform;
        root.SetParent(parent, false);

        CavernChamber chamber = layout.LowGravityChamber;
        if (chamber != null)
        {
            BuildZone(chamber, random, root);
        }

        for (int attempt = 0; attempt < 12; attempt++)
        {
            Vector3 point = generator.RandomFloorPoint(attempt % 2 == 1, random);
            if (point == Vector3.zero || generator.InTrainCorridor(new Vector2(point.x, point.z), 1.5f) || generator.NearStart(point, 25f))
            {
                continue;
            }

            GravityStone.Create(point, root);
            break;
        }
    }

    private static void BuildZone(CavernChamber chamber, System.Random random, Transform root)
    {
        GameObject holder = new GameObject("LowGravityCave");
        holder.transform.SetParent(root, false);
        LowGravityZone zone = holder.AddComponent<LowGravityZone>();
        zone.center = chamber.FloorPoint(chamber.Center);
        zone.radius = chamber.OuterRadius + 1f;
        zone.bottom = chamber.Floor - 3f;
        zone.top = chamber.Floor + chamber.DomeHeight + 3f;
        holder.transform.position = zone.center;

        Material rock = RuntimeMaterials.Lit(new Color(0.42f, 0.44f, 0.55f), "FloatingRock");
        Material mote = RuntimeMaterials.Glow(new Color(0.55f, 0.85f, 1f), "GravityMote", 3f);
        int platforms = 4 + random.Next(2);
        float maxHeight = Mathf.Max(6f, chamber.DomeHeight - 4f);
        for (int i = 0; i < platforms; i++)
        {
            float angle = (i + (float)random.NextDouble() * 0.6f) / platforms * Mathf.PI * 2f;
            float distance = chamber.InnerRadius * Mathf.Lerp(0.25f, 0.75f, (float)random.NextDouble());
            float height = Mathf.Lerp(5f, maxHeight, (i + 1f) / platforms);
            Vector3 local = new Vector3(Mathf.Cos(angle) * distance, height, Mathf.Sin(angle) * distance);
            Vector3 size = new Vector3(Mathf.Lerp(2.6f, 4f, (float)random.NextDouble()), 0.7f, Mathf.Lerp(2.6f, 4f, (float)random.NextDouble()));
            GameObject slab = Prims.Box(holder.transform, "FloatingRock", local, size, rock, true);
            slab.transform.localRotation = Quaternion.Euler(0f, (float)random.NextDouble() * 360f, 0f);
            highSpots.Add(holder.transform.TransformPoint(local + Vector3.up * 0.4f));
        }

        for (int i = 0; i < 36; i++)
        {
            float angle = (float)random.NextDouble() * Mathf.PI * 2f;
            float distance = chamber.Radius * Mathf.Sqrt((float)random.NextDouble());
            Vector3 local = new Vector3(Mathf.Cos(angle) * distance, Mathf.Lerp(0.5f, maxHeight, (float)random.NextDouble()), Mathf.Sin(angle) * distance);
            GameObject dot = Prims.Ball(holder.transform, "GravityMote", local, Vector3.one * 0.12f, mote);
            zone.motes.Add(dot.transform);
            zone.moteHomes.Add(local);
        }

        Prims.PointLight(holder.transform, new Vector3(0f, maxHeight * 0.6f, 0f), new Color(0.5f, 0.75f, 1f), chamber.Radius * 2f, 2.5f);
    }

    private bool Contains(Vector3 point)
    {
        if (point.y < bottom || point.y > top)
        {
            return false;
        }

        Vector2 flat = new Vector2(point.x - center.x, point.z - center.z);
        return flat.sqrMagnitude <= radius * radius;
    }

    private void OnEnable()
    {
        zones.Add(this);
    }

    private void OnDisable()
    {
        zones.Remove(this);
    }

    private void FixedUpdate()
    {
        Vector3 middle = new Vector3(center.x, (bottom + top) * 0.5f, center.z);
        Vector3 half = new Vector3(radius, (top - bottom) * 0.5f, radius);
        int count = Physics.OverlapBoxNonAlloc(middle, half, overlap, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore);
        HashSet<Rigidbody> pushed = null;
        for (int i = 0; i < count; i++)
        {
            Rigidbody body = overlap[i].attachedRigidbody;
            if (body == null || body.isKinematic || !body.useGravity || !Contains(body.position))
            {
                continue;
            }

            pushed ??= new HashSet<Rigidbody>();
            if (pushed.Add(body))
            {
                body.AddForce(-Physics.gravity * (1f - FallScale), ForceMode.Acceleration);
            }
        }
    }

    private void Update()
    {
        float time = Time.time;
        for (int i = 0; i < motes.Count; i++)
        {
            Vector3 home = moteHomes[i];
            motes[i].localPosition = home + new Vector3(Mathf.Sin(time * 0.3f + i), Mathf.Sin(time * 0.5f + i * 1.7f) * 1.5f, Mathf.Cos(time * 0.35f + i * 0.6f));
        }

        PlayerMotor local = null;
        foreach (PlayerMotor motor in PlayerMotor.All)
        {
            if (motor != null && motor.IsLocallyControlled)
            {
                local = motor;
                break;
            }
        }

        localInside = local != null && Contains(local.transform.position);
    }

    private void OnGUI()
    {
        if (!localInside)
        {
            return;
        }

        style ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 20, fontStyle = FontStyle.Bold };
        style.normal.textColor = new Color(0.6f, 0.85f, 1f);
        GUI.Label(new Rect(Screen.width * 0.5f - 200f, 20f, 400f, 30f), "LOW GRAVITY", style);
    }
}
