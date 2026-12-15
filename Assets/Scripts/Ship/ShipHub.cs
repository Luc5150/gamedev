using UnityEngine;

public class ShipHub : MonoBehaviour
{
    private const float HallHalfWidth = 8f;
    private const float HallHalfLength = 10f;
    private const float WallHeight = 4f;
    private const float WallThickness = 0.5f;
    private const float DoorWidth = 3f;
    private const float DoorHeight = 3f;
    private const float ButtonReach = 2.5f;
    private const int LeftWingRuns = 1;
    private const int BackRoomRuns = 3;

    private static readonly Color ButtonReadyColor = new Color(0.9f, 0.15f, 0.1f);
    private static readonly Color ButtonUsedColor = new Color(0.35f, 0.35f, 0.35f);
    private static readonly Color ScreenColor = new Color(0.08f, 0.1f, 0.12f);
    private static readonly Color ScreenTextColor = new Color(0.3f, 1f, 0.45f);
    private static readonly Color PromptTextColor = new Color(0.1f, 0.1f, 0.12f);
    private static readonly Color BarrierColor = new Color(0.55f, 0.12f, 0.1f);
    private static readonly Color BarrierTextColor = new Color(1f, 0.85f, 0.2f);
    private static readonly Color WingFloorColor = new Color(0.45f, 0.62f, 0.75f);
    private static readonly Color HallFloorColor = new Color(0.5f, 0.52f, 0.55f);
    private static readonly Color HullColor = new Color(0.42f, 0.5f, 0.6f);

    private Transform button;
    private Transform grappleStand;
    private TextMesh grappleText;
    private Transform grappleHook;
    private Renderer buttonRenderer;
    private TextMesh promptText;
    private readonly Transform[] armoryRacks = new Transform[3];
    private readonly Transform[] armoryModels = new Transform[3];
    private readonly TextMesh[] armoryTexts = new TextMesh[3];
    private Material barrierMaterial;
    private Material buttonReadyMaterial;
    private Material buttonUsedMaterial;
    private Material floorSource;
    private Material wallSource;
    private int builtRuns = -1;
    private bool showingLaunched;
    private Transform resetButton;
    private TextMesh resetText;
    private float resetConfirmTimer;

    public static ShipHub Instance { get; private set; }

    public static ShipHub Create(Vector3 position, Material floorMaterial, Material wallMaterial)
    {
        ShipHub hub = new GameObject("Ship").AddComponent<ShipHub>();
        hub.transform.position = position;
        hub.floorSource = floorMaterial;
        hub.wallSource = wallMaterial;
        hub.Rebuild(CurrentRuns());
        return hub;
    }

    public static Pose SpotFor(int playerIndex)
    {
        if (Instance == null)
        {
            return new Pose(Vector3.up, Quaternion.identity);
        }

        Vector3 offset = SpawnSpots.Offset(playerIndex);
        Vector3 local = new Vector3(offset.x, 0.05f, -5f - offset.z);
        return new Pose(Instance.transform.TransformPoint(local), Instance.transform.rotation);
    }

    private static int CurrentRuns()
    {
        return RunDirector.Instance != null ? RunDirector.Instance.RunsCompleted : RunCounter.Completed;
    }

    private void Awake()
    {
        Instance = this;
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }

    private void Rebuild(int runs)
    {
        for (int i = transform.childCount - 1; i >= 0; i--)
        {
            Destroy(transform.GetChild(i).gameObject);
        }

        builtRuns = runs;
        showingLaunched = false;
        Build(runs, floorSource, wallSource);
        SoftShapes.Soften(transform);
    }

    private void Build(int runs, Material floorMaterial, Material wallMaterial)
    {
        float edgeX = HallHalfWidth + WallThickness * 0.5f;
        float edgeZ = HallHalfLength + WallThickness * 0.5f;
        Material wingFloor = SurfaceKit.Tinted(SurfaceKit.TreadPlate, WingFloorColor, "ShipWingFloor", floorMaterial);
        Material hallFloor = SurfaceKit.Tinted(SurfaceKit.TreadPlate, HallFloorColor, "ShipHallFloor", floorMaterial);
        Material hull = SurfaceKit.Tinted(SurfaceKit.HullPanel, HullColor, "ShipHullPanel", wallMaterial);
        if (barrierMaterial == null)
        {
            barrierMaterial = Tinted(wallMaterial, BarrierColor, "ShipBarrierRed");
        }


        Block("Hall_Floor", new Vector3(0f, -0.25f, 0f), new Vector3(edgeX * 2f + WallThickness, 0.5f, edgeZ * 2f + WallThickness), hallFloor);
        Wall("Hall_Wall_Front", new Vector3(-edgeX, 0f, edgeZ), new Vector3(edgeX, 0f, edgeZ), false, hull);
        Wall("Hall_Wall_Back", new Vector3(-edgeX, 0f, -edgeZ), new Vector3(edgeX, 0f, -edgeZ), true, hull);
        Wall("Hall_Wall_Left", new Vector3(-edgeX, 0f, -edgeZ), new Vector3(-edgeX, 0f, edgeZ), true, hull);
        Wall("Hall_Wall_Right", new Vector3(edgeX, 0f, -edgeZ), new Vector3(edgeX, 0f, edgeZ), true, hull);

        float wingFar = edgeX + 8.5f;
        float wingNear = edgeX + WallThickness * 0.5f;
        Block("LeftWing_Floor", new Vector3(-(wingNear + wingFar) * 0.5f, -0.25f, 0f), new Vector3(wingFar - wingNear, 0.5f, 11f), wingFloor);
        Wall("LeftWing_Wall_Out", new Vector3(-wingFar, 0f, -5.5f), new Vector3(-wingFar, 0f, 5.5f), false, hull);
        Wall("LeftWing_Wall_N", new Vector3(-wingFar, 0f, 5.5f), new Vector3(-edgeX, 0f, 5.5f), false, hull);
        Wall("LeftWing_Wall_S", new Vector3(-wingFar, 0f, -5.5f), new Vector3(-edgeX, 0f, -5.5f), false, hull);
        Lock("LeftWing", new Vector3(-edgeX, 0f, 0f), Vector3.forward, Vector3.right, LeftWingRuns, runs);
        BuildGrappleStand(new Vector3(-wingFar + 2f, 0f, 0f), wallMaterial);

        Block("RightWing_Floor", new Vector3((wingNear + wingFar) * 0.5f, -0.25f, 0f), new Vector3(wingFar - wingNear, 0.5f, 11f), wingFloor);
        Wall("RightWing_Wall_Out", new Vector3(wingFar, 0f, -5.5f), new Vector3(wingFar, 0f, 5.5f), false, hull);
        Wall("RightWing_Wall_N", new Vector3(edgeX, 0f, 5.5f), new Vector3(wingFar, 0f, 5.5f), false, hull);
        Wall("RightWing_Wall_S", new Vector3(edgeX, 0f, -5.5f), new Vector3(wingFar, 0f, -5.5f), false, hull);
        BuildArmory(wingFar, wallMaterial);
        ShipShop.Create(transform, new Vector3(-edgeX + 1.1f, 0f, 3.2f), Quaternion.Euler(0f, 90f, 0f));

        float backFar = edgeZ + 8.5f;
        float backNear = edgeZ + WallThickness * 0.5f;
        Block("BackRoom_Floor", new Vector3(0f, -0.25f, -(backNear + backFar) * 0.5f), new Vector3(11f, 0.5f, backFar - backNear), wingFloor);
        Wall("BackRoom_Wall_Out", new Vector3(-5.5f, 0f, -backFar), new Vector3(5.5f, 0f, -backFar), false, hull);
        Wall("BackRoom_Wall_W", new Vector3(-5.5f, 0f, -backFar), new Vector3(-5.5f, 0f, -edgeZ), false, hull);
        Wall("BackRoom_Wall_E", new Vector3(5.5f, 0f, -backFar), new Vector3(5.5f, 0f, -edgeZ), false, hull);
        Lock("BackRoom", new Vector3(0f, 0f, -edgeZ), Vector3.right, Vector3.forward, BackRoomRuns, runs);

        Block("Console", new Vector3(0f, 0.5f, 7f), new Vector3(1.4f, 1f, 0.8f), wallMaterial);
        if (buttonReadyMaterial == null)
        {
            buttonReadyMaterial = Tinted(wallMaterial, ButtonReadyColor, "ShipButtonRed");
            buttonUsedMaterial = Tinted(wallMaterial, ButtonUsedColor, "ShipButtonGrey");
        }

        GameObject buttonObject = Block("LaunchButton", new Vector3(0f, 1.1f, 7f), new Vector3(0.6f, 0.2f, 0.6f), buttonReadyMaterial);
        button = buttonObject.transform;
        buttonRenderer = buttonObject.GetComponent<Renderer>();

        Block("RunScreen", new Vector3(0f, 2.7f, HallHalfLength - 0.05f), new Vector3(5f, 1.8f, 0.1f), Tinted(wallMaterial, ScreenColor, "ShipScreenDark"));
        Label("RunCounterText", new Vector3(0f, 2.7f, HallHalfLength - 0.15f), Quaternion.identity, "RUNS COMPLETED\n" + runs, 0.045f, ScreenTextColor);
        promptText = Label("PromptText", new Vector3(0f, 1.6f, 7f), Quaternion.identity, "Press E to launch", 0.018f, PromptTextColor);

        Block("ResetConsole", new Vector3(5.5f, 0.5f, 7f), new Vector3(1f, 1f, 0.8f), wallMaterial);
        resetButton = Block("ResetRunButton", new Vector3(5.5f, 1.1f, 7f), new Vector3(0.45f, 0.2f, 0.45f), Tinted(wallMaterial, new Color(0.95f, 0.75f, 0.1f), "ShipButtonYellow")).transform;
        resetText = Label("ResetRunText", new Vector3(5.5f, 1.6f, 7f), Quaternion.identity, "Reset Run", 0.016f, PromptTextColor);
    }

    private void BuildGrappleStand(Vector3 localPosition, Material wallMaterial)
    {
        GameObject stand = Block("GrappleStand", localPosition + Vector3.up * 0.5f, new Vector3(1f, 1f, 1f), wallMaterial);
        grappleStand = stand.transform;

        Material hookMaterial = Tinted(wallMaterial, new Color(0.2f, 0.9f, 1f), "GrappleHookCyan");
        GameObject hook = new GameObject("GrappleHook");
        hook.transform.SetParent(transform, false);
        hook.transform.localPosition = localPosition + Vector3.up * 1.4f;
        grappleHook = hook.transform;
        Piece(hook.transform, new Vector3(0f, 0f, 0f), new Vector3(0.12f, 0.12f, 0.7f), Quaternion.identity, hookMaterial);
        Piece(hook.transform, new Vector3(0f, 0.12f, 0.35f), new Vector3(0.08f, 0.3f, 0.08f), Quaternion.Euler(30f, 0f, 0f), hookMaterial);
        Piece(hook.transform, new Vector3(0f, -0.12f, 0.35f), new Vector3(0.08f, 0.3f, 0.08f), Quaternion.Euler(-30f, 0f, 0f), hookMaterial);

        grappleText = Label("GrappleText", localPosition + new Vector3(1.2f, 2.1f, 0f), Quaternion.LookRotation(Vector3.left), "GRAPPLE HOOK\nPress E to take", 0.02f, BarrierTextColor);
    }

    private void BuildArmory(float wingFar, Material wallMaterial)
    {
        Label("Armory_Sign", new Vector3(wingFar - 0.3f, 3.3f, 0f), Quaternion.LookRotation(Vector3.right), "ARMORY", 0.03f, BarrierTextColor);

        Material handle = Tinted(wallMaterial, new Color(0.15f, 0.15f, 0.18f), "ArmoryHandleDark");
        Material batWood = Tinted(wallMaterial, new Color(0.45f, 0.28f, 0.12f), "ArmoryBatBrown");
        Material clubHead = Tinted(wallMaterial, new Color(0.35f, 0.55f, 0.85f), "ArmoryClubBlue");
        Material hammerHead = Tinted(wallMaterial, new Color(0.6f, 0.2f, 0.85f), "ArmoryHammerPurple");
        float[] spots = { 3.5f, 0f, -3.5f };

        for (int i = 0; i < 3; i++)
        {
            Vector3 basePosition = new Vector3(wingFar - 1.8f, 0f, spots[i]);
            GameObject rack = Block("Armory_Rack_" + (i + 1), basePosition + Vector3.up * 0.45f, new Vector3(0.9f, 0.9f, 0.9f), wallMaterial);
            armoryRacks[i] = rack.transform;

            GameObject model = new GameObject("Armory_Weapon_" + (i + 1));
            model.transform.SetParent(transform, false);
            model.transform.localPosition = basePosition + Vector3.up * 1.35f;
            armoryModels[i] = model.transform;

            if (i == 0)
            {
                Piece(model.transform, Vector3.zero, new Vector3(0.08f, 0.08f, 0.9f), Quaternion.identity, batWood);
            }
            else if (i == 1)
            {
                Piece(model.transform, new Vector3(0f, 0f, -0.2f), new Vector3(0.07f, 0.07f, 0.6f), Quaternion.identity, handle);
                Piece(model.transform, new Vector3(0f, 0f, 0.3f), new Vector3(0.2f, 0.2f, 0.45f), Quaternion.identity, clubHead);
            }
            else
            {
                Piece(model.transform, new Vector3(0f, 0f, -0.1f), new Vector3(0.08f, 0.08f, 0.9f), Quaternion.identity, handle);
                Piece(model.transform, new Vector3(0f, 0f, 0.4f), new Vector3(0.6f, 0.3f, 0.3f), Quaternion.identity, hammerHead);
            }

            armoryTexts[i] = Label("Armory_Text_" + (i + 1), basePosition + Vector3.up * 2.35f, Quaternion.LookRotation(Vector3.right), string.Empty, 0.016f, BarrierTextColor);
        }
    }

    private void UpdateArmory(PlayerNetwork local)
    {
        if (armoryRacks[0] == null)
        {
            return;
        }

        PlayerMelee melee = local != null ? local.GetComponent<PlayerMelee>() : null;
        int closest = -1;
        float closestDistance = ButtonReach;
        for (int i = 0; i < armoryRacks.Length; i++)
        {
            armoryModels[i].Rotate(0f, 50f * Time.deltaTime, 0f, Space.World);
            if (local == null)
            {
                continue;
            }

            Vector3 offset = local.transform.position - armoryRacks[i].position;
            offset.y = 0f;
            if (offset.magnitude <= closestDistance)
            {
                closestDistance = offset.magnitude;
                closest = i;
            }
        }

        for (int i = 0; i < armoryTexts.Length; i++)
        {
            string name = melee != null ? melee.TierName(i).ToUpperInvariant() : "WEAPON";
            string damage = melee != null ? melee.TierDamage(i) + " damage" : string.Empty;
            string state = melee != null && melee.ChosenTier == i ? "EQUIPPED" : "Press E to equip";
            string text = name + "\n" + damage + "\n" + state;
            if (armoryTexts[i].text != text)
            {
                armoryTexts[i].text = text;
            }
        }

        if (closest < 0 || melee == null || local.Motor == null || local.Motor.IsDown)
        {
            return;
        }

        PlayerInputReader input = local.GetComponent<PlayerInputReader>();
        if (input != null && input.enabled && input.Current.Interact)
        {
            melee.Choose(closest);
        }
    }

    private void Piece(Transform parent, Vector3 localPosition, Vector3 scale, Quaternion rotation, Material material)
    {
        GameObject piece = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Destroy(piece.GetComponent<Collider>());
        piece.transform.SetParent(parent, false);
        piece.transform.localPosition = localPosition;
        piece.transform.localRotation = rotation;
        piece.transform.localScale = scale;
        piece.GetComponent<Renderer>().sharedMaterial = material;
    }

    private void UpdateGrappleStand(PlayerNetwork local)
    {
        if (grappleStand == null)
        {
            return;
        }

        grappleHook.Rotate(0f, 60f * Time.deltaTime, 0f, Space.World);
        PlayerGrapple grapple = local != null ? local.GetComponent<PlayerGrapple>() : null;
        bool owned = grapple != null && grapple.HasGrapple;
        string text = owned ? "GRAPPLE HOOK\nYou have it! Press Q to use" : "GRAPPLE HOOK\nPress E to take";
        if (grappleText.text != text)
        {
            grappleText.text = text;
        }

        if (owned || local == null || local.Motor == null || local.Motor.IsDown)
        {
            return;
        }

        Vector3 offset = local.transform.position - grappleStand.position;
        offset.y = 0f;
        PlayerInputReader input = local.GetComponent<PlayerInputReader>();
        if (offset.magnitude <= ButtonReach && input != null && input.enabled && input.Current.Interact)
        {
            grapple.Give();
        }
    }

    private void Wall(string wallName, Vector3 from, Vector3 to, bool hasDoor, Material material)
    {
        Vector3 along = (to - from).normalized;
        float length = (to - from).magnitude + WallThickness;
        Vector3 middle = (from + to) * 0.5f;

        if (!hasDoor)
        {
            Block(wallName, middle + Vector3.up * WallHeight * 0.5f, WallScale(along, length, WallHeight), material);
            return;
        }

        float piece = (length - DoorWidth) * 0.5f;
        float offset = DoorWidth * 0.5f + piece * 0.5f;
        Block(wallName, middle - along * offset + Vector3.up * WallHeight * 0.5f, WallScale(along, piece, WallHeight), material);
        Block(wallName, middle + along * offset + Vector3.up * WallHeight * 0.5f, WallScale(along, piece, WallHeight), material);
        float lintel = WallHeight - DoorHeight;
        Block(wallName + "_Top", middle + Vector3.up * (DoorHeight + lintel * 0.5f), WallScale(along, DoorWidth, lintel), material);
    }

    private void Lock(string areaName, Vector3 doorCenter, Vector3 along, Vector3 intoHall, int runsNeeded, int runsDone)
    {
        if (runsDone >= runsNeeded)
        {
            return;
        }

        Block(areaName + "_Barrier", doorCenter + Vector3.up * DoorHeight * 0.5f, WallScale(along, DoorWidth, DoorHeight), barrierMaterial);
        int runsLeft = runsNeeded - runsDone;
        string text = "LOCKED\n" + runsLeft + (runsLeft == 1 ? " more run" : " more runs");
        Label(areaName + "_LockText", doorCenter + intoHall * (WallThickness * 0.5f + 0.05f) + Vector3.up * 1.6f, Quaternion.LookRotation(-intoHall), text, 0.025f, BarrierTextColor);
    }

    private static Vector3 WallScale(Vector3 along, float length, float height)
    {
        if (Mathf.Abs(along.x) > 0.5f)
        {
            return new Vector3(length, height, WallThickness);
        }

        return new Vector3(WallThickness, height, length);
    }

    private void Update()
    {
        int runs = CurrentRuns();
        if (runs != builtRuns)
        {
            Rebuild(runs);
            return;
        }

        UpdateGrappleStand(PlayerNetwork.Local);
        UpdateArmory(PlayerNetwork.Local);
        UpdateResetButton(PlayerNetwork.Local);

        bool launched = RunDirector.Instance != null && RunDirector.Instance.RunInProgress;
        int nextLevel = RunDirector.Instance != null ? RunDirector.Instance.Level : 0;
        string label = launched ? "Launched" : nextLevel > 0 ? "Press E to launch level " + nextLevel + " of " + RunDirector.Instance.LevelsInRun : "Press E to start a new run";
        if (button != null && promptText != null && promptText.text != label)
        {
            showingLaunched = launched;
            buttonRenderer.sharedMaterial = launched ? buttonUsedMaterial : buttonReadyMaterial;
            promptText.text = label;
        }

        if (launched || button == null || RunDirector.Instance == null)
        {
            return;
        }

        PlayerNetwork local = PlayerNetwork.Local;
        if (local == null || local.Motor == null || local.Motor.IsDown)
        {
            return;
        }

        Vector3 offset = local.transform.position - button.position;
        offset.y = 0f;
        if (offset.magnitude > ButtonReach)
        {
            return;
        }

        PlayerInputReader input = local.GetComponent<PlayerInputReader>();
        if (input != null && input.enabled && input.Current.Interact)
        {
            RunDirector.Instance.RequestLaunchRpc();
        }
    }

    private void UpdateResetButton(PlayerNetwork local)
    {
        if (resetButton == null || resetText == null || RunDirector.Instance == null)
        {
            return;
        }

        if (resetConfirmTimer > 0f)
        {
            resetConfirmTimer -= Time.deltaTime;
        }

        bool midRun = RunDirector.Instance.MidRun || RunDirector.Instance.RunInProgress;
        string label = !midRun ? "Reset Run\n(no run going)" : resetConfirmTimer > 0f ? "Press E again\nto RESET the run" : "Press E to\nReset Run";
        if (resetText.text != label)
        {
            resetText.text = label;
        }

        if (!midRun || local == null || local.Motor == null || local.Motor.IsDown)
        {
            return;
        }

        Vector3 offset = local.transform.position - resetButton.position;
        offset.y = 0f;
        if (offset.magnitude > ButtonReach)
        {
            return;
        }

        PlayerInputReader input = local.GetComponent<PlayerInputReader>();
        if (input == null || !input.enabled || !input.Current.Interact)
        {
            return;
        }

        if (resetConfirmTimer > 0f)
        {
            resetConfirmTimer = 0f;
            RunDirector.Instance.RequestResetRunRpc();
            SynthSounds.PlayAt("click", resetButton.position, 0.6f);
        }
        else
        {
            resetConfirmTimer = 3f;
        }
    }

    private GameObject Block(string blockName, Vector3 localPosition, Vector3 scale, Material material)
    {
        GameObject block = GameObject.CreatePrimitive(PrimitiveType.Cube);
        block.name = blockName;
        block.transform.SetParent(transform, false);
        block.transform.localPosition = localPosition;
        block.transform.localScale = scale;
        if (material != null)
        {
            block.GetComponent<Renderer>().sharedMaterial = material;
            SurfaceKit.FitCube(block);
        }

        return block;
    }

    private TextMesh Label(string labelName, Vector3 localPosition, Quaternion localRotation, string text, float size, Color color)
    {
        GameObject labelObject = new GameObject(labelName);
        labelObject.transform.SetParent(transform, false);
        labelObject.transform.localPosition = localPosition;
        labelObject.transform.localRotation = localRotation;

        Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        TextMesh label = labelObject.AddComponent<TextMesh>();
        label.font = font;
        label.text = text;
        label.fontSize = 100;
        label.characterSize = size;
        label.anchor = TextAnchor.MiddleCenter;
        label.alignment = TextAlignment.Center;
        label.color = color;
        labelObject.GetComponent<MeshRenderer>().sharedMaterial = WorldTextMaterial.For(font);
        return label;
    }

    private static Material Tinted(Material source, Color color, string materialName)
    {
        Material material;
        if (source != null)
        {
            material = new Material(source);
        }
        else
        {
            material = new Material(RuntimeMaterials.Lit(color, materialName));
        }

        material.name = materialName;
        material.color = color;
        return material;
    }
}
