using System.Collections;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using Stopwatch = System.Diagnostics.Stopwatch;

[DefaultExecutionOrder(-100)]
public partial class FacilityGenerator : MonoBehaviour
{
    public const uint CaveLightLayer = 2u;
    public const uint OutdoorLightLayers = 3u;
    private const float ElementSpotClearance = 7.2f;

    [Header("Spawning")]
    [SerializeField] private GameObject enemyPrefab;
    [SerializeField] private GameObject partPrefab;
    [SerializeField] private GameObject slimePrefab;
    [SerializeField] private GameObject stalkerPrefab;
    [SerializeField] private GameObject brutePrefab;
    [SerializeField] private GameObject spiderPrefab;
    [SerializeField] private GameObject meatballPrefab;
    [SerializeField] private GameObject grabberPrefab;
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
    [SerializeField] private Material rockMaterial;
    [SerializeField] private Material rockCeilingMaterial;
    [SerializeField] private Material surfaceMaterial;
    [SerializeField] private Material crystalMaterial;

    private static readonly Vector3 StartSpotCenter = new Vector3(0f, 0.05f, -7f);
    private static readonly Color CaveAmbient = new Color(0.19f, 0.2f, 0.27f);
    private static readonly Color CaveFog = new Color(0.085f, 0.095f, 0.125f);
    private const float CrystalGlow = 0.24f;
    private static readonly Color[] CrystalColors =
    {
        new Color(0.3f, 0.95f, 1f),
        new Color(0.75f, 0.4f, 1f),
        new Color(0.45f, 1f, 0.6f)
    };

    private Transform geometryRoot;
    private Transform surfaceRoot;
    private Transform markersRoot;
    private Transform itemsRoot;
    private bool spawnNetworked;
    private readonly List<NetworkObject> networkedSpawns = new List<NetworkObject>();
    private readonly List<Turret> turrets = new List<Turret>();
    private readonly List<SideItemPickup> sideItems = new List<SideItemPickup>();
    private NavMeshDataInstance navMeshInstance;
    private Coroutine bakeRoutine;
    private MonsterBudget budget;
    private int runNumber;
    private System.Random decorRandom;
    private readonly List<Transform> partPoints = new List<Transform>();
    private readonly List<Vector3> sideItemPoints = new List<Vector3>();
    private readonly List<Vector3> turretPoints = new List<Vector3>();
    private readonly List<Vector3> turretFacingTargets = new List<Vector3>();
    private readonly List<Pose> enemySpots = new List<Pose>();
    private readonly List<string> enemySpotNames = new List<string>();
    private readonly List<Pose> elementSpots = new List<Pose>();
    private readonly List<Vector3> keepClear = new List<Vector3>();
    private readonly List<Vector2> scaffoldFootprint = new List<Vector2>();
    private Transform doorRoot;
    private readonly List<Light> caveLights = new List<Light>();
    private readonly List<float> caveLightBase = new List<float>();
    private readonly List<Material> runMaterials = new List<Material>();
    private Material rockFloor;
    private Material rockCeiling;
    private Material surface;
    private Material boulderMaterial;
    private Material[] crystals;
    private bool ambientSaved;
    private AmbientMode savedAmbientMode;
    private Color savedAmbientLight;
    private float savedAmbientIntensity;
    private float savedReflectionIntensity;
    private float appliedBrightness = -1f;
    private uint decorLayers = CaveLightLayer;

    public static FacilityGenerator Instance { get; private set; }
    public CavernLayout Layout { get; private set; }
    public bool HasGenerated { get; private set; }
    public IReadOnlyList<Light> CaveLights => caveLights;
    public IReadOnlyList<Pose> ElementSpots => elementSpots;

    private void Awake()
    {
        Instance = this;
    }

    private void Start()
    {
        ShipHub.Create(shipPosition, floorMaterial, wallMaterial);
        if (GameFeatures.ElementalTools)
        {
            ToolRack.Create(shipPosition, wallMaterial);
        }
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

        RestoreAmbient();
    }

    private void Update()
    {
        if (!HasGenerated)
        {
            return;
        }

        float brightness = DevSettings.CaveBrightness;
        if (!Mathf.Approximately(brightness, appliedBrightness))
        {
            ApplyBrightness(brightness);
        }

        bool hideRoof = DevSettings.HideRoof;
        if (hideRoof != roofHidden)
        {
            ApplyRoof(hideRoof);
        }
    }

    private bool roofHidden;

    private void ApplyRoof(bool hide)
    {
        roofHidden = hide;
        foreach (Transform root in new[] { surfaceRoot, geometryRoot })
        {
            if (root == null)
            {
                continue;
            }

            foreach (MeshRenderer renderer in root.GetComponentsInChildren<MeshRenderer>(true))
            {
                string objectName = renderer.gameObject.name;
                if (objectName.StartsWith("MoonSurface") || objectName.StartsWith("CaveCeiling") || objectName.StartsWith("Stalactite"))
                {
                    renderer.shadowCastingMode = hide ? ShadowCastingMode.ShadowsOnly : ShadowCastingMode.TwoSided;
                }
            }
        }
    }

    public static Pose StartSpot(int playerIndex)
    {
        Vector3 origin = Vector3.zero;
        if (Instance != null && Instance.Layout != null)
        {
            origin = Instance.Layout.Mouth.FloorPoint(Instance.Layout.Mouth.Center);
        }

        return new Pose(origin + StartSpotCenter + SpawnSpots.Offset(playerIndex), Quaternion.Euler(0f, 90f, 0f));
    }

    public void Generate(int layoutSeed, bool isServer, int runTurretCount)
    {
        turretCount = Mathf.Max(0, runTurretCount);
        CurrentLevel = RunDirector.LevelFromSeed(layoutSeed);
        if (HasGenerated)
        {
            ClearRun();
        }

        Stopwatch timer = Stopwatch.StartNew();
        spawnNetworked = isServer;
        HasGenerated = true;
        runNumber++;
        CavernLayout.HandLibrary = HandRoomLibrary.Load();
        Layout = CavernLayout.Generate(layoutSeed);
        long layoutTime = timer.ElapsedMilliseconds;
        decorRandom = new System.Random(layoutSeed ^ 0x5f3759df);
        partPoints.Clear();
        sideItemPoints.Clear();
        turretPoints.Clear();
        turretFacingTargets.Clear();
        enemySpots.Clear();
        enemySpotNames.Clear();
        elementSpots.Clear();
        keepClear.Clear();
        caveLights.Clear();
        caveLightBase.Clear();

        geometryRoot = new GameObject("Geometry").transform;
        geometryRoot.SetParent(transform, false);
        surfaceRoot = new GameObject("MoonSurface").transform;
        surfaceRoot.SetParent(transform, false);
        markersRoot = new GameObject("PartSpawnPoints").transform;
        markersRoot.SetParent(transform, false);

        PrepareMaterials();
        BuildShell();
        BuildHandRooms();
        long shellTime = timer.ElapsedMilliseconds - layoutTime;
        PlaceFlags();
        ReserveTrainCorridor();
        ReserveRifts();
        ReserveScaffold();
        reliefKeepStart = keepClear.Count;
        ReserveRelief();
        reliefKeepEnd = keepClear.Count;
        doorRoot = new GameObject("CaveDoors").transform;
        doorRoot.SetParent(transform, false);
        List<Vector4> doorSpots = CaveDoor.PickSpots(Layout);
        foreach (Vector4 door in doorSpots)
        {
            AddKeepClear(new Vector2(door.x, door.z), 3f);
        }

        CaveDoor.Build(Layout, doorSpots, geometryRoot, doorRoot);
        ReserveSpots();
        hardKeepCount = keepClear.Count;
        CollectRoamPoints();
        BuildBridges();
        BuildSeals();
        BuildGroupObstacles();

        foreach (CavernChamber chamber in Layout.Chambers)
        {
            BuildChamberDecor(chamber);
        }

        BuildTunnelDecor();
        BuildStalactites();
        ElementalPuzzles.SetTemplate(wallMaterial);
        if (GameFeatures.ElementalTools)
        {
            ElementalPuzzles.Build(layoutSeed, geometryRoot, elementSpots, wallMaterial);
        }
        TeamTrain train = TeamTrain.Build(Layout, transform, geometryRoot, layoutSeed);
        BuildWorkLamps();
        BuildDressing(layoutSeed);
        AmbientMood.Ensure();
        MoveIntoCaveLight();
        HazardNet.BuildLevelHazards(this, Layout, decorRandom, geometryRoot);
        LowGravityZone.Build(this, Layout, new System.Random(layoutSeed ^ 0x13572468), geometryRoot);
        MiningScaffold.Build(this, Layout, new System.Random(layoutSeed ^ 0x24681357), geometryRoot);
        if (GameFeatures.BlastDoors)
        {
            BlastDoor.Build(this, Layout, new System.Random(layoutSeed ^ 0x35792468), geometryRoot);
        }
        SoftShapes.Soften(transform, softRockMaterials, true);
        int ore = ItemSpawner.Spawn(this, decorRandom, null);
        if (train != null)
        {
            train.TotalOre = ore;
        }

        SpawnTurrets();
        if (spawnNetworked)
        {
            bakeRoutine = StartCoroutine(BakeNavMeshThenSpawnEnemies(runNumber));
        }

        SpawnSideItems();
        SpawnPart();
        SaveAmbient();
        ApplyBrightness(DevSettings.CaveBrightness);
        CaveAtmosphere.Create(geometryRoot, this);

        Debug.Log("Moon cavern generated with seed " + layoutSeed + ": " + Layout.Chambers.Count + " caves, " + Layout.Tunnels.Count + " tunnels, " + Layout.Bridges.Count + " bridges.");
        Debug.Log("Loading time: map ready in " + timer.ElapsedMilliseconds + " ms (layout " + layoutTime + " ms, cave walls " + shellTime + " ms, props and spawns " + (timer.ElapsedMilliseconds - layoutTime - shellTime) + " ms).");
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

        if (bakeRoutine != null)
        {
            StopCoroutine(bakeRoutine);
            bakeRoutine = null;
        }

        if (budget != null)
        {
            Destroy(budget.gameObject);
            budget = null;
        }

        networkedSpawns.Clear();
        turrets.Clear();
        sideItems.Clear();
        partPoints.Clear();
        caveLights.Clear();
        caveLightBase.Clear();
        elementSpots.Clear();
        ElementalPuzzles.Clear();
        TeamTrain.Clear();
        Stealth.ClearBrightSpots();
        if (ItemNet.Instance != null)
        {
            ItemNet.Instance.ClearRunItems();
        }

        if (HazardNet.Instance != null)
        {
            HazardNet.Instance.ClearRun();
        }

        foreach (Transform root in new[] { geometryRoot, surfaceRoot, markersRoot, itemsRoot, doorRoot })
        {
            if (root != null)
            {
                Destroy(root.gameObject);
            }
        }

        foreach (Material material in runMaterials)
        {
            if (material != null)
            {
                Destroy(material);
            }
        }

        runMaterials.Clear();

        if (navMeshInstance.valid)
        {
            navMeshInstance.Remove();
        }

        RestoreAmbient();
        HasGenerated = false;
        appliedBrightness = -1f;
        roofHidden = false;
    }

    public void AddDevTurret(Vector3 position, Quaternion facing)
    {
        if (geometryRoot == null)
        {
            return;
        }

        Material bodyMaterial = wallMaterial != null ? RunMaterial(wallMaterial, new Color(0.25f, 0.27f, 0.3f)) : null;
        Turret turret = Turret.Create(position, facing, geometryRoot, bodyMaterial, turrets.Count);
        turret.name = "RivetGun_Dev_" + turrets.Count;
        foreach (Light light in turret.GetComponentsInChildren<Light>(true))
        {
            Prims.LightLayers(light);
        }

        turrets.Add(turret);
    }

    public static int CurrentLevel { get; private set; } = 1;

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

    public int RunNumber => runNumber;

    public bool NearStart(Vector3 point, float radius)
    {
        if (Layout == null)
        {
            return false;
        }

        Vector2 flat = new Vector2(point.x, point.z);
        return Vector2.Distance(flat, Layout.Mouth.Center) < Layout.Mouth.OuterRadius + radius * 0.5f;
    }

    public Vector3 RandomFloorPoint(bool deep, System.Random random)
    {
        return RandomFloorPoint(deep, 1, random);
    }

    public Vector3 RandomFloorPoint(bool deep, int minHops, System.Random random)
    {
        if (Layout == null)
        {
            return Vector3.zero;
        }

        List<CavernChamber> pool = new List<CavernChamber>();
        for (int hops = minHops; hops >= 1 && pool.Count == 0; hops--)
        {
            CollectLootChambers(pool, deep, hops);
        }

        if (pool.Count == 0)
        {
            CollectLootChambers(pool, !deep, 1);
        }

        return PointInPool(pool, random);
    }

    private void CollectLootChambers(List<CavernChamber> pool, bool deep, int minHops)
    {
        foreach (CavernChamber chamber in Layout.Chambers)
        {
            if (chamber.Room == null || chamber.Room.Hops < minHops)
            {
                continue;
            }

            if (chamber.Kind == CavernChamberKind.Mouth || chamber.Kind == CavernChamberKind.Sinkhole || chamber.Kind == CavernChamberKind.Hand)
            {
                continue;
            }

            if (chamber.Room != null && chamber.Room.IsRoute)
            {
                continue;
            }

            if (Layout.IsDeep(chamber.Center) == deep)
            {
                pool.Add(chamber);
                if (chamber.Room.Hops >= 2)
                {
                    pool.Add(chamber);
                }
            }
        }
    }

    private Vector3 PointInPool(List<CavernChamber> pool, System.Random random)
    {
        if (pool.Count == 0)
        {
            return Vector3.zero;
        }

        for (int attempt = 0; attempt < 24; attempt++)
        {
            CavernChamber chamber = pool[random.Next(pool.Count)];
            float angle = (float)random.NextDouble() * Mathf.PI * 2f;
            float distance = chamber.InnerRadius * 0.8f * Mathf.Sqrt((float)random.NextDouble());
            Vector2 point = chamber.Center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * distance;
            if (!Layout.IsOpenAt(point) || DistanceToKeepClear(point) < 1f || Layout.IsAbyss(point))
            {
                continue;
            }

            float floor = Layout.SampleFloor(point);
            if (Layout.SampleCeiling(point) - floor < 3.5f)
            {
                continue;
            }

            return new Vector3(point.x, floor, point.y);
        }

        return Vector3.zero;
    }

    public Vector3 RandomPartPoint(Vector3 avoid)
    {
        if (partPoints.Count == 0)
        {
            return avoid;
        }

        Vector3 mouth = Layout.Mouth.FloorPoint(Layout.Mouth.Center);
        List<Transform> far = new List<Transform>();
        foreach (Transform point in partPoints)
        {
            Vector3 offset = point.position - mouth;
            offset.y = 0f;
            bool nearMidpoint = Layout.Midpoint == null || point.position.x >= Layout.Midpoint.Center.x - 70f;
            if (!Layout.IsDeep(point.position) && nearMidpoint && offset.magnitude >= 60f && (point.position - avoid).sqrMagnitude >= 1f)
            {
                far.Add(point);
            }
        }

        if (far.Count == 0)
        {
            far.AddRange(partPoints);
        }

        Transform chosen = far[Random.Range(0, far.Count)];
        Debug.Log("A new train part appeared in " + chosen.name + ".");
        return chosen.position;
    }

    public List<Vector3> PatrolLoop(float height)
    {
        List<Vector3> points = new List<Vector3>();
        if (Layout == null)
        {
            return points;
        }

        foreach (float range in new[] { 3f, 7f, 100f })
        {
            points.Clear();
            foreach (CavernChamber chamber in Layout.Chambers)
            {
                if (chamber != Layout.Mouth && Mathf.Abs(chamber.Floor - height) <= range)
                {
                    points.Add(chamber.FloorPoint(chamber.Center));
                }
            }

            foreach (CavernTunnel tunnel in Layout.Tunnels)
            {
                float middle = tunnel.Length * 0.5f;
                float floor = tunnel.FloorAt(middle);
                if (!tunnel.Cliff && !tunnel.Rift && Mathf.Abs(floor - height) <= range)
                {
                    Vector2 point = tunnel.PointAt(middle);
                    points.Add(new Vector3(point.x, floor, point.y));
                }
            }

            if (points.Count >= 3)
            {
                break;
            }
        }

        if (points.Count == 0)
        {
            return points;
        }

        Vector3 centre = Vector3.zero;
        foreach (Vector3 point in points)
        {
            centre += point;
        }

        centre /= points.Count;
        points.Sort((a, b) => Mathf.Atan2(a.z - centre.z, a.x - centre.x).CompareTo(Mathf.Atan2(b.z - centre.z, b.x - centre.x)));
        return points;
    }

    public void SpawnSmallSlime(Vector3 position, Quaternion rotation)
    {
        if (!spawnNetworked || slimePrefab == null || !HasGenerated)
        {
            return;
        }

        if (budget != null && !budget.CanSplit())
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
            chaser.SetHuntFraction(0.7f);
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

    private void PrepareMaterials()
    {
        Material basis = wallMaterial != null ? wallMaterial : floorMaterial;
        rockFloor = SurfaceKit.IsTextured(rockMaterial) ? rockMaterial : SurfaceMaterial(SurfaceKit.CaveFloor, rockMaterial != null ? rockMaterial : basis, ColorOr(rockMaterial, new Color(0.38f, 0.37f, 0.42f)));
        rockCeiling = SurfaceKit.IsTextured(rockCeilingMaterial) ? rockCeilingMaterial : SurfaceMaterial(SurfaceKit.CaveWall, rockCeilingMaterial != null ? rockCeilingMaterial : basis, ColorOr(rockCeilingMaterial, new Color(0.29f, 0.28f, 0.33f)));
        surface = SurfaceKit.IsTextured(surfaceMaterial) ? surfaceMaterial : SurfaceMaterial(SurfaceKit.CaveFloor, surfaceMaterial != null ? surfaceMaterial : basis, ColorOr(surfaceMaterial, new Color(0.62f, 0.62f, 0.66f)));
        boulderMaterial = SurfaceMaterial(SurfaceKit.CaveWall, rockFloor, new Color(0.44f, 0.42f, 0.47f));
        softRockMaterials.Clear();
        softRockMaterials.Add(boulderMaterial);
        crystals = new Material[CrystalColors.Length];
        for (int i = 0; i < CrystalColors.Length; i++)
        {
            Material source = crystalMaterial != null ? crystalMaterial : basis;
            Material crystal = RunMaterial(source, CrystalColors[i] * 0.45f);
            crystal.EnableKeyword("_EMISSION");
            crystal.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            crystal.SetColor("_EmissionColor", CrystalColors[i] * CrystalGlow);
            if (crystal.HasProperty("_Smoothness"))
            {
                crystal.SetFloat("_Smoothness", 0.85f);
            }
            crystals[i] = crystal;
        }
    }

    private static Color ColorOr(Material material, Color fallback)
    {
        return material != null && material.HasProperty("_BaseColor") ? material.GetColor("_BaseColor") : fallback;
    }

    private Material SurfaceMaterial(string surfaceName, Material fallback, Color color)
    {
        Material textured = SurfaceKit.Source(surfaceName);
        return textured != null ? RunMaterial(textured, SurfaceKit.Lift(color)) : RunMaterial(fallback, color);
    }

    private Material RunMaterial(Material source, Color color)
    {
        Material material = source != null ? new Material(source) : new Material(RuntimeMaterials.Lit(Color.white, "RunFallback"));
        material.color = color;
        runMaterials.Add(material);
        return material;
    }

    private class MeshBuffer
    {
        public readonly List<Vector3> Vertices = new List<Vector3>();
        public readonly List<int> Triangles = new List<int>();

        public void Add(Vector3 a, Vector3 b, Vector3 c)
        {
            int start = Vertices.Count;
            Vertices.Add(a);
            Vertices.Add(b);
            Vertices.Add(c);
            Triangles.Add(start);
            Triangles.Add(start + 1);
            Triangles.Add(start + 2);
        }

        public void AddQuad(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            int start = Vertices.Count;
            Vertices.Add(a);
            Vertices.Add(b);
            Vertices.Add(c);
            Vertices.Add(d);
            Triangles.Add(start);
            Triangles.Add(start + 1);
            Triangles.Add(start + 2);
            Triangles.Add(start);
            Triangles.Add(start + 2);
            Triangles.Add(start + 3);
        }
    }

    private const float AbyssKillHeight = -40f;
    private const float AbyssVoidHeight = -90f;

    private void BuildShell()
    {
        CavernLayout layout = Layout;
        ComputeShellWarp();
        MeshBuffer caveFloor = new MeshBuffer();
        MeshBuffer outdoorFloor = new MeshBuffer();
        MeshBuffer ceiling = new MeshBuffer();
        MeshBuffer lid = new MeshBuffer();
        float outdoorReach = layout.ExitOutdoors ? layout.Exit.OuterRadius + 3f : -1f;
        float top = CavernLayout.RockTop;

        for (int z = 0; z < layout.Rows - 1; z++)
        {
            int runStart = -1;
            for (int x = 0; x < layout.Columns - 1; x++)
            {
                Vector2Int a = new Vector2Int(x, z);
                Vector2Int b = new Vector2Int(x, z + 1);
                Vector2Int c = new Vector2Int(x + 1, z + 1);
                Vector2Int d = new Vector2Int(x + 1, z);

                ShellTriangle(a, b, c, caveFloor, outdoorFloor, ceiling, outdoorReach);
                ShellTriangle(a, c, d, caveFloor, outdoorFloor, ceiling, outdoorReach);

                bool skyCell = layout.Sky[a.x, a.y] || layout.Sky[b.x, b.y] || layout.Sky[c.x, c.y] || layout.Sky[d.x, d.y];
                if (!skyCell)
                {
                    if (runStart < 0)
                    {
                        runStart = x;
                    }

                    continue;
                }

                if (runStart >= 0)
                {
                    LidRun(lid, runStart, x - 1, z, top);
                    runStart = -1;
                }

                LidTriangle(lid, a, b, c, top);
                LidTriangle(lid, a, c, d, top);
            }

            if (runStart >= 0)
            {
                LidRun(lid, runStart, layout.Columns - 2, z, top);
            }
        }

        RoughenWalls(caveFloor, outdoorFloor, ceiling);
        Material floorShell = TwoSided(rockFloor);
        Material ceilingShell = TwoSided(rockCeiling);
        MakeMeshObject("CaveFloor", caveFloor, floorShell, geometryRoot, CaveLightLayer, ShadowCastingMode.On, true);
        MakeMeshObject("SinkholeFloor", outdoorFloor, floorShell, geometryRoot, OutdoorLightLayers, ShadowCastingMode.On, true);
        MakeMeshObject("CaveCeiling", ceiling, ceilingShell, geometryRoot, CaveLightLayer, ShadowCastingMode.TwoSided, true);
        MakeMeshObject("MoonSurface", lid, surface, surfaceRoot, 1u, ShadowCastingMode.TwoSided);

        float height = top - CavernLayout.BottomLimit + 6f;
        float middleY = (top + 0.6f + CavernLayout.BottomLimit - 5.4f) * 0.5f;
        float width = CavernLayout.Width;
        float depth = CavernLayout.Depth;
        CreateBlock("MoonCliff", surfaceRoot, new Vector3(-0.6f, middleY, depth * 0.5f), Quaternion.identity, new Vector3(1.2f, height, depth + 2.4f), surface);
        CreateBlock("MoonCliff", surfaceRoot, new Vector3(width + 0.6f, middleY, depth * 0.5f), Quaternion.identity, new Vector3(1.2f, height, depth + 2.4f), surface);
        CreateBlock("MoonCliff", surfaceRoot, new Vector3(width * 0.5f, middleY, -0.6f), Quaternion.identity, new Vector3(width, height, 1.2f), surface);
        CreateBlock("MoonCliff", surfaceRoot, new Vector3(width * 0.5f, middleY, depth + 0.6f), Quaternion.identity, new Vector3(width, height, 1.2f), surface);
        BuildAbyss();
    }

    private Material TwoSided(Material source)
    {
        if (source == null || !source.HasProperty("_Cull"))
        {
            return source;
        }

        Material copy = new Material(source);
        copy.SetFloat("_Cull", 0f);
        copy.doubleSidedGI = true;
        runMaterials.Add(copy);
        return copy;
    }

    private void BuildAbyss()
    {
        Material dark = new Material(rockFloor);
        dark.color = Color.black;
        dark.mainTexture = null;
        if (dark.HasProperty("_Smoothness"))
        {
            dark.SetFloat("_Smoothness", 0f);
        }

        if (dark.HasProperty("_Metallic"))
        {
            dark.SetFloat("_Metallic", 0f);
        }

        float width = CavernLayout.Width;
        float depth = CavernLayout.Depth;
        GameObject voidBlock = CreateBlock("AbyssVoid", geometryRoot, new Vector3(width * 0.5f, AbyssVoidHeight, depth * 0.5f), Quaternion.identity, new Vector3(width + 40f, 1f, depth + 40f), dark, CaveLightLayer);
        Collider voidCollider = voidBlock.GetComponent<Collider>();
        if (voidCollider != null)
        {
            Destroy(voidCollider);
        }

        GameObject zone = new GameObject("AbyssKillZone");
        zone.transform.SetParent(geometryRoot, false);
        zone.transform.position = new Vector3(width * 0.5f, 0f, depth * 0.5f);
        PitKillZone pit = zone.AddComponent<PitKillZone>();
        pit.Configure(width, AbyssKillHeight);
    }

    private void ShellTriangle(Vector2Int a, Vector2Int b, Vector2Int c, MeshBuffer caveFloor, MeshBuffer outdoorFloor, MeshBuffer ceiling, float outdoorReach)
    {
        CavernLayout layout = Layout;
        if (!layout.Open[a.x, a.y] && !layout.Open[b.x, b.y] && !layout.Open[c.x, c.y])
        {
            return;
        }

        Vector2 centroid = (CavernLayout.VertexPoint(a.x, a.y) + CavernLayout.VertexPoint(b.x, b.y) + CavernLayout.VertexPoint(c.x, c.y)) / 3f;
        MeshBuffer floor = (centroid - layout.Exit.Center).magnitude <= outdoorReach ? outdoorFloor : caveFloor;
        float abyssLine = CavernLayout.RiftFloor + 0.05f;
        bool abyss = layout.Floor[a.x, a.y] <= abyssLine && layout.Floor[b.x, b.y] <= abyssLine && layout.Floor[c.x, c.y] <= abyssLine;
        if (!abyss)
        {
            floor.Add(FloorVertex(a), FloorVertex(b), FloorVertex(c));
        }

        float skyLine = CavernLayout.RockTop - 0.01f;
        if (layout.Ceiling[a.x, a.y] >= skyLine && layout.Ceiling[b.x, b.y] >= skyLine && layout.Ceiling[c.x, c.y] >= skyLine)
        {
            return;
        }

        ceiling.Add(CeilingVertex(a), CeilingVertex(c), CeilingVertex(b));
    }

    private Vector3 FloorVertex(Vector2Int cell)
    {
        Vector2 point = WarpedPoint(cell);
        return new Vector3(point.x, MeshFloorAt(cell), point.y);
    }

    private Vector3 CeilingVertex(Vector2Int cell)
    {
        Vector2 point = WarpedPoint(cell);
        return new Vector3(point.x, MeshCeilingAt(cell), point.y);
    }

    private void LidRun(MeshBuffer lid, int fromColumn, int toColumn, int row, float top)
    {
        Vector2 a = CavernLayout.VertexPoint(fromColumn, row);
        Vector2 c = CavernLayout.VertexPoint(toColumn + 1, row + 1);
        lid.AddQuad(new Vector3(a.x, top, a.y), new Vector3(a.x, top, c.y), new Vector3(c.x, top, c.y), new Vector3(c.x, top, a.y));
    }

    private void LidTriangle(MeshBuffer lid, Vector2Int a, Vector2Int b, Vector2Int c, float top)
    {
        if (Layout.Sky[a.x, a.y] || Layout.Sky[b.x, b.y] || Layout.Sky[c.x, c.y])
        {
            return;
        }

        Vector2 pa = CavernLayout.VertexPoint(a.x, a.y);
        Vector2 pb = CavernLayout.VertexPoint(b.x, b.y);
        Vector2 pc = CavernLayout.VertexPoint(c.x, c.y);
        lid.Add(new Vector3(pa.x, top, pa.y), new Vector3(pb.x, top, pb.y), new Vector3(pc.x, top, pc.y));
    }

    private static void MakeMeshObject(string name, MeshBuffer buffer, Material material, Transform parent, uint lightLayers, ShadowCastingMode shadows, bool smooth = false)
    {
        if (buffer.Triangles.Count == 0)
        {
            return;
        }

        Mesh mesh = new Mesh { name = name, indexFormat = IndexFormat.UInt32 };
        mesh.SetVertices(buffer.Vertices);
        mesh.SetTriangles(buffer.Triangles, 0);
        if (smooth)
        {
            mesh.SetNormals(SmoothedNormals(buffer.Vertices, buffer.Triangles));
        }
        else
        {
            mesh.RecalculateNormals();
        }
        if (SurfaceKit.IsTextured(material))
        {
            SurfaceKit.AddPlanarUVs(mesh, buffer.Vertices, buffer.Triangles);
        }

        mesh.RecalculateBounds();

        GameObject shell = new GameObject(name);
        shell.transform.SetParent(parent, false);
        shell.AddComponent<MeshFilter>().sharedMesh = mesh;
        MeshRenderer renderer = shell.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.renderingLayerMask = lightLayers;
        renderer.shadowCastingMode = shadows;
        shell.AddComponent<MeshCollider>().sharedMesh = mesh;
        shell.AddComponent<MeshCleanup>().Track(mesh);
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

        CavernChamber mouth = Layout.Mouth;
        Vector3 start = mouth.FloorPoint(mouth.Center + new Vector2(-4f, 6.5f));
        AddKeepClear(new Vector2(mouth.Center.x, mouth.Center.y - 6f), 4.5f);
        AddKeepClear(new Vector2(start.x, start.z), 2.5f);

        CavernChamber exit = Layout.Exit;
        Vector2 exitSpot = exit.Center + new Vector2(-4f, 7f);
        Vector3 end = exit.FloorPoint(exitSpot);
        AddKeepClear(exitSpot, 3f);

        AddLight(mouth.FloorPoint(mouth.Center + new Vector2(-5f, 0f)) + Vector3.up * 6f, new Color(1f, 0.88f, 0.7f), 24f, 2.4f);

        if (template == null)
        {
            return;
        }

        template.transform.position = start;
        ReturnFlag copy = Instantiate(template, end, template.transform.rotation, geometryRoot);
        copy.name = "ReturnFlag_B";
        copy.MarkAsCopy();
    }

    private void ReserveScaffold()
    {
        scaffoldFootprint.Clear();
        MiningScaffold.Footprint(Layout, scaffoldFootprint);
        foreach (Vector2 point in scaffoldFootprint)
        {
            AddKeepClear(point, 1.4f);
        }
    }

    private bool NearScaffold(Vector2 point, float radius)
    {
        foreach (Vector2 other in scaffoldFootprint)
        {
            if ((other - point).sqrMagnitude < radius * radius)
            {
                return true;
            }
        }

        return false;
    }

    private void ReserveSpots()
    {
        foreach (CavernChamber chamber in Layout.Chambers)
        {
            if (chamber.Kind == CavernChamberKind.Mouth || chamber.Kind == CavernChamberKind.Geode)
            {
                continue;
            }

            int count = !GameFeatures.ElementalTools ? 0 : chamber.Kind == CavernChamberKind.Hollow ? 2 : 1;
            for (int i = 0; i < count; i++)
            {
                TryAddElementSpot(chamber, i);
            }
        }

        foreach (CavernChamber chamber in Layout.Chambers)
        {
            string label = chamber.Kind + "_Cave_" + chamber.Id;
            if (chamber.Kind == CavernChamberKind.Mouth)
            {
                continue;
            }

            if (chamber.Kind == CavernChamberKind.Hand)
            {
                AddHandEnemySpots(chamber, label);
                continue;
            }

            if (chamber.Kind == CavernChamberKind.Sinkhole)
            {
                if (PickSpot(chamber, 0.3f, 0.8f, 1.5f, out Vector2 exitItem))
                {
                    sideItemPoints.Add(chamber.FloorPoint(exitItem));
                }

                continue;
            }

            bool hollow = chamber.Kind == CavernChamberKind.Hollow;
            for (int i = 0; i < (hollow ? 4 : 2); i++)
            {
                if (PickSpot(chamber, 0.15f, 0.7f, 2f, out Vector2 spot))
                {
                    AddEnemySpot(chamber.FloorPoint(spot), label);
                }
            }

            for (int i = 0; i < (hollow ? 3 : 2); i++)
            {
                if (PickSpot(chamber, 0.2f, 0.75f, 1.5f, out Vector2 spot))
                {
                    AddPartPoint(chamber.FloorPoint(spot), label);
                }
            }

            if (PickSpot(chamber, 0.4f, 0.85f, 1.5f, out Vector2 item))
            {
                sideItemPoints.Add(chamber.FloorPoint(item));
            }

            for (int i = 0; i < (hollow ? 2 : 1); i++)
            {
                if (PickSpot(chamber, 0.7f, 0.88f, 1.5f, out Vector2 turret))
                {
                    turretPoints.Add(chamber.FloorPoint(turret));
                    turretFacingTargets.Add(chamber.FloorPoint(chamber.Center));
                }
            }
        }

        foreach (CavernTunnel tunnel in Layout.Tunnels)
        {
            if (tunnel.Cliff || tunnel.Rift)
            {
                continue;
            }

            float middle = tunnel.Length * 0.5f;
            Vector2 point = tunnel.PointAt(middle);
            if (NearStation(point, 30f))
            {
                continue;
            }

            if (Mathf.Abs(Layout.SampleFloor(point) - tunnel.FloorAt(middle)) < 0.3f)
            {
                AddEnemySpot(new Vector3(point.x, tunnel.FloorAt(middle), point.y), "Tunnel_" + tunnel.From + "_" + tunnel.To);
                AddKeepClear(point, 2f);
            }
        }
    }

    private void CollectRoamPoints()
    {
        EnemyRoam.Clear();
        foreach (CavernChamber chamber in Layout.Chambers)
        {
            if (chamber.Kind == CavernChamberKind.Mouth || chamber.Kind == CavernChamberKind.Sinkhole || NearStation(chamber.Center, 12f))
            {
                continue;
            }

            EnemyRoam.Add(chamber.FloorPoint(chamber.Center));
        }

        foreach (CavernTunnel tunnel in Layout.Tunnels)
        {
            if (tunnel.Cliff || tunnel.Rift || tunnel.Length < 8f)
            {
                continue;
            }

            float middle = tunnel.Length * 0.5f;
            Vector2 point = tunnel.PointAt(middle);
            if (!NearStation(point, 25f))
            {
                EnemyRoam.Add(new Vector3(point.x, tunnel.FloorAt(middle), point.y));
            }
        }
    }

    private void ReserveTrainCorridor()
    {
        foreach (List<CavernTunnel> group in new[] { Layout.RailLegs, Layout.CrossLegs })
        {
            foreach (CavernTunnel leg in group)
            {
                for (float s = 0f; s <= leg.Length; s += 2f)
                {
                    AddKeepClear(leg.PointAt(s), CavernLayout.RailWidth * 0.5f);
                }
            }
        }

        foreach (List<Vector3> route in new[] { Layout.MainRailPoints, Layout.KnownRailPoints })
        {
            for (int i = 0; i < route.Count; i += 3)
            {
                AddKeepClear(new Vector2(route[i].x, route[i].z), CavernLayout.RailWidth * 0.5f);
            }
        }
    }

    private void ReserveRifts()
    {
        foreach (CavernTunnel tunnel in Layout.Tunnels)
        {
            if (!tunnel.Rift)
            {
                continue;
            }

            for (float s = 0f; s <= tunnel.Length; s += 1.5f)
            {
                AddKeepClear(tunnel.PointAt(s), tunnel.Width * 0.5f + 1.5f);
            }
        }
    }

    private readonly List<Transform> sealRoots = new List<Transform>();
    private readonly List<Transform> blastRubble = new List<Transform>();

    private void BuildSeals()
    {
        sealRoots.Clear();
        blastRubble.Clear();
        foreach (CavernSeal seal in Layout.Seals)
        {
            Vector2 flat = new Vector2(seal.Position.x, seal.Position.z);
            Vector2 side = new Vector2(-seal.Direction.y, seal.Direction.x);
            AddKeepClear(flat, 2.2f);
            Transform root = new GameObject("Seal_" + sealRoots.Count).transform;
            root.SetParent(geometryRoot, false);
            root.position = seal.Position;
            sealRoots.Add(root);
            int pieces = 4 + decorRandom.Next(3);
            for (int i = 0; i < pieces; i++)
            {
                float size = RandomRange(1.3f, 2.4f);
                Vector2 spot = flat + side * RandomRange(-1.3f, 1.3f) + seal.Direction * RandomRange(-0.4f, 0.9f);
                float lift = i < 3 ? size * 0.25f : RandomRange(1.2f, 2.4f);
                Quaternion tumble = Quaternion.Euler(RandomRange(-30f, 30f), RandomRange(0f, 360f), RandomRange(-30f, 30f));
                CreateBlock("SealRubble", root, new Vector3(spot.x, seal.Position.y + lift, spot.y), tumble, new Vector3(size, size * RandomRange(0.6f, 0.85f), size), boulderMaterial, CaveLightLayer);
            }

            CreateBlock("SealPlug", root, seal.Position + new Vector3(seal.Direction.x, 0f, seal.Direction.y) * 0.9f + Vector3.up * 2f, Quaternion.LookRotation(new Vector3(seal.Direction.x, 0f, seal.Direction.y)), new Vector3(CavernLayout.MouthWidth + 0.8f, 4.6f, 1.4f), boulderMaterial, CaveLightLayer);
        }
    }

    public static readonly List<Vector3> GroupLootSpots = new List<Vector3>();

    private void BuildGroupObstacles()
    {
        GroupLootSpots.Clear();
        System.Random random = new System.Random(Layout.Seed ^ 0x51a7c0de);
        List<CavernChamber> options = new List<CavernChamber>();
        foreach (CavernChamber chamber in Layout.Chambers)
        {
            if (chamber.Room != null && !chamber.Room.IsRoute && chamber.Room.Hops >= 1 && chamber.Kind != CavernChamberKind.Chase && chamber.Kind != CavernChamberKind.Geode && chamber.Kind != CavernChamberKind.Hand && chamber.InnerRadius > 8f)
            {
                options.Add(chamber);
            }
        }

        int count = Mathf.Min(options.Count, 1 + random.Next(2));
        Material slick = RuntimeMaterials.Lit(new Color(0.55f, 0.6f, 0.68f), "Cave_SlickRock");
        Material band = RuntimeMaterials.Glow(new Color(0.95f, 0.75f, 0.2f), "Cave_StackBand", 0.6f);
        for (int i = 0; i < count; i++)
        {
            int pick = random.Next(options.Count);
            CavernChamber chamber = options[pick];
            options.RemoveAt(pick);
            float angle = (float)random.NextDouble() * Mathf.PI * 2f;
            Vector2 spot = chamber.Center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * chamber.InnerRadius * 0.35f;
            if (!Layout.IsOpenAt(spot) || DistanceToKeepClear(spot) < 4f)
            {
                continue;
            }

            float floor = Layout.SampleFloor(spot);
            float ceiling = Layout.SampleCeiling(spot);
            const float height = 6.6f;
            if (ceiling - floor < height + 3.5f)
            {
                continue;
            }

            Transform root = new GameObject("StackMesa").transform;
            root.SetParent(geometryRoot, false);
            root.position = new Vector3(spot.x, floor, spot.y);
            GameObject mesa = CreateBlock("StackMesa", root, new Vector3(spot.x, floor + height * 0.5f - 0.3f, spot.y), Quaternion.Euler(0f, (float)random.NextDouble() * 90f, 0f), new Vector3(4.6f, height + 0.6f, 4.6f), slick, CaveLightLayer);
            mesa.AddComponent<NoClimb>();
            GameObject stripe = CreateBlock("StackBand", root, new Vector3(spot.x, floor + 1.2f, spot.y), mesa.transform.rotation, new Vector3(4.7f, 0.25f, 4.7f), band, CaveLightLayer);
            stripe.AddComponent<NoClimb>();
            AddKeepClear(spot, 3.6f);
            GroupLootSpots.Add(new Vector3(spot.x, floor + height + 0.6f, spot.y));
        }
    }

    public void Blast(Vector3 at, float radius)
    {
        if (Layout == null || geometryRoot == null)
        {
            return;
        }

        if (TeamTrain.Current != null)
        {
            TeamTrain.Current.OnBlast(at, radius);
        }

        bool opened = false;
        for (int i = 0; i < sealRoots.Count; i++)
        {
            Transform seal = sealRoots[i];
            if (seal == null || Vector3.Distance(seal.position, at) > radius + 2f)
            {
                continue;
            }

            Vector3 spot = seal.position + Vector3.up * 0.8f;
            Destroy(seal.gameObject);
            sealRoots[i] = null;
            opened = true;
            if (ItemNet.Instance != null)
            {
                ItemKind[] stash = { ItemKind.MoonOre, ItemKind.Crystal, ItemKind.Electronic, ItemKind.Boulder };
                for (int k = 0; k < 2; k++)
                {
                    ItemKind kind = stash[(i + k * 3 + Layout.Seed) & 3];
                    ItemNet.Instance.SpawnLocal(1600 + i * 2 + k, kind, spot + new Vector3(k - 0.5f, 0.4f * k, 0f), Quaternion.identity, null);
                }
            }
        }

        for (int i = blastRubble.Count - 1; i >= 0; i--)
        {
            Transform pile = blastRubble[i];
            if (pile == null || Vector3.Distance(pile.position, at) <= radius)
            {
                if (pile != null)
                {
                    Destroy(pile.gameObject);
                    opened = true;
                }

                blastRubble.RemoveAt(i);
            }
        }

        if (opened)
        {
            return;
        }

        Vector2 flat = new Vector2(at.x, at.z);
        if (!Layout.IsOpenAt(flat) || InTrainCorridor(flat, 2f) || NearStation(flat, 10f))
        {
            return;
        }

        float floor = Layout.SampleFloor(flat);
        float ceiling = Layout.SampleCeiling(flat);
        if (ceiling - floor > 7.5f)
        {
            return;
        }

        Transform root = new GameObject("BlastRubble").transform;
        root.SetParent(geometryRoot, false);
        root.position = new Vector3(at.x, floor, at.z);
        System.Random random = new System.Random(Mathf.RoundToInt(at.x * 13f + at.z * 7f));
        float height = ceiling - floor;
        for (int i = 0; i < 7; i++)
        {
            float size = 1.8f + (float)random.NextDouble() * 1.4f;
            Vector3 spot = new Vector3(at.x + ((float)random.NextDouble() - 0.5f) * 4.2f, floor + size * 0.3f + (i >= 4 ? height * 0.5f : 0f), at.z + ((float)random.NextDouble() - 0.5f) * 4.2f);
            Quaternion tumble = Quaternion.Euler((float)random.NextDouble() * 60f - 30f, (float)random.NextDouble() * 360f, (float)random.NextDouble() * 60f - 30f);
            CreateBlock("BlastRubble", root, spot, tumble, new Vector3(size, size * 0.8f, size), boulderMaterial, CaveLightLayer);
        }

        GameObject plug = new GameObject("BlastPlug");
        plug.transform.SetParent(root, false);
        plug.transform.position = new Vector3(at.x, floor + height * 0.5f, at.z);
        NavMeshObstacle obstacle = plug.AddComponent<NavMeshObstacle>();
        obstacle.shape = NavMeshObstacleShape.Box;
        obstacle.size = new Vector3(5f, height, 5f);
        obstacle.carving = true;
        blastRubble.Add(root);
        SynthSounds.PlayAt("rumble", root.position + Vector3.up * 2f, 1f, 0.9f, 60f);
    }

    public bool TrainFloorNear(Vector2 point, float margin, out float floor)
    {
        floor = float.MinValue;
        bool found = false;
        foreach (CavernTunnel leg in Layout.RailLegs)
        {
            if (leg.DistanceTo(point, out float along) < CavernLayout.RailWidth * 0.5f + margin)
            {
                floor = Mathf.Max(floor, leg.FloorAt(along));
                found = true;
            }
        }

        foreach (CavernTunnel leg in Layout.CrossLegs)
        {
            if (leg.DistanceTo(point, out float along) < CavernLayout.RailWidth * 0.5f + margin)
            {
                floor = Mathf.Max(floor, leg.FloorAt(along));
                found = true;
            }
        }

        return found;
    }

    public bool InTrainCorridor(Vector2 point, float margin)
    {
        return Layout.InTrainCorridor(point, margin);
    }

    private void TryAddElementSpot(CavernChamber chamber, int index)
    {
        float reach = chamber.InnerRadius - 1f - ElementSpotClearance;
        if (reach < 0f)
        {
            return;
        }

        float bestAngle = 0f;
        float bestScore = float.MinValue;
        for (int i = 0; i < 12; i++)
        {
            float angle = i * Mathf.PI / 6f + index * 0.26f;
            Vector2 candidate = chamber.Center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * reach;
            float score = Mathf.Min(DistanceToTunnels(candidate), DistanceToKeepClear(candidate));
            if (score > bestScore)
            {
                bestScore = score;
                bestAngle = angle;
            }
        }

        Vector2 direction = new Vector2(Mathf.Cos(bestAngle), Mathf.Sin(bestAngle));
        Vector2 spot = chamber.Center + direction * reach;
        if (DistanceToKeepClear(spot) < ElementSpotClearance)
        {
            return;
        }

        Vector3 forward = reach > 0.5f ? new Vector3(-direction.x, 0f, -direction.y) : new Vector3(direction.x, 0f, direction.y);
        elementSpots.Add(new Pose(chamber.FloorPoint(spot), Quaternion.LookRotation(forward)));
        AddKeepClear(spot, ElementSpotClearance);
    }

    private bool PickSpot(CavernChamber chamber, float minFraction, float maxFraction, float clearance, out Vector2 spot)
    {
        for (int attempt = 0; attempt < 40; attempt++)
        {
            float angle = (float)decorRandom.NextDouble() * Mathf.PI * 2f;
            float limit = chamber.RadiusAtAngle(angle) - 1.5f - clearance;
            float distance = Mathf.Lerp(minFraction, maxFraction, (float)decorRandom.NextDouble()) * limit;
            spot = chamber.Center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * distance;
            if (DistanceToKeepClear(spot) >= clearance && DistanceToBridges(spot) >= clearance + 1.5f && OnMainFloor(chamber, spot))
            {
                AddKeepClear(spot, clearance);
                return true;
            }
        }

        spot = chamber.Center;
        return false;
    }

    private bool OnMainFloor(CavernChamber chamber, Vector2 spot)
    {
        return Layout.IsOpenAt(spot) && Mathf.Abs(Layout.SampleFloor(spot) - chamber.Floor) < 0.6f;
    }

    private void AddKeepClear(Vector2 point, float radius)
    {
        keepClear.Add(new Vector3(point.x, point.y, radius));
    }

    private float DistanceToKeepClear(Vector2 point)
    {
        float best = float.MaxValue;
        foreach (Vector3 circle in keepClear)
        {
            best = Mathf.Min(best, (new Vector2(circle.x, circle.y) - point).magnitude - circle.z);
        }

        return best;
    }

    private float DistanceToTunnels(Vector2 point)
    {
        float best = float.MaxValue;
        foreach (CavernTunnel tunnel in Layout.Tunnels)
        {
            best = Mathf.Min(best, tunnel.DistanceTo(point, out _) - tunnel.Width * 0.5f);
        }

        return best;
    }

    private float DistanceToBridges(Vector2 point)
    {
        float best = float.MaxValue;
        foreach (CavernBridge bridge in Layout.Bridges)
        {
            Vector2 a = new Vector2(bridge.Start.x, bridge.Start.z);
            Vector2 b = new Vector2(bridge.End.x, bridge.End.z);
            Vector2 ab = b - a;
            float t = ab.sqrMagnitude > 0.0001f ? Mathf.Clamp01(Vector2.Dot(point - a, ab) / ab.sqrMagnitude) : 0f;
            best = Mathf.Min(best, (point - (a + ab * t)).magnitude - bridge.Width * 0.5f);
        }

        return best;
    }

    private bool DecorFits(Vector2 point, float radius)
    {
        return Layout.IsOpenAt(point) && DistanceToKeepClear(point) >= radius && DistanceToTunnels(point) >= radius + 1.5f && DistanceToBridges(point) >= radius + 1f;
    }

    private Vector2 clusterAnchor;
    private bool hasClusterAnchor;

    private bool PickClusterSpot(CavernChamber chamber, int index, float minFraction, float maxFraction, float radius, out Vector2 spot)
    {
        if (index == 0 || !hasClusterAnchor || decorRandom.Next(100) < 30)
        {
            float angle = (float)decorRandom.NextDouble() * Mathf.PI * 2f;
            float limit = chamber.RadiusAtAngle(angle) - 1f - radius;
            clusterAnchor = chamber.Center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * Mathf.Lerp(minFraction, maxFraction, (float)decorRandom.NextDouble()) * limit;
            hasClusterAnchor = true;
        }

        for (int attempt = 0; attempt < 14; attempt++)
        {
            float spread = 2.2f + radius + attempt * 0.25f;
            spot = clusterAnchor + new Vector2(RandomRange(-spread, spread), RandomRange(-spread, spread));
            if ((spot - chamber.Center).magnitude > chamber.RadiusAt(spot) - 1f - radius)
            {
                continue;
            }

            if (DecorFits(spot, radius))
            {
                AddKeepClear(spot, radius);
                return true;
            }
        }

        hasClusterAnchor = false;
        return PickDecorSpot(chamber, minFraction, maxFraction, radius, out spot);
    }

    private bool PickDecorSpot(CavernChamber chamber, float minFraction, float maxFraction, float radius, out Vector2 spot)
    {
        for (int attempt = 0; attempt < 30; attempt++)
        {
            float angle = (float)decorRandom.NextDouble() * Mathf.PI * 2f;
            float limit = chamber.RadiusAtAngle(angle) - 1f - radius;
            float distance = Mathf.Lerp(minFraction, maxFraction, (float)decorRandom.NextDouble()) * limit;
            spot = chamber.Center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * distance;
            if (DecorFits(spot, radius))
            {
                AddKeepClear(spot, radius);
                return true;
            }
        }

        spot = chamber.Center;
        return false;
    }

    private void BuildBridges()
    {
        foreach (CavernBridge bridge in Layout.Bridges)
        {
            Vector3 along = bridge.End - bridge.Start;
            Vector3 middle = (bridge.Start + bridge.End) * 0.5f;
            Quaternion facing = Quaternion.LookRotation(along.normalized);
            const float thickness = 0.7f;
            Vector3 center = middle + facing * (Vector3.up * (0.08f - thickness * 0.5f));
            CreateBlock("RockBridge", geometryRoot, center, facing, new Vector3(bridge.Width, thickness, along.magnitude), boulderMaterial, decorLayers);
            sideItemPoints.Add(middle + Vector3.up * 0.08f);
        }
    }

    private void BuildChamberDecor(CavernChamber chamber)
    {
        if (chamber.Kind == CavernChamberKind.Hand)
        {
            return;
        }

        decorLayers = chamber.OpenSky ? OutdoorLightLayers : CaveLightLayer;
        Color crystalColor = CrystalColors[decorRandom.Next(CrystalColors.Length)];

        switch (chamber.Kind)
        {
            case CavernChamberKind.Mouth:
                ScatterBoulders(chamber, 3, 1.5f, 3f, 0.6f, 0.9f);
                break;
            case CavernChamberKind.Sinkhole:
                ScatterBoulders(chamber, 4, 1.5f, 3.5f, 0.45f, 0.9f);
                ScatterStalagmites(chamber, 2, 2f, 4f);
                break;
            case CavernChamberKind.Hollow:
                BuildNeedle(chamber);
                ScatterStalagmites(chamber, 6, 2.5f, 7f);
                ScatterBoulders(chamber, 4, 2f, 4.5f, 0.4f, 0.9f);
                ScatterCrystals(chamber, 3, crystalColor, 2);
                break;
            case CavernChamberKind.Grotto:
                ScatterCrystals(chamber, 5, crystalColor, 3);
                ScatterStalagmites(chamber, 4, 2f, 5f);
                break;
            case CavernChamberKind.Spires:
                ScatterStalagmites(chamber, 11, 3f, 8f);
                ScatterCrystals(chamber, 1, crystalColor, 1);
                break;
            case CavernChamberKind.Boulders:
                ScatterBoulders(chamber, 8, 2.5f, 5.5f, 0.2f, 0.9f);
                ScatterCrystals(chamber, 1, crystalColor, 1);
                break;
            case CavernChamberKind.Geode:
                ScatterCrystals(chamber, 7, CrystalColors[1], 2);
                break;
            case CavernChamberKind.Columns:
                ScatterColumns(chamber, 5);
                ScatterCrystals(chamber, 1, crystalColor, 1);
                break;
        }

        decorLayers = CaveLightLayer;
    }

    private void ScatterBoulders(CavernChamber chamber, int count, float minSize, float maxSize, float minFraction, float maxFraction)
    {
        for (int i = 0; i < count; i++)
        {
            float size = Mathf.Lerp(minSize, maxSize, (float)decorRandom.NextDouble());
            if (!PickDecorSpot(chamber, minFraction, maxFraction, size * 0.75f, out Vector2 spot))
            {
                continue;
            }

            Quaternion tumble = Quaternion.Euler(RandomRange(-35f, 35f), RandomRange(0f, 360f), RandomRange(-35f, 35f));
            Vector3 scale = new Vector3(size, size * RandomRange(0.55f, 0.8f), size * RandomRange(0.75f, 1f));
            CreateBlock("Boulder", geometryRoot, chamber.FloorPoint(spot) + Vector3.up * scale.y * 0.15f, tumble, scale, boulderMaterial, decorLayers);
        }
    }

    private void ScatterStalagmites(CavernChamber chamber, int count, float minHeight, float maxHeight)
    {
        for (int i = 0; i < count; i++)
        {
            float height = Mathf.Lerp(minHeight, maxHeight, (float)decorRandom.NextDouble());
            float width = Mathf.Clamp(height * 0.35f, 1f, 2.6f) * RandomRange(0.75f, 1.3f);
            if (!PickClusterSpot(chamber, i, 0.1f, 0.92f, width * 0.8f, out Vector2 spot))
            {
                continue;
            }

            float room = Layout.SampleCeiling(spot) - chamber.Floor - 1.5f;
            BuildStalagmite(chamber.FloorPoint(spot), Mathf.Min(height, room), width);
            int buddies = 1 + decorRandom.Next(3);
            for (int k = 0; k < buddies; k++)
            {
                float angle = RandomRange(0f, Mathf.PI * 2f);
                Vector2 near = spot + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * width * RandomRange(0.55f, 0.9f);
                if (Layout.IsOpenAt(near) && Mathf.Abs(Layout.SampleFloor(near) - Layout.SampleFloor(spot)) < 0.6f)
                {
                    BuildStalagmite(new Vector3(near.x, Layout.SampleFloor(near), near.y), Mathf.Min(height, room) * RandomRange(0.3f, 0.6f), width * RandomRange(0.4f, 0.65f));
                }
            }
        }
    }

    private void BuildStalagmite(Vector3 basePoint, float height, float width)
    {
        if (height < 1.2f)
        {
            return;
        }

        Quaternion turn = Quaternion.Euler(RandomRange(-5f, 5f), RandomRange(0f, 360f), RandomRange(-5f, 5f));
        CreateBlock("RockSpire", geometryRoot, basePoint + Vector3.up * (height * 0.5f - 0.35f), turn, new Vector3(width * 1.15f, height + 0.35f, width * 1.15f), boulderMaterial, decorLayers);
    }

    private void ScatterColumns(CavernChamber chamber, int count)
    {
        for (int i = 0; i < count; i++)
        {
            float width = RandomRange(1.6f, 3.8f);
            if (!PickClusterSpot(chamber, i, 0.2f, 0.75f, width, out Vector2 spot))
            {
                continue;
            }

            float top = Layout.SampleCeiling(spot) + 1.5f;
            float bottom = Mathf.Min(chamber.Floor, Layout.SampleFloor(spot)) - 0.5f;
            CreateBlock("RockPillar", geometryRoot, new Vector3(spot.x, (bottom + top) * 0.5f, spot.y), Quaternion.Euler(0f, RandomRange(0f, 360f), 0f), new Vector3(width * 1.2f, top - bottom, width * 1.2f), boulderMaterial, decorLayers);
        }
    }

    private void ScatterCrystals(CavernChamber chamber, int clusters, Color color, int lights)
    {
        for (int i = 0; i < clusters; i++)
        {
            if (!PickDecorSpot(chamber, 0.55f, 0.95f, 1.6f, out Vector2 spot))
            {
                continue;
            }

            BuildCrystalCluster(chamber.FloorPoint(spot), color, i < lights);
        }
    }

    private void BuildCrystalCluster(Vector3 basePoint, Color color, bool withLight)
    {
        Material material = CrystalFor(color);
        int shards = 3 + decorRandom.Next(4);
        for (int i = 0; i < shards; i++)
        {
            float height = RandomRange(1.2f, 3.2f);
            float thickness = RandomRange(0.35f, 0.6f);
            Quaternion tilt = Quaternion.Euler(0f, RandomRange(0f, 360f), 0f) * Quaternion.Euler(RandomRange(8f, 32f), 0f, 0f);
            Vector3 center = basePoint + Vector3.down * 0.2f + tilt * (Vector3.up * height * 0.5f);
            CreateBlock("Crystal", geometryRoot, center, tilt, new Vector3(thickness, height, thickness), material, decorLayers);
        }

        for (int i = 0; i < 3; i++)
        {
            float size = RandomRange(0.5f, 0.9f);
            Vector3 offset = Quaternion.Euler(0f, i * 120f + RandomRange(0f, 60f), 0f) * Vector3.forward * RandomRange(0.3f, 0.6f);
            CreateBlock("Boulder", geometryRoot, basePoint + offset + Vector3.up * size * 0.15f, Quaternion.Euler(0f, RandomRange(0f, 360f), 0f), new Vector3(size, size * 0.6f, size), boulderMaterial, decorLayers);
        }

        if (withLight)
        {
            AddLight(basePoint + Vector3.up * 2.2f, color, 10f, 2.2f);
        }
        else
        {
            AddLight(basePoint + Vector3.up * 2.6f, color, 6f, 0.8f);
        }
    }

    private Material CrystalFor(Color color)
    {
        for (int i = 0; i < CrystalColors.Length; i++)
        {
            if (CrystalColors[i] == color)
            {
                return crystals[i];
            }
        }

        return crystals[0];
    }

    private void BuildNeedle(CavernChamber chamber)
    {
        float bestAngle = 0f;
        float bestScore = float.MinValue;
        for (int i = 0; i < 12; i++)
        {
            float angle = i * Mathf.PI / 6f;
            Vector2 candidate = chamber.Center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * 6f;
            float score = Mathf.Min(DistanceToTunnels(candidate), DistanceToKeepClear(candidate), DistanceToBridges(candidate));
            if (score > bestScore)
            {
                bestScore = score;
                bestAngle = angle;
            }
        }

        Vector2 spot = chamber.Center + new Vector2(Mathf.Cos(bestAngle), Mathf.Sin(bestAngle)) * 6f;
        if (DistanceToBridges(spot) < 4.5f)
        {
            return;
        }

        float[] sizes = { 7f, 5.2f, 3.8f, 2.6f };
        float[] heights = { 5f, 5f, 4.5f, 4f };
        float limit = Layout.SampleCeiling(spot) - 4f;
        Vector3 position = chamber.FloorPoint(spot);
        float y = chamber.Floor - 0.3f;
        for (int i = 0; i < sizes.Length; i++)
        {
            float pieceHeight = heights[i] + 0.3f;
            if (y + pieceHeight > limit)
            {
                break;
            }

            Vector3 shift = i == 0 ? Vector3.zero : new Vector3(RandomRange(-0.5f, 0.5f), 0f, RandomRange(-0.5f, 0.5f));
            position += shift;
            CreateBlock("Needle", geometryRoot, new Vector3(position.x, y + pieceHeight * 0.5f, position.z), Quaternion.Euler(0f, RandomRange(0f, 90f), 0f), new Vector3(sizes[i], pieceHeight, sizes[i]), boulderMaterial, decorLayers);
            y += pieceHeight - 0.3f;
        }

        Vector3 summit = new Vector3(position.x, y + 0.3f, position.z);
        sideItemPoints.Add(summit);
        AddLight(summit + Vector3.up * 2.5f, CrystalColors[0], 12f, 2.5f);
        AddKeepClear(spot, 4.5f);
    }

    private void BuildTunnelDecor()
    {
        int index = 0;
        foreach (CavernTunnel tunnel in Layout.Tunnels)
        {
            index++;
            if (tunnel.Rift)
            {
                Vector2 low = tunnel.PointAt(tunnel.Length * 0.5f);
                AddLight(new Vector3(low.x, tunnel.FloorAt(tunnel.Length * 0.5f) + 2f, low.y), new Color(1f, 0.35f, 0.2f), 18f, 2.4f);
                continue;
            }

            float s = tunnel.Length * RandomRange(0.35f, 0.65f);
            Vector2 point = tunnel.PointAt(s);
            Vector2 direction = tunnel.DirectionAt(s);
            Vector2 side = new Vector2(-direction.y, direction.x) * (decorRandom.Next(2) == 0 ? 1f : -1f);
            Vector2 spot = point + side * (tunnel.Width * 0.5f - 0.5f);
            float floor = tunnel.FloorAt(s);
            if (!Layout.IsOpenAt(spot) || Mathf.Abs(Layout.SampleFloor(spot) - floor) > 0.2f || DistanceToKeepClear(spot) < 1.5f || DistanceToBridges(spot) < 2f || IsInsideAnyChamber(spot))
            {
                continue;
            }

            Color color = CrystalColors[decorRandom.Next(CrystalColors.Length)];
            BuildSmallCrystals(new Vector3(spot.x, floor, spot.y), color, index % 2 == 0);
        }
    }

    private void BuildSmallCrystals(Vector3 basePoint, Color color, bool withLight)
    {
        Material material = CrystalFor(color);
        for (int i = 0; i < 3; i++)
        {
            float height = RandomRange(0.6f, 1.3f);
            Quaternion tilt = Quaternion.Euler(0f, RandomRange(0f, 360f), 0f) * Quaternion.Euler(RandomRange(10f, 35f), 0f, 0f);
            Vector3 center = basePoint + Vector3.down * 0.1f + tilt * (Vector3.up * height * 0.5f);
            CreateBlock("Crystal", geometryRoot, center, tilt, new Vector3(0.25f, height, 0.25f), material, CaveLightLayer);
        }

        if (withLight)
        {
            AddLight(basePoint + Vector3.up * 1.5f, color, 8f, 1.6f);
        }
    }

    private bool IsInsideAnyChamber(Vector2 point)
    {
        foreach (CavernChamber chamber in Layout.Chambers)
        {
            if ((point - chamber.Center).magnitude <= chamber.OuterRadius + 1f)
            {
                return true;
            }
        }

        return false;
    }

    private void BuildStalactites()
    {
        foreach (CavernChamber chamber in Layout.Chambers)
        {
            if (chamber.OpenSky || chamber.Kind == CavernChamberKind.Hand)
            {
                continue;
            }

            int count = chamber.Kind == CavernChamberKind.Hollow ? 10 : 4;
            for (int i = 0; i < count; i++)
            {
                float angle = (float)decorRandom.NextDouble() * Mathf.PI * 2f;
                float distance = RandomRange(0.1f, 0.75f) * chamber.RadiusAtAngle(angle);
                Vector2 spot = chamber.Center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * distance;
                float ceiling = Layout.SampleCeiling(spot);
                float length = RandomRange(1.5f, 3.5f);
                if (!Layout.IsOpenAt(spot) || ceiling - length - Layout.SampleFloor(spot) < 5f || DistanceToBridges(spot) < 3f || InTrainCorridor(spot, 2f) || NearScaffold(spot, 3f))
                {
                    continue;
                }

                float width = RandomRange(0.6f, 1.2f);
                float top = ceiling + 1f;
                float pieceLength = length + 1f;
                CreateBlock("Stalactite", geometryRoot, new Vector3(spot.x, top - pieceLength * 0.5f, spot.y), Quaternion.Euler(RandomRange(-3f, 3f), RandomRange(0f, 90f), RandomRange(-3f, 3f)), new Vector3(width, pieceLength, width), boulderMaterial, CaveLightLayer);
                CreateBlock("Stalactite", geometryRoot, new Vector3(spot.x, top - pieceLength - 0.35f, spot.y), Quaternion.Euler(0f, RandomRange(0f, 90f), 0f), new Vector3(width * 0.5f, 1f, width * 0.5f), boulderMaterial, CaveLightLayer);
            }
        }
    }

    private void MoveIntoCaveLight()
    {
        float outdoorReach = Layout.ExitOutdoors ? Layout.Exit.OuterRadius + 3f : -1f;
        foreach (Renderer renderer in geometryRoot.GetComponentsInChildren<Renderer>(true))
        {
            if (renderer.renderingLayerMask != 1u)
            {
                continue;
            }

            Vector3 position = renderer.transform.position;
            bool outdoors = (new Vector2(position.x, position.z) - Layout.Exit.Center).magnitude <= outdoorReach;
            renderer.renderingLayerMask = outdoors ? OutdoorLightLayers : CaveLightLayer;
        }
    }

    private void BuildWorkLamps()
    {
        Transform lamps = new GameObject("WorkLamps").transform;
        lamps.SetParent(geometryRoot, false);
        Material housing = RuntimeMaterials.Lit(new Color(0.25f, 0.25f, 0.27f), "Lamp_Housing");
        Material bulb = RuntimeMaterials.Glow(new Color(0.85f, 0.95f, 1f), "Lamp_Tube", 2.2f);
        Material dead = RuntimeMaterials.Lit(new Color(0.35f, 0.37f, 0.38f), "Lamp_TubeOff");
        Color warm = new Color(0.82f, 0.93f, 1f);
        foreach (CavernChamber chamber in Layout.Chambers)
        {
            if (chamber.OpenSky || chamber.Kind == CavernChamberKind.Mouth || chamber.Kind == CavernChamberKind.Hand)
            {
                continue;
            }

            bool deep = Layout.IsDeep(chamber.Center);
            bool sideCave = chamber.Room != null && !chamber.Room.IsRoute;
            int count = chamber.Kind == CavernChamberKind.Hollow ? 2 : (deep || (sideCave && decorRandom.Next(3) == 0) ? 0 : 1);
            for (int i = 0; i < count; i++)
            {
                float angle = RandomRange(0f, Mathf.PI * 2f);
                float distance = chamber.InnerRadius * RandomRange(0.1f, 0.5f);
                Vector2 spot = chamber.Center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * distance;
                AddWorkLamp(lamps, spot, housing, bulb, dead, warm, deep || decorRandom.Next(3) == 0);
            }
        }

        foreach (CavernTunnel leg in Layout.RailLegs)
        {
            for (float s = 15f; s < leg.Length - 10f; s += 24f)
            {
                Vector2 spot = leg.PointAt(s);
                if (!Layout.IsDeep(spot) || decorRandom.Next(2) == 0)
                {
                    AddWorkLamp(lamps, spot, housing, bulb, dead, warm, Layout.IsDeep(spot) || decorRandom.Next(3) == 0);
                }
            }
        }

        BuildRailSupports(lamps);
    }

    private void BuildRailSupports(Transform parent)
    {
        Material timber = RuntimeMaterials.Lit(new Color(0.33f, 0.23f, 0.14f), "Rail_Timber");
        Material glass = RuntimeMaterials.Glow(new Color(1f, 0.68f, 0.38f), "Rail_Bulb", 1.3f);
        int count = 0;
        foreach (CavernTunnel leg in Layout.RailLegs)
        {
            for (float s = 6f; s < leg.Length - 6f; s += 9f)
            {
                Vector2 spot = leg.PointAt(s);
                Vector2 along = (leg.PointAt(s + 1f) - spot).normalized;
                Vector2 side = new Vector2(-along.y, along.x);
                float floor = leg.FloorAt(s);
                float ceiling = Layout.SampleCeiling(spot);
                if (!Layout.IsOpenAt(spot) || ceiling - floor < 5.2f || ceiling - floor > 11f || NearStation(spot, 12f))
                {
                    continue;
                }

                float beam = floor + 4.5f;
                count++;
                Transform frame = new GameObject("RailSupport").transform;
                frame.SetParent(parent, false);
                frame.position = new Vector3(spot.x, 0f, spot.y);
                frame.rotation = Quaternion.LookRotation(new Vector3(along.x, 0f, along.y));
                for (int i = -1; i <= 1; i += 2)
                {
                    Vector2 foot = spot + side * (3.05f * i);
                    float footY = Mathf.Min(Layout.SampleFloor(foot), floor) - 0.3f;
                    float height = beam - footY;
                    Prims.Box(frame, "TimberPost", new Vector3(-3.05f * i, footY + height * 0.5f, 0f), new Vector3(0.32f, height, 0.32f), timber, true);
                    Prims.Box(frame, "TimberBrace", new Vector3(-2.5f * i, beam - 0.55f, 0f), new Vector3(0.18f, 1.4f, 0.18f), timber).transform.localRotation = Quaternion.Euler(0f, 0f, 40f * i);
                }

                Prims.Box(frame, "TimberBeam", new Vector3(0f, beam + 0.17f, 0f), new Vector3(6.7f, 0.34f, 0.36f), timber);
                if (count % 2 == 0)
                {
                    Prims.Ball(frame, "RailBulb", new Vector3(2.2f, beam - 0.12f, 0f), new Vector3(0.18f, 0.22f, 0.18f), glass);
                    AddLight(new Vector3(spot.x, beam - 0.4f, spot.y) - new Vector3(side.x, 0f, side.y) * 2.2f, new Color(1f, 0.78f, 0.55f), 9f, 1.4f);
                }
            }
        }
    }

    private void AddWorkLamp(Transform parent, Vector2 spot, Material housing, Material bulb, Material dead, Color color, bool flicker)
    {
        if (!Layout.IsOpenAt(spot))
        {
            return;
        }

        float floor = Layout.SampleFloor(spot);
        float ceiling = Layout.SampleCeiling(spot);
        if (ceiling - floor < 5f || ceiling > CavernLayout.RockTop - 1f)
        {
            return;
        }

        float hang = Mathf.Min(ceiling - 0.9f, floor + 9f);
        Vector3 top = new Vector3(spot.x, ceiling + 0.5f, spot.y);
        Vector3 lamp = new Vector3(spot.x, hang, spot.y);
        GameObject root = new GameObject("WorkLamp");
        root.transform.SetParent(parent, false);
        root.transform.position = lamp;
        float cable = top.y - lamp.y;
        Prims.Box(root.transform, "Cable", new Vector3(0f, cable * 0.5f + 0.15f, 0f), new Vector3(0.05f, cable, 0.05f), housing);
        root.transform.rotation = Quaternion.Euler(0f, RandomRange(0f, 180f), 0f);
        Prims.Box(root.transform, "Housing", new Vector3(0f, 0.1f, 0f), new Vector3(1.5f, 0.1f, 0.28f), housing);
        GameObject tube = Prims.Box(root.transform, "Tube", new Vector3(0f, 0f, 0f), new Vector3(1.35f, 0.08f, 0.1f), bulb);
        Prims.SetLayers(root.transform, CaveLightLayer);
        float drop = hang - floor;
        Light down = AddLight(lamp + Vector3.down * 0.3f, color, drop + 7f, drop * drop * (flicker ? 0.28f : 0.4f));
        down.type = LightType.Spot;
        down.spotAngle = 125f;
        down.innerSpotAngle = 70f;
        down.transform.rotation = Quaternion.LookRotation(Vector3.down, Vector3.forward);
        if (flicker)
        {
            FlickerLight flickering = caveLights[caveLights.Count - 1].gameObject.AddComponent<FlickerLight>();
            flickering.SetTube(tube.GetComponent<Renderer>(), bulb, dead);
        }

        Stealth.AddBrightSpot(new Vector3(spot.x, floor, spot.y), 7f);
    }

    private Light AddLight(Vector3 position, Color color, float range, float intensity)
    {
        GameObject holder = new GameObject("CaveLight");
        holder.transform.SetParent(geometryRoot, false);
        holder.transform.position = position;
        Light light = holder.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = color;
        light.range = range;
        light.intensity = intensity;
        light.shadows = LightShadows.None;
        Prims.LightLayers(light);
        caveLights.Add(light);
        caveLightBase.Add(intensity);
        return light;
    }

    private bool savedFog;
    private Color savedFogColor;
    private FogMode savedFogMode;
    private float savedFogDensity;

    private void SaveAmbient()
    {
        if (ambientSaved)
        {
            return;
        }

        savedAmbientMode = RenderSettings.ambientMode;
        savedAmbientLight = RenderSettings.ambientLight;
        savedAmbientIntensity = RenderSettings.ambientIntensity;
        savedReflectionIntensity = RenderSettings.reflectionIntensity;
        savedFog = RenderSettings.fog;
        savedFogColor = RenderSettings.fogColor;
        savedFogMode = RenderSettings.fogMode;
        savedFogDensity = RenderSettings.fogDensity;
        ambientSaved = true;
    }

    private void RestoreAmbient()
    {
        if (!ambientSaved)
        {
            return;
        }

        RenderSettings.ambientMode = savedAmbientMode;
        RenderSettings.ambientLight = savedAmbientLight;
        RenderSettings.ambientIntensity = savedAmbientIntensity;
        RenderSettings.reflectionIntensity = savedReflectionIntensity;
        RenderSettings.fog = savedFog;
        RenderSettings.fogColor = savedFogColor;
        RenderSettings.fogMode = savedFogMode;
        RenderSettings.fogDensity = savedFogDensity;
        ambientSaved = false;
    }

    private void ApplyBrightness(float brightness)
    {
        appliedBrightness = brightness;
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = CaveAmbient * brightness;
        RenderSettings.reflectionIntensity = 0f;
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogColor = CaveAtmosphere.FogColor(CaveFog, brightness);
        RenderSettings.fogDensity = CaveAtmosphere.TargetDensity(brightness);
        for (int i = 0; i < caveLights.Count; i++)
        {
            if (caveLights[i] != null)
            {
                caveLights[i].intensity = caveLightBase[i] * brightness;
            }
        }
    }

    private float RandomRange(float min, float max)
    {
        return min + (float)decorRandom.NextDouble() * (max - min);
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
            bodyMaterial = RunMaterial(wallMaterial, new Color(0.25f, 0.27f, 0.3f));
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
            foreach (Light light in turret.GetComponentsInChildren<Light>(true))
            {
                Prims.LightLayers(light);
            }

            turrets.Add(turret);
        }
    }

    private void AddEnemySpot(Vector3 position, string label)
    {
        Quaternion facing = Quaternion.Euler(0f, decorRandom.Next(360), 0f);
        enemySpots.Add(new Pose(position, facing));
        enemySpotNames.Add(label);
    }

    private void SpawnEnemies()
    {
        if (budget != null)
        {
            Destroy(budget.gameObject);
        }

        budget = MonsterBudget.Begin(this, CurrentLevel);
    }

    private GameObject PrefabFor(MonsterKind kind)
    {
        switch (kind)
        {
            case MonsterKind.Slime: return slimePrefab;
            case MonsterKind.Meatball: return meatballPrefab;
            case MonsterKind.Stalker: return stalkerPrefab;
            case MonsterKind.Spider: return spiderPrefab;
            case MonsterKind.Brute: return brutePrefab;
            default: return enemyPrefab;
        }
    }

    public bool SpawnDevMonster(MonsterKind kind, Vector3 position, Quaternion facing)
    {
        GameObject prefab = PrefabFor(kind);
        if (prefab == null || !spawnNetworked || !HasGenerated || !NavMesh.SamplePosition(position, out NavMeshHit spot, 12f, NavMesh.AllAreas))
        {
            Debug.LogWarning("Could not summon a " + kind + " here.");
            return false;
        }

        return SpawnNetworked(prefab, spot.position, facing, kind + "_Dev") != null;
    }

    public bool SpawnBudgetMonster(MonsterKind kind)
    {
        GameObject prefab = kind == MonsterKind.Grabber || kind == MonsterKind.Snatcher ? grabberPrefab : PrefabFor(kind);
        if (prefab == null || !spawnNetworked || !HasGenerated)
        {
            return false;
        }

        List<Vector3> others = LiveMonsterPositions();
        if (kind == MonsterKind.Grabber || kind == MonsterKind.Snatcher)
        {
            return SpawnTrackMonster(kind == MonsterKind.Snatcher, others);
        }

        List<int> far = new List<int>();
        int farthest = -1;
        float farthestDistance = -1f;
        for (int i = 0; i < enemySpots.Count; i++)
        {
            Vector3 spot = enemySpots[i].position;
            if (NearStart(spot, 20f) || (kind == MonsterKind.Spider && enemySpotNames[i].StartsWith("Tunnel_")))
            {
                continue;
            }

            float nearest = float.MaxValue;
            foreach (PlayerMotor player in PlayerMotor.All)
            {
                nearest = Mathf.Min(nearest, Vector3.Distance(player.transform.position, spot));
            }

            float apart = float.MaxValue;
            foreach (Vector3 other in others)
            {
                apart = Mathf.Min(apart, Vector3.Distance(other, spot));
            }

            if (apart < MonsterSpacing)
            {
                continue;
            }

            if (nearest >= 45f)
            {
                far.Add(i);
            }

            if (nearest > farthestDistance)
            {
                farthestDistance = nearest;
                farthest = i;
            }
        }

        int pick = far.Count > 0 ? far[Random.Range(0, far.Count)] : farthest;
        if (pick < 0)
        {
            return false;
        }

        GameObject spawned = SpawnNetworked(prefab, enemySpots[pick].position, enemySpots[pick].rotation, kind + "_" + enemySpotNames[pick]);
        EnemyChaser chaser = spawned != null ? spawned.GetComponent<EnemyChaser>() : null;
        if (chaser != null)
        {
            chaser.CueRpc(EnemyChaser.CueWake);
        }

        Debug.Log("A " + kind + " woke up at " + enemySpotNames[pick] + ".");
        return true;
    }

    public bool NearStation(Vector2 point, float margin)
    {
        if (Layout == null)
        {
            return false;
        }

        if (Layout.Mouth != null && Vector2.Distance(point, Layout.Mouth.Center) < Layout.Mouth.Radius + margin)
        {
            return true;
        }

        return Layout.Exit != null && Vector2.Distance(point, Layout.Exit.Center) < Layout.Exit.Radius + margin;
    }

    private const float MonsterSpacing = 40f;

    private List<Vector3> LiveMonsterPositions()
    {
        List<Vector3> positions = new List<Vector3>();
        foreach (EnemyHealth health in FindObjectsByType<EnemyHealth>(FindObjectsSortMode.None))
        {
            if (!health.IsDead)
            {
                positions.Add(health.transform.position);
            }
        }

        foreach (CeilingGrabber grabber in FindObjectsByType<CeilingGrabber>(FindObjectsSortMode.None))
        {
            positions.Add(grabber.transform.position);
        }

        return positions;
    }

    private bool TrackSpotFree(Vector3 spot, List<Vector3> others)
    {
        foreach (PlayerMotor player in PlayerMotor.All)
        {
            if (Vector3.Distance(player.transform.position, spot) < 45f)
            {
                return false;
            }
        }

        foreach (Vector3 other in others)
        {
            if (Vector3.Distance(other, spot) < MonsterSpacing)
            {
                return false;
            }
        }

        return true;
    }

    private bool SpawnTrackMonster(bool snatcher, List<Vector3> others)
    {
        if (Layout.RailLegs.Count < 3)
        {
            return false;
        }

        for (int attempt = 0; attempt < 50; attempt++)
        {
            CavernTunnel leg = Layout.RailLegs[1 + Random.Range(0, Layout.RailLegs.Count - 2)];
            if (snatcher && leg.Length < 12f)
            {
                continue;
            }

            float s = leg.Length * (snatcher ? Random.Range(0.25f, 0.75f) : Random.Range(0.2f, 0.8f));
            Vector2 point = leg.PointAt(s);
            if (NearStation(point, 35f))
            {
                continue;
            }

            if (!snatcher)
            {
                float ceiling = Mathf.Min(leg.CeilingAt(s), Layout.SampleCeiling(point));
                Vector3 hang = new Vector3(point.x, ceiling - 0.2f, point.y);
                if (!TrackSpotFree(hang, others))
                {
                    continue;
                }

                SpawnNetworked(grabberPrefab, hang, Quaternion.Euler(0f, RandomRange(0f, 360f), 0f), "CeilingGrabber_" + networkedSpawns.Count);
                return true;
            }

            Vector2 along = leg.PointAt(Mathf.Min(leg.Length, s + 1f)) - leg.PointAt(Mathf.Max(0f, s - 1f));
            if (along.sqrMagnitude < 0.001f)
            {
                continue;
            }

            along.Normalize();
            Vector2 side = new Vector2(-along.y, along.x) * (Random.value < 0.5f ? 1f : -1f);
            Vector2 wall = point + side * (leg.Width * 0.5f - 0.15f);
            Vector3 position = new Vector3(wall.x, leg.FloorAt(s) + 3.1f, wall.y);
            if (!TrackSpotFree(position, others))
            {
                continue;
            }

            Vector3 toTrack = new Vector3(-side.x, 0f, -side.y);
            GameObject spawned = Instantiate(grabberPrefab, position, Quaternion.FromToRotation(Vector3.down, toTrack));
            spawned.name = "TrainSnatcher_" + networkedSpawns.Count;
            CeilingGrabber grabber = spawned.GetComponent<CeilingGrabber>();
            if (grabber != null)
            {
                grabber.ServerMakeSnatcher();
            }

            NetworkObject networkObject = spawned.GetComponent<NetworkObject>();
            networkObject.Spawn(true);
            networkedSpawns.Add(networkObject);
            return true;
        }

        return false;
    }

    private GameObject SpawnNetworked(GameObject prefab, Vector3 position, Quaternion rotation, string objectName)
    {
        GameObject spawned = Instantiate(prefab, position, rotation);
        spawned.name = objectName;
        NetworkObject networkObject = spawned.GetComponent<NetworkObject>();
        networkObject.Spawn(true);
        networkedSpawns.Add(networkObject);
        return spawned;
    }

    private void AddPartPoint(Vector3 position, string label)
    {
        GameObject point = new GameObject(label + "_Part_" + partPoints.Count);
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
        if (ItemNet.Instance == null)
        {
            return;
        }

        for (int i = 0; i < count; i++)
        {
            Vector3 point = sideItemPoints[i];
            if (InTrainCorridor(new Vector2(point.x, point.z), 1f))
            {
                continue;
            }

            KitRoom room = Layout.RoomContaining(new Vector2(point.x, point.z));
            if (room == null || room.Hops < 1 || (room.Hops == 1 && i % 2 == 0))
            {
                continue;
            }

            ItemNet.Instance.SpawnLocal(1300 + i, ItemKind.Pebble, point + Vector3.up * 0.5f, Quaternion.identity, null);
        }
    }

    private IEnumerator BakeNavMeshThenSpawnEnemies(int run)
    {
        Stopwatch timer = Stopwatch.StartNew();
        List<NavMeshBuildSource> sources = new List<NavMeshBuildSource>();
        NavMeshBuilder.CollectSources(geometryRoot, ~0, NavMeshCollectGeometry.PhysicsColliders, 0, new List<NavMeshBuildMarkup>(), sources);

        float low = CavernLayout.BottomLimit - 2f;
        float high = CavernLayout.RockTop + 2f;
        Vector3 size = new Vector3(CavernLayout.Width + 4f, high - low, CavernLayout.Depth + 4f);
        Vector3 middle = new Vector3(CavernLayout.Width * 0.5f, (high + low) * 0.5f, CavernLayout.Depth * 0.5f);
        Bounds bounds = new Bounds(middle, size);

        NavMeshBuildSettings settings = NavMesh.GetSettingsByID(0);
        settings.overrideVoxelSize = true;
        settings.voxelSize = Mathf.Max(0.1f, settings.agentRadius * 0.5f);

        NavMeshData data = new NavMeshData(settings.agentTypeID);
        navMeshInstance = NavMesh.AddNavMeshData(data);
        AsyncOperation bake = NavMeshBuilder.UpdateNavMeshDataAsync(data, settings, sources, bounds);
        while (!bake.isDone)
        {
            yield return null;
        }

        bakeRoutine = null;
        if (run != runNumber || !HasGenerated)
        {
            yield break;
        }

        SpawnEnemies();
        Debug.Log("Loading time: enemy paths built in the background in " + timer.ElapsedMilliseconds + " ms, enemies spawned.");
    }

    private static readonly HashSet<Material> softRockMaterials = new HashSet<Material>();

    private static GameObject CreateBlock(string name, Transform parent, Vector3 position, Quaternion rotation, Vector3 scale, Material material, uint lightLayers = 1u)
    {
        GameObject block = GameObject.CreatePrimitive(PrimitiveType.Cube);
        block.name = name;
        block.transform.SetParent(parent, false);
        block.transform.SetPositionAndRotation(position, rotation);
        block.transform.localScale = scale;
        Renderer renderer = block.GetComponent<Renderer>();
        if (material != null)
        {
            renderer.sharedMaterial = material;
        }

        renderer.renderingLayerMask = lightLayers;
        SoftShapes.ApplyTo(block, SoftShapes.RockShaped(name, material != null && softRockMaterials.Contains(material)), true);
        SurfaceKit.FitCube(block);
        return block;
    }
}
