using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;

[DefaultExecutionOrder(-100)]
public class FacilityGenerator : MonoBehaviour
{
    public const float CellSize = 28f;
    public const float FloorHeight = 6f;
    public const float SlabThickness = 0.5f;
    public const float WallHeight = FloorHeight - SlabThickness;
    public const float WallThickness = 1f;
    public const float HallwayLength = 8f;
    public const float CellPitch = CellSize + HallwayLength;
    public const float DoorWidth = 4f;
    public const float DoorHeight = 3.5f;
    public const float RampRun = 14f;
    public const float RampHalfWidth = 2.25f;
    public const float RampThickness = 0.4f;
    public const float LedgeHeight = 3.3f;
    public const float BalconyWidth = 3.5f;
    public const float PitHalf = 6f;
    public const float PitDepth = 10f;
    public const float DropHoleHalf = 2f;
    private static readonly Vector2 LadderHoleMin = new Vector2(-1.3f, -2.6f);
    private static readonly Vector2 LadderHoleMax = new Vector2(1.3f, 0f);

    [Header("Layout")]
    [SerializeField] private bool newLayoutEveryPlay = true;
    [SerializeField] private int seed = 12345;
    [SerializeField] private int columns = 7;
    [SerializeField] private int rows = 4;
    [SerializeField] private int floors = 4;
    [SerializeField] private int hallsPerFloor = 1;
    [SerializeField] private int branchesPerFloor = 2;
    [SerializeField] private int atriums = 2;
    [SerializeField] [Range(0f, 1f)] private float dropHoleChance = 0.6f;
    [SerializeField] [Range(0f, 1f)] private float extraDoorChance = 0.3f;

    [Header("Spawning")]
    [SerializeField] private GameObject enemyPrefab;
    [SerializeField] private GameObject partPrefab;
    [SerializeField] private GameObject slimePrefab;
    [SerializeField] private GameObject stalkerPrefab;
    [SerializeField] private int sideItemCount = 8;
    [SerializeField] private int turretCount = 5;

    [Header("Ship")]
    [SerializeField] private Vector3 shipPosition = new Vector3(-60f, 0f, -10f);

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
    private readonly List<Pose> elementSpots = new List<Pose>();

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
        ToolRack.Create(shipPosition, wallMaterial);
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
        Vector3 origin = Vector3.zero;
        if (Instance != null && Instance.Layout != null)
        {
            origin = CellCenter(Instance.Layout.StartCell.x, Instance.Layout.StartCell.y, 0);
        }

        return new Pose(origin + StartSpotCenter + SpawnSpots.Offset(playerIndex), Quaternion.Euler(0f, 90f, 0f));
    }

    public void Generate(int layoutSeed, bool isServer, int runTurretCount)
    {
        turretCount = Mathf.Max(0, runTurretCount);
        if (HasGenerated)
        {
            ClearRun();
        }

        seed = layoutSeed;
        spawnNetworked = isServer;
        HasGenerated = true;
        Layout = FacilityLayout.Generate(layoutSeed, columns, rows, floors, hallsPerFloor, atriums, dropHoleChance, extraDoorChance, branchesPerFloor);
        decorRandom = new System.Random(layoutSeed ^ 0x5f3759df);
        partPoints.Clear();
        sideItemPoints.Clear();
        turretPoints.Clear();
        turretFacingTargets.Clear();
        enemySpots.Clear();
        enemySpotNames.Clear();
        elementSpots.Clear();

        geometryRoot = new GameObject("Geometry").transform;
        geometryRoot.SetParent(transform, false);
        markersRoot = new GameObject("PartSpawnPoints").transform;
        markersRoot.SetParent(transform, false);

        BuildFloors();
        BuildWalls();
        PlaceFlags();

        foreach (FacilityRoom room in Layout.Rooms)
        {
            BuildRoomContents(room);
        }

        ElementalPuzzles.Build(layoutSeed, geometryRoot, elementSpots, wallMaterial);

        SpawnTurrets();
        if (spawnNetworked)
        {
            BakeNavMesh();
            SpawnEnemies();
        }

        SpawnSideItems();
        SpawnPart();

        Debug.Log("Facility generated with seed " + layoutSeed + ": " + Layout.Rooms.Count + " rooms on " + Layout.Floors + " floors.");
    }

    private void PlaceFlags()
    {
        ReturnFlag template = null;
        foreach (ReturnFlag flag in ReturnFlag.All)
        {
            if (flag != null && !flag.IsCopy)
            {
                template = flag;
                break;
            }
        }

        if (template == null)
        {
            return;
        }

        Vector3 start = CellCenter(Layout.StartCell.x, Layout.StartCell.y, 0);
        template.transform.position = start + new Vector3(-6f, 0f, 6f);

        Vector3 end = CellCenter(Layout.EndCell.x, Layout.EndCell.y, 0);
        ReturnFlag copy = Instantiate(template, end + new Vector3(6f, 0f, 6f), template.transform.rotation, geometryRoot);
        copy.name = "ReturnFlag_B";
        copy.MarkAsCopy();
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
        ElementalPuzzles.Clear();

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

        float middleX = (Layout.Columns - 1) * CellPitch * 0.5f;
        List<Transform> central = new List<Transform>();
        foreach (Transform point in partPoints)
        {
            if (Mathf.Abs(point.position.x - middleX) <= CellPitch * 1.1f && (point.position - avoid).sqrMagnitude >= 1f)
            {
                central.Add(point);
            }
        }

        if (central.Count == 0)
        {
            central.AddRange(partPoints);
        }

        Transform chosen = central[Random.Range(0, central.Count)];
        Debug.Log("A new ship part appeared in " + chosen.name + ".");
        return chosen.position;
    }

    public static Vector3 CellCenter(int column, int row, int floor)
    {
        return new Vector3(column * CellPitch, floor * FloorHeight, row * CellPitch);
    }

    private const float Half = CellSize * 0.5f;

    private void BuildFloors()
    {
        for (int floor = 0; floor < Layout.Floors; floor++)
        {
            for (int row = 0; row < Layout.Rows; row++)
            {
                for (int column = 0; column < Layout.Columns; column++)
                {
                    FacilityRoom room = Layout.RoomAt(column, row, floor);
                    if (room == null)
                    {
                        continue;
                    }

                    Vector3 center = CellCenter(column, row, floor) + Vector3.down * SlabThickness * 0.5f;
                    Material material = floor % 2 == 0 ? floorMaterial : upperFloorMaterial;
                    Quaternion turn = Quaternion.Euler(0f, room.Rotation * 90f, 0f);

                    switch (room.Kind)
                    {
                        case FacilityRoomKind.Start:
                            BuildSlab(center, turn, Vector2.zero, Vector2.zero, startFloorMaterial);
                            break;
                        case FacilityRoomKind.Atrium when floor > room.Floor:
                            float inner = Half - BalconyWidth;
                            BuildSlab(center, Quaternion.identity, new Vector2(-inner, -inner), new Vector2(inner, inner), material);
                            break;
                        case FacilityRoomKind.Stairwell when room.IsUpperStairwell:
                            BuildSlab(center, turn, new Vector2(-RampRun * 0.5f, -RampHalfWidth), new Vector2(RampRun * 0.5f, RampHalfWidth), material);
                            break;
                        case FacilityRoomKind.LadderTop:
                            BuildSlab(center, turn, LadderHoleMin, LadderHoleMax, material);
                            break;
                        case FacilityRoomKind.DropHole:
                            BuildSlab(center, turn, new Vector2(-DropHoleHalf, -DropHoleHalf), new Vector2(DropHoleHalf, DropHoleHalf), material);
                            break;
                        case FacilityRoomKind.Pit:
                            BuildSlab(center, Quaternion.identity, new Vector2(-PitHalf, -PitHalf), new Vector2(PitHalf, PitHalf), material);
                            break;
                        default:
                            BuildSlab(center, turn, Vector2.zero, Vector2.zero, material);
                            break;
                    }
                }
            }
        }
    }

    private void BuildSlab(Vector3 center, Quaternion turn, Vector2 holeMin, Vector2 holeMax, Material material)
    {
        if (holeMax.x - holeMin.x <= 0f || holeMax.y - holeMin.y <= 0f)
        {
            CreateBlock("Floor", geometryRoot, center, Quaternion.identity, new Vector3(CellSize, SlabThickness, CellSize), material);
            return;
        }

        SlabPiece(center, turn, new Vector2(-Half, -Half), new Vector2(Half, holeMin.y), material);
        SlabPiece(center, turn, new Vector2(-Half, holeMax.y), new Vector2(Half, Half), material);
        SlabPiece(center, turn, new Vector2(-Half, holeMin.y), new Vector2(holeMin.x, holeMax.y), material);
        SlabPiece(center, turn, new Vector2(holeMax.x, holeMin.y), new Vector2(Half, holeMax.y), material);
    }

    private void SlabPiece(Vector3 center, Quaternion turn, Vector2 min, Vector2 max, Material material)
    {
        float width = max.x - min.x;
        float depth = max.y - min.y;
        if (width <= 0.01f || depth <= 0.01f)
        {
            return;
        }

        Vector3 local = new Vector3((min.x + max.x) * 0.5f, 0f, (min.y + max.y) * 0.5f);
        CreateBlock("Floor", geometryRoot, center + turn * local, turn, new Vector3(width, SlabThickness, depth), material);
    }

    private void BuildWalls()
    {
        for (int floor = 0; floor < Layout.Floors; floor++)
        {
            for (int row = 0; row < Layout.Rows; row++)
            {
                for (int column = 0; column < Layout.Columns; column++)
                {
                    FacilityRoom room = Layout.RoomAt(column, row, floor);
                    if (room == null)
                    {
                        continue;
                    }

                    Vector3 center = CellCenter(column, row, floor);
                    float height = IsTallBelowTop(room, floor) ? WallHeight + SlabThickness * 0.5f : WallHeight;
                    float inset = Half - WallThickness * 0.5f;

                    BuildCellSide(room, column, row, floor, new Vector2Int(0, 1), center + Vector3.forward * inset, Vector3.right, CellSize, height);
                    BuildCellSide(room, column, row, floor, new Vector2Int(0, -1), center + Vector3.back * inset, Vector3.right, CellSize, height);
                    BuildCellSide(room, column, row, floor, new Vector2Int(1, 0), center + Vector3.right * inset, Vector3.forward, CellSize - WallThickness * 2f, height);
                    BuildCellSide(room, column, row, floor, new Vector2Int(-1, 0), center + Vector3.left * inset, Vector3.forward, CellSize - WallThickness * 2f, height);
                }
            }
        }
    }

    private void BuildCellSide(FacilityRoom room, int column, int row, int floor, Vector2Int step, Vector3 wallCenter, Vector3 along, float length, float height)
    {
        FacilityRoom neighbour = Layout.RoomAt(column + step.x, row + step.y, floor);
        bool positive = step.x > 0 || step.y > 0;

        if (neighbour == room)
        {
            if (positive)
            {
                BuildRoomBridge(room, column, row, floor, step, height);
            }

            return;
        }

        bool door = false;
        if (neighbour != null)
        {
            Vector2Int lowCell = positive ? new Vector2Int(column, row) : new Vector2Int(column + step.x, row + step.y);
            door = Layout.HasDoor(floor, lowCell, step.x != 0);
        }

        BuildWallLine(wallCenter, along, length, door, floor, height);

        if (door && positive)
        {
            BuildHallway(CellCenter(column, row, floor), new Vector3(step.x, 0f, step.y), floor);
        }
    }

    private void BuildRoomBridge(FacilityRoom room, int column, int row, int floor, Vector2Int step, float height)
    {
        Vector3 direction = new Vector3(step.x, 0f, step.y);
        Vector3 across = Vector3.Cross(Vector3.up, direction);
        Vector3 middle = CellCenter(column, row, floor) + direction * (Half + HallwayLength * 0.5f);
        Vector3 floorSize = step.x != 0 ? new Vector3(HallwayLength, SlabThickness, CellSize) : new Vector3(CellSize, SlabThickness, HallwayLength);
        Material material = room.Kind == FacilityRoomKind.Start ? startFloorMaterial : (floor % 2 == 0 ? floorMaterial : upperFloorMaterial);
        CreateBlock("Floor_Bridge", geometryRoot, middle + Vector3.down * SlabThickness * 0.5f, Quaternion.identity, floorSize, material);

        FacilityRoom aboveFirst = floor + 1 < Layout.Floors ? Layout.RoomAt(column, row, floor + 1) : null;
        FacilityRoom aboveSecond = floor + 1 < Layout.Floors ? Layout.RoomAt(column + step.x, row + step.y, floor + 1) : null;
        if (aboveFirst != null && aboveSecond != null && aboveFirst != aboveSecond)
        {
            float ceilingThickness = 0.3f;
            float inner = CellSize - WallThickness * 2f;
            Vector3 ceilingSize = step.x != 0 ? new Vector3(HallwayLength, ceilingThickness, inner) : new Vector3(inner, ceilingThickness, HallwayLength);
            CreateBlock("Ceiling_Bridge", geometryRoot, middle + Vector3.up * (WallHeight - ceilingThickness * 0.5f), Quaternion.identity, ceilingSize, wallMaterial);
        }

        float sideLength = step.x != 0 ? HallwayLength : HallwayLength + WallThickness * 2f;
        float sideOffset = Half - WallThickness * 0.5f;
        float baseY = floor * FloorHeight;
        foreach (float sign in new[] { 1f, -1f })
        {
            Vector3 position = middle + across * sign * sideOffset;
            position.y = baseY + height * 0.5f;
            CreateBlock("Wall_Bridge", geometryRoot, position, Quaternion.identity, WallScale(direction, sideLength, height), wallMaterial);
        }
    }

    private void BuildHallway(Vector3 cellCenter, Vector3 direction, int floor)
    {
        Vector3 across = Vector3.Cross(Vector3.up, direction);
        Vector3 middle = cellCenter + direction * (Half + HallwayLength * 0.5f);
        float baseY = floor * FloorHeight;
        float outerWidth = DoorWidth + WallThickness * 2f;
        Material material = floor % 2 == 0 ? floorMaterial : upperFloorMaterial;

        Vector3 floorSize = direction.x != 0f ? new Vector3(HallwayLength, SlabThickness, outerWidth) : new Vector3(outerWidth, SlabThickness, HallwayLength);
        CreateBlock("Hallway_Floor", geometryRoot, new Vector3(middle.x, baseY - SlabThickness * 0.5f, middle.z), Quaternion.identity, floorSize, material);

        float roofThickness = 0.3f;
        CreateBlock("Hallway_Ceiling", geometryRoot, new Vector3(middle.x, baseY + DoorHeight + roofThickness * 0.5f, middle.z), Quaternion.identity, new Vector3(floorSize.x, roofThickness, floorSize.z), wallMaterial);

        float sideOffset = DoorWidth * 0.5f + WallThickness * 0.5f;
        foreach (float sign in new[] { 1f, -1f })
        {
            Vector3 position = middle + across * sign * sideOffset;
            position.y = baseY + DoorHeight * 0.5f;
            CreateBlock("Hallway_Wall", geometryRoot, position, Quaternion.identity, WallScale(direction, HallwayLength, DoorHeight), wallMaterial);
        }
    }

    private static bool IsTallBelowTop(FacilityRoom room, int floor)
    {
        return room != null && room.Height > 1 && floor < room.TopFloor;
    }

    private void BuildWallLine(Vector3 wallCenter, Vector3 along, float length, bool door, int floor, float height)
    {
        float baseY = floor * FloorHeight;
        Vector3 center = new Vector3(wallCenter.x, baseY + height * 0.5f, wallCenter.z);

        if (!door)
        {
            CreateBlock("Wall", geometryRoot, center, Quaternion.identity, WallScale(along, length, height), wallMaterial);
            return;
        }

        float pieceLength = (length - DoorWidth) * 0.5f;
        float pieceOffset = DoorWidth * 0.5f + pieceLength * 0.5f;
        CreateBlock("Wall_DoorSide", geometryRoot, center - along * pieceOffset, Quaternion.identity, WallScale(along, pieceLength, height), wallMaterial);
        CreateBlock("Wall_DoorSide", geometryRoot, center + along * pieceOffset, Quaternion.identity, WallScale(along, pieceLength, height), wallMaterial);

        float lintelHeight = height - DoorHeight;
        Vector3 lintelCenter = new Vector3(center.x, baseY + DoorHeight + lintelHeight * 0.5f, center.z);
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
        Vector3 partLocal = new Vector3(-9f, 0f, 9f);
        Vector3 sideLocal = new Vector3(9f, 0f, -9f);
        Vector3 turretLocal = new Vector3(9f, 0f, 9f);

        switch (room.Kind)
        {
            case FacilityRoomKind.Start:
                return;
            case FacilityRoomKind.Plain:
                CreateBlock("Mezzanine", geometryRoot, center + turn * new Vector3(9.5f, LedgeHeight - 0.2f, 9.5f), turn, new Vector3(8f, 0.4f, 8f), crateMaterial);
                CreateBlock("MezzaninePost", geometryRoot, center + turn * new Vector3(5.8f, (LedgeHeight - 0.4f) * 0.5f, 5.8f), turn, new Vector3(0.6f, LedgeHeight - 0.4f, 0.6f), wallMaterial);
                sideLocal = new Vector3(9.5f, LedgeHeight, 9.5f);
                turretLocal = new Vector3(9f, 0f, -9f);
                break;
            case FacilityRoomKind.Pillars:
                foreach (Vector3 corner in new[] { new Vector3(7f, 0f, 7f), new Vector3(-7f, 0f, 7f), new Vector3(7f, 0f, -7f), new Vector3(-7f, 0f, -7f) })
                {
                    CreateBlock("Pillar", geometryRoot, center + corner + Vector3.up * WallHeight * 0.5f, Quaternion.identity, new Vector3(1.5f, WallHeight, 1.5f), wallMaterial);
                }

                CreateBlock("Catwalk", geometryRoot, center + turn * new Vector3(0f, LedgeHeight - 0.15f, 7f), turn, new Vector3(14f, 0.3f, 1.5f), crateMaterial);
                partLocal = new Vector3(-10.5f, 0f, 10.5f);
                sideLocal = new Vector3(0f, LedgeHeight, 7f);
                turretLocal = new Vector3(10.5f, 0f, 10.5f);
                break;
            case FacilityRoomKind.Crates:
                BuildCrates(center, turn);
                CreateBlock("TallCrate", geometryRoot, center + turn * new Vector3(-7f, 1.1f, 7f), turn, new Vector3(2.6f, 2.2f, 2.6f), crateMaterial);
                CreateBlock("TallCrateTop", geometryRoot, center + turn * new Vector3(-7f, 2.9f, 7f), turn * Quaternion.Euler(0f, 20f, 0f), new Vector3(1.8f, 1.4f, 1.8f), crateMaterial);
                sideLocal = new Vector3(-7f, 3.6f, 7f);
                turretLocal = new Vector3(-2f, 0f, 10.5f);
                break;
            case FacilityRoomKind.Maze:
                BuildMaze(center, turn);
                enemyLocal = new Vector3(3f, 0f, 3f);
                break;
            case FacilityRoomKind.Platforms:
                BuildPlatforms(center, turn);
                sideLocal = new Vector3(-4f, 3.5f, 8f);
                partLocal = new Vector3(9f, 0f, -9f);
                enemyLocal = new Vector3(4f, 0f, 0f);
                break;
            case FacilityRoomKind.Hall:
                Vector2Int secondCell = room.Cells[1];
                Vector3 secondCenter = CellCenter(secondCell.x, secondCell.y, room.Floor);
                Vector3 seam = (center + secondCenter) * 0.5f;
                Vector3 across = Vector3.Cross(Vector3.up, (secondCenter - center).normalized);
                CreateBlock("HallPillar", geometryRoot, seam + across * 7f + Vector3.up * WallHeight * 0.5f, Quaternion.identity, new Vector3(1.5f, WallHeight, 1.5f), wallMaterial);
                CreateBlock("HallPillar", geometryRoot, seam - across * 7f + Vector3.up * WallHeight * 0.5f, Quaternion.identity, new Vector3(1.5f, WallHeight, 1.5f), wallMaterial);
                SpawnEnemy(center, room);
                AddPartPoint(secondCenter + across * 9f, room);
                sideItemPoints.Add(center - across * 9f);
                turretPoints.Add(secondCenter - across * 9f);
                turretFacingTargets.Add(seam);
                return;
            case FacilityRoomKind.Stairwell:
                if (!room.IsUpperStairwell)
                {
                    BuildRamp(center, turn);
                }

                enemyLocal = new Vector3(0f, 0f, 8f);
                partLocal = new Vector3(0f, 0f, -9f);
                sideLocal = new Vector3(9f, 0f, 8f);
                turretLocal = new Vector3(-9f, 0f, 8f);
                break;
            case FacilityRoomKind.Ladder:
                BuildLadder(center, turn, center.y, center.y + FloorHeight + 1f);
                enemyLocal = new Vector3(0f, 0f, -8f);
                break;
            case FacilityRoomKind.LadderTop:
                enemyLocal = new Vector3(7f, 0f, 7f);
                break;
            case FacilityRoomKind.DropHole:
                enemyLocal = new Vector3(7f, 0f, -7f);
                break;
            case FacilityRoomKind.Pit:
                BuildPit(center);
                enemyLocal = new Vector3(0f, 0f, 10f);
                partLocal = new Vector3(-10f, 0f, -10f);
                sideLocal = new Vector3(0f, 0f, 0f);
                turretLocal = new Vector3(10f, 0f, 10f);
                break;
            case FacilityRoomKind.Atrium:
                BuildAtrium(center, turn, room.Height);
                sideLocal = new Vector3(0f, room.Height * FloorHeight - 2.5f, 0f);
                enemyLocal = new Vector3(8f, 0f, -8f);
                break;
        }

        if (room.Kind == FacilityRoomKind.Plain || room.Kind == FacilityRoomKind.Ladder || room.Kind == FacilityRoomKind.LadderTop || room.Kind == FacilityRoomKind.DropHole)
        {
            elementSpots.Add(new Pose(center + turn * new Vector3(-8f, 0f, -8f), turn));
        }

        SpawnEnemy(center + turn * enemyLocal, room);
        AddPartPoint(center + turn * partLocal, room);
        sideItemPoints.Add(center + turn * sideLocal);
        turretPoints.Add(center + turn * turretLocal);
        turretFacingTargets.Add(center);
    }

    private void BuildMaze(Vector3 center, Quaternion turn)
    {
        float[] spots = { -6f, 0f, 6f };
        foreach (float x in spots)
        {
            foreach (float z in spots)
            {
                if (decorRandom.Next(3) == 0 || (x == 0f && z == 0f))
                {
                    continue;
                }

                bool alongX = decorRandom.Next(2) == 0;
                Vector3 size = alongX ? new Vector3(6f, 2.2f, 0.6f) : new Vector3(0.6f, 2.2f, 6f);
                CreateBlock("MazeWall", geometryRoot, center + turn * new Vector3(x, 1.1f, z), turn, size, wallMaterial);
            }
        }
    }

    private void BuildPlatforms(Vector3 center, Quaternion turn)
    {
        Vector3[] spots = { new Vector3(-6f, 0f, -6f), new Vector3(-8.5f, 0f, -1.5f), new Vector3(-8.5f, 0f, 3.5f), new Vector3(-4f, 0f, 8f) };
        float[] heights = { 0.9f, 1.8f, 2.7f, 3.5f };
        for (int i = 0; i < spots.Length; i++)
        {
            float size = i == spots.Length - 1 ? 3.5f : 2.5f;
            CreateBlock("Platform", geometryRoot, center + turn * (spots[i] + Vector3.up * heights[i] * 0.5f), turn, new Vector3(size, heights[i], size), crateMaterial);
        }
    }

    private void BuildLadder(Vector3 center, Quaternion turn, float bottom, float top)
    {
        float height = top - bottom;
        Vector3 boardLocal = new Vector3(0f, 0f, -0.09f);
        Vector3 boardCenter = new Vector3(center.x, bottom + height * 0.5f, center.z) + turn * boardLocal;
        GameObject board = CreateBlock("Ladder", geometryRoot, boardCenter, turn, new Vector3(0.9f, height, 0.15f), wallMaterial);
        board.AddComponent<Ladder>();

        Material rungMaterial = rampMaterial;
        for (float y = bottom + 0.3f; y < top; y += 0.4f)
        {
            GameObject rung = CreateBlock("Rung", geometryRoot, new Vector3(center.x, y, center.z) + turn * new Vector3(0f, 0f, -0.2f), turn, new Vector3(0.8f, 0.06f, 0.08f), rungMaterial);
            Destroy(rung.GetComponent<Collider>());
        }
    }

    private void BuildPit(Vector3 center)
    {
        float wallLength = PitHalf * 2f + WallThickness * 2f;
        float pitWallHeight = PitDepth - SlabThickness - 0.02f;
        float wallY = -SlabThickness - 0.02f - pitWallHeight * 0.5f;
        float offset = PitHalf + WallThickness * 0.5f + 0.01f;
        CreateBlock("PitWall", geometryRoot, center + new Vector3(offset, wallY, 0f), Quaternion.identity, new Vector3(WallThickness, pitWallHeight, wallLength), wallMaterial);
        CreateBlock("PitWall", geometryRoot, center + new Vector3(-offset, wallY, 0f), Quaternion.identity, new Vector3(WallThickness, pitWallHeight, wallLength - 0.04f), wallMaterial);
        CreateBlock("PitWall", geometryRoot, center + new Vector3(0f, wallY, offset), Quaternion.identity, new Vector3(wallLength - 0.04f, pitWallHeight, WallThickness), wallMaterial);
        CreateBlock("PitWall", geometryRoot, center + new Vector3(0f, wallY, -offset), Quaternion.identity, new Vector3(wallLength - 0.04f, pitWallHeight, WallThickness), wallMaterial);

        Material bottomMaterial = new Material(wallMaterial != null ? wallMaterial : crateMaterial);
        bottomMaterial.name = "PitBottomRed";
        bottomMaterial.color = new Color(0.45f, 0.05f, 0.05f);
        CreateBlock("PitBottom", geometryRoot, center + Vector3.down * (PitDepth + 0.25f), Quaternion.identity, new Vector3(PitHalf * 2f, 0.5f, PitHalf * 2f), bottomMaterial);

        bool plankAlongX = decorRandom.Next(2) == 0;
        Vector3 plankSize = plankAlongX ? new Vector3(PitHalf * 2f + 1f, 0.25f, 1f) : new Vector3(1f, 0.25f, PitHalf * 2f + 1f);
        CreateBlock("Plank", geometryRoot, center + Vector3.up * (0.03f - plankSize.y * 0.5f), Quaternion.identity, plankSize, crateMaterial);

        GameObject killZone = new GameObject("PitKillZone");
        killZone.transform.SetParent(geometryRoot, false);
        killZone.transform.position = center;
        killZone.AddComponent<PitKillZone>().Configure(PitHalf, -2.5f);
    }

    private void BuildAtrium(Vector3 center, Quaternion turn, int height)
    {
        float towerHeight = height * FloorHeight - 2.7f;
        CreateBlock("AtriumTower", geometryRoot, center + Vector3.up * towerHeight * 0.5f, turn, new Vector3(3.5f, towerHeight, 3.5f), wallMaterial);

        for (int i = 0; i < 4; i++)
        {
            float angle = i * 90f + 45f;
            Vector3 local = Quaternion.Euler(0f, angle, 0f) * new Vector3(0f, 0f, 6f + (float)decorRandom.NextDouble() * 2f);
            float crateHeight = 1.5f + (float)decorRandom.NextDouble() * 2f;
            CreateBlock("AtriumCrate", geometryRoot, center + turn * (local + Vector3.up * crateHeight * 0.5f), turn * Quaternion.Euler(0f, decorRandom.Next(90), 0f), new Vector3(2.2f, crateHeight, 2.2f), crateMaterial);
        }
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
        const float spread = CellSize / 20f;
        foreach (Vector3 quadrant in quadrants)
        {
            int count = 1 + decorRandom.Next(2);
            for (int i = 0; i < count; i++)
            {
                float size = 1.5f + (float)decorRandom.NextDouble();
                float height = 1f + (float)decorRandom.NextDouble() * 1.5f;
                float x = (3.5f + (float)decorRandom.NextDouble() * 4f) * spread;
                float z = (3.5f + (float)decorRandom.NextDouble() * 4f) * spread;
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

        int stalkersPerRun = DevSettings.Stalkers;
        int slimesPerRun = DevSettings.Slimes;
        int redLimit = stalkersPerRun + slimesPerRun + DevSettings.RedEnemies;
        for (int i = 0; i < order.Count && i < redLimit; i++)
        {
            int spot = order[i];
            GameObject prefab = enemyPrefab;
            string kind = "Enemy";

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

        Vector3 size = new Vector3(Layout.Columns * CellPitch + 4f, Layout.Floors * FloorHeight + PitDepth + 4f, Layout.Rows * CellPitch + 4f);
        Vector3 middle = new Vector3((Layout.Columns - 1) * CellPitch * 0.5f, (Layout.Floors * FloorHeight - PitDepth) * 0.5f, (Layout.Rows - 1) * CellPitch * 0.5f);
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
