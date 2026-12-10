using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;

[DefaultExecutionOrder(-100)]
public class FacilityGenerator : MonoBehaviour
{
    public const float CellSize = 20f;
    public const float FloorHeight = 6f;
    public const float SlabThickness = 0.5f;
    public const float WallHeight = FloorHeight - SlabThickness;
    public const float WallThickness = 1f;
    public const float DoorWidth = 4f;
    public const float DoorHeight = 3.5f;
    public const float RampRun = 14f;
    public const float RampHalfWidth = 2.25f;
    public const float RampThickness = 0.4f;
    public const float LedgeHeight = 3.3f;

    [Header("Layout")]
    [SerializeField] private bool newLayoutEveryPlay = true;
    [SerializeField] private int seed = 12345;
    [SerializeField] private int columns = 3;
    [SerializeField] private int rows = 2;
    [SerializeField] private int stairwells = 2;
    [SerializeField] private int hallsPerFloor = 1;
    [SerializeField] [Range(0f, 1f)] private float extraDoorChance = 0.3f;

    [Header("Spawning")]
    [SerializeField] private GameObject enemyPrefab;
    [SerializeField] private GameObject partPrefab;
    [SerializeField] private GameObject slimePrefab;
    [SerializeField] private GameObject stalkerPrefab;
    [SerializeField] private int slimesPerRun = 2;
    [SerializeField] private int stalkersPerRun = 1;
    [SerializeField] private int sideItemCount = 5;
    [SerializeField] private int turretCount = 3;

    [Header("Ship")]
    [SerializeField] private Vector3 shipPosition = new Vector3(-40f, 0f, -10f);

    [Header("Materials")]
    [SerializeField] private Material floorMaterial;
    [SerializeField] private Material upperFloorMaterial;
    [SerializeField] private Material startFloorMaterial;
    [SerializeField] private Material wallMaterial;
    [SerializeField] private Material rampMaterial;
    [SerializeField] private Material crateMaterial;
    [SerializeField] private Material sideItemMaterial;

    private static readonly Vector3 StartSpotCenter = new Vector3(0f, 0.05f, -7f);

    private Transform geometryRoot;
    private Transform markersRoot;
    private Transform itemsRoot;
    private bool spawnNetworked;
    private readonly List<NetworkObject> networkedSpawns = new List<NetworkObject>();
    private readonly List<Turret> turrets = new List<Turret>();
    private readonly List<SideItemPickup> sideItems = new List<SideItemPickup>();
    private NavMeshDataInstance navMeshInstance;
    private System.Random decorRandom;
    private readonly List<Transform> partPoints = new List<Transform>();
    private readonly List<Vector3> sideItemPoints = new List<Vector3>();
    private readonly List<Vector3> turretPoints = new List<Vector3>();
    private readonly List<Vector3> turretFacingTargets = new List<Vector3>();
    private readonly List<Pose> enemySpots = new List<Pose>();
    private readonly List<string> enemySpotNames = new List<string>();

    public static FacilityGenerator Instance { get; private set; }
    public FacilityLayout Layout { get; private set; }
    public bool HasGenerated { get; private set; }

    private void Awake()
    {
        Instance = this;
    }

    private void Start()
    {
        ShipHub.Create(shipPosition, floorMaterial, wallMaterial);
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }

        if (navMeshInstance.valid)
        {
            navMeshInstance.Remove();
        }
    }

    public static Pose StartSpot(int playerIndex)
    {
        return new Pose(StartSpotCenter + SpawnSpots.Offset(playerIndex), Quaternion.identity);
    }

    public void Generate(int layoutSeed, bool isServer)
    {
        if (HasGenerated)
        {
            ClearRun();
        }

        seed = layoutSeed;
        spawnNetworked = isServer;
        HasGenerated = true;
        Layout = FacilityLayout.Generate(layoutSeed, columns, rows, stairwells, hallsPerFloor, extraDoorChance);
        decorRandom = new System.Random(layoutSeed ^ 0x5f3759df);
        partPoints.Clear();
        sideItemPoints.Clear();
        turretPoints.Clear();
        turretFacingTargets.Clear();
        enemySpots.Clear();
        enemySpotNames.Clear();

        geometryRoot = new GameObject("Geometry").transform;
        geometryRoot.SetParent(transform, false);
        markersRoot = new GameObject("PartSpawnPoints").transform;
        markersRoot.SetParent(transform, false);

        BuildFloors();
        BuildWalls();

        foreach (FacilityRoom room in Layout.Rooms)
        {
            BuildRoomContents(room);
        }

        SpawnTurrets();
        if (spawnNetworked)
        {
            BakeNavMesh();
            SpawnEnemies();
        }

        SpawnSideItems();
        SpawnPart();

        Debug.Log("Facility generated with seed " + layoutSeed + ": " + Layout.Rooms.Count + " rooms on 2 floors.");
    }

    public void ClearRun()
    {
        NetworkManager manager = NetworkManager.Singleton;
        bool canDespawn = manager != null && manager.IsServer && !manager.ShutdownInProgress;
        foreach (NetworkObject spawned in networkedSpawns)
        {
            if (canDespawn && spawned != null && spawned.IsSpawned)
            {
                spawned.Despawn(true);
            }
        }

        networkedSpawns.Clear();
        turrets.Clear();
        sideItems.Clear();
        partPoints.Clear();

        if (geometryRoot != null)
        {
            Destroy(geometryRoot.gameObject);
        }

        if (markersRoot != null)
        {
            Destroy(markersRoot.gameObject);
        }

        if (itemsRoot != null)
        {
            Destroy(itemsRoot.gameObject);
        }

        if (navMeshInstance.valid)
        {
            navMeshInstance.Remove();
        }

        HasGenerated = false;
    }

    public Turret GetTurret(int index)
    {
        return index >= 0 && index < turrets.Count ? turrets[index] : null;
    }

    public void RemoveSideItem(int index)
    {
        if (index >= 0 && index < sideItems.Count && sideItems[index] != null)
        {
            Destroy(sideItems[index].gameObject);
            sideItems[index] = null;
        }
    }

    public Vector3 RandomPartPoint(Vector3 avoid)
    {
        if (partPoints.Count == 0)
        {
            return avoid;
        }

        int index = Random.Range(0, partPoints.Count);
        if (partPoints.Count > 1 && (partPoints[index].position - avoid).sqrMagnitude < 1f)
        {
            index = (index + Random.Range(1, partPoints.Count)) % partPoints.Count;
        }

        Debug.Log("A new ship part appeared in " + partPoints[index].name + ".");
        return partPoints[index].position;
    }

    public static Vector3 CellCenter(int column, int row, int floor)
    {
        return new Vector3(column * CellSize, floor * FloorHeight, row * CellSize);
    }

    private void BuildFloors()
    {
        for (int floor = 0; floor < Layout.Floors; floor++)
        {
            for (int row = 0; row < Layout.Rows; row++)
            {
                for (int column = 0; column < Layout.Columns; column++)
                {
                    FacilityRoom room = Layout.RoomAt(column, row, floor);
                    Vector3 center = CellCenter(column, row, floor) + Vector3.down * SlabThickness * 0.5f;
                    Material material = floor == 0 ? floorMaterial : upperFloorMaterial;
                    if (room.Kind == FacilityRoomKind.Start)
                    {
                        material = startFloorMaterial;
                    }

                    if (room.IsUpperStairwell)
                    {
                        BuildFloorWithHole(center, room.Rotation, material);
                        continue;
                    }

                    CreateBlock("Floor", geometryRoot, center, Quaternion.identity, new Vector3(CellSize, SlabThickness, CellSize), material);
                }
            }
        }
    }

    private void BuildFloorWithHole(Vector3 center, int rotation, Material material)
    {
        Quaternion turn = Quaternion.Euler(0f, rotation * 90f, 0f);
        float half = CellSize * 0.5f;
        float holeHalfLength = RampRun * 0.5f;
        float stripDepth = half - RampHalfWidth;
        float endLength = half - holeHalfLength;

        CreateBlock("Floor_N", geometryRoot, center + turn * new Vector3(0f, 0f, RampHalfWidth + stripDepth * 0.5f), turn, new Vector3(CellSize, SlabThickness, stripDepth), material);
        CreateBlock("Floor_S", geometryRoot, center + turn * new Vector3(0f, 0f, -RampHalfWidth - stripDepth * 0.5f), turn, new Vector3(CellSize, SlabThickness, stripDepth), material);
        CreateBlock("Floor_W", geometryRoot, center + turn * new Vector3(-holeHalfLength - endLength * 0.5f, 0f, 0f), turn, new Vector3(endLength, SlabThickness, RampHalfWidth * 2f), material);
        CreateBlock("Floor_E", geometryRoot, center + turn * new Vector3(holeHalfLength + endLength * 0.5f, 0f, 0f), turn, new Vector3(endLength, SlabThickness, RampHalfWidth * 2f), material);
    }

    private void BuildWalls()
    {
        float half = CellSize * 0.5f;

        for (int floor = 0; floor < Layout.Floors; floor++)
        {
            float wallY = floor * FloorHeight + WallHeight * 0.5f;

            for (int line = 0; line <= Layout.Columns; line++)
            {
                float x = line * CellSize - half;
                for (int row = 0; row < Layout.Rows; row++)
                {
                    FacilityRoom west = Layout.RoomAt(line - 1, row, floor);
                    FacilityRoom east = Layout.RoomAt(line, row, floor);
                    if (west != null && west == east)
                    {
                        continue;
                    }

                    bool door = west != null && east != null && Layout.HasDoor(floor, new Vector2Int(line - 1, row), true);
                    BuildWallLine(new Vector3(x, wallY, row * CellSize), Vector3.forward, door, floor);
                }
            }

            for (int line = 0; line <= Layout.Rows; line++)
            {
                float z = line * CellSize - half;
                for (int column = 0; column < Layout.Columns; column++)
                {
                    FacilityRoom south = Layout.RoomAt(column, line - 1, floor);
                    FacilityRoom north = Layout.RoomAt(column, line, floor);
                    if (south != null && south == north)
                    {
                        continue;
                    }

                    bool door = south != null && north != null && Layout.HasDoor(floor, new Vector2Int(column, line - 1), false);
                    BuildWallLine(new Vector3(column * CellSize, wallY, z), Vector3.right, door, floor);
                }
            }
        }
    }

    private void BuildWallLine(Vector3 center, Vector3 along, bool door, int floor)
    {
        if (!door)
        {
            CreateBlock("Wall", geometryRoot, center, Quaternion.identity, WallScale(along, CellSize + WallThickness, WallHeight), wallMaterial);
            return;
        }

        float pieceLength = (CellSize - DoorWidth) * 0.5f + WallThickness * 0.5f;
        float pieceOffset = DoorWidth * 0.5f + pieceLength * 0.5f;
        CreateBlock("Wall_DoorSide", geometryRoot, center - along * pieceOffset, Quaternion.identity, WallScale(along, pieceLength, WallHeight), wallMaterial);
        CreateBlock("Wall_DoorSide", geometryRoot, center + along * pieceOffset, Quaternion.identity, WallScale(along, pieceLength, WallHeight), wallMaterial);

        float lintelHeight = WallHeight - DoorHeight;
        Vector3 lintelCenter = new Vector3(center.x, floor * FloorHeight + DoorHeight + lintelHeight * 0.5f, center.z);
        CreateBlock("Wall_DoorTop", geometryRoot, lintelCenter, Quaternion.identity, WallScale(along, DoorWidth, lintelHeight), wallMaterial);
    }

    private static Vector3 WallScale(Vector3 along, float length, float height)
    {
        if (along == Vector3.right)
        {
            return new Vector3(length, height, WallThickness);
        }

        return new Vector3(WallThickness, height, length);
    }

    private void BuildRoomContents(FacilityRoom room)
    {
        Vector2Int firstCell = room.Cells[0];
        Vector3 center = CellCenter(firstCell.x, firstCell.y, room.Floor);
        Quaternion turn = Quaternion.Euler(0f, room.Rotation * 90f, 0f);
        Vector3 enemyLocal = Vector3.zero;
        Vector3 partLocal = new Vector3(-6.5f, 0f, 6.5f);
        Vector3 sideLocal = new Vector3(6.5f, 0f, -6.5f);
        Vector3 turretLocal = new Vector3(6.5f, 0f, 6.5f);

        switch (room.Kind)
        {
            case FacilityRoomKind.Start:
                return;
            case FacilityRoomKind.Plain:
                CreateBlock("Mezzanine", geometryRoot, center + turn * new Vector3(6.25f, LedgeHeight - 0.2f, 6.25f), turn, new Vector3(6.5f, 0.4f, 6.5f), crateMaterial);
                CreateBlock("MezzaninePost", geometryRoot, center + turn * new Vector3(3.5f, (LedgeHeight - 0.4f) * 0.5f, 3.5f), turn, new Vector3(0.6f, LedgeHeight - 0.4f, 0.6f), wallMaterial);
                sideLocal = new Vector3(6.5f, LedgeHeight, 6.5f);
                turretLocal = new Vector3(6.5f, 0f, -6.5f);
                break;
            case FacilityRoomKind.Pillars:
                foreach (Vector3 corner in new[] { new Vector3(5f, 0f, 5f), new Vector3(-5f, 0f, 5f), new Vector3(5f, 0f, -5f), new Vector3(-5f, 0f, -5f) })
                {
                    CreateBlock("Pillar", geometryRoot, center + corner + Vector3.up * WallHeight * 0.5f, Quaternion.identity, new Vector3(1.5f, WallHeight, 1.5f), wallMaterial);
                }

                CreateBlock("Catwalk", geometryRoot, center + turn * new Vector3(0f, LedgeHeight - 0.15f, 5f), turn, new Vector3(10f, 0.3f, 1.5f), crateMaterial);
                partLocal = new Vector3(-7.5f, 0f, 7.5f);
                sideLocal = new Vector3(0f, LedgeHeight, 5f);
                turretLocal = new Vector3(7.5f, 0f, 7.5f);
                break;
            case FacilityRoomKind.Crates:
                BuildCrates(center, turn);
                CreateBlock("TallCrate", geometryRoot, center + turn * new Vector3(-5f, 1.1f, 5f), turn, new Vector3(2.6f, 2.2f, 2.6f), crateMaterial);
                CreateBlock("TallCrateTop", geometryRoot, center + turn * new Vector3(-5f, 2.9f, 5f), turn * Quaternion.Euler(0f, 20f, 0f), new Vector3(1.8f, 1.4f, 1.8f), crateMaterial);
                sideLocal = new Vector3(-5f, 3.6f, 5f);
                turretLocal = new Vector3(-1.5f, 0f, 7.5f);
                break;
            case FacilityRoomKind.Hall:
                Vector2Int secondCell = room.Cells[1];
                Vector3 secondCenter = CellCenter(secondCell.x, secondCell.y, room.Floor);
                Vector3 seam = (center + secondCenter) * 0.5f;
                Vector3 across = Vector3.Cross(Vector3.up, (secondCenter - center).normalized);
                CreateBlock("HallPillar", geometryRoot, seam + across * 5f + Vector3.up * WallHeight * 0.5f, Quaternion.identity, new Vector3(1.5f, WallHeight, 1.5f), wallMaterial);
                CreateBlock("HallPillar", geometryRoot, seam - across * 5f + Vector3.up * WallHeight * 0.5f, Quaternion.identity, new Vector3(1.5f, WallHeight, 1.5f), wallMaterial);
                SpawnEnemy(center, room);
                AddPartPoint(secondCenter + across * 6f, room);
                sideItemPoints.Add(center - across * 6f);
                turretPoints.Add(secondCenter - across * 6f);
                turretFacingTargets.Add(seam);
                return;
            case FacilityRoomKind.Stairwell:
                if (!room.IsUpperStairwell)
                {
                    BuildRamp(center, turn);
                }

                enemyLocal = new Vector3(0f, 0f, 6f);
                partLocal = new Vector3(0f, 0f, -6.5f);
                sideLocal = new Vector3(7f, 0f, 6f);
                turretLocal = new Vector3(-7f, 0f, 6f);
                break;
        }

        SpawnEnemy(center + turn * enemyLocal, room);
        AddPartPoint(center + turn * partLocal, room);
        sideItemPoints.Add(center + turn * sideLocal);
        turretPoints.Add(center + turn * turretLocal);
        turretFacingTargets.Add(center);
    }

    private void SpawnTurrets()
    {
        Transform turretsRoot = new GameObject("Turrets").transform;
        turretsRoot.SetParent(geometryRoot, false);

        List<int> order = new List<int>();
        for (int i = 0; i < turretPoints.Count; i++)
        {
            order.Add(i);
        }

        for (int i = order.Count - 1; i > 0; i--)
        {
            int swap = decorRandom.Next(i + 1);
            int temporary = order[i];
            order[i] = order[swap];
            order[swap] = temporary;
        }

        Material bodyMaterial = null;
        if (wallMaterial != null)
        {
            bodyMaterial = new Material(wallMaterial);
            bodyMaterial.name = "TurretBodyDark";
            bodyMaterial.color = new Color(0.25f, 0.27f, 0.3f);
        }

        int count = Mathf.Min(turretCount, order.Count);
        for (int i = 0; i < count; i++)
        {
            Vector3 position = turretPoints[order[i]];
            Vector3 look = turretFacingTargets[order[i]] - position;
            look.y = 0f;
            Quaternion facing = look.sqrMagnitude > 0.01f ? Quaternion.LookRotation(look) : Quaternion.identity;
            Turret turret = Turret.Create(position, facing, turretsRoot, bodyMaterial, i);
            turret.name = "Turret_" + (i + 1);
            turrets.Add(turret);
        }
    }

    private void BuildCrates(Vector3 center, Quaternion turn)
    {
        Vector3[] quadrants = { new Vector3(1f, 0f, 1f), new Vector3(1f, 0f, -1f), new Vector3(-1f, 0f, -1f) };
        foreach (Vector3 quadrant in quadrants)
        {
            int count = 1 + decorRandom.Next(2);
            for (int i = 0; i < count; i++)
            {
                float size = 1.5f + (float)decorRandom.NextDouble();
                float height = 1f + (float)decorRandom.NextDouble() * 1.5f;
                float x = 3.5f + (float)decorRandom.NextDouble() * 4f;
                float z = 3.5f + (float)decorRandom.NextDouble() * 4f;
                Vector3 local = new Vector3(quadrant.x * x, height * 0.5f, quadrant.z * z);
                Quaternion spin = Quaternion.Euler(0f, decorRandom.Next(90), 0f);
                CreateBlock("Crate", geometryRoot, center + turn * local, spin, new Vector3(size, height, size), crateMaterial);
            }
        }
    }

    private void BuildRamp(Vector3 center, Quaternion turn)
    {
        float angle = Mathf.Atan2(FloorHeight, RampRun) * Mathf.Rad2Deg;
        float length = Mathf.Sqrt(RampRun * RampRun + FloorHeight * FloorHeight);
        float radians = angle * Mathf.Deg2Rad;
        Vector3 local = new Vector3(RampThickness * 0.5f * Mathf.Sin(radians), FloorHeight * 0.5f - RampThickness * 0.5f * Mathf.Cos(radians), 0f);
        Quaternion rotation = turn * Quaternion.Euler(0f, 0f, angle);
        CreateBlock("Ramp", geometryRoot, center + turn * local, rotation, new Vector3(length, RampThickness, RampHalfWidth * 2f), rampMaterial);
    }

    private void SpawnEnemy(Vector3 position, FacilityRoom room)
    {
        Quaternion facing = Quaternion.Euler(0f, decorRandom.Next(360), 0f);
        enemySpots.Add(new Pose(position, facing));
        enemySpotNames.Add("Room_" + room.Id + "_Floor_" + (room.Floor + 1));
    }

    private void SpawnEnemies()
    {
        List<int> order = new List<int>();
        for (int i = 0; i < enemySpots.Count; i++)
        {
            order.Add(i);
        }

        for (int i = order.Count - 1; i > 0; i--)
        {
            int swap = Random.Range(0, i + 1);
            int temporary = order[i];
            order[i] = order[swap];
            order[swap] = temporary;
        }

        int redCount = 0;
        for (int i = 0; i < order.Count; i++)
        {
            int spot = order[i];
            GameObject prefab = enemyPrefab;
            string kind = "Enemy";
            bool special = i < stalkersPerRun + slimesPerRun;
            if (!special && redCount++ % 2 == 1)
            {
                continue;
            }

            if (i < stalkersPerRun && stalkerPrefab != null)
            {
                prefab = stalkerPrefab;
                kind = "Stalker";
            }
            else if (i < stalkersPerRun + slimesPerRun && slimePrefab != null)
            {
                prefab = slimePrefab;
                kind = "Slime";
            }

            if (prefab == null)
            {
                continue;
            }

            GameObject enemy = Instantiate(prefab, enemySpots[spot].position, enemySpots[spot].rotation);
            enemy.name = kind + "_" + enemySpotNames[spot];
            NetworkObject networkObject = enemy.GetComponent<NetworkObject>();
            networkObject.Spawn(true);
            networkedSpawns.Add(networkObject);
        }
    }

    public List<Vector3> PatrolLoop(float height)
    {
        List<Vector3> points = new List<Vector3>();
        if (Layout == null)
        {
            return points;
        }

        int floor = Mathf.Clamp(Mathf.RoundToInt(height / FloorHeight), 0, Layout.Floors - 1);
        Vector3 middle = Vector3.zero;
        foreach (FacilityRoom room in Layout.Rooms)
        {
            if (room.Floor != floor)
            {
                continue;
            }

            Vector3 center = Vector3.zero;
            foreach (Vector2Int cell in room.Cells)
            {
                center += CellCenter(cell.x, cell.y, floor);
            }

            center /= room.Cells.Count;
            points.Add(center);
            middle += center;
        }

        if (points.Count == 0)
        {
            return points;
        }

        middle /= points.Count;
        points.Sort((a, b) => Mathf.Atan2(a.z - middle.z, a.x - middle.x).CompareTo(Mathf.Atan2(b.z - middle.z, b.x - middle.x)));
        return points;
    }

    public void SpawnSmallSlime(Vector3 position, Quaternion rotation)
    {
        if (!spawnNetworked || slimePrefab == null || !HasGenerated)
        {
            return;
        }

        GameObject slime = Instantiate(slimePrefab, position, rotation);
        slime.name = "SmallSlime";
        EnemyHealth slimeHealth = slime.GetComponent<EnemyHealth>();
        if (slimeHealth != null)
        {
            slimeHealth.ConfigureAsSplitChild(1, 1);
        }

        EnemyChaser chaser = slime.GetComponent<EnemyChaser>();
        if (chaser != null)
        {
            chaser.SetSpeedFractions(0.45f, 0.7f);
        }

        SlimeEnemy slimeEnemy = slime.GetComponent<SlimeEnemy>();
        if (slimeEnemy != null)
        {
            slimeEnemy.MakeSmall();
        }

        NetworkObject networkObject = slime.GetComponent<NetworkObject>();
        networkObject.Spawn(true);
        networkedSpawns.Add(networkObject);
    }

    private void AddPartPoint(Vector3 position, FacilityRoom room)
    {
        GameObject point = new GameObject(room.Kind + "_Room_" + room.Id + "_Floor_" + (room.Floor + 1));
        point.transform.SetParent(markersRoot, false);
        point.transform.position = position;
        partPoints.Add(point.transform);
    }

    private void SpawnPart()
    {
        if (!spawnNetworked)
        {
            return;
        }

        if (partPrefab == null || partPoints.Count == 0)
        {
            Debug.LogWarning("FacilityGenerator has no ship part prefab assigned, so no part will spawn.");
            return;
        }

        Vector3 position = RandomPartPoint(Vector3.one * 9999f);
        GameObject part = Instantiate(partPrefab, position, Quaternion.identity);
        NetworkObject networkObject = part.GetComponent<NetworkObject>();
        networkObject.Spawn(true);
        networkedSpawns.Add(networkObject);
        part.GetComponent<ShipPartPickup>().PlaceAt(position);
    }

    private void SpawnSideItems()
    {
        itemsRoot = new GameObject("SideItems").transform;
        itemsRoot.SetParent(transform, false);

        for (int i = sideItemPoints.Count - 1; i > 0; i--)
        {
            int swap = decorRandom.Next(i + 1);
            Vector3 temporary = sideItemPoints[i];
            sideItemPoints[i] = sideItemPoints[swap];
            sideItemPoints[swap] = temporary;
        }

        int count = Mathf.Min(sideItemCount, sideItemPoints.Count);
        for (int i = 0; i < count; i++)
        {
            GameObject item = new GameObject("SideItem_" + (i + 1));
            item.transform.SetParent(itemsRoot, false);
            item.transform.position = sideItemPoints[i];

            GameObject visual = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            visual.name = "Visual";
            visual.transform.SetParent(item.transform, false);
            visual.transform.localPosition = new Vector3(0f, 0.8f, 0f);
            visual.transform.localScale = Vector3.one * 0.45f;
            Destroy(visual.GetComponent<Collider>());
            if (sideItemMaterial != null)
            {
                visual.GetComponent<Renderer>().sharedMaterial = sideItemMaterial;
            }

            SideItemPickup pickupItem = item.AddComponent<SideItemPickup>();
            pickupItem.Configure(visual.transform, i);
            sideItems.Add(pickupItem);
        }
    }

    private void BakeNavMesh()
    {
        List<NavMeshBuildSource> sources = new List<NavMeshBuildSource>();
        NavMeshBuilder.CollectSources(geometryRoot, ~0, NavMeshCollectGeometry.PhysicsColliders, 0, new List<NavMeshBuildMarkup>(), sources);

        Vector3 size = new Vector3(Layout.Columns * CellSize + 4f, Layout.Floors * FloorHeight + 4f, Layout.Rows * CellSize + 4f);
        Vector3 middle = new Vector3((Layout.Columns - 1) * CellSize * 0.5f, Layout.Floors * FloorHeight * 0.5f - 1f, (Layout.Rows - 1) * CellSize * 0.5f);
        Bounds bounds = new Bounds(middle, size);

        NavMeshData data = NavMeshBuilder.BuildNavMeshData(NavMesh.GetSettingsByID(0), sources, bounds, Vector3.zero, Quaternion.identity);
        navMeshInstance = NavMesh.AddNavMeshData(data);
    }

    private static GameObject CreateBlock(string name, Transform parent, Vector3 position, Quaternion rotation, Vector3 scale, Material material)
    {
        GameObject block = GameObject.CreatePrimitive(PrimitiveType.Cube);
        block.name = name;
        block.transform.SetParent(parent, false);
        block.transform.SetPositionAndRotation(position, rotation);
        block.transform.localScale = scale;
        if (material != null)
        {
            block.GetComponent<Renderer>().sharedMaterial = material;
        }

        return block;
    }
}
