using System.Collections.Generic;
using UnityEngine;

[DefaultExecutionOrder(-60)]
public class TeamTrain : MonoBehaviour
{
    public const int CarCount = 3;
    public const float CarLength = 7f;
    public const float CarGap = 0.6f;
    public const float CarWidth = 3f;
    public const float FloorTop = 1.15f;
    public const int OrePerRun = 6;

    private const int CargoCar = 0;
    private const int PassengerCar = 1;
    private const int LocoCar = 2;
    private const float RearMargin = 3.4f;
    private const float FrontMargin = 1.6f;
    private const float BogieInset = 1.3f;
    private const float LeverReach = 2.2f;
    private const float PromptRange = 4.5f;
    private const float DragReach = 3.5f;
    private const float HoldTimeout = 0.35f;
    private const float HoldSendInterval = 0.05f;
    private const float RiderSendInterval = 1f / 15f;
    private const float RemoteRiderTimeout = 0.6f;
    private const float Spring = 25f;
    private const float Damping = 7f;
    private const float RampLength = 2f;
    private const float RampDownAngle = -21.4f;
    private const float RampUpAngle = 80f;

    private static readonly Color LocoColor = new Color(0.95f, 0.6f, 0.12f);
    private static readonly Color PassengerColor = new Color(0.22f, 0.52f, 0.58f);
    private static readonly Color CargoColor = new Color(0.46f, 0.48f, 0.52f);
    private static readonly Color TrimColor = new Color(0.18f, 0.18f, 0.2f);
    private static readonly Color OreColor = new Color(1f, 0.55f, 0.15f);
    private static readonly Color GoColor = new Color(0.25f, 1f, 0.35f);
    private static readonly Color StopColor = new Color(1f, 0.25f, 0.2f);

    private class Lever
    {
        public int Car;
        public Transform Stand;
        public Transform Handle;
        public Renderer Lamp;
        public TextMesh Prompt;
        public string ShownText;
    }

    private class Ore
    {
        public Transform Root;
        public Rigidbody Body;
        public Light Glow;
        public TextMesh Prompt;
        public bool Stowed;
        public Vector3 NetPosition;
        public Quaternion NetRotation;
        public bool WasAwake;
        public readonly Dictionary<ulong, Vector3> HoldTargets = new Dictionary<ulong, Vector3>();
        public readonly Dictionary<ulong, float> HoldTimes = new Dictionary<ulong, float>();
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
    private readonly List<Ore> ores = new List<Ore>();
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
    private TextMesh cargoLabel;
    private int stowedCount;
    private Material goLamp;
    private Material stopLamp;
    private AudioSource engineSound;
    private bool soundedRunning;
    private bool leverSoundReady;

    private int ridingCar = -1;
    private Vector3 riderLocal;
    private float riderYaw;
    private float riderSendTimer;
    private bool riderAnnounced;
    private int heldOre = -1;
    private float holdDistance;
    private float holdSendTimer;

    public float Position => position;
    public float Speed => speed;
    public int OreCount => ores.Count;
    public bool Running => TrainNet.Instance != null && TrainNet.Instance.IsSpawned ? TrainNet.Instance.Running : localRunning;
    public int Direction => TrainNet.Instance != null && TrainNet.Instance.IsSpawned ? TrainNet.Instance.Direction : localDirection;
    private float TopSpeed => TrainNet.Instance != null && TrainNet.Instance.IsSpawned ? TrainNet.Instance.TopSpeed : TrainSettings.TopSpeed;
    private float Acceleration => Mathf.Max(0.05f, TrainNet.Instance != null && TrainNet.Instance.IsSpawned ? TrainNet.Instance.Acceleration : TrainSettings.Acceleration);
    private static bool Networked => TrainNet.Instance != null && TrainNet.Instance.IsSpawned;
    private static bool IsAuthority => !Net.IsActive || Net.IsServer;

    public static TeamTrain Build(CavernLayout layout, Transform owner, Transform geometryRoot, int seed)
    {
        Clear();
        if (layout == null || layout.RailLegs.Count == 0)
        {
            return null;
        }

        TrainTrack track = TrainTrack.FromLayout(layout);
        if (track.Length < CarCount * (CarLength + CarGap) + RearMargin + FrontMargin + 5f)
        {
            return null;
        }

        TrainTrackBuilder.Build(track, layout, geometryRoot);

        TeamTrain train = new GameObject("TeamTrain").AddComponent<TeamTrain>();
        train.transform.SetParent(owner, false);
        train.Setup(layout, track, seed);
        Current = train;

        if (TrainNet.Instance != null)
        {
            TrainNet.Instance.ServerResetForRun();
        }

        return train;
    }

    public static void Clear()
    {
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

    private void Setup(CavernLayout cavern, TrainTrack rail, int seed)
    {
        layout = cavern;
        track = rail;
        minPosition = RearMargin;
        maxPosition = track.Length - FrontMargin - CarCount * CarLength - (CarCount - 1) * CarGap;
        position = minPosition;
        speed = 0f;

        for (int i = 0; i < CarCount; i++)
        {
            cars[i] = BuildCar(i);
        }

        PlaceCars();
        Physics.SyncTransforms();
        SpawnOre(seed);
        UpdateCargoLabel();
    }

    private Transform BuildCar(int index)
    {
        string[] names = { "CargoCar", "PassengerCar", "Locomotive" };
        Color[] colors = { CargoColor, PassengerColor, LocoColor };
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

        if (index != CargoCar)
        {
            Part(t, "CouplerBack", new Vector3(0f, 0.8f, -half - 0.14f), new Vector3(0.24f, 0.2f, 0.28f), trim, false);
        }

        if (index == CargoCar)
        {
            BuildCargo(t, paint, trim);
        }
        else if (index == PassengerCar)
        {
            BuildPassenger(t, trim);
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
        float wallBottom = FloorTop - 0.05f;
        float wallTop = FloorTop + 1f;
        float wallHeight = wallTop - wallBottom;
        foreach (float side in new[] { -1f, 1f })
        {
            Part(t, "SideWall", new Vector3(side * (CarWidth * 0.5f - 0.075f), (wallBottom + wallTop) * 0.5f, 0f), new Vector3(0.15f, wallHeight, CarLength), paint, true);
        }

        Part(t, "FrontWall", new Vector3(0f, (wallBottom + wallTop) * 0.5f, half - 0.075f), new Vector3(CarWidth - 0.3f, wallHeight, 0.15f), paint, true);

        rampPivot = new GameObject("RampHinge").transform;
        rampPivot.SetParent(t, false);
        rampPivot.localPosition = new Vector3(0f, FloorTop, -half);
        rampPivot.localRotation = Quaternion.Euler(RampDownAngle, 0f, 0f);
        Part(rampPivot, "Ramp", new Vector3(0f, -0.06f, -RampLength * 0.5f), new Vector3(2.4f, 0.12f, RampLength), trim, true);

        AddLever(t, CargoCar, new Vector3(-1.1f, FloorTop, half - 0.45f), trim);

        cargoLabel = Label(t, "CargoLabel", new Vector3(0f, wallTop + 0.45f, half - 0.1f), Quaternion.LookRotation(Vector3.forward), 0.05f, new Color(1f, 0.8f, 0.35f));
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
        light.renderingLayerMask = -1;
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
        light.renderingLayerMask = -1;
        return light;
    }

    private void AddLever(Transform car, int carIndex, Vector3 basePosition, Material trim)
    {
        Transform stand = Part(car, "LeverStand", basePosition + Vector3.up * 0.45f, new Vector3(0.22f, 1f, 0.22f), trim, true).transform;
        GameObject pivot = new GameObject("LeverPivot");
        pivot.transform.SetParent(car, false);
        pivot.transform.localPosition = basePosition + Vector3.up * 0.95f;
        Part(pivot.transform, "LeverHandle", new Vector3(0f, 0.3f, 0f), new Vector3(0.07f, 0.6f, 0.07f), trim, false);
        Renderer lamp = Part(car, "LeverLamp", basePosition + Vector3.up * 1.0f + Vector3.right * 0.15f, new Vector3(0.1f, 0.14f, 0.14f), StateMaterial(false), false).GetComponent<Renderer>();
        TextMesh prompt = Label(car, "LeverPrompt", basePosition + Vector3.up * 1.85f, Quaternion.identity, 0.03f, Color.white);
        levers.Add(new Lever { Car = carIndex, Stand = stand, Handle = pivot.transform, Lamp = lamp, Prompt = prompt });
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

    private void SpawnOre(int seed)
    {
        System.Random random = new System.Random(seed ^ 0x2f1a6b);
        List<CavernChamber> chambers = new List<CavernChamber>();
        foreach (CavernChamber chamber in layout.Chambers)
        {
            if (chamber != layout.Mouth && chamber != layout.Exit)
            {
                chambers.Add(chamber);
            }
        }

        if (chambers.Count == 0)
        {
            return;
        }

        CavernLayout.Shuffle(chambers, random);
        Material oreMaterial = ElementalPuzzles.Tinted(OreColor, "Train_Ore");
        oreMaterial.EnableKeyword("_EMISSION");
        oreMaterial.SetColor("_EmissionColor", OreColor * 0.6f);
        Vector3 halfExtents = new Vector3(0.6f, 0.5f, 0.6f);

        for (int i = 0; i < OrePerRun; i++)
        {
            CavernChamber chamber = chambers[i % chambers.Count];
            for (int attempt = 0; attempt < 40; attempt++)
            {
                float angle = (float)random.NextDouble() * Mathf.PI * 2f;
                float distance = Mathf.Lerp(0.15f, 0.7f, (float)random.NextDouble()) * chamber.RadiusAtAngle(angle);
                Vector2 spot = chamber.Center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * distance;
                Vector3 point = new Vector3(spot.x, layout.SampleFloor(spot) + 0.65f, spot.y);
                if (!layout.IsOpenAt(spot) || track.DistanceTo(point, out _) < 5f || Physics.CheckBox(point, halfExtents, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore) || TooCloseToOre(point))
                {
                    continue;
                }

                ores.Add(BuildOre(point, Quaternion.Euler(0f, (float)random.NextDouble() * 360f, 0f), oreMaterial, ores.Count));
                break;
            }
        }
    }

    private bool TooCloseToOre(Vector3 point)
    {
        foreach (Ore ore in ores)
        {
            if ((ore.Root.position - point).sqrMagnitude < 9f)
            {
                return true;
            }
        }

        return false;
    }

    private Ore BuildOre(Vector3 point, Quaternion rotation, Material material, int index)
    {
        GameObject root = new GameObject("MoonOre_" + index);
        root.transform.SetParent(transform, false);
        root.transform.SetPositionAndRotation(point, rotation);
        BoxCollider box = root.AddComponent<BoxCollider>();
        box.size = new Vector3(0.9f, 0.7f, 0.8f);
        Part(root.transform, "OreChunk", Vector3.zero, new Vector3(0.9f, 0.7f, 0.8f), material, false);
        GameObject bump = Part(root.transform, "OreChunk", new Vector3(0.2f, 0.3f, -0.1f), new Vector3(0.45f, 0.4f, 0.45f), material, false);
        bump.transform.localRotation = Quaternion.Euler(20f, 35f, 10f);

        Rigidbody body = root.AddComponent<Rigidbody>();
        body.mass = TrainSettings.OreWeight;
        if (IsAuthority)
        {
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        }
        else
        {
            body.isKinematic = true;
        }

        GameObject glowHolder = new GameObject("OreGlow");
        glowHolder.transform.SetParent(root.transform, false);
        glowHolder.transform.localPosition = Vector3.up * 0.8f;
        Light glow = glowHolder.AddComponent<Light>();
        glow.type = LightType.Point;
        glow.color = OreColor;
        glow.range = 4f;
        glow.intensity = 1.4f;
        glow.shadows = LightShadows.None;
        glow.renderingLayerMask = -1;

        foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>())
        {
            renderer.renderingLayerMask = FacilityGenerator.CaveLightLayer;
        }

        TextMesh prompt = Label(transform, "OrePrompt_" + index, point + Vector3.up * 1.2f, Quaternion.identity, 0.025f, Color.white);
        return new Ore { Root = root.transform, Body = body, Glow = glow, Prompt = prompt, NetPosition = point, NetRotation = rotation };
    }

    private void Update()
    {
        if (track == null)
        {
            return;
        }

        float deltaTime = Time.deltaTime;
        Simulate(deltaTime);
        PlaceCars();
        AnimateParts(deltaTime);
        SmoothRemoteOre(deltaTime);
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
            HandleDragging(local, deltaTime);
        }
        else
        {
            heldOre = -1;
            HideLeverPrompts();
        }

        UpdateOrePrompts(local);

        if (IsAuthority)
        {
            CheckStowing();
            HitMonsters();
        }
    }

    private void FixedUpdate()
    {
        if (track == null || !IsAuthority)
        {
            return;
        }

        float now = Time.time;
        float grip = TrainSettings.Grip;
        for (int i = 0; i < ores.Count; i++)
        {
            Ore ore = ores[i];
            if (ore.Stowed)
            {
                continue;
            }

            Vector3 target = Vector3.zero;
            int holders = 0;
            List<ulong> stale = null;
            foreach (KeyValuePair<ulong, float> hold in ore.HoldTimes)
            {
                if (now - hold.Value > HoldTimeout)
                {
                    stale ??= new List<ulong>();
                    stale.Add(hold.Key);
                    continue;
                }

                target += ore.HoldTargets[hold.Key];
                holders++;
            }

            if (stale != null)
            {
                foreach (ulong id in stale)
                {
                    ore.HoldTimes.Remove(id);
                    ore.HoldTargets.Remove(id);
                }
            }

            Rigidbody body = ore.Body;
            if (!Mathf.Approximately(body.mass, TrainSettings.OreWeight))
            {
                body.mass = TrainSettings.OreWeight;
            }

            if (holders == 0)
            {
                body.angularDamping = 0.05f;
                continue;
            }

            target /= holders;
            Vector3 wanted = (target - body.worldCenterOfMass) * Spring - body.linearVelocity * Damping - Physics.gravity;
            Vector3 force = Vector3.ClampMagnitude(wanted * body.mass, grip * holders);
            body.angularDamping = 4f;
            body.WakeUp();
            body.AddForce(force);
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
            int car = CarBelow(motor, reach);
            if (car >= 0)
            {
                ridingCar = car;
                riderLocal = cars[car].InverseTransformPoint(motor.transform.position);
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
        bool running = Running;
        float top = TopSpeed;
        float acceleration = Acceleration;
        float target = running ? direction * top : 0f;
        float remaining = direction > 0 ? maxPosition - position : position - minPosition;
        float stopping = speed * speed / (2f * acceleration);
        if (running && speed * direction > 0f && remaining <= stopping + 0.05f)
        {
            target = direction * Mathf.Min(top, 0.4f);
        }

        speed = Mathf.MoveTowards(speed, target, acceleration * deltaTime);

        float correction = pendingCorrection * Mathf.Min(1f, deltaTime * 2.5f);
        pendingCorrection -= correction;
        position += speed * deltaTime + correction;

        if (position >= maxPosition)
        {
            position = maxPosition;
            speed = Mathf.Min(speed, 0f);
        }
        else if (position <= minPosition)
        {
            position = minPosition;
            speed = Mathf.Max(speed, 0f);
        }

        if (IsAuthority && running && Mathf.Abs(speed) < 0.01f && AtEnd(direction))
        {
            if (Networked)
            {
                TrainNet.Instance.ServerArrived();
            }
            else
            {
                localRunning = false;
                localDirection = -localDirection;
            }
        }
    }

    public bool AtEnd(int direction)
    {
        return direction > 0 ? position >= maxPosition - 0.05f : position <= minPosition + 0.05f;
    }

    public void ApplySnapshot(float serverPosition, float serverSpeed, float latency)
    {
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
            lever.Handle.localRotation = Quaternion.Euler(running ? 35f : -35f, 0f, 0f);
            if (lever.Lamp.sharedMaterial != lamp)
            {
                lever.Lamp.sharedMaterial = lamp;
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

    private void CarryLocalRider(PlayerMotor motor)
    {
        Transform car = cars[ridingCar];
        Vector3 target = car.TransformPoint(riderLocal);
        float yawDelta = Mathf.DeltaAngle(riderYaw, car.eulerAngles.y);
        Transform player = motor.transform;
        if ((target - player.position).sqrMagnitude > 25f)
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
        Transform eyes = local.transform.Find("CameraRoot");
        Transform view = eyes != null ? eyes : local.transform;
        Lever closest = null;
        float closestDistance = LeverReach;
        bool running = Running;
        foreach (Lever lever in levers)
        {
            Vector3 offset = local.transform.position - lever.Stand.position;
            float vertical = Mathf.Abs(offset.y);
            offset.y = 0f;
            float distance = offset.magnitude;

            bool show = distance <= PromptRange && vertical < 3f;
            string text = show ? (running ? "STOP TRAIN [E]" : "GO [E]") : string.Empty;
            if (lever.ShownText != text)
            {
                lever.ShownText = text;
                lever.Prompt.text = text;
                lever.Prompt.color = running ? StopColor : GoColor;
            }

            if (show)
            {
                lever.Prompt.transform.rotation = Quaternion.LookRotation(lever.Prompt.transform.position - view.position);
            }

            if (distance <= closestDistance && vertical < 2.5f)
            {
                closestDistance = distance;
                closest = lever;
            }
        }

        if (closest != null && heldOre < 0 && input != null && input.enabled && input.Current.Interact && OreInView(view, local.transform, out _) < 0)
        {
            RequestToggle();
        }
    }

    private void HideLeverPrompts()
    {
        foreach (Lever lever in levers)
        {
            if (!string.IsNullOrEmpty(lever.ShownText))
            {
                lever.ShownText = string.Empty;
                lever.Prompt.text = string.Empty;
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
                localDirection = -localDirection;
            }

            localRunning = next;
        }
    }

    private void HandleDragging(PlayerNetwork local, float deltaTime)
    {
        PlayerInputReader input = local.GetComponent<PlayerInputReader>();
        bool holding = input != null && input.enabled && input.Current.InteractHeld;
        Transform view = local.transform.Find("CameraRoot");
        if (view == null)
        {
            view = local.transform;
        }

        if (!holding)
        {
            heldOre = -1;
            return;
        }

        if (heldOre < 0 && input.Current.Interact)
        {
            int ore = OreInView(view, local.transform, out float distance);
            if (ore >= 0)
            {
                heldOre = ore;
                holdDistance = Mathf.Clamp(distance, 1.8f, 3f);
                holdSendTimer = 0f;
            }
        }

        if (heldOre < 0)
        {
            return;
        }

        Ore held = ores[heldOre];
        if (held.Stowed || (held.Root.position - view.position).sqrMagnitude > 36f)
        {
            heldOre = -1;
            return;
        }

        Vector3 target = view.position + view.forward * holdDistance;
        holdSendTimer -= deltaTime;
        if (holdSendTimer > 0f)
        {
            return;
        }

        holdSendTimer = HoldSendInterval;
        if (Networked)
        {
            TrainNet.Instance.SendHold(heldOre, target);
        }
        else if (IsAuthority)
        {
            ServerHold(heldOre, 0, target);
        }
    }

    private int OreInView(Transform view, Transform player, out float distance)
    {
        distance = 0f;
        RaycastHit[] hits = Physics.RaycastAll(view.position, view.forward, DragReach, ~0, QueryTriggerInteraction.Ignore);
        float best = float.MaxValue;
        int found = -1;
        foreach (RaycastHit hit in hits)
        {
            if (hit.collider.transform.IsChildOf(player) || hit.distance >= best)
            {
                continue;
            }

            best = hit.distance;
            found = -1;
            for (int i = 0; i < ores.Count; i++)
            {
                if (!ores[i].Stowed && hit.collider.transform == ores[i].Root)
                {
                    found = i;
                    break;
                }
            }
        }

        distance = best;
        return found;
    }

    private void UpdateOrePrompts(PlayerNetwork local)
    {
        Transform view = local != null ? local.transform.Find("CameraRoot") : null;
        for (int i = 0; i < ores.Count; i++)
        {
            Ore ore = ores[i];
            string text = string.Empty;
            if (!ore.Stowed && view != null && (ore.Root.position - view.position).sqrMagnitude <= PromptRange * PromptRange)
            {
                text = heldOre == i ? "DRAGGING" : "MOON ORE\nhold E to drag";
                ore.Prompt.transform.position = ore.Root.position + Vector3.up * 1.1f;
                ore.Prompt.transform.rotation = Quaternion.LookRotation(ore.Prompt.transform.position - view.position);
            }

            if (ore.Prompt.text != text)
            {
                ore.Prompt.text = text;
            }
        }
    }

    public void ServerHold(int index, ulong clientId, Vector3 target)
    {
        if (!IsAuthority || index < 0 || index >= ores.Count || ores[index].Stowed)
        {
            return;
        }

        Ore ore = ores[index];
        if ((ore.Root.position - target).sqrMagnitude > 36f)
        {
            return;
        }

        ore.HoldTargets[clientId] = target;
        ore.HoldTimes[clientId] = Time.time;
    }

    public bool OreNeedsSync(int index, out Vector3 position, out Quaternion rotation)
    {
        Ore ore = ores[index];
        position = ore.Root.position;
        rotation = ore.Root.rotation;
        if (ore.Stowed)
        {
            return false;
        }

        bool awake = !ore.Body.IsSleeping();
        bool send = awake || ore.WasAwake;
        ore.WasAwake = awake;
        return send;
    }

    public void ApplyOrePose(int index, Vector3 position, Quaternion rotation)
    {
        if (index < 0 || index >= ores.Count || ores[index].Stowed)
        {
            return;
        }

        ores[index].NetPosition = position;
        ores[index].NetRotation = rotation;
    }

    private void SmoothRemoteOre(float deltaTime)
    {
        if (IsAuthority)
        {
            return;
        }

        float blend = Mathf.Min(1f, deltaTime * 12f);
        foreach (Ore ore in ores)
        {
            if (ore.Stowed)
            {
                continue;
            }

            ore.Root.SetPositionAndRotation(Vector3.Lerp(ore.Root.position, ore.NetPosition, blend), Quaternion.Slerp(ore.Root.rotation, ore.NetRotation, blend));
        }
    }

    private void CheckStowing()
    {
        Transform cargo = cars[CargoCar];
        float halfWidth = CarWidth * 0.5f - 0.15f;
        float half = CarLength * 0.5f;
        for (int i = 0; i < ores.Count; i++)
        {
            Ore ore = ores[i];
            if (ore.Stowed)
            {
                continue;
            }

            Vector3 local = cargo.InverseTransformPoint(ore.Body.worldCenterOfMass);
            if (Mathf.Abs(local.x) < halfWidth && local.y > FloorTop && local.y < FloorTop + 1.7f && local.z > -half && local.z < half - 0.15f)
            {
                Vector3 localPosition = cargo.InverseTransformPoint(ore.Root.position);
                Quaternion localRotation = Quaternion.Inverse(cargo.rotation) * ore.Root.rotation;
                ApplyStow(i, localPosition, localRotation);
                if (Networked)
                {
                    TrainNet.Instance.SendStow(i, localPosition, localRotation);
                }

                if (MissionState.Instance != null)
                {
                    MissionState.Instance.AddScore(TrainSettings.OreValue);
                }
            }
        }
    }

    public void ApplyStow(int index, Vector3 localPosition, Quaternion localRotation)
    {
        if (index < 0 || index >= ores.Count || ores[index].Stowed)
        {
            return;
        }

        Ore ore = ores[index];
        ore.Stowed = true;
        ore.HoldTargets.Clear();
        ore.HoldTimes.Clear();
        if (heldOre == index)
        {
            heldOre = -1;
        }

        if (!ore.Body.isKinematic)
        {
            ore.Body.linearVelocity = Vector3.zero;
            ore.Body.angularVelocity = Vector3.zero;
        }

        ore.Body.collisionDetectionMode = CollisionDetectionMode.Discrete;
        ore.Body.isKinematic = true;
        ore.Body.interpolation = RigidbodyInterpolation.None;
        ore.Root.SetParent(cars[CargoCar], false);
        ore.Root.localPosition = localPosition;
        ore.Root.localRotation = localRotation;
        ore.Glow.range = 3f;
        ore.Prompt.text = string.Empty;
        carBodies[ore.Body] = CargoCar;
        stowedCount++;
        UpdateCargoLabel();
        SetCarLayers(CargoCar, carOutdoors[CargoCar]);
    }

    private void UpdateCargoLabel()
    {
        if (cargoLabel != null)
        {
            cargoLabel.text = "CARGO  " + stowedCount + " / " + ores.Count + " ORE";
        }
    }

    private void HitMonsters()
    {
        if (Mathf.Abs(speed) < 1.5f)
        {
            return;
        }

        Transform lead = speed > 0f ? cars[LocoCar] : cars[CargoCar];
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
