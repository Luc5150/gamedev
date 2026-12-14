using System.Collections.Generic;
using UnityEngine;

[DefaultExecutionOrder(-60)]
public partial class TeamTrain : MonoBehaviour
{
    public const int CarCount = 3;
    public const float CarLength = 7f;
    public const float CarGap = 0.6f;
    public const float CarWidth = 3f;
    public const float FloorTop = 1.15f;
    public const float TrainLength = CarCount * CarLength + (CarCount - 1) * CarGap;

    private const int CargoIndex = 0;
    private const int PassengerCar = 1;
    private const int LocoCar = 2;
    private const float RearMargin = 3.4f;
    private const float FrontMargin = 1.6f;
    private const float BogieInset = 1.3f;
    private const float LeverReach = 2.2f;
    private const float PromptRange = 4.5f;
    private const float GateClearance = 2f;
    private const float RiderSendInterval = 1f / 15f;
    private const float RemoteRiderTimeout = 0.6f;
    private const float RampLength = 2f;
    private const float RampDownAngle = -21.4f;
    private const float RampUpAngle = 80f;
    private const float BayFrontSmall = -1f;
    private const float BayFrontMedium = -0.15f;
    private const float BayFrontLarge = 0.7f;
    private float bayFront = BayFrontSmall;
    public float BayFront => bayFront;

    public static float BayFrontFor(int upgrades)
    {
        if ((upgrades & UpgradeBayLarge) != 0)
        {
            return BayFrontLarge;
        }

        return (upgrades & UpgradeBayMedium) != 0 ? BayFrontMedium : BayFrontSmall;
    }
    private const float BayWallHeight = 0.75f;
    public const float FastFactor = 1.7f;
    private const float FastBrakeFactor = 3f;
    private const float CrashSpeed = 1.2f;

    private static readonly Color LocoColor = new Color(0.95f, 0.6f, 0.12f);
    private static readonly Color PassengerColor = new Color(0.22f, 0.52f, 0.58f);
    private static readonly Color CargoColor = new Color(0.46f, 0.48f, 0.52f);
    private static readonly Color TrimColor = new Color(0.18f, 0.18f, 0.2f);
    private static readonly Color GoColor = new Color(0.25f, 1f, 0.35f);
    private static readonly Color StopColor = new Color(1f, 0.25f, 0.2f);

    private class Lever
    {
        public bool Direction;
        public bool RouteSwitch;
        public bool Throttle;
        public int Car;
        public Transform Stand;
        public Transform Handle;
        public Renderer Lamp;
        public string ShownText;
    }

    private class RemoteRider
    {
        public int Car;
        public Vector3 Local;
        public Vector3 Smoothed;
        public float LastHeard;
    }

    public static TeamTrain Current { get; private set; }

    private CavernLayout layout;
    private TrainTrack track;
    private readonly Transform[] cars = new Transform[CarCount];
    private readonly Dictionary<Rigidbody, int> carBodies = new Dictionary<Rigidbody, int>();
    private readonly bool[] carOutdoors = new bool[CarCount];
    private readonly List<Lever> levers = new List<Lever>();
    private readonly Dictionary<ulong, RemoteRider> remoteRiders = new Dictionary<ulong, RemoteRider>();
    private readonly Dictionary<EnemyChaser, float> recentHits = new Dictionary<EnemyChaser, float>();
    private readonly Collider[] overlapBuffer = new Collider[32];

    private float position;
    private float speed;
    private float minPosition;
    private float maxPosition;
    private float pendingCorrection;
    private bool localRunning;
    private int localDirection = 1;

    private Transform rampPivot;
    private float rampAngle = RampDownAngle;
    private Light headlight;
    private Light taillight;
    private int stowedOre;
    private int stowedItems;
    private int totalOre;
    private float noiseTimer;
    private Material goLamp;
    private Material stopLamp;
    private AudioSource engineSound;
    private bool soundedRunning;
    private bool leverSoundReady;
    private bool leverHeld;

    public static float LeverDistance { get; private set; } = float.MaxValue;

    private int ridingCar = -1;
    private Vector3 riderLocal;
    private float riderYaw;
    private float riderSendTimer;
    private bool riderAnnounced;

    public float Position => position;
    public float Speed => speed;
    public int StowedOre => stowedOre;
    public int TotalOre { get => totalOre; set { totalOre = value; } }
    public Transform CargoCar => cars[CargoIndex];
    public bool Running => DriveOn || (handcar && PumpSpeed > PumpMoving);
    private bool DriveOn => TrainNet.Instance != null && TrainNet.Instance.IsSpawned ? TrainNet.Instance.Running : localRunning;
    public int Direction => TrainNet.Instance != null && TrainNet.Instance.IsSpawned ? TrainNet.Instance.Direction : localDirection;
    private float TopSpeed => TrainNet.Instance != null && TrainNet.Instance.IsSpawned ? TrainNet.Instance.TopSpeed : TrainSettings.TopSpeed;
    private float Acceleration => Mathf.Max(0.05f, TrainNet.Instance != null && TrainNet.Instance.IsSpawned ? TrainNet.Instance.Acceleration : TrainSettings.Acceleration);
    private static bool Networked => TrainNet.Instance != null && TrainNet.Instance.IsSpawned;
    private static bool IsAuthority => !Net.IsActive || Net.IsServer;

    public static TeamTrain Build(CavernLayout layout, Transform owner, Transform geometryRoot, int seed)
    {
        Clear();
        TrainEvents.Active = TrainEventKind.None;
        if (layout == null || layout.RailLegs.Count == 0)
        {
            return null;
        }

        TrainTrack track = layout.MainRailPoints.Count > 1 ? TrainTrack.FromPoints(layout.MainRailPoints) : TrainTrack.FromLayout(layout);
        if (track.Length < CarCount * (CarLength + CarGap) + RearMargin + FrontMargin + 5f)
        {
            return null;
        }

        TrainTrack known = layout.KnownRailPoints.Count > 10 ? TrainTrack.FromPoints(layout.KnownRailPoints) : null;
        TrainTrackBuilder.Build(track, layout, geometryRoot, 0f, track.Length, true, false);
        if (known != null)
        {
            float from = known.NearestS(layout.MergePoint);
            float to = known.NearestS(layout.JunctionPoint);
            TrainTrackBuilder.Build(known, layout, geometryRoot, Mathf.Min(from, to), Mathf.Max(from, to), false, false);
        }

        TeamTrain train = new GameObject("TeamTrain").AddComponent<TeamTrain>();
        train.transform.SetParent(owner, false);
        train.Setup(layout, track, known, seed);
        Current = train;

        if (TrainNet.Instance != null)
        {
            TrainNet.Instance.ServerResetForRun();
            TrainNet.Instance.ServerSetHandcar(train.handcar);
        }

        return train;
    }

    public static void Clear()
    {
        TrainEvents.Active = TrainEventKind.None;
        if (Current != null)
        {
            Destroy(Current.gameObject);
            Current = null;
        }
    }

    private void OnDestroy()
    {
        if (Current == this)
        {
            Current = null;
        }
    }

    private void Setup(CavernLayout cavern, TrainTrack rail, TrainTrack known, int seed)
    {
        layout = cavern;
        track = rail;
        handcar = Networked && !Net.IsServer ? TrainNet.Instance.Handcar : DecideHandcar();
        SetupRoutes(known);
        position = minPosition;
        speed = 0f;

        for (int i = 0; i < CarCount; i++)
        {
            cars[i] = BuildCar(i);
        }

        PlaceCars();
        Physics.SyncTransforms();
        BuildStops(seed);
    }

    private Transform BuildCar(int index)
    {
        string[] names = { "CargoCar", "PassengerCar", handcar ? "Handcar" : "Locomotive" };
        Color[] colors = { CargoColor, PassengerColor, handcar ? HandcarColor : LocoColor };
        GameObject car = new GameObject(names[index]);
        car.transform.SetParent(transform, false);
        Rigidbody body = car.AddComponent<Rigidbody>();
        body.isKinematic = true;
        body.useGravity = false;
        body.interpolation = RigidbodyInterpolation.None;
        carBodies[body] = index;

        Material paint = SurfaceKit.Tinted(SurfaceKit.HullPanel, colors[index], "Train_" + names[index], ElementalPuzzles.Tinted(colors[index], "Train_" + names[index]));
        Material trim = ElementalPuzzles.Tinted(TrimColor, "Train_Trim");
        Transform t = car.transform;
        float half = CarLength * 0.5f;

        Part(t, "Floor", new Vector3(0f, FloorTop - 0.125f, 0f), new Vector3(CarWidth, 0.25f, CarLength), paint, true);
        foreach (float z in new[] { -half + BogieInset, half - BogieInset })
        {
            Part(t, "Bogie", new Vector3(0f, 0.78f, z), new Vector3(1.3f, 0.3f, 1.6f), trim, false);
            foreach (float x in new[] { -TrainTrackBuilder.RailGauge, TrainTrackBuilder.RailGauge })
            {
                foreach (float dz in new[] { -0.45f, 0.45f })
                {
                    Wheel(t, new Vector3(x, 0.74f, z + dz), trim);
                }
            }
        }

        if (index != LocoCar)
        {
            Part(t, "CouplerFront", new Vector3(0f, 0.8f, half + 0.14f), new Vector3(0.24f, 0.2f, 0.28f), trim, false);
        }

        if (index != CargoIndex)
        {
            Part(t, "CouplerBack", new Vector3(0f, 0.8f, -half - 0.14f), new Vector3(0.24f, 0.2f, 0.28f), trim, false);
        }

        if (index == CargoIndex)
        {
            BuildCargo(t, paint, trim);
        }
        else if (index == PassengerCar)
        {
            BuildPassenger(t, trim);
        }
        else if (handcar)
        {
            BuildHandcar(t, paint, trim);
        }
        else
        {
            BuildLoco(t, paint, trim);
        }

        ApplyLayers(t, FacilityGenerator.CaveLightLayer);
        return t;
    }

    private void BuildCargo(Transform t, Material paint, Material trim)
    {
        float half = CarLength * 0.5f;
        bayFront = BayFrontFor(OwnedUpgrades);
        float wallBottom = FloorTop - 0.05f;
        float wallTop = FloorTop + BayWallHeight;
        float wallHeight = wallTop - wallBottom;
        float bayLength = BayFront + half;
        foreach (float side in new[] { -1f, 1f })
        {
            Part(t, "SideWall", new Vector3(side * (CarWidth * 0.5f - 0.075f), (wallBottom + wallTop) * 0.5f, (BayFront - half) * 0.5f), new Vector3(0.15f, wallHeight, bayLength), paint, true);
            Part(t, "DeckRail", new Vector3(side * (CarWidth * 0.5f - 0.06f), FloorTop + 0.5f, (BayFront + half) * 0.5f), new Vector3(0.1f, 0.1f, half - BayFront), trim, true);
        }

        Part(t, "BayWall", new Vector3(0f, (wallBottom + wallTop) * 0.5f, BayFront + 0.075f), new Vector3(CarWidth - 0.3f, wallHeight, 0.15f), paint, true);
        Part(t, "BaySign", new Vector3(0f, wallTop + 0.18f, BayFront + 0.075f), new Vector3(1.6f, 0.3f, 0.06f), ElementalPuzzles.Tinted(new Color(0.95f, 0.75f, 0.15f), "Train_GateStripe"), false);
        BuildGravityFloor(t, wallTop, bayLength);

        rampPivot = new GameObject("RampHinge").transform;
        rampPivot.SetParent(t, false);
        rampPivot.localPosition = new Vector3(0f, FloorTop, -half);
        rampPivot.localRotation = Quaternion.Euler(RampDownAngle, 0f, 0f);
        Part(rampPivot, "Ramp", new Vector3(0f, -0.06f, -RampLength * 0.5f), new Vector3(2.4f, 0.12f, RampLength), trim, true);

        AddLever(t, CargoIndex, new Vector3(-1.1f, FloorTop, half - 0.45f), trim);

        taillight = AddSpot(t, new Vector3(0f, FloorTop + 0.6f, -half - 0.2f), Quaternion.LookRotation(Vector3.back));
    }

    private void BuildPassenger(Transform t, Material trim)
    {
        float half = CarLength * 0.5f;
        float postTop = FloorTop + 0.95f;
        float postBottom = FloorTop - 0.05f;
        foreach (float side in new[] { -1f, 1f })
        {
            float x = side * (CarWidth * 0.5f - 0.1f);
            foreach (float z in new[] { -half + 0.15f, -0.9f, 0.9f, half - 0.15f })
            {
                Part(t, "RailPost", new Vector3(x, (postBottom + postTop) * 0.5f, z), new Vector3(0.12f, postTop - postBottom, 0.12f), trim, true);
            }

            foreach (float sign in new[] { -1f, 1f })
            {
                float from = sign * (half - 0.15f);
                float to = sign * 0.9f;
                Part(t, "RailBar", new Vector3(x, postTop - 0.1f, (from + to) * 0.5f), new Vector3(0.08f, 0.1f, Mathf.Abs(from - to)), trim, true);
            }
        }

        Part(t, "Bench", new Vector3(0f, FloorTop + 0.22f, 0f), new Vector3(0.7f, 0.5f, 3.2f), trim, true);
    }

    private void BuildLoco(Transform t, Material paint, Material trim)
    {
        float half = CarLength * 0.5f;
        float hoodFront = half - 0.2f;
        float hoodBack = 0.5f;
        Part(t, "Hood", new Vector3(0f, 1.925f, (hoodFront + hoodBack) * 0.5f), new Vector3(2.4f, 1.65f, hoodFront - hoodBack), paint, true);
        Part(t, "Stack", new Vector3(0f, 3.1f, hoodFront - 0.7f), new Vector3(0.5f, 0.8f, 0.5f), trim, true);
        Part(t, "CabRoof", new Vector3(0f, 3.4f, (-half + 0.1f + hoodBack - 0.1f) * 0.5f), new Vector3(CarWidth, 0.15f, hoodBack - 0.1f + half - 0.1f), paint, true);
        foreach (float x in new[] { -1.4f, 1.4f })
        {
            foreach (float z in new[] { -half + 0.2f, hoodBack - 0.2f })
            {
                Part(t, "CabPost", new Vector3(x, 2.225f, z), new Vector3(0.15f, 2.25f, 0.15f), trim, true);
            }
        }

        Part(t, "Plow", new Vector3(0f, 0.75f, half + 0.2f), new Vector3(2.8f, 0.55f, 0.5f), trim, true);
        Material lamp = ElementalPuzzles.Tinted(new Color(1f, 0.95f, 0.7f), "Train_Lamp");
        lamp.EnableKeyword("_EMISSION");
        lamp.SetColor("_EmissionColor", new Color(1f, 0.95f, 0.7f) * 2f);
        Part(t, "HeadlampFront", new Vector3(0f, 2.3f, hoodFront + 0.03f), new Vector3(0.6f, 0.4f, 0.1f), lamp, false);

        AddLever(t, LocoCar, new Vector3(0.6f, FloorTop, 0.05f), trim);
        AddLever(t, LocoCar, new Vector3(-0.6f, FloorTop, 0.05f), trim).Direction = true;
        AddLever(t, LocoCar, new Vector3(-1.05f, FloorTop, -1.3f), trim).Throttle = true;
        GuideConsole.Create(t, new Vector3(1.05f, FloorTop, -2.2f), trim);
        engineSound = GameSounds.AddLoop(t.gameObject, GameSounds.TrainEngine);
        headlight = AddSpot(t, new Vector3(0f, 2.3f, hoodFront + 0.3f), Quaternion.LookRotation(new Vector3(0f, -0.12f, 1f)));

        GameObject cabLight = new GameObject("CabLight");
        cabLight.transform.SetParent(t, false);
        cabLight.transform.localPosition = new Vector3(0f, 3.0f, -1.5f);
        Light light = cabLight.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = new Color(1f, 0.85f, 0.6f);
        light.range = 9f;
        light.intensity = 1.6f;
        light.shadows = LightShadows.None;
        Prims.LightLayers(light);
    }

    private Light AddSpot(Transform parent, Vector3 localPosition, Quaternion localRotation)
    {
        GameObject holder = new GameObject("TrainSpot");
        holder.transform.SetParent(parent, false);
        holder.transform.localPosition = localPosition;
        holder.transform.localRotation = localRotation;
        Light light = holder.AddComponent<Light>();
        light.type = LightType.Spot;
        light.color = new Color(1f, 0.95f, 0.8f);
        light.range = 32f;
        light.spotAngle = 70f;
        light.intensity = 6f;
        light.shadows = LightShadows.None;
        Prims.LightLayers(light);
        return light;
    }

    private Lever AddLever(Transform car, int carIndex, Vector3 basePosition, Material trim)
    {
        Transform stand = Part(car, "LeverStand", basePosition + Vector3.up * 0.45f, new Vector3(0.22f, 1f, 0.22f), trim, true).transform;
        GameObject pivot = new GameObject("LeverPivot");
        pivot.transform.SetParent(car, false);
        pivot.transform.localPosition = basePosition + Vector3.up * 0.95f;
        Part(pivot.transform, "LeverHandle", new Vector3(0f, 0.3f, 0f), new Vector3(0.07f, 0.6f, 0.07f), trim, false);
        Renderer lamp = Part(car, "LeverLamp", basePosition + Vector3.up * 1.0f + Vector3.right * 0.15f, new Vector3(0.1f, 0.14f, 0.14f), StateMaterial(false), false).GetComponent<Renderer>();
        Lever lever = new Lever { Car = carIndex, Stand = stand, Handle = pivot.transform, Lamp = lamp };
        levers.Add(lever);
        return lever;
    }

    private static Material StateMaterial(bool going)
    {
        Color color = going ? GoColor : StopColor;
        Material material = ElementalPuzzles.Tinted(color, going ? "Train_LampGo" : "Train_LampStop");
        material.EnableKeyword("_EMISSION");
        material.SetColor("_EmissionColor", color * 1.5f);
        return material;
    }

    private static GameObject Part(Transform parent, string name, Vector3 localPosition, Vector3 size, Material material, bool collider)
    {
        GameObject part = GameObject.CreatePrimitive(PrimitiveType.Cube);
        part.name = name;
        part.transform.SetParent(parent, false);
        part.transform.localPosition = localPosition;
        part.transform.localScale = size;
        if (!collider)
        {
            Destroy(part.GetComponent<Collider>());
        }

        part.GetComponent<Renderer>().sharedMaterial = material;
        SurfaceKit.FitCube(part);
        return part;
    }

    private static void Wheel(Transform parent, Vector3 localPosition, Material material)
    {
        GameObject wheel = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        wheel.name = "Wheel";
        Destroy(wheel.GetComponent<Collider>());
        wheel.transform.SetParent(parent, false);
        wheel.transform.localPosition = localPosition;
        wheel.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
        wheel.transform.localScale = new Vector3(0.8f, 0.06f, 0.8f);
        wheel.GetComponent<Renderer>().sharedMaterial = material;
    }

    private static TextMesh Label(Transform parent, string name, Vector3 localPosition, Quaternion localRotation, float size, Color color)
    {
        GameObject holder = new GameObject(name);
        holder.transform.SetParent(parent, false);
        holder.transform.localPosition = localPosition;
        holder.transform.localRotation = localRotation;
        Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        TextMesh label = holder.AddComponent<TextMesh>();
        label.font = font;
        label.fontSize = 100;
        label.characterSize = size;
        label.anchor = TextAnchor.MiddleCenter;
        label.alignment = TextAlignment.Center;
        label.color = color;
        label.text = string.Empty;
        holder.GetComponent<MeshRenderer>().sharedMaterial = WorldTextMaterial.For(font);
        return label;
    }

    private void Update()
    {
        if (track == null)
        {
            return;
        }

        float deltaTime = Time.deltaTime;
        AutoRoute();
        SyncRoute();
        Vector3 cargoBefore = cars[CargoIndex].position;
        Quaternion cargoTurnBefore = cars[CargoIndex].rotation;
        Simulate(deltaTime);
        PlaceCars();
        if (ItemNet.Instance != null)
        {
            ItemNet.Instance.CarryCargo(cargoBefore, cargoTurnBefore, cars[CargoIndex].position, cars[CargoIndex].rotation);
            TrackCargoForces(cargoBefore, deltaTime);
            if (!StationOpen)
            {
                stowedMass = ItemNet.Instance.CargoMass(out stowedOre);
            }
        }
        if (IsAuthority && ItemNet.Instance != null)
        {
            ItemNet.Instance.ServerGravityFloor(deltaTime);
        }

        UpdateHandcar(deltaTime);
        AnimateParts(deltaTime);
        AnimateBarriers(deltaTime);
        AnimateBufferStop(deltaTime);
        UpdateUpgrades(deltaTime);
        UpdateStops(deltaTime);
        UpdateEvents(deltaTime);
        Physics.SyncTransforms();

        PlayerNetwork local = PlayerNetwork.Local;
        PlayerMotor motor = local != null ? local.Motor : null;
        bool active = motor != null && motor.IsLocallyControlled && !motor.IsGhost && !motor.WaitingForGround;
        if (active && ridingCar >= 0)
        {
            CarryLocalRider(motor);
        }
        else if (active)
        {
            PushOutOfTrain(motor);
        }

        if (active && !motor.IsDown)
        {
            HandleLevers(local, deltaTime);
        }
        else
        {
            HideLeverPrompts();
        }

        if (IsAuthority)
        {
            HitMonsters();
            MakeEngineNoise(deltaTime);
        }
    }

    private void LateUpdate()
    {
        if (track == null)
        {
            return;
        }

        PlayerNetwork local = PlayerNetwork.Local;
        PlayerMotor motor = local != null ? local.Motor : null;
        int previous = ridingCar;
        ridingCar = -1;
        if (motor != null && motor.IsLocallyControlled && !motor.IsGhost && !motor.WaitingForGround)
        {
            float reach = previous >= 0 ? 3.5f : 0.9f;
            int car = NetOn && previous >= 0 ? previous : CarBelow(motor, reach);
            if (car < 0 && NetOn)
            {
                car = CarAround(motor.transform.position);
            }

            if (car >= 0)
            {
                ridingCar = car;
                riderLocal = cars[car].InverseTransformPoint(motor.transform.position);
                if (NetOn)
                {
                    float half = CarLength * 0.5f - 0.5f;
                    riderLocal = new Vector3(Mathf.Clamp(riderLocal.x, -CarWidth * 0.5f + 0.45f, CarWidth * 0.5f - 0.45f), FloorTop + 0.02f, Mathf.Clamp(riderLocal.z, -half, half));
                }

                riderYaw = cars[car].eulerAngles.y;
            }
        }

        if (local != null && TrainNet.Instance != null)
        {
            riderSendTimer -= Time.deltaTime;
            if (ridingCar >= 0 && (riderSendTimer <= 0f || ridingCar != previous))
            {
                riderSendTimer = RiderSendInterval;
                TrainNet.Instance.SendRider(local.NetworkObjectId, ridingCar, riderLocal);
                riderAnnounced = true;
            }
            else if (ridingCar < 0 && riderAnnounced)
            {
                riderAnnounced = false;
                TrainNet.Instance.SendRider(local.NetworkObjectId, -1, Vector3.zero);
            }
        }

        UpdateRemoteRiders(local);
    }

    private void Simulate(float deltaTime)
    {
        int direction = Direction;
        bool drive = Running;
        bool chute = OnPlunge(direction) && (drive || (handcar && Mathf.Abs(speed) > 0.3f));
        bool running = (drive || chute) && !EventHoldsTrain();
        bool plunging = running && chute;
        bool throttleFast = FastThrottle && !handcar;
        bool pumped = handcar && !DriveOn;
        float cruise = pumped ? Mathf.Min(PumpSpeed, TopSpeed) : TopSpeed * (throttleFast ? FastFactor : 1f);
        bool fast = plunging || (!pumped && Mathf.Abs(speed) > cruise + 0.1f);
        float top = Mathf.Min(plunging ? PlungeSpeed : cruise, EventSpeedCap());
        float acceleration = fast ? PlungeAcceleration : Acceleration;
        float target = running ? direction * top : 0f;
        if (Mathf.Abs(target) < Mathf.Abs(speed) - 0.01f || target * speed < 0f)
        {
            acceleration = Mathf.Max(acceleration, Acceleration * (throttleFast ? FastBrakeFactor : 1f));
        }

        float limit = ForwardLimit();
        float backLimit = BackwardLimit();
        float brakeLimit = ForwardLimit(true);
        float brakeBackLimit = BackwardLimit(true);
        if (!plunging)
        {
            float hold = PassengerHoldLimit(direction);
            if (direction > 0)
            {
                limit = Mathf.Min(limit, hold);
                brakeLimit = Mathf.Min(brakeLimit, hold);
            }
            else
            {
                backLimit = Mathf.Max(backLimit, hold);
                brakeBackLimit = Mathf.Max(brakeBackLimit, hold);
            }
        }
        float remaining = direction > 0 ? brakeLimit - position : position - brakeBackLimit;
        float stopping = speed * speed / (2f * Mathf.Max(acceleration, Acceleration * (throttleFast ? FastBrakeFactor : 1f)));
        if (running && !plunging && speed * direction > 0f && remaining <= stopping + 0.05f)
        {
            target = direction * Mathf.Min(top, 0.4f);
        }

        speed = Mathf.MoveTowards(speed, target, acceleration * deltaTime);
        float speedBefore = speed;

        float correction = pendingCorrection * Mathf.Min(1f, deltaTime * 2.5f);
        pendingCorrection -= correction;
        position += speed * deltaTime + correction;

        if (position >= limit)
        {
            position = limit;
            speed = Mathf.Min(speed, 0f);
        }
        else if (position <= backLimit)
        {
            position = backLimit;
            speed = Mathf.Max(speed, 0f);
        }

        if (IsAuthority && Mathf.Abs(speedBefore - speed) > CrashSpeed)
        {
            Crash(speedBefore - speed);
        }

        if (IsAuthority && running && Mathf.Abs(speed) < 0.01f && AtEnd(direction))
        {
            ServerStopPump();
            if (Networked)
            {
                TrainNet.Instance.ServerArrived();
            }
            else
            {
                localRunning = false;
            }
        }
    }

    public bool AtEnd(int direction)
    {
        return direction > 0 ? position >= ForwardLimit() - 0.05f : position <= BackwardLimit() + 0.05f;
    }

    public void ApplySnapshot(float serverPosition, float serverSpeed, float latency, int route)
    {
        if (route != activeRoute)
        {
            return;
        }

        float predicted = serverPosition + serverSpeed * Mathf.Clamp(latency, 0f, 0.5f);
        float error = predicted - position;
        if (Mathf.Abs(error) > 6f)
        {
            position = predicted;
            pendingCorrection = 0f;
        }
        else
        {
            pendingCorrection = error;
        }

        speed = serverSpeed;
    }

    private void PlaceCars()
    {
        for (int i = 0; i < CarCount; i++)
        {
            float rear = position + i * (CarLength + CarGap);
            Vector3 back = track.PointAt(rear + BogieInset);
            Vector3 front = track.PointAt(rear + CarLength - BogieInset);
            Vector3 forward = front - back;
            if (forward.sqrMagnitude < 0.0001f)
            {
                forward = track.TangentAt(rear + CarLength * 0.5f);
            }

            cars[i].SetPositionAndRotation((back + front) * 0.5f, Quaternion.LookRotation(forward.normalized, Vector3.up));

            bool outdoors = TrainTrackBuilder.IsOutdoors(layout, cars[i].position);
            if (outdoors != carOutdoors[i])
            {
                SetCarLayers(i, outdoors);
            }
        }
    }

    private void SetCarLayers(int index, bool outdoors)
    {
        carOutdoors[index] = outdoors;
        ApplyLayers(cars[index], outdoors ? FacilityGenerator.OutdoorLightLayers : FacilityGenerator.CaveLightLayer);
    }

    private static void ApplyLayers(Transform root, uint layers)
    {
        foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>(true))
        {
            if (renderer.GetComponent<TextMesh>() == null)
            {
                renderer.renderingLayerMask = layers;
            }
        }
    }

    private void AnimateParts(float deltaTime)
    {
        bool running = Running;
        bool parked = !running && Mathf.Abs(speed) < 0.05f;
        rampAngle = Mathf.MoveTowards(rampAngle, parked ? RampDownAngle : RampUpAngle, 120f * deltaTime);
        if (rampPivot != null)
        {
            rampPivot.localRotation = Quaternion.Euler(rampAngle, 0f, 0f);
        }

        int direction = Direction;
        if (headlight != null)
        {
            headlight.enabled = direction > 0;
        }

        if (taillight != null)
        {
            taillight.enabled = direction < 0;
        }

        UpdateTrainSounds(running);
        goLamp ??= StateMaterial(true);
        stopLamp ??= StateMaterial(false);
        Material lamp = running ? goLamp : stopLamp;
        foreach (Lever lever in levers)
        {
            bool on = lever.Throttle ? FastThrottle : lever.RouteSwitch ? activeRoute == 1 : (lever.Direction ? direction > 0 : running);
            lever.Handle.localRotation = Quaternion.Euler(on ? 35f : -35f, 0f, 0f);
            Material wanted = lever.Throttle ? (FastThrottle ? stopLamp : goLamp) : lever.RouteSwitch ? (activeRoute == 0 ? goLamp : stopLamp) : (lever.Direction ? (direction > 0 ? goLamp : stopLamp) : lamp);
            if (lever.Lamp.sharedMaterial != wanted)
            {
                lever.Lamp.sharedMaterial = wanted;
            }
        }
    }

    private void UpdateTrainSounds(bool running)
    {
        if (engineSound != null)
        {
            float speed01 = Mathf.Clamp01(Mathf.Abs(speed) / Mathf.Max(0.5f, TopSpeed));
            float targetVolume = running || speed01 > 0.01f ? 0.25f + 0.45f * speed01 : 0.1f;
            engineSound.volume = Mathf.MoveTowards(engineSound.volume, targetVolume, Time.deltaTime);
            engineSound.pitch = 0.7f + 0.45f * speed01;
        }

        if (leverSoundReady && running != soundedRunning)
        {
            foreach (Lever lever in levers)
            {
                if (lever.Handle != null)
                {
                    GameSounds.PlayAt(GameSounds.TrainLever, lever.Handle.position, 0.6f, running ? 1.1f : 0.85f);
                }
            }
        }

        soundedRunning = running;
        leverSoundReady = true;
    }

    private int CarBelow(PlayerMotor motor, float reach)
    {
        Vector3 origin = motor.transform.position + Vector3.up * 0.5f;
        RaycastHit[] hits = Physics.RaycastAll(origin, Vector3.down, reach + 0.5f, ~0, QueryTriggerInteraction.Ignore);
        float best = float.MaxValue;
        int car = -1;
        foreach (RaycastHit hit in hits)
        {
            if (hit.collider.transform.IsChildOf(motor.transform) || hit.distance >= best)
            {
                continue;
            }

            best = hit.distance;
            Rigidbody body = hit.collider.attachedRigidbody;
            car = body != null && carBodies.TryGetValue(body, out int index) ? index : -1;
        }

        return car;
    }

    public bool IsAboard(Vector3 world)
    {
        return CarAround(world) >= 0;
    }

    private int CarAround(Vector3 world)
    {
        for (int i = 0; i < CarCount; i++)
        {
            Vector3 local = cars[i].InverseTransformPoint(world);
            if (Mathf.Abs(local.x) < CarWidth * 0.5f + 0.3f && Mathf.Abs(local.z) < CarLength * 0.5f + 0.3f && local.y > FloorTop - 0.6f && local.y < FloorTop + 2.6f)
            {
                return i;
            }
        }

        return -1;
    }

    private void CarryLocalRider(PlayerMotor motor)
    {
        Transform car = cars[ridingCar];
        Vector3 target = car.TransformPoint(riderLocal);
        float yawDelta = Mathf.DeltaAngle(riderYaw, car.eulerAngles.y);
        Transform player = motor.transform;
        if ((target - player.position).sqrMagnitude > 25f && !NetOn)
        {
            ridingCar = -1;
            return;
        }

        player.position = target;
        player.Rotate(0f, yawDelta, 0f, Space.World);
        riderYaw = car.eulerAngles.y;
        Physics.SyncTransforms();
    }

    private void PushOutOfTrain(PlayerMotor motor)
    {
        CharacterController controller = motor.GetComponent<CharacterController>();
        if (controller == null || !controller.enabled)
        {
            return;
        }

        Transform player = motor.transform;
        Vector3 center = player.TransformPoint(controller.center);
        float offset = Mathf.Max(0f, controller.height * 0.5f - controller.radius);
        int count = Physics.OverlapCapsuleNonAlloc(center + Vector3.up * offset, center - Vector3.up * offset, controller.radius, overlapBuffer, ~0, QueryTriggerInteraction.Ignore);
        bool moved = false;
        for (int i = 0; i < count; i++)
        {
            Collider other = overlapBuffer[i];
            Rigidbody body = other.attachedRigidbody;
            if (body == null || !carBodies.ContainsKey(body))
            {
                continue;
            }

            if (Physics.ComputePenetration(controller, player.position, player.rotation, other, other.transform.position, other.transform.rotation, out Vector3 direction, out float distance))
            {
                player.position += direction * (distance + 0.01f);
                moved = true;
            }
        }

        if (moved)
        {
            Physics.SyncTransforms();
        }
    }

    private void HandleLevers(PlayerNetwork local, float deltaTime)
    {
        PlayerInputReader input = local.GetComponent<PlayerInputReader>();
        PlayerCarry carry = local.GetComponent<PlayerCarry>();
        Transform eyes = local.transform.Find("CameraRoot");
        Transform view = eyes != null ? eyes : local.transform;
        Lever closest = null;
        float closestDistance = PromptRange;
        foreach (Lever lever in levers)
        {
            Vector3 offset = local.transform.position - lever.Stand.position;
            float vertical = Mathf.Abs(offset.y);
            offset.y = 0f;
            float distance = offset.magnitude;
            if (distance <= closestDistance && vertical < 3f)
            {
                closestDistance = distance;
                closest = lever;
            }
        }

        LeverDistance = closest != null ? closestDistance : float.MaxValue;
        bool consoleCloser = GuideConsole.IsOpen || (closest != null && GuideConsole.PlayerDistance <= closestDistance);
        if (consoleCloser)
        {
            closest = null;
        }

        float pumpDistance = float.MaxValue;
        int pumpEnd = -1;
        if (handcar && !GuideConsole.IsOpen)
        {
            pumpEnd = NearestPumpEnd(local.transform.position, out pumpDistance);
        }

        if (pumpEnd >= 0 && pumpDistance < closestDistance && pumpDistance < GuideConsole.PlayerDistance)
        {
            closest = null;
            LeverDistance = Mathf.Min(LeverDistance, pumpDistance);
            HandlePump(local, input, carry, pumpEnd);
            return;
        }

        bool running = Running;
        int direction = Direction;
        foreach (Lever lever in levers)
        {
            string text = string.Empty;
            Color color = Color.white;
            if (lever == closest)
            {
                if (lever.Throttle)
                {
                    text = FastThrottle ? "SPEED: FAST (cargo piled above the walls may fly out!)   Normal speed [E]" : "SPEED: NORMAL   Go fast [E]";
                    color = FastThrottle ? new Color(1f, 0.45f, 0.3f) : new Color(1f, 0.8f, 0.35f);
                }
                else if (lever.RouteSwitch)
                {
                    string route = activeRoute == 0 ? "ROUTE: ONWARD (UNKNOWN ARM)" : "ROUTE: BACK THE KNOWN WAY";
                    bool can = CanSwitchRoute();
                    text = knownTrack == null ? string.Empty : route + (can ? "   Switch [E]" : "   (stop past the junction to switch)");
                    color = can ? new Color(1f, 0.8f, 0.35f) : new Color(0.75f, 0.75f, 0.75f);
                }
                else if (lever.Direction)
                {
                    text = running || Mathf.Abs(speed) > 0.05f ? "STOP FIRST TO REVERSE" : (direction > 0 ? "FORWARD\nREVERSE [E]" : "REVERSE\nFORWARD [E]");
                    color = running ? new Color(0.7f, 0.7f, 0.7f) : new Color(1f, 0.8f, 0.35f);
                }
                else if (EventLeverText(out string eventText))
                {
                    text = eventText;
                    color = new Color(1f, 0.6f, 0.3f);
                }
                else if (PassengerHoldActive())
                {
                    text = "STOPPING FOR A PASSENGER";
                    color = new Color(1f, 0.8f, 0.35f);
                }
                else if (running)
                {
                    text = handcar ? "BRAKE [E]" : "STOP TRAIN [E]";
                    color = StopColor;
                }
                else if (AtEnd(direction))
                {
                    Barrier blocking = NextClosedBarrier(direction);
                    if (blocking != null && blocking.Station)
                    {
                        text = "STATION: SELLING CARGO...";
                    }
                    else if (blocking != null && blocking.Event)
                    {
                        text = EventBarrierText(blocking);
                    }
                    else if (blocking != null && blocking.Vip)
                    {
                        text = "VIP GATE: PICK UP THE PASSENGER AT THE TOP FIRST";
                    }
                    else if (blocking != null)
                    {
                        text = "TOLL BOOTH: NEEDS " + Mathf.Max(0, blocking.RequiredMass - Mathf.RoundToInt(stowedMass)) + " MORE KG";
                    }
                    else
                    {
                        text = "END OF TRACK\nFLIP DIRECTION LEVER";
                    }

                    color = new Color(1f, 0.8f, 0.35f);
                }
                else if (handcar)
                {
                    text = "PUMP THE HANDLE TO MOVE";
                    color = GoColor;
                }
                else
                {
                    text = "GO [E]";
                    color = GoColor;
                }
            }

            if (text.Length > 0)
            {
                ScreenPrompt.Show(text.Replace("\n", "   "), color);
            }
        }

        bool handsFree = carry == null || !carry.IsCarryingPlayer;
        if (closest != null && closestDistance <= LeverReach && handsFree && input != null && input.enabled && input.Current.Interact && !leverHeld)
        {
            leverHeld = true;
            if (closest.Throttle)
            {
                RequestThrottle();
            }
            else if (closest.RouteSwitch)
            {
                RequestRouteSwitch();
            }
            else if (closest.Direction)
            {
                RequestFlip();
            }
            else if (handcar)
            {
                RequestBrake();
            }
            else
            {
                RequestToggle();
            }
        }

        if (input == null || !input.Current.Interact)
        {
            leverHeld = false;
        }
    }

    private void RequestFlip()
    {
        if (Networked)
        {
            TrainNet.Instance.FlipRpc();
            return;
        }

        if (!Net.IsActive && !localRunning && Mathf.Abs(speed) < 0.05f)
        {
            localDirection = -localDirection;
            pumpSpeed = 0f;
        }
    }

    private void HideLeverPrompts()
    {
        foreach (Lever lever in levers)
        {
            if (!string.IsNullOrEmpty(lever.ShownText))
            {
                lever.ShownText = string.Empty;
            }
        }
    }

    private void RequestToggle()
    {
        if (Networked)
        {
            TrainNet.Instance.ToggleRpc();
            return;
        }

        if (!Net.IsActive)
        {
            bool next = !localRunning;
            if (next && AtEnd(localDirection))
            {
                return;
            }

            localRunning = next;
        }
    }

    private void HitMonsters()
    {
        if (Mathf.Abs(speed) < 1.5f)
        {
            return;
        }

        Transform lead = speed > 0f ? cars[LocoCar] : cars[CargoIndex];
        float sign = speed > 0f ? 1f : -1f;
        Vector3 center = lead.TransformPoint(new Vector3(0f, 1.6f, sign * (CarLength * 0.5f + 0.9f)));
        int count = Physics.OverlapBoxNonAlloc(center, new Vector3(1.8f, 1.4f, 1.1f), overlapBuffer, lead.rotation, ~0, QueryTriggerInteraction.Ignore);
        float now = Time.time;
        for (int i = 0; i < count; i++)
        {
            EnemyChaser chaser = overlapBuffer[i].GetComponentInParent<EnemyChaser>();
            if (chaser == null || (recentHits.TryGetValue(chaser, out float last) && now - last < 1f))
            {
                continue;
            }

            EnemyHealth health = chaser.GetComponent<EnemyHealth>();
            if (health != null && health.IsDead)
            {
                continue;
            }

            recentHits[chaser] = now;
            Vector3 forward = lead.forward * sign;
            float side = Vector3.Dot(chaser.transform.position - lead.position, lead.right) >= 0f ? 1f : -1f;
            chaser.Knockback(forward * (Mathf.Abs(speed) * 2f + 4f) + lead.right * side * 4f + Vector3.up * 5f);
            if (health != null)
            {
                health.TakeDamage(TrainSettings.HitDamage);
            }
        }
    }

    public bool InCargoBay(Vector3 world)
    {
        if (cars[CargoIndex] == null)
        {
            return false;
        }

        Vector3 local = cars[CargoIndex].InverseTransformPoint(world);
        float half = CarLength * 0.5f;
        return Mathf.Abs(local.x) < CarWidth * 0.5f - 0.15f && local.y > FloorTop && local.y < FloorTop + 1.7f && local.z > -half && local.z < BayFront - 0.05f;
    }

    public void CargoChanged(LootItem item, bool inCargo)
    {
        if (item == null || item.Body == null)
        {
            return;
        }

        if (inCargo)
        {
            carBodies[item.Body] = CargoIndex;
            ApplyLayers(item.transform, carOutdoors[CargoIndex] ? FacilityGenerator.OutdoorLightLayers : FacilityGenerator.CaveLightLayer);
            SynthSounds.PlayAt("coin", item.transform.position, 0.4f, 1.1f, 20f);
        }
        else
        {
            carBodies.Remove(item.Body);
        }
    }

    public void AcceptCargo(LootItem item)
    {
        if (item == null)
        {
            return;
        }

        if (item.Body != null)
        {
            carBodies[item.Body] = CargoIndex;
        }

        if (item.Kind == ItemKind.MoonOre)
        {
            stowedOre++;
        }

        stowedMass += item.Def.Weight;
        stowedItems++;
        ApplyLayers(item.transform, carOutdoors[CargoIndex] ? FacilityGenerator.OutdoorLightLayers : FacilityGenerator.CaveLightLayer);
    }

    private void MakeEngineNoise(float deltaTime)
    {
        if (Mathf.Abs(speed) < 0.5f)
        {
            noiseTimer = 0f;
            return;
        }

        noiseTimer -= deltaTime;
        if (noiseTimer <= 0f)
        {
            noiseTimer = 1f;
            Stealth.MakeNoise(cars[LocoCar].position, handcar ? 9f : 14f);
        }
    }

    public void ApplyRemoteRider(ulong playerObjectId, int car, Vector3 local)
    {
        if (car < 0 || car >= CarCount)
        {
            remoteRiders.Remove(playerObjectId);
            return;
        }

        if (!remoteRiders.TryGetValue(playerObjectId, out RemoteRider rider))
        {
            rider = new RemoteRider { Smoothed = local };
            remoteRiders[playerObjectId] = rider;
        }
        else if (rider.Car != car)
        {
            rider.Smoothed = local;
        }

        rider.Car = car;
        rider.Local = local;
        rider.LastHeard = Time.time;
    }

    private void UpdateRemoteRiders(PlayerNetwork local)
    {
        if (remoteRiders.Count == 0)
        {
            return;
        }

        float now = Time.time;
        float blend = Mathf.Min(1f, Time.deltaTime * 12f);
        List<ulong> expired = null;
        foreach (KeyValuePair<ulong, RemoteRider> pair in remoteRiders)
        {
            RemoteRider rider = pair.Value;
            PlayerNetwork player = Net.FindSpawned<PlayerNetwork>(pair.Key);
            if (now - rider.LastHeard > RemoteRiderTimeout || player == null)
            {
                expired ??= new List<ulong>();
                expired.Add(pair.Key);
                continue;
            }

            if (player == local)
            {
                continue;
            }

            rider.Smoothed = Vector3.Lerp(rider.Smoothed, rider.Local, blend);
            player.transform.position = cars[rider.Car].TransformPoint(rider.Smoothed);
        }

        if (expired != null)
        {
            foreach (ulong id in expired)
            {
                remoteRiders.Remove(id);
            }
        }
    }
}
