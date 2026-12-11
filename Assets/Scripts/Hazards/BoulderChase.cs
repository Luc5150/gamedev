using System.Collections.Generic;
using UnityEngine;

public class BoulderChase : MonoBehaviour
{
    public const int RelicIdBase = 1500;
    private const float Radius = 1.75f;
    private const float DropTime = 0.7f;
    private const float WarnTime = 0.9f;
    private const float TopSpeed = 8.5f;
    private const float Acceleration = 4.5f;

    private static readonly List<BoulderChase> all = new List<BoulderChase>();

    public static IReadOnlyList<BoulderChase> All => all;
    public int Index { get; private set; }
    public int RelicId => RelicIdBase + Index;
    public Vector3 RelicSpot { get; private set; }
    public bool Triggered { get; private set; }
    public bool Rolling => Triggered && !finished;

    private readonly List<Vector3> path = new List<Vector3>();
    private readonly HashSet<Object> struck = new HashSet<Object>();
    private Transform boulder;
    private Vector3 hangPoint;
    private float clock;
    private float travelled;
    private float speed;
    private float pathLength;
    private bool finished;
    private float noiseTimer;

    public static BoulderChase Create(int index, KitRoom room, CavernLayout layout, Transform parent)
    {
        GameObject root = new GameObject("BoulderChase_" + index);
        root.transform.SetParent(parent, false);
        BoulderChase chase = root.AddComponent<BoulderChase>();
        chase.Index = index;
        chase.Build(room, layout);
        return chase;
    }

    private void Awake()
    {
        all.Add(this);
    }

    private void OnDestroy()
    {
        all.Remove(this);
    }

    private Vector3 Ground(CavernLayout layout, Vector2 local, KitRoom room, float lift)
    {
        Vector2 world = room.ToWorld(local);
        return new Vector3(world.x, layout.SampleFloor(world) + lift, world.y);
    }

    private void Build(KitRoom room, CavernLayout layout)
    {
        Material stone = RuntimeMaterials.Lit(new Color(0.42f, 0.38f, 0.34f), "Hazard_ChaseStone");
        Material gold = RuntimeMaterials.Glow(new Color(1f, 0.78f, 0.25f), "Hazard_ChaseGold", 0.6f);
        Vector3 pedestal = Ground(layout, new Vector2(12.5f, 0f), room, 0f);
        Vector2 forward = CavernLayout.DirectionVector(room.Forward);
        Quaternion facing = Quaternion.LookRotation(new Vector3(-forward.x, 0f, -forward.y));
        GameObject stand = Prims.Box(transform, "Pedestal", Vector3.zero, new Vector3(1.3f, 1.1f, 1.3f), stone, true);
        stand.transform.SetPositionAndRotation(pedestal + Vector3.up * 0.55f, facing);
        GameObject rim = Prims.Box(transform, "PedestalRim", Vector3.zero, new Vector3(1.5f, 0.12f, 1.5f), gold);
        rim.transform.SetPositionAndRotation(pedestal + Vector3.up * 1.12f, facing);
        RelicSpot = pedestal + Vector3.up * 1.45f;
        Prims.PointLight(transform, RelicSpot + Vector3.up * 1.2f - transform.position, new Color(1f, 0.8f, 0.4f), 9f, 1.6f);

        for (float x = 16.5f; x >= -27f; x -= 0.5f)
        {
            path.Add(Ground(layout, new Vector2(x, 0f), room, Radius));
        }

        pathLength = (path.Count - 1) * 0.5f;
        hangPoint = path[0] + Vector3.up * 3.1f;
        GameObject ball = Prims.Ball(transform, "Boulder", Vector3.zero, Vector3.one * Radius * 2f, stone);
        ball.transform.position = hangPoint;
        boulder = ball.transform;
        foreach (Renderer renderer in GetComponentsInChildren<Renderer>(true))
        {
            renderer.renderingLayerMask = FacilityGenerator.CaveLightLayer;
        }
    }

    public void Trigger()
    {
        if (Triggered)
        {
            return;
        }

        Triggered = true;
        clock = 0f;
        SynthSounds.PlayAt("crack", hangPoint, 1f, 0.7f, 50f);
        SynthSounds.PlayAt("rumble", hangPoint, 1f, 0.6f, 70f);
        ShakeLocal(hangPoint, 30f, 0.35f, 0.8f);
    }

    private Vector3 PointAt(float s)
    {
        float f = Mathf.Clamp(s, 0f, pathLength) / 0.5f;
        int i = Mathf.Min(Mathf.FloorToInt(f), path.Count - 2);
        return Vector3.Lerp(path[i], path[i + 1], f - i);
    }

    private void Update()
    {
        if (!Triggered || finished || boulder == null)
        {
            return;
        }

        float deltaTime = Time.deltaTime;
        clock += deltaTime;
        if (clock < WarnTime)
        {
            boulder.position = hangPoint + Random.insideUnitSphere * 0.08f;
            return;
        }

        if (clock < WarnTime + DropTime)
        {
            float t = (clock - WarnTime) / DropTime;
            boulder.position = Vector3.Lerp(hangPoint, path[0], t * t);
            if (clock + deltaTime >= WarnTime + DropTime)
            {
                SynthSounds.PlayAt("thud", path[0], 1f, 0.5f, 50f);
                ShakeLocal(path[0], 25f, 0.6f, 0.4f);
            }

            return;
        }

        Vector3 before = boulder.position;
        speed = Mathf.MoveTowards(speed, TopSpeed, Acceleration * deltaTime);
        travelled += speed * deltaTime;
        Vector3 next = PointAt(travelled);
        boulder.position = next;
        Vector3 moved = next - before;
        moved.y = 0f;
        if (moved.sqrMagnitude > 0.000001f)
        {
            Vector3 axis = Vector3.Cross(Vector3.up, moved.normalized);
            boulder.Rotate(axis, moved.magnitude / Radius * Mathf.Rad2Deg, Space.World);
        }

        ShakeLocal(next, 14f, 0.15f, 0.1f);
        if (!Net.IsActive || Net.IsServer)
        {
            ServerHits(moved);
        }

        if (travelled >= pathLength)
        {
            Crumble();
        }
    }

    private void ServerHits(Vector3 moved)
    {
        Vector3 center = boulder.position;
        Vector3 push = moved.sqrMagnitude > 0.0001f ? moved.normalized : Vector3.forward;
        noiseTimer -= Time.deltaTime;
        if (noiseTimer <= 0f)
        {
            noiseTimer = 0.5f;
            Stealth.MakeNoise(center, 24f);
        }

        foreach (PlayerHealth player in PlayerHealth.All)
        {
            if (player == null || player.IsGhost || struck.Contains(player))
            {
                continue;
            }

            Vector3 offset = player.transform.position + Vector3.up - center;
            if (offset.magnitude < Radius + 0.7f)
            {
                struck.Add(player);
                if (!player.IsDown)
                {
                    player.TakeHit(2);
                }

                MechBody mech = player.GetComponent<MechBody>();
                if (mech != null)
                {
                    mech.ShoveRpc(push * 15f + Vector3.up * 5f, true);
                }
            }
        }

        foreach (EnemyChaser chaser in FindObjectsByType<EnemyChaser>(FindObjectsSortMode.None))
        {
            if (chaser == null || struck.Contains(chaser))
            {
                continue;
            }

            if ((chaser.transform.position + Vector3.up - center).magnitude < Radius + 1f)
            {
                struck.Add(chaser);
                chaser.Knockback(push * 14f + Vector3.up * 6f);
                EnemyHealth health = chaser.GetComponent<EnemyHealth>();
                if (health != null && !health.IsDead)
                {
                    health.TakeDamage(5);
                }
            }
        }
    }

    private void Crumble()
    {
        finished = true;
        Vector3 at = boulder.position;
        Material stone = boulder.GetComponent<Renderer>().sharedMaterial;
        Destroy(boulder.gameObject);
        SynthSounds.PlayAt("boom", at, 0.8f, 0.7f, 60f);
        ShakeLocal(at, 25f, 0.5f, 0.5f);
        for (int i = 0; i < 7; i++)
        {
            GameObject chunk = Prims.Box(transform, "BoulderChunk", Vector3.zero, Vector3.one * Random.Range(0.5f, 1.1f), stone, true);
            chunk.transform.SetPositionAndRotation(at + Random.insideUnitSphere * 1.2f, Random.rotation);
            chunk.GetComponent<Renderer>().renderingLayerMask = FacilityGenerator.CaveLightLayer;
            Rigidbody body = chunk.AddComponent<Rigidbody>();
            body.mass = 20f;
            body.linearVelocity = Random.insideUnitSphere * 4f + Vector3.up * 2f;
            Destroy(chunk, 8f);
        }
    }

    private static void ShakeLocal(Vector3 at, float range, float strength, float seconds)
    {
        if (PlayerGear.Local != null && Vector3.Distance(PlayerGear.Local.transform.position, at) < range)
        {
            HazardFx.Shake(strength, seconds);
        }
    }
}
