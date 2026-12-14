using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

public class CaveDoor : MonoBehaviour
{
    public const int MaxDoors = CaveDoorLimits.MaxDoors;
    public const float OpeningWidth = CaveDoorLimits.OpeningWidth;
    public const float OpeningHeight = CaveDoorLimits.OpeningHeight;
    private const float OpenAngle = 100f;
    private const float UseReach = 3.4f;
    private const float BumpSpeed = 4.2f;
    private const float MonsterReach = 2.4f;

    private static readonly List<CaveDoor> all = new List<CaveDoor>();
    private static readonly List<CavernTunnel> doorTunnels = new List<CavernTunnel>();
    private static readonly List<NavMeshAgent> agents = new List<NavMeshAgent>();
    private static Material[] woodMaterials;
    private static Material ironMaterial;
    private static float nextAgentScan;
    private static float nextMonsterCheck;
    private static float lastRequest;

    private Transform hinge;
    private Collider leafCollider;
    private float angle;
    private float targetAngle;
    private float swingSpeed = 160f;
    private bool open;
    private float bornAt;

    public static IReadOnlyList<CaveDoor> All => all;
    public int Index { get; private set; }
    public bool IsOpen => open;

    public static bool HasDoor(CavernTunnel tunnel)
    {
        return doorTunnels.Contains(tunnel);
    }

    public static bool NearDoor(Vector3 point, float radius)
    {
        foreach (CaveDoor door in all)
        {
            if (door != null && (door.transform.position - point).sqrMagnitude < radius * radius)
            {
                return true;
            }
        }

        return false;
    }

    public static List<Vector4> PickSpots(CavernLayout layout)
    {
        return CaveDoorPlanner.PickSpots(layout, doorTunnels);
    }

    public static void Build(CavernLayout layout, List<Vector4> spots, Transform frameParent, Transform leafParent)
    {
        all.Clear();
        woodMaterials = new[]
        {
            RuntimeMaterials.Lit(new Color(0.42f, 0.29f, 0.17f), "CaveDoorWoodA"),
            RuntimeMaterials.Lit(new Color(0.36f, 0.24f, 0.14f), "CaveDoorWoodB"),
            RuntimeMaterials.Lit(new Color(0.48f, 0.34f, 0.2f), "CaveDoorWoodC")
        };
        ironMaterial = RuntimeMaterials.Lit(new Color(0.22f, 0.2f, 0.19f), "CaveDoorIron");
        Transform frames = new GameObject("CaveDoorFrames").transform;
        frames.SetParent(frameParent, false);
        for (int i = 0; i < spots.Count && i < doorTunnels.Count; i++)
        {
            Vector4 spot = spots[i];
            Vector3 point = new Vector3(spot.x, spot.y, spot.z);
            CavernTunnel tunnel = doorTunnels[i];
            float ceiling = Mathf.Max(layout.SampleCeiling(new Vector2(point.x, point.z)), point.y + tunnel.Headroom);
            Create(i, point, Quaternion.Euler(0f, spot.w, 0f), tunnel.Width, ceiling - point.y, frames, leafParent);
        }

        HazardNet net = HazardNet.Instance;
        if (net != null)
        {
            ApplyState(net.DoorOpenMask, net.DoorSideMask, true);
        }
    }

    private static Material Wood(int index)
    {
        return woodMaterials[((index % woodMaterials.Length) + woodMaterials.Length) % woodMaterials.Length];
    }

    private static void Create(int index, Vector3 point, Quaternion facing, float tunnelWidth, float headroom, Transform frames, Transform leafParent)
    {
        Transform frame = new GameObject("CaveDoorFrame_" + index).transform;
        frame.SetParent(frames, false);
        frame.SetPositionAndRotation(point, facing);
        float half = OpeningWidth * 0.5f;
        float reach = tunnelWidth * 0.5f + 1.6f;
        float top = headroom + 1.5f;
        Piece(frame, "DoorPostL", new Vector3(-half - 0.15f, (OpeningHeight + 0.3f) * 0.5f, 0f), new Vector3(0.3f, OpeningHeight + 0.3f, 0.36f), Wood(1), true);
        Piece(frame, "DoorPostR", new Vector3(half + 0.15f, (OpeningHeight + 0.3f) * 0.5f, 0f), new Vector3(0.3f, OpeningHeight + 0.3f, 0.36f), Wood(1), true);
        Piece(frame, "DoorLintel", new Vector3(0f, OpeningHeight + 0.15f, 0f), new Vector3(OpeningWidth + 0.9f, 0.3f, 0.4f), Wood(2), true);
        int plankIndex = 0;
        for (int side = -1; side <= 1; side += 2)
        {
            for (float x = half + 0.3f; x < reach; x += 0.55f)
            {
                float width = Mathf.Min(0.55f, reach - x);
                float lean = ((plankIndex * 37) % 7 - 3) * 0.6f;
                Piece(frame, "WallPlank", new Vector3(side * (x + width * 0.5f), top * 0.5f - 0.3f, ((plankIndex * 13) % 3 - 1) * 0.03f), new Vector3(width - 0.03f, top + 0.6f, 0.16f), Wood(plankIndex), true).transform.localRotation = Quaternion.Euler(0f, 0f, lean);
                plankIndex++;
            }
        }

        float above = top - OpeningHeight - 0.3f;
        if (above > 0.1f)
        {
            for (float y = OpeningHeight + 0.3f; y < top; y += 0.5f)
            {
                Piece(frame, "TopPlank", new Vector3(0f, y + 0.25f, 0.02f), new Vector3(OpeningWidth + 0.6f, 0.47f, 0.14f), Wood(plankIndex++), true);
            }
        }

        Piece(frame, "WallBrace", new Vector3(-half - 1.2f, 1.6f, -0.12f), new Vector3(0.14f, 3f, 0.08f), Wood(2), false).transform.localRotation = Quaternion.Euler(0f, 0f, 35f);
        Piece(frame, "WallBrace", new Vector3(half + 1.2f, 1.6f, -0.12f), new Vector3(0.14f, 3f, 0.08f), Wood(0), false).transform.localRotation = Quaternion.Euler(0f, 0f, -35f);

        GameObject root = new GameObject("CaveDoor_" + index);
        root.transform.SetParent(leafParent, false);
        root.transform.SetPositionAndRotation(point, facing);
        CaveDoor door = root.AddComponent<CaveDoor>();
        door.Index = index;
        door.bornAt = Time.time;
        door.hinge = new GameObject("Hinge").transform;
        door.hinge.SetParent(root.transform, false);
        door.hinge.localPosition = new Vector3(-half + 0.02f, CaveDoorLimits.LeafGap, 0f);
        float leafWidth = OpeningWidth - 0.06f;
        float leafHeight = OpeningHeight - CaveDoorLimits.LeafGap - 0.05f;
        int boards = 5;
        for (int b = 0; b < boards; b++)
        {
            float w = leafWidth / boards;
            Piece(door.hinge, "DoorBoard", new Vector3(w * (b + 0.5f), leafHeight * 0.5f + 0.03f - (b % 2) * 0.04f, 0f), new Vector3(w - 0.025f, leafHeight - (b % 2) * 0.08f, 0.1f), Wood(b + index), false);
        }

        for (int side = -1; side <= 1; side += 2)
        {
            Piece(door.hinge, "DoorBrace", new Vector3(leafWidth * 0.5f, 0.55f, side * 0.07f), new Vector3(leafWidth - 0.1f, 0.18f, 0.05f), Wood(2), false);
            Piece(door.hinge, "DoorBrace", new Vector3(leafWidth * 0.5f, leafHeight - 0.55f, side * 0.07f), new Vector3(leafWidth - 0.1f, 0.18f, 0.05f), Wood(2), false);
            Piece(door.hinge, "DoorBrace", new Vector3(leafWidth * 0.5f, leafHeight * 0.5f, side * 0.07f), new Vector3(0.16f, Mathf.Sqrt(leafWidth * leafWidth + leafHeight * leafHeight) * 0.78f, 0.05f), Wood(1), false).transform.localRotation = Quaternion.Euler(0f, 0f, -Mathf.Atan2(leafWidth, leafHeight - 1.1f) * Mathf.Rad2Deg);
            Piece(door.hinge, "DoorHandle", new Vector3(leafWidth - 0.3f, 1.25f, side * 0.1f), new Vector3(0.08f, 0.3f, 0.06f), ironMaterial, false);
            Piece(door.hinge, "DoorStrap", new Vector3(0.35f, 0.55f, side * 0.1f), new Vector3(0.7f, 0.07f, 0.02f), ironMaterial, false);
            Piece(door.hinge, "DoorStrap", new Vector3(0.35f, leafHeight - 0.55f, side * 0.1f), new Vector3(0.7f, 0.07f, 0.02f), ironMaterial, false);
        }

        BoxCollider box = door.hinge.gameObject.AddComponent<BoxCollider>();
        box.center = new Vector3(leafWidth * 0.5f, leafHeight * 0.5f + 0.03f, 0f);
        box.size = new Vector3(leafWidth, leafHeight, 0.16f);
        door.leafCollider = box;
        all.Add(door);
    }

    private static GameObject Piece(Transform parent, string name, Vector3 local, Vector3 size, Material material, bool collider)
    {
        GameObject piece = Prims.Box(parent, name, local, size, material, collider);
        Renderer renderer = piece.GetComponent<Renderer>();
        if (renderer != null)
        {
            renderer.renderingLayerMask = FacilityGenerator.CaveLightLayer;
        }

        return piece;
    }

    public static void ApplyState(int openMask, int sideMask, bool instant)
    {
        foreach (CaveDoor door in all)
        {
            if (door == null)
            {
                continue;
            }

            int bit = 1 << door.Index;
            door.SetOpen((openMask & bit) != 0, (sideMask & bit) != 0, instant);
        }
    }

    private void SetOpen(bool value, bool positive, bool instant)
    {
        float wanted = value ? (positive ? OpenAngle : -OpenAngle) : 0f;
        if (Mathf.Approximately(wanted, targetAngle) && open == value)
        {
            return;
        }

        bool changed = open != value;
        open = value;
        targetAngle = wanted;
        swingSpeed = value ? 200f : 150f;
        if (instant)
        {
            angle = targetAngle;
            hinge.localRotation = Quaternion.Euler(0f, angle, 0f);
            return;
        }

        if (changed && Time.time - bornAt > 3f)
        {
            Vector3 at = transform.position + Vector3.up * 1.5f;
            SynthSounds.PlayAt("creak", at, 0.55f, Random.Range(0.85f, 1.15f), 28f);
            if (!value)
            {
                SynthSounds.PlayAt("thud", at, 0.6f, 1.1f, 25f);
            }
        }
    }

    public bool PositiveSideFor(Vector3 from)
    {
        return Vector3.Dot(from - transform.position, transform.forward) > 0f;
    }

    private void Update()
    {
        if (!Mathf.Approximately(angle, targetAngle))
        {
            angle = Mathf.MoveTowards(angle, targetAngle, swingSpeed * Time.deltaTime);
            hinge.localRotation = Quaternion.Euler(0f, angle, 0f);
        }

        if (all.Count > 0 && all[0] == this)
        {
            TickShared();
        }
    }

    private static void TickShared()
    {
        HazardNet net = HazardNet.Instance;
        if (net == null || !net.IsSpawned)
        {
            return;
        }

        TickLocalPlayer(net);
        if (net.IsServer)
        {
            TickMonsters(net);
        }
    }

    private static void TickLocalPlayer(HazardNet net)
    {
        PlayerNetwork local = PlayerNetwork.Local;
        if (local == null || local.Motor == null || local.Motor.IsDown)
        {
            return;
        }

        Vector3 body = local.transform.position;
        CaveDoor nearest = null;
        float nearestDistance = 6f;
        foreach (CaveDoor door in all)
        {
            if (door == null)
            {
                continue;
            }

            float distance = Vector3.Distance(door.transform.position + Vector3.up * 1.2f, body + Vector3.up * 1.2f);
            if (distance < nearestDistance)
            {
                nearest = door;
                nearestDistance = distance;
            }
        }

        if (nearest == null)
        {
            return;
        }

        Vector3 velocity = local.Motor.Velocity;
        velocity.y = 0f;
        if (!nearest.open && velocity.magnitude > BumpSpeed)
        {
            Vector3 local3 = nearest.transform.InverseTransformPoint(body);
            Vector3 localVelocity = nearest.transform.InverseTransformDirection(velocity);
            bool inFront = Mathf.Abs(local3.x) < OpeningWidth * 0.5f + 0.3f && Mathf.Abs(local3.z) < 1.5f && local3.z * localVelocity.z < 0f;
            if (inFront && Time.time - lastRequest > 0.4f)
            {
                lastRequest = Time.time;
                net.RequestCaveDoorRpc(nearest.Index, true, nearest.PositiveSideFor(body), true);
            }
        }

        Camera view = PlayerGear.Local != null && PlayerGear.Local.ActiveCamera != null ? PlayerGear.Local.ActiveCamera : Camera.main;
        if (view == null || !nearest.Aimed(view, body, local.transform))
        {
            return;
        }

        ScreenPrompt.Show(nearest.open ? "E  close the door" : "E  open the door", new Color(1f, 0.85f, 0.6f));
        PlayerInputReader input = local.GetComponent<PlayerInputReader>();
        if (input != null && input.enabled && input.Current.Interact && Time.time - lastRequest > 0.25f)
        {
            lastRequest = Time.time;
            net.RequestCaveDoorRpc(nearest.Index, !nearest.open, nearest.PositiveSideFor(body), false);
        }
    }

    private bool Aimed(Camera view, Vector3 body, Transform self)
    {
        Vector3 middle = transform.position + Vector3.up * 1.3f;
        Vector3 flat = middle - body;
        flat.y = 0f;
        if (flat.magnitude < UseReach + 0.8f && Vector3.Angle(view.transform.forward, middle - view.transform.position) < 40f)
        {
            return true;
        }

        float extra = Vector3.Distance(view.transform.position, body + Vector3.up * 2f);
        RaycastHit[] hits = Physics.RaycastAll(new Ray(view.transform.position, view.transform.forward), UseReach + extra, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        System.Array.Sort(hits, (x, y) => x.distance.CompareTo(y.distance));
        foreach (RaycastHit hit in hits)
        {
            if (hit.collider.transform.IsChildOf(self))
            {
                continue;
            }

            if (hit.collider == leafCollider || hit.collider.transform.IsChildOf(transform))
            {
                return true;
            }

            Vector3 local3 = transform.InverseTransformPoint(hit.point);
            return Vector3.Distance(hit.point, body) < UseReach && Mathf.Abs(local3.x) < OpeningWidth * 0.5f + 0.4f && Mathf.Abs(local3.z) < 0.6f && local3.y < OpeningHeight + 0.4f;
        }

        return false;
    }

    private static void TickMonsters(HazardNet net)
    {
        if (Time.time >= nextAgentScan)
        {
            nextAgentScan = Time.time + 1.5f;
            agents.Clear();
            agents.AddRange(Object.FindObjectsByType<NavMeshAgent>(FindObjectsSortMode.None));
        }

        if (Time.time < nextMonsterCheck)
        {
            return;
        }

        nextMonsterCheck = Time.time + 0.2f;
        foreach (NavMeshAgent agent in agents)
        {
            if (agent == null || !agent.isActiveAndEnabled)
            {
                continue;
            }

            Vector3 position = agent.transform.position;
            foreach (CaveDoor door in all)
            {
                if (door == null || door.open)
                {
                    continue;
                }

                Vector3 offset = door.transform.InverseTransformPoint(position);
                if (Mathf.Abs(offset.x) < OpeningWidth * 0.5f + 0.8f && Mathf.Abs(offset.z) < MonsterReach && offset.y > -1.5f && offset.y < 3f)
                {
                    net.ServerSetCaveDoor(door.Index, true, door.PositiveSideFor(position), true);
                }
            }
        }
    }

    private void OnDestroy()
    {
        all.Remove(this);
    }
}
