using System.Collections.Generic;
using UnityEngine;

public partial class TeamTrain
{
    public const int LocoPartsNeeded = 4;
    private const float PumpMoving = 0.05f;
    private const float StrokeBoost = 0.55f;
    private const float HelperBonus = 0.35f;
    private const float PartBonus = 0.1f;
    private const float PumpDrag = 0.2f;
    private const float PumpFriction = 0.08f;
    private const float StoredPumpMargin = 1.5f;
    private const float LoadForHalfPower = 300f;
    private const float StrokeTravel = 0.3f;
    private const float SpringSeconds = 0.8f;
    private const float PumpTilt = 20f;
    private const float PumpReach = 1.5f;
    private const float PumpServerReach = 3.2f;
    private const float PumpPivotHeight = 1.5f;
    private const float PumpStandZ = 1.85f;
    private const float ClackSpacing = 3.5f;

    private static readonly Color HandcarColor = new Color(0.78f, 0.17f, 0.13f);
    private static readonly string[] LocoPartNames = { "DRIVE MOTOR", "FIREBOX", "BOILER", "SMOKESTACK" };

    private bool handcar;
    private Transform pumpPivot;
    private float pumpAngle;
    private float pumpSpeed;
    private int pumpStrokes;
    private float lastStroke = -10f;
    private bool springPending;
    private int shownStrokes = -1;
    private int shownParts = -1;
    private float clackDistance;
    private readonly List<GameObject> locoPartPieces = new List<GameObject>();

    public bool IsHandcar => handcar;
    private float PumpSpeed => Networked && !Net.IsServer ? TrainNet.Instance.PumpSpeed : pumpSpeed;
    private int PumpStrokes => Networked && !Net.IsServer ? TrainNet.Instance.PumpStrokes : pumpStrokes;
    public static int LocoParts => ShopNet.Instance != null ? ShopNet.Instance.LocoParts : 0;

    public static bool DecideHandcar()
    {
        int mode = DevSettings.TrainDriveMode;
        if (mode == 1)
        {
            return true;
        }

        if (mode == 2)
        {
            return false;
        }

        return LocoParts < LocoPartsNeeded;
    }

    private void BuildHandcar(Transform t, Material paint, Material trim)
    {
        float half = CarLength * 0.5f;
        foreach (float side in new[] { -1f, 1f })
        {
            Part(t, "Skirt", new Vector3(side * (CarWidth * 0.5f - 0.05f), FloorTop - 0.35f, 0f), new Vector3(0.1f, 0.3f, CarLength), paint, false);
            Part(t, "EndBeam", new Vector3(0f, FloorTop - 0.35f, side * (half - 0.05f)), new Vector3(CarWidth, 0.3f, 0.1f), paint, false);
        }

        Part(t, "PumpBase", new Vector3(0f, FloorTop + 0.25f, 0f), new Vector3(1.2f, 0.5f, 1.3f), paint, true);
        float rise = PumpPivotHeight - 0.5f;
        float legLength = Mathf.Sqrt(rise * rise + 0.55f * 0.55f);
        foreach (float x in new[] { -0.42f, 0.42f })
        {
            foreach (float dz in new[] { -1f, 1f })
            {
                GameObject leg = Part(t, "PumpLeg", new Vector3(x, FloorTop + 0.5f + rise * 0.5f, dz * 0.275f), new Vector3(0.1f, legLength, 0.1f), paint, false);
                leg.transform.localRotation = Quaternion.Euler(Mathf.Atan2(-dz * 0.55f, rise) * Mathf.Rad2Deg, 0f, 0f);
            }
        }

        Part(t, "PumpBrace", new Vector3(0f, FloorTop + 1f, 0f), new Vector3(0.84f, 0.08f, 0.08f), paint, false);
        Part(t, "PumpAxle", new Vector3(0f, FloorTop + PumpPivotHeight, 0f), new Vector3(1f, 0.1f, 0.1f), trim, false);
        Wheel(t, new Vector3(0.66f, FloorTop + 0.55f, 0f), trim);
        Part(t, "PumpRod", new Vector3(0.66f, FloorTop + 1f, 0f), new Vector3(0.05f, 0.9f, 0.05f), trim, false);

        GameObject pivot = new GameObject("PumpPivot");
        pivot.transform.SetParent(t, false);
        pivot.transform.localPosition = new Vector3(0f, FloorTop + PumpPivotHeight + 0.05f, 0f);
        Part(pivot.transform, "PumpBar", Vector3.zero, new Vector3(0.12f, 0.08f, 2.7f), trim, false);
        Material grip = ElementalPuzzles.Tinted(new Color(0.95f, 0.85f, 0.2f), "Train_PumpGrip");
        foreach (float dz in new[] { -1f, 1f })
        {
            Part(pivot.transform, "PumpGrip", new Vector3(0f, 0f, dz * 1.3f), new Vector3(1f, 0.1f, 0.1f), grip, false);
        }

        pumpPivot = pivot.transform;
        pumpAngle = PumpTargetAngle(PumpStrokes);
        pumpPivot.localRotation = Quaternion.Euler(pumpAngle, 0f, 0f);

        Part(t, "Bumper", new Vector3(0f, 0.75f, half + 0.15f), new Vector3(2.6f, 0.35f, 0.3f), trim, true);
        AddLever(t, LocoCar, new Vector3(1.15f, FloorTop, half - 0.45f), trim);
        AddLever(t, LocoCar, new Vector3(-1.15f, FloorTop, half - 0.45f), trim).Direction = true;
        GuideConsole.Create(t, new Vector3(1.05f, FloorTop, -half + 0.55f), trim);

        Material lamp = RuntimeMaterials.Glow(new Color(1f, 0.85f, 0.55f), "Train_Lantern", 1.8f);
        Part(t, "Lantern", new Vector3(0f, FloorTop + 0.2f, half + 0.05f), new Vector3(0.35f, 0.3f, 0.12f), lamp, false);
        headlight = AddSpot(t, new Vector3(0f, FloorTop + 0.3f, half + 0.25f), Quaternion.LookRotation(new Vector3(0f, -0.08f, 1f)));
        headlight.intensity = 3.5f;
        headlight.range = 22f;
        headlight.spotAngle = 60f;
    }

    private static float PumpTargetAngle(int strokes)
    {
        return strokes % 2 == 0 ? -PumpTilt : PumpTilt;
    }

    private static bool EndIsUp(int end, int strokes)
    {
        return (strokes % 2 == 0) == (end == 0);
    }

    private Vector3 PumpStand(int end)
    {
        return cars[LocoCar].TransformPoint(new Vector3(0f, FloorTop, end == 0 ? PumpStandZ : -PumpStandZ));
    }

    private int NearestPumpEnd(Vector3 world, out float distance)
    {
        distance = float.MaxValue;
        int best = -1;
        if (!handcar || cars[LocoCar] == null)
        {
            return best;
        }

        for (int end = 0; end < 2; end++)
        {
            Vector3 offset = world - PumpStand(end);
            if (Mathf.Abs(offset.y) > 2f)
            {
                continue;
            }

            offset.y = 0f;
            float flat = offset.magnitude;
            if (flat <= PumpReach && flat < distance)
            {
                distance = flat;
                best = end;
            }
        }

        return best;
    }

    private void HandlePump(PlayerNetwork local, PlayerInputReader input, PlayerCarry carry, int end)
    {
        bool up = EndIsUp(end, PumpStrokes);
        string text;
        Color color;
        if (EventLeverText(out string eventText))
        {
            text = eventText;
            color = new Color(1f, 0.6f, 0.3f);
        }
        else if (up)
        {
            text = "PUMP [E]   (" + (Direction > 0 ? "FORWARD" : "REVERSE") + ")";
            color = GoColor;
        }
        else
        {
            text = "PUMP: WAIT FOR YOUR END TO COME UP   (a mech on the other end makes it faster)";
            color = new Color(0.75f, 0.75f, 0.75f);
        }

        ScreenPrompt.Show(text, color);
        bool handsFree = carry == null || !carry.IsCarryingPlayer;
        if (up && handsFree && input != null && input.enabled && input.Current.Interact && !leverHeld)
        {
            leverHeld = true;
            RequestPump(end, local.transform.position);
        }

        if (input == null || !input.Current.Interact)
        {
            leverHeld = false;
        }
    }

    private void RequestPump(int end, Vector3 from)
    {
        if (Networked)
        {
            TrainNet.Instance.PumpRpc(end);
        }
        else if (!Net.IsActive)
        {
            ServerPump(end, from);
        }
    }

    private void RequestBrake()
    {
        if (Networked)
        {
            TrainNet.Instance.BrakeRpc();
        }
        else if (!Net.IsActive)
        {
            ServerStopPump();
        }
    }

    public void ServerPump(int end, Vector3 pusher)
    {
        if (!handcar || !IsAuthority || cars[LocoCar] == null || end < 0 || end > 1)
        {
            return;
        }

        if (!EndIsUp(end, pumpStrokes) || Time.time - lastStroke < StrokeTravel)
        {
            return;
        }

        Vector3 stand = PumpStand(end);
        Vector3 offset = pusher - stand;
        if (Mathf.Abs(offset.y) > 3f)
        {
            return;
        }

        offset.y = 0f;
        if (offset.magnitude > PumpServerReach)
        {
            return;
        }

        int helpers = 0;
        foreach (PlayerMotor motor in PlayerMotor.All)
        {
            if (motor == null || motor.IsGhost || motor.IsDown)
            {
                continue;
            }

            Vector3 near = motor.transform.position - stand;
            if (Mathf.Abs(near.y) > 2.5f)
            {
                continue;
            }

            near.y = 0f;
            if (near.magnitude <= PumpReach + 0.3f)
            {
                helpers++;
            }
        }

        helpers = Mathf.Max(1, helpers);
        float boost = StrokeBoost * TopSpeed * (1f + HelperBonus * (helpers - 1)) * (1f + PartBonus * Mathf.Min(LocoParts, LocoPartsNeeded)) / (1f + stowedMass / LoadForHalfPower);
        pumpStrokes++;
        lastStroke = Time.time;
        springPending = true;
        pumpSpeed = Mathf.Min(TopSpeed, pumpSpeed + boost);
        Stealth.MakeNoise(stand, 7f);
        SyncPump();
    }

    public void ServerStopPump()
    {
        if (!IsAuthority)
        {
            return;
        }

        pumpSpeed = 0f;
        SyncPump();
    }

    private void SyncPump()
    {
        if (Networked && Net.IsServer)
        {
            TrainNet.Instance.ServerSyncPump(pumpSpeed, pumpStrokes);
        }
    }

    private void UpdateHandcar(float deltaTime)
    {
        if (Networked && !Net.IsServer && TrainNet.Instance.Handcar != handcar)
        {
            RebuildFront(TrainNet.Instance.Handcar);
        }

        if (!handcar)
        {
            return;
        }

        if (IsAuthority)
        {
            if (springPending && Time.time - lastStroke > SpringSeconds)
            {
                springPending = false;
                pumpStrokes++;
                lastStroke = Time.time;
            }

            pumpSpeed = Mathf.Max(0f, pumpSpeed - (pumpSpeed * PumpDrag + PumpFriction * TopSpeed) * deltaTime);
            pumpSpeed = Mathf.Min(pumpSpeed, Mathf.Abs(speed) + StoredPumpMargin + TopSpeed * 0.3f);
            if (pumpSpeed < PumpMoving)
            {
                pumpSpeed = 0f;
            }

            SyncPump();
        }

        int strokes = PumpStrokes;
        if (shownStrokes < 0)
        {
            shownStrokes = strokes;
        }

        if (pumpPivot != null)
        {
            if (strokes != shownStrokes)
            {
                shownStrokes = strokes;
                SynthSounds.PlayAt("creak", pumpPivot.position, 0.45f, strokes % 2 == 0 ? 1.25f : 1.05f, 25f);
            }

            pumpAngle = Mathf.MoveTowards(pumpAngle, PumpTargetAngle(strokes), 2f * PumpTilt / StrokeTravel * deltaTime);
            pumpPivot.localRotation = Quaternion.Euler(pumpAngle, 0f, 0f);
        }

        clackDistance += Mathf.Abs(speed) * deltaTime;
        if (clackDistance >= ClackSpacing)
        {
            clackDistance = 0f;
            SynthSounds.PlayAt("click", cars[LocoCar].position, 0.25f, 0.6f, 20f);
        }

        int parts = Mathf.Min(LocoParts, LocoPartsNeeded);
        if (parts != shownParts)
        {
            BuildLocoParts(parts);
        }
    }

    private void BuildLocoParts(int parts)
    {
        foreach (GameObject piece in locoPartPieces)
        {
            if (piece != null)
            {
                Destroy(piece);
            }
        }

        locoPartPieces.Clear();
        shownParts = parts;
        if (!handcar || cars[LocoCar] == null)
        {
            return;
        }

        Transform t = cars[LocoCar];
        float half = CarLength * 0.5f;
        Material iron = ElementalPuzzles.Tinted(new Color(0.25f, 0.26f, 0.28f), "Train_LocoPart");
        if (parts >= 1)
        {
            locoPartPieces.Add(Part(t, "LocoPart_Motor", new Vector3(0f, 0.72f, 0f), new Vector3(1f, 0.4f, 1.1f), iron, false));
        }

        if (parts >= 2)
        {
            locoPartPieces.Add(Part(t, "LocoPart_Firebox", new Vector3(-0.85f, FloorTop + 0.35f, -half + 0.55f), new Vector3(0.75f, 0.7f, 0.75f), iron, true));
            Material fire = RuntimeMaterials.Glow(new Color(1f, 0.45f, 0.1f), "Train_FireboxGlow", 1.5f);
            locoPartPieces.Add(Part(t, "LocoPart_FireboxDoor", new Vector3(-0.85f, FloorTop + 0.3f, -half + 0.94f), new Vector3(0.4f, 0.3f, 0.04f), fire, false));
        }

        if (parts >= 3)
        {
            GameObject boiler = Prims.Tube(t, "LocoPart_Boiler", new Vector3(0f, FloorTop + 0.42f, half - 0.55f), new Vector3(0.8f, 0.4f, 0.8f), iron, true);
            boiler.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            locoPartPieces.Add(boiler);
        }

        if (parts >= 4)
        {
            locoPartPieces.Add(Prims.Tube(t, "LocoPart_Smokestack", new Vector3(0f, FloorTop + 1.05f, half - 0.4f), new Vector3(0.3f, 0.3f, 0.3f), iron, false));
        }

        uint layers = carOutdoors[LocoCar] ? FacilityGenerator.OutdoorLightLayers : FacilityGenerator.CaveLightLayer;
        foreach (GameObject piece in locoPartPieces)
        {
            Prims.SetLayers(piece.transform, layers);
        }
    }

    private void ServerAwardTrainPart()
    {
        if (ShopNet.Instance == null)
        {
            return;
        }

        int before = ShopNet.Instance.LocoParts;
        if (before >= LocoPartsNeeded)
        {
            return;
        }

        int now = ShopNet.Instance.ServerAddLocoPart();
        if (now <= before)
        {
            return;
        }

        string part = LocoPartNames[Mathf.Clamp(now - 1, 0, LocoPartNames.Length - 1)];
        if (now >= LocoPartsNeeded)
        {
            Company("The station crew found the last locomotive part: a " + part + ". From the next level on, your crew rides a real locomotive.");
        }
        else
        {
            Company("The station crew salvaged a locomotive part for you: a " + part + " (" + now + " of " + LocoPartsNeeded + "). It's bolted to the handcar for now.");
        }
    }

    private void RebuildFront(bool value)
    {
        handcar = value;
        Transform old = cars[LocoCar];
        if (old != null)
        {
            List<Rigidbody> gone = new List<Rigidbody>();
            foreach (KeyValuePair<Rigidbody, int> pair in carBodies)
            {
                if (pair.Value == LocoCar)
                {
                    gone.Add(pair.Key);
                }
            }

            foreach (Rigidbody body in gone)
            {
                carBodies.Remove(body);
            }

            levers.RemoveAll(lever => lever.Car == LocoCar);
            netPieces.RemoveAll(piece => piece == null || piece.transform.IsChildOf(old));
            old.gameObject.SetActive(false);
            Destroy(old.gameObject);
        }

        headlight = null;
        engineSound = null;
        pumpPivot = null;
        locoPartPieces.Clear();
        shownParts = -1;
        shownStrokes = -1;
        builtUpgrades = -1;
        cars[LocoCar] = BuildCar(LocoCar);
        carOutdoors[LocoCar] = false;
        BuildNetFor(LocoCar);
        PlaceCars();
        Physics.SyncTransforms();
    }

    private void BuildGravityFloor(Transform t, float wallTop, float bayLength)
    {
        float half = CarLength * 0.5f;
        float middle = (BayFront - half) * 0.5f;
        float length = bayLength - 0.3f;
        Material field = RuntimeMaterials.Glow(new Color(0.45f, 0.35f, 1f), "Train_GravityFloor", 1.6f);
        foreach (float x in new[] { -0.85f, 0f, 0.85f })
        {
            Part(t, "GravityPlate", new Vector3(x, FloorTop + 0.01f, middle), new Vector3(0.5f, 0.02f, length), field, false);
        }

        for (float z = -half + 0.5f; z < BayFront - 0.2f; z += 1.1f)
        {
            Part(t, "GravityRung", new Vector3(0f, FloorTop + 0.012f, z), new Vector3(CarWidth - 0.5f, 0.02f, 0.08f), field, false);
        }

        foreach (float side in new[] { -1f, 1f })
        {
            Part(t, "GravityFillLine", new Vector3(side * (CarWidth * 0.5f - 0.16f), wallTop - 0.05f, middle), new Vector3(0.02f, 0.05f, length), field, false);
        }

        Part(t, "GravityFillLine", new Vector3(0f, wallTop - 0.05f, BayFront - 0.01f), new Vector3(CarWidth - 0.3f, 0.05f, 0.02f), field, false);
    }

    public bool InGravityField(Vector3 world)
    {
        if (cars[CargoIndex] == null || !InCargoBay(world))
        {
            return false;
        }

        return cars[CargoIndex].InverseTransformPoint(world).y < FloorTop + BayWallHeight;
    }
}
