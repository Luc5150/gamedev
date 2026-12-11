using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

public class BlastDoor : MonoBehaviour
{
    public const int MaxDoors = 6;
    private const float PanelHeight = 4.6f;
    private const float PanelWidth = 4.4f;

    private static readonly List<BlastDoor> all = new List<BlastDoor>();

    private Transform panel;
    private BoxCollider blocker;
    private NavMeshObstacle obstacle;
    private Renderer lamp;
    private Material openLamp;
    private Material closedLamp;
    private float closed01;
    private bool wantClosed;

    public static IReadOnlyList<BlastDoor> All => all;
    public int Index { get; private set; }
    public Vector2 MapPoint => new Vector2(transform.position.x, transform.position.z);
    public bool Closed => wantClosed;

    public static void Build(FacilityGenerator generator, CavernLayout layout, System.Random random, Transform parent)
    {
        all.Clear();
        List<Vector3> points = new List<Vector3>();
        List<Vector3> facings = new List<Vector3>();
        foreach (CavernTunnel tunnel in layout.Tunnels)
        {
            if (tunnel.Rail || tunnel.Rift || tunnel.Cliff || tunnel.From < 0 || tunnel.To < 0 || tunnel.Length < 10f)
            {
                continue;
            }

            for (int end = 0; end < 2; end++)
            {
                CavernChamber chamber = layout.Chambers[end == 0 ? tunnel.From : tunnel.To];
                for (float step = 0f; step < tunnel.Length * 0.5f; step += 0.5f)
                {
                    float s = end == 0 ? step : tunnel.Length - step;
                    Vector2 point = tunnel.PointAt(s);
                    float gap = (point - chamber.Center).magnitude - chamber.RadiusAt(point);
                    if (gap < 1.6f)
                    {
                        continue;
                    }

                    Vector2 ahead = tunnel.PointAt(Mathf.Clamp(s + 0.5f, 0f, tunnel.Length)) - tunnel.PointAt(Mathf.Clamp(s - 0.5f, 0f, tunnel.Length));
                    if (generator.InTrainCorridor(point, 2f) || ahead.sqrMagnitude < 0.0001f)
                    {
                        break;
                    }

                    points.Add(new Vector3(point.x, layout.SampleFloor(point), point.y));
                    facings.Add(new Vector3(ahead.x, 0f, ahead.y).normalized);
                    break;
                }
            }
        }

        Transform root = new GameObject("BlastDoors").transform;
        root.SetParent(parent, false);
        List<int> order = new List<int>();
        for (int i = 0; i < points.Count; i++)
        {
            order.Add(i);
        }

        for (int i = order.Count - 1; i > 0; i--)
        {
            int swap = random.Next(i + 1);
            (order[i], order[swap]) = (order[swap], order[i]);
        }

        foreach (int pick in order)
        {
            if (all.Count >= MaxDoors)
            {
                break;
            }

            bool crowded = false;
            foreach (BlastDoor door in all)
            {
                if (Vector3.Distance(door.transform.position, points[pick]) < 30f)
                {
                    crowded = true;
                    break;
                }
            }

            if (!crowded)
            {
                Create(points[pick], facings[pick], root);
            }
        }
    }

    private static void Create(Vector3 point, Vector3 facing, Transform parent)
    {
        GameObject root = new GameObject("BlastDoor_" + (all.Count + 1));
        root.transform.SetParent(parent, false);
        root.transform.SetPositionAndRotation(point, Quaternion.LookRotation(facing));
        Material frameMaterial = RuntimeMaterials.Lit(new Color(0.3f, 0.3f, 0.33f), "BlastDoorFrame");
        Material panelMaterial = RuntimeMaterials.Lit(new Color(0.75f, 0.55f, 0.15f), "BlastDoorPanel");
        Prims.Box(root.transform, "DoorFrameTop", new Vector3(0f, PanelHeight + 0.15f, 0f), new Vector3(PanelWidth + 0.6f, 0.3f, 0.5f), frameMaterial);
        Prims.Box(root.transform, "DoorFrameL", new Vector3(-PanelWidth * 0.5f - 0.15f, PanelHeight * 0.5f, 0f), new Vector3(0.3f, PanelHeight, 0.5f), frameMaterial);
        Prims.Box(root.transform, "DoorFrameR", new Vector3(PanelWidth * 0.5f + 0.15f, PanelHeight * 0.5f, 0f), new Vector3(0.3f, PanelHeight, 0.5f), frameMaterial);
        GameObject panelObject = Prims.Box(root.transform, "DoorPanel", new Vector3(0f, PanelHeight * 0.5f + PanelHeight, 0f), new Vector3(PanelWidth, PanelHeight, 0.25f), panelMaterial);
        BlastDoor door = root.AddComponent<BlastDoor>();
        door.Index = all.Count;
        door.panel = panelObject.transform;
        door.blocker = root.AddComponent<BoxCollider>();
        door.blocker.center = new Vector3(0f, PanelHeight * 0.5f, 0f);
        door.blocker.size = new Vector3(PanelWidth, PanelHeight, 0.4f);
        door.blocker.enabled = false;
        door.obstacle = root.AddComponent<NavMeshObstacle>();
        door.obstacle.shape = NavMeshObstacleShape.Box;
        door.obstacle.center = door.blocker.center;
        door.obstacle.size = door.blocker.size;
        door.obstacle.carving = true;
        door.obstacle.enabled = false;
        door.openLamp = RuntimeMaterials.Glow(new Color(0.3f, 1f, 0.4f), "BlastDoorOpen", 2f);
        door.closedLamp = RuntimeMaterials.Glow(new Color(1f, 0.2f, 0.1f), "BlastDoorClosed", 2f);
        door.lamp = Prims.Box(root.transform, "DoorLamp", new Vector3(0f, PanelHeight + 0.45f, -0.3f), new Vector3(0.4f, 0.2f, 0.1f), door.openLamp).GetComponent<Renderer>();
        TextMesh label = Prims.Label(root.transform, "DoorNumber", new Vector3(0f, PanelHeight + 0.85f, -0.3f), 0.05f, new Color(1f, 0.85f, 0.4f), "DOOR " + (door.Index + 1));
        label.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
        all.Add(door);
    }

    public static void ApplyMask(int mask)
    {
        foreach (BlastDoor door in all)
        {
            if (door != null)
            {
                door.SetClosed((mask & (1 << door.Index)) != 0);
            }
        }
    }

    private void SetClosed(bool value)
    {
        if (value == wantClosed)
        {
            return;
        }

        wantClosed = value;
        lamp.sharedMaterial = value ? closedLamp : openLamp;
        blocker.enabled = value;
        obstacle.enabled = value;
        SynthSounds.PlayAt("rumble", transform.position + Vector3.up * 2f, 0.8f, 1.3f, 40f);
    }

    private void Update()
    {
        closed01 = Mathf.MoveTowards(closed01, wantClosed ? 1f : 0f, Time.deltaTime * 2.5f);
        panel.localPosition = new Vector3(0f, PanelHeight * 0.5f + PanelHeight * (1f - closed01), 0f);
    }

    private void OnDestroy()
    {
        all.Remove(this);
    }
}
