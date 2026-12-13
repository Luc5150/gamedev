using System.Collections.Generic;
using UnityEngine;

public enum TrainEventKind
{
    None,
    Boulder,
    LostPart,
    Ravine
}

public static class TrainEvents
{
    public const int SparePartId = 1450;

    public static TrainEventKind Active { get; set; }

    public static TrainEventKind FromSeed(int seed)
    {
        return (TrainEventKind)((seed >> 11) & 3);
    }
}

public partial class TeamTrain
{
    private const float CrawlSpeed = 1.2f;
    private const float PushReach = 3.8f;
    private const float SoloPushRate = 0.1f;
    private const float TeamPushRate = 0.4f;
    private const float EmptySeconds = 2f;
    private const float EjectSeconds = 9f;
    private const float RepairReach = 4.5f;

    private static string companyLine = string.Empty;
    private static float companyTimer;
    private static GUIStyle companyStyle;

    private TrainEventKind eventKind;
    private int localEventStage;
    private float localEventProgress;
    private bool localFast;
    private int seenStage;

    private Barrier boulderBarrier;
    private Transform boulder;
    private Vector3 boulderHome;
    private Vector3 boulderSide;
    private float boulderGone01;
    private bool boulderBlasted;
    private float pushSendTimer;
    private float serverPushProgress;
    private readonly Dictionary<ulong, float> pushers = new Dictionary<ulong, float>();

    private float breakS;
    private Transform beacon;

    private Barrier ravineA;
    private Barrier ravineB;
    private Vector3 spanFrom;
    private Vector3 spanTo;
    private int crossDirection = 1;
    private float emptyTimer;
    private float waitTimer;
    private float warnTimer;
    private float creakTimer;
    private readonly Dictionary<PlayerMotor, float> deckTimers = new Dictionary<PlayerMotor, float>();

    private Vector3 lastCargoVelocity;
    private Vector3 smoothCargoAccel;
    private bool hasCargoVelocity;
    private float crashCooldown;

    public TrainEventKind EventKind => eventKind;
    public int EventStage => Networked ? TrainNet.Instance.EventStage : localEventStage;
    private float EventProgress => Networked ? TrainNet.Instance.EventProgress : localEventProgress;
    public bool FastThrottle => Networked ? TrainNet.Instance.FastThrottle : localFast;

    public static void ShowCompanyLine(string line)
    {
        companyLine = line;
        companyTimer = 8f;
        SynthSounds.Play2D("company", 0.6f);
        SynthSounds.Play2D("radio", 0.5f, 0.8f);
    }

    public static void PlayCrash(Vector3 at, float strength)
    {
        if (strength <= 0.01f)
        {
            SynthSounds.PlayAt("creak", at, 0.9f, Random.Range(0.8f, 1.1f), 45f);
            return;
        }

        SynthSounds.PlayAt("boom", at, Mathf.Clamp01(0.4f + strength * 0.12f), 1.3f, 60f);
        SynthSounds.PlayAt("clatter", at + Vector3.up, 0.9f, 0.8f, 40f);
        PlayerNetwork local = PlayerNetwork.Local;
        if (local != null && Vector3.Distance(local.transform.position, at) < 30f)
        {
            HazardFx.Shake(Mathf.Clamp(strength * 0.08f, 0.1f, 0.6f), 0.5f);
        }
    }

    private void Company(string line)
    {
        if (Networked)
        {
            TrainNet.Instance.ServerCompany(line);
        }
        else if (!Net.IsActive)
        {
            ShowCompanyLine(line);
        }
    }

    private void SetEventStage(int stage)
    {
        if (Networked)
        {
            TrainNet.Instance.ServerSetEventStage(stage);
        }
        else
        {
            localEventStage = stage;
        }
    }

    private void SetEventProgress(float progress)
    {
        if (Networked)
        {
            TrainNet.Instance.ServerSetEventProgress(progress);
        }
        else
        {
            localEventProgress = progress;
        }
    }

    private void SetRunning(bool value)
    {
        if (Networked)
        {
            TrainNet.Instance.ServerSetRunning(value);
        }
        else
        {
            localRunning = value;
        }
    }

    private void RequestThrottle()
    {
        if (Networked)
        {
            TrainNet.Instance.ThrottleRpc();
        }
        else if (!Net.IsActive)
        {
            localFast = !localFast;
        }
    }

    public bool EventHoldsTrain()
    {
        return eventKind == TrainEventKind.LostPart && EventStage == 1;
    }

    private float EventSpeedCap()
    {
        return eventKind == TrainEventKind.Ravine && EventStage == 2 ? CrawlSpeed : float.MaxValue;
    }

    private bool EventBarrierOpen(Barrier barrier)
    {
        if (barrier == boulderBarrier)
        {
            return EventStage >= 1;
        }

        return EventStage == 2;
    }

    private string EventBarrierText(Barrier barrier)
    {
        if (barrier == boulderBarrier)
        {
            return "BOULDER ON THE TRACK: PUSH IT OFF (HOLD E, TWO MECHS ARE FASTER) OR BLOW IT UP";
        }

        return "RICKETY BRIDGE: EVERYBODY OFF, THE TRAIN CROSSES ALONE";
    }

    private bool EventLeverText(out string text)
    {
        text = string.Empty;
        int stage = EventStage;
        if (eventKind == TrainEventKind.LostPart && stage == 1)
        {
            text = "BROKEN DOWN: BRING THE SPARE DRIVE GEAR (ORANGE BEACON) TO THE " + (handcar ? "HANDCAR" : "LOCOMOTIVE");
        }
        else if (eventKind == TrainEventKind.Ravine && stage == 1)
        {
            text = "EVERYBODY OFF! THE BRIDGE ONLY HOLDS AN EMPTY TRAIN";
        }
        else if (eventKind == TrainEventKind.Ravine && stage == 2)
        {
            text = "THE TRAIN IS CROSSING ALONE. GET OFF AND FIND ANOTHER WAY AROUND";
        }

        return text.Length > 0;
    }

    private void BuildEvent(int seed, Material trim, Material stripe)
    {
        eventKind = TrainEvents.FromSeed(layout.Seed);
        if (eventKind == TrainEventKind.Ravine && !BuildRavine(trim, stripe))
        {
            eventKind = TrainEventKind.Boulder;
        }

        if (eventKind == TrainEventKind.Boulder && !BuildBoulder(seed))
        {
            eventKind = TrainEventKind.None;
        }

        if (eventKind == TrainEventKind.LostPart && !SetupLostPart(seed))
        {
            eventKind = TrainEventKind.None;
        }

        TrainEvents.Active = eventKind;
        seenStage = 0;
    }

    private bool EventWindow(out float from, out float to)
    {
        float vipS = mainTrack.NearestS(layout.VipGatePoint);
        from = Mathf.Max(junctionMain + 25f, RearMargin + TrainLength + 20f);
        to = Mathf.Min(vipS - 25f, mainTrack.Length - TrainLength - 30f);
        return to > from + 10f;
    }

    private bool NearOtherStop(float s, float margin)
    {
        foreach (Barrier barrier in barriers)
        {
            if (Mathf.Abs(mainTrack.NearestS(barrier.World) - s) < margin)
            {
                return true;
            }
        }

        foreach (Vector3 stop in layout.PassengerPoints)
        {
            if (Mathf.Abs(mainTrack.NearestS(stop) - s) < margin)
            {
                return true;
            }
        }

        return false;
    }

    private bool BuildBoulder(int seed)
    {
        if (!EventWindow(out float from, out float to))
        {
            return false;
        }

        float best = -1f;
        float bestS = Mathf.Lerp(from, to, 0.4f);
        for (float s = from; s <= to; s += 2f)
        {
            if (NearOtherStop(s + 9f, 30f))
            {
                continue;
            }

            float turn = Vector3.Angle(mainTrack.TangentAt(s - 8f), mainTrack.TangentAt(s + 8f));
            if (turn > best)
            {
                best = turn;
                bestS = s;
            }
        }

        float at = Mathf.Clamp(bestS + 9f, from, to);
        if (NearOtherStop(at, 30f))
        {
            return false;
        }

        Vector3 point = mainTrack.PointAt(at);
        System.Random random = new System.Random(seed ^ 0x2b0b);
        Material rock = ElementalPuzzles.Tinted(new Color(0.4f, 0.37f, 0.35f), "Train_Boulder");
        GameObject root = new GameObject("TrackBoulder");
        root.transform.SetParent(transform, false);
        root.transform.position = point + Vector3.up * 1.35f;
        root.transform.rotation = Quaternion.Euler(0f, (float)random.NextDouble() * 360f, 0f);
        GameObject body = Prims.Ball(root.transform, "BoulderBody", Vector3.zero, new Vector3(3.1f, 2.6f, 2.9f), rock, true);
        body.GetComponent<Renderer>().renderingLayerMask = FacilityGenerator.CaveLightLayer;
        for (int i = 0; i < 4; i++)
        {
            Vector3 offset = new Vector3((float)random.NextDouble() - 0.5f, (float)random.NextDouble() * 0.6f, (float)random.NextDouble() - 0.5f) * 2f;
            GameObject lump = Prims.Box(root.transform, "BoulderLump", offset, Vector3.one * (0.7f + (float)random.NextDouble() * 0.5f), rock);
            lump.transform.localRotation = Quaternion.Euler((float)random.NextDouble() * 90f, (float)random.NextDouble() * 90f, 0f);
        }

        ApplyLayers(root.transform, FacilityGenerator.CaveLightLayer);
        boulder = root.transform;
        boulderHome = root.transform.position;
        boulderSide = mainTrack.FlatRightAt(at) * (random.Next(2) == 0 ? 1f : -1f);
        boulderBarrier = new Barrier { World = point, Event = true, Surprise = true };
        barriers.Add(boulderBarrier);
        return true;
    }

    private bool SetupLostPart(int seed)
    {
        if (!EventWindow(out float from, out float to))
        {
            return false;
        }

        System.Random random = new System.Random(seed ^ 0x9a17);
        breakS = Mathf.Lerp(from, to, 0.25f + 0.35f * (float)random.NextDouble());
        GameObject holder = new GameObject("SpareGearBeacon");
        holder.transform.SetParent(transform, false);
        GameObject column = Prims.Tube(holder.transform, "BeaconColumn", Vector3.up * 15f, new Vector3(0.35f, 15f, 0.35f), RuntimeMaterials.Ghost(new Color(1f, 0.6f, 0.15f), "Train_Beacon", 0.35f));
        column.GetComponent<Renderer>().renderingLayerMask = uint.MaxValue;
        Light light = Prims.PointLight(holder.transform, Vector3.up * 2f, new Color(1f, 0.6f, 0.2f), 14f, 2.5f);
        Prims.LightLayers(light);
        beacon = holder.transform;
        beacon.gameObject.SetActive(false);
        return true;
    }

    private bool BuildRavine(Material trim, Material stripe)
    {
        float first = -1f;
        float last = -1f;
        float end = Mathf.Min(mainTrack.Length - 20f, stationMain > 0f ? stationMain - 20f : mainTrack.Length);
        for (float s = RearMargin + TrainLength + 10f; s < end; s += 0.5f)
        {
            Vector3 point = mainTrack.PointAt(s);
            bool abyss = layout.IsAbyss(new Vector2(point.x, point.z));
            if (abyss && first < 0f)
            {
                first = s;
            }

            if (abyss)
            {
                last = s;
            }
            else if (first >= 0f && s - last > 3f)
            {
                break;
            }
        }

        if (first < 0f || last - first < 1.5f)
        {
            return false;
        }

        float a = first - 2.5f;
        float b = last + 2.5f;
        spanFrom = mainTrack.PointAt(a);
        spanTo = mainTrack.PointAt(b);
        ravineA = new Barrier { World = mainTrack.PointAt(a - 1.5f), Event = true };
        ravineB = new Barrier { World = mainTrack.PointAt(b + 1.5f), Event = true };
        barriers.Add(ravineA);
        barriers.Add(ravineB);

        Material wood = ElementalPuzzles.Tinted(new Color(0.45f, 0.3f, 0.18f), "Train_RicketyWood");
        foreach (float s in new[] { a - 1.5f, b + 1.5f })
        {
            Vector3 point = mainTrack.PointAt(s);
            Vector3 right = mainTrack.FlatRightAt(s);
            Vector3 tangent = mainTrack.TangentAt(s);
            tangent.y = 0f;
            Quaternion facing = Quaternion.LookRotation(tangent.sqrMagnitude > 0.001f ? tangent.normalized : Vector3.forward);
            foreach (float side in new[] { -1f, 1f })
            {
                Vector3 basePoint = point + right * side * 2.55f;
                GameObject post = Part(transform, "RicketyPost", basePoint + Vector3.up * 1.2f, new Vector3(0.2f, 2.4f, 0.2f), wood, false);
                post.transform.rotation = facing * Quaternion.Euler(0f, 0f, side * 4f);
                ApplyLayers(post.transform, FacilityGenerator.CaveLightLayer);
            }

            GameObject board = Part(transform, "RicketySign", point + Vector3.up * 2.6f, new Vector3(5.3f, 0.55f, 0.08f), stripe, false);
            board.transform.rotation = facing;
            ApplyLayers(board.transform, FacilityGenerator.CaveLightLayer);
            TextMesh label = Label(transform, "RicketyText", point + Vector3.up * 2.6f - facing * Vector3.forward * 0.06f, facing * Quaternion.Euler(0f, 180f, 0f), 0.018f, TicketInk);
            label.text = "RICKETY BRIDGE: EMPTY TRAIN ONLY";
            TextMesh back = Label(transform, "RicketyText", point + Vector3.up * 2.6f + facing * Vector3.forward * 0.06f, facing, 0.018f, TicketInk);
            back.text = "RICKETY BRIDGE: EMPTY TRAIN ONLY";
        }

        System.Random random = new System.Random(layout.Seed ^ 0x51ab);
        for (float s = a + 1f; s < b - 0.5f; s += 1.3f)
        {
            Vector3 point = mainTrack.PointAt(s);
            Vector3 right = mainTrack.FlatRightAt(s);
            Vector3 tangent = mainTrack.TangentAt(s);
            float side = random.Next(2) == 0 ? -1f : 1f;
            float droop = 0.4f + (float)random.NextDouble() * 0.9f;
            GameObject plank = Part(transform, "DanglingPlank", point + right * side * 1.55f + Vector3.down * (0.55f + droop * 0.5f), new Vector3(0.22f, droop, 0.05f), wood, false);
            plank.transform.rotation = Quaternion.LookRotation(tangent, Vector3.up) * Quaternion.Euler(0f, 0f, side * (8f + (float)random.NextDouble() * 15f));
            ApplyLayers(plank.transform, FacilityGenerator.CaveLightLayer);
        }

        return true;
    }

    public void OnBlast(Vector3 at, float radius)
    {
        if (boulder == null || eventKind != TrainEventKind.Boulder || EventStage >= 1)
        {
            return;
        }

        if (Vector3.Distance(at, boulderHome) > radius + 2.5f)
        {
            return;
        }

        boulderBlasted = true;
        if (IsAuthority)
        {
            SetEventStage(1);
            Company("Boulder cleared. Lovely bit of demolition. The fee comes out of your pay.");
        }
    }

    public void ServerPush(ulong clientId)
    {
        pushers[clientId] = Time.time;
    }

    private void TrackCargoForces(Vector3 cargoBefore, float deltaTime)
    {
        if (!IsAuthority || deltaTime <= 0.0001f || NetOn)
        {
            hasCargoVelocity = false;
            smoothCargoAccel = Vector3.zero;
            return;
        }

        Vector3 velocity = (cars[CargoIndex].position - cargoBefore) / deltaTime;
        if (hasCargoVelocity)
        {
            Vector3 acceleration = (velocity - lastCargoVelocity) / deltaTime;
            if (acceleration.magnitude > 80f)
            {
                acceleration = Vector3.zero;
            }

            smoothCargoAccel = Vector3.Lerp(smoothCargoAccel, acceleration, 1f - Mathf.Exp(-deltaTime * 6f));
        }

        lastCargoVelocity = velocity;
        hasCargoVelocity = true;
        ItemNet.Instance.ServerSpillCargo(smoothCargoAccel, deltaTime, speed, TopSpeed * 1.15f);
    }

    private void Crash(float speedChange)
    {
        if (Time.time < crashCooldown || NetOn)
        {
            return;
        }

        crashCooldown = Time.time + 0.5f;
        Transform lead = speedChange > 0f ? cars[LocoCar] : cars[CargoIndex];
        if (ItemNet.Instance != null)
        {
            ItemNet.Instance.ServerCrashCargo(cars[CargoIndex].forward * speedChange);
        }

        Vector3 at = lead.TransformPoint(new Vector3(0f, 1.5f, Mathf.Sign(speedChange) * CarLength * 0.5f));
        if (Networked)
        {
            TrainNet.Instance.ServerCrashFx(at, Mathf.Abs(speedChange));
        }
        else
        {
            PlayCrash(at, Mathf.Abs(speedChange));
        }
    }

    private void UpdateEvents(float deltaTime)
    {
        if (companyTimer > 0f)
        {
            companyTimer -= deltaTime;
        }

        if (eventKind == TrainEventKind.None)
        {
            return;
        }

        int stage = EventStage;
        if (stage != seenStage)
        {
            OnStageChanged(seenStage, stage);
            seenStage = stage;
        }

        switch (eventKind)
        {
            case TrainEventKind.Boulder:
                UpdateBoulder(deltaTime, stage);
                break;
            case TrainEventKind.LostPart:
                UpdateLostPart(stage);
                break;
            case TrainEventKind.Ravine:
                UpdateRavine(deltaTime, stage);
                break;
        }
    }

    private void OnStageChanged(int from, int to)
    {
        if (eventKind == TrainEventKind.LostPart && to == 1)
        {
            ThrowGear();
        }
        else if (eventKind == TrainEventKind.LostPart && to == 2)
        {
            SynthSounds.PlayAt("clatter", cars[LocoCar].position, 1f, 1.3f, 40f);
            SynthSounds.PlayAt("chirp", cars[LocoCar].position + Vector3.up * 2f, 0.8f, 0.8f, 40f);
        }
        else if (eventKind == TrainEventKind.Boulder && to >= 1)
        {
            SynthSounds.PlayAt(boulderBlasted ? "crack" : "rumble", boulderHome, 1f, 0.7f, 60f);
            if (boulder != null)
            {
                foreach (Collider collider in boulder.GetComponentsInChildren<Collider>())
                {
                    collider.enabled = false;
                }

                if (boulderBlasted)
                {
                    BreakBoulder();
                }
            }
        }
        else if (eventKind == TrainEventKind.Ravine && to == 2)
        {
            SynthSounds.PlayAt("creak", (spanFrom + spanTo) * 0.5f, 1f, 0.9f, 60f);
        }
    }

    private void ThrowGear()
    {
        Transform loco = cars[LocoCar];
        SynthSounds.PlayAt("crack", loco.position, 1f, 0.6f, 60f);
        SynthSounds.PlayAt("clatter", loco.position, 1f, 0.7f, 60f);
        Material steel = RuntimeMaterials.Lit(new Color(0.55f, 0.57f, 0.6f), "Item_GearSteel");
        GameObject gear = Prims.Tube(null, "FlyingGear", loco.TransformPoint(new Vector3(1.2f, 0.8f, 1.3f)), new Vector3(0.62f, 0.09f, 0.62f), steel, true);
        gear.transform.rotation = loco.rotation * Quaternion.Euler(0f, 0f, 90f);
        Rigidbody body = gear.AddComponent<Rigidbody>();
        body.mass = 5f;
        body.linearVelocity = loco.right * 7f + loco.forward * 4f + Vector3.up * 6f;
        body.angularVelocity = Random.insideUnitSphere * 15f;
        Destroy(gear, 6f);
    }

    private void BreakBoulder()
    {
        Material rock = ElementalPuzzles.Tinted(new Color(0.4f, 0.37f, 0.35f), "Train_Boulder");
        for (int i = 0; i < 10; i++)
        {
            GameObject chunk = Prims.Box(null, "BoulderChunk", boulderHome + Random.insideUnitSphere * 1.2f, Vector3.one * Random.Range(0.35f, 0.8f), rock, true);
            chunk.transform.rotation = Random.rotation;
            Rigidbody body = chunk.AddComponent<Rigidbody>();
            body.mass = 20f;
            body.linearVelocity = Random.insideUnitSphere * 6f + Vector3.up * 3f;
            Destroy(chunk, 5f);
        }

        boulder.gameObject.SetActive(false);
    }

    private void UpdateBoulder(float deltaTime, int stage)
    {
        if (boulder == null)
        {
            return;
        }

        if (stage >= 1)
        {
            if (boulder.gameObject.activeSelf && boulderGone01 < 1f)
            {
                boulderGone01 = Mathf.MoveTowards(boulderGone01, 1f, deltaTime * 0.8f);
                float eased = 1f - (1f - boulderGone01) * (1f - boulderGone01);
                boulder.position = boulderHome + boulderSide * 2.4f * eased + Vector3.down * 0.9f * eased;
                boulder.localScale = Vector3.one * Mathf.Lerp(1f, 0.5f, eased);
                boulder.Rotate(Vector3.Cross(Vector3.up, boulderSide), deltaTime * 140f * (1f - eased), Space.World);
            }

            return;
        }

        PlayerNetwork local = PlayerNetwork.Local;
        PlayerMotor motor = local != null ? local.Motor : null;
        if (motor != null && motor.IsLocallyControlled && !motor.IsDown && !motor.IsGhost)
        {
            Vector3 offset = local.transform.position - boulderHome;
            float vertical = Mathf.Abs(offset.y);
            offset.y = 0f;
            if (offset.magnitude < PushReach && vertical < 3.5f)
            {
                float progress = EventProgress;
                ScreenPrompt.Show("BOULDER: hold E to push it off the track" + (progress > 0.01f ? "  (" + Mathf.RoundToInt(progress * 100f) + "%)" : string.Empty) + "   Two mechs push faster. Dynamite works too.", new Color(1f, 0.75f, 0.4f));
                PlayerInputReader input = local.GetComponent<PlayerInputReader>();
                pushSendTimer -= deltaTime;
                if (input != null && input.enabled && input.Current.InteractHeld && pushSendTimer <= 0f)
                {
                    pushSendTimer = 0.2f;
                    if (Networked)
                    {
                        TrainNet.Instance.PushBoulderRpc();
                    }
                    else
                    {
                        ServerPush(0);
                    }

                    boulder.position = boulderHome + boulderSide * Random.Range(0f, 0.06f);
                }
            }
        }

        if (!IsAuthority)
        {
            return;
        }

        float now = Time.time;
        int count = 0;
        foreach (float last in pushers.Values)
        {
            if (now - last < 0.45f)
            {
                count++;
            }
        }

        if (count == 0)
        {
            return;
        }

        serverPushProgress = Mathf.Max(serverPushProgress, EventProgress) + (count >= 2 ? TeamPushRate : SoloPushRate) * deltaTime;
        if (serverPushProgress >= 1f)
        {
            SetEventProgress(1f);
            SetEventStage(1);
            Company("Boulder off the track. Good shove, crew.");
            return;
        }

        if (serverPushProgress - EventProgress >= 0.02f)
        {
            SetEventProgress(serverPushProgress);
        }
    }

    private void UpdateLostPart(int stage)
    {
        LootItem spare = ItemNet.Instance != null ? ItemNet.Instance.Find(TrainEvents.SparePartId) : null;
        bool showBeacon = stage == 1 && spare != null;
        if (beacon != null)
        {
            if (beacon.gameObject.activeSelf != showBeacon)
            {
                beacon.gameObject.SetActive(showBeacon);
            }

            if (showBeacon)
            {
                beacon.position = spare.transform.position;
            }
        }

        if (!IsAuthority)
        {
            return;
        }

        if (stage == 0 && activeRoute == 0 && Direction > 0 && speed > 0.5f && position + TrainLength >= breakS)
        {
            SetEventStage(1);
            SetRunning(false);
            Crash(speed);
            speed = 0f;
            Company("CLANG. That was your drive gear. A spare is stored in a supply cave: follow the orange beacon and bring it to the " + (handcar ? "handcar." : "locomotive."));
            return;
        }

        if (stage == 1 && spare != null && Vector3.Distance(spare.transform.position, cars[LocoCar].position) < RepairReach)
        {
            ItemNet.Instance.RemoveRpc(spare.Id);
            SetEventStage(2);
            Company("Gear fitted. Back in business. Try not to lose the next one.");
        }
    }

    private Barrier FarRavineBarrier(int direction)
    {
        if (ravineA == null || ravineB == null)
        {
            return null;
        }

        return direction > 0 ? (ravineA.S > ravineB.S ? ravineA : ravineB) : (ravineA.S < ravineB.S ? ravineA : ravineB);
    }

    private bool AnyoneAboard()
    {
        foreach (PlayerMotor motor in PlayerMotor.All)
        {
            if (motor != null && !motor.IsGhost && IsAboard(motor.transform.position))
            {
                return true;
            }
        }

        return false;
    }

    private void UpdateRavine(float deltaTime, int stage)
    {
        if (ravineA == null || !IsAuthority)
        {
            return;
        }

        if (stage == 2)
        {
            creakTimer -= deltaTime;
            if (creakTimer <= 0f && Mathf.Abs(speed) > 0.2f)
            {
                creakTimer = Random.Range(1.2f, 2.4f);
                if (Networked)
                {
                    TrainNet.Instance.ServerCrashFx(cars[PassengerCar].position + Vector3.down, 0f);
                }
            }
        }

        CheckBridgeWalkers(deltaTime);
        if (stage == 0)
        {
            Barrier ahead = NextClosedBarrier(Direction);
            if ((ahead == ravineA || ahead == ravineB) && AtEnd(Direction) && Mathf.Abs(speed) < 0.05f)
            {
                crossDirection = Direction;
                emptyTimer = 0f;
                waitTimer = 0f;
                SetEventStage(1);
                Company("Hold it! That bridge only holds an EMPTY train. Everybody OFF. It will cross by itself; find your own way to the other side. No walking on the tracks.");
            }

            return;
        }

        if (stage == 1)
        {
            if (Direction != crossDirection || !AtEnd(Direction))
            {
                SetEventStage(0);
                return;
            }

            bool aboard = AnyoneAboard();
            emptyTimer = aboard ? 0f : emptyTimer + deltaTime;
            waitTimer += deltaTime;
            if (aboard && waitTimer > EjectSeconds)
            {
                waitTimer = 0f;
                EjectRiders();
                Company("Fine, we'll help you off. Company policy.");
            }

            if (emptyTimer >= EmptySeconds)
            {
                SetEventStage(2);
                SetRunning(true);
                Company("Train is empty. Crossing now... very slowly.");
            }

            return;
        }

        if (stage == 2)
        {
            bool aboard = AnyoneAboard();
            SetRunning(!aboard);
            warnTimer -= deltaTime;
            if (aboard && warnTimer <= 0f)
            {
                warnTimer = 6f;
                Company("GET OFF THE TRAIN! The bridge can't take the weight!");
            }

            Barrier far = FarRavineBarrier(crossDirection);
            bool past = crossDirection > 0 ? position > far.S + GateClearance + 0.5f : position + TrainLength < far.S - GateClearance - 0.5f;
            if (past)
            {
                SetEventStage(0);
                SetRunning(false);
                Company("Made it across. Climb back aboard.");
            }
        }
    }

    private void EjectRiders()
    {
        Vector3 middle = cars[PassengerCar].position;
        Vector3 right = cars[PassengerCar].right;
        int index = 0;
        foreach (PlayerMotor motor in PlayerMotor.All)
        {
            if (motor == null || motor.IsGhost || !IsAboard(motor.transform.position))
            {
                continue;
            }

            PlayerCarry carry = motor.GetComponent<PlayerCarry>();
            if (carry == null)
            {
                continue;
            }

            float side = index % 2 == 0 ? 1f : -1f;
            Vector3 spot = middle + right * side * 2.9f + cars[PassengerCar].forward * ((index / 2) * 1.5f - 1.5f);
            spot.y = layout.SampleFloor(new Vector2(spot.x, spot.z)) + 0.2f;
            carry.TeleportRpc(spot);
            index++;
        }
    }

    private void CheckBridgeWalkers(float deltaTime)
    {
        Vector3 along = spanTo - spanFrom;
        float length = along.magnitude;
        if (length < 0.5f)
        {
            return;
        }

        Vector3 dir = along / length;
        foreach (PlayerMotor motor in PlayerMotor.All)
        {
            if (motor == null || motor.IsGhost || motor.IsDown || IsAboard(motor.transform.position))
            {
                deckTimers.Remove(motor);
                continue;
            }

            Vector3 offset = motor.transform.position - spanFrom;
            float t = Vector3.Dot(offset, dir);
            Vector3 closest = spanFrom + dir * Mathf.Clamp(t, 0f, length);
            Vector3 flat = motor.transform.position - closest;
            float height = flat.y;
            flat.y = 0f;
            bool onDeck = t > 0.5f && t < length - 0.5f && flat.magnitude < 2.2f && height > -0.8f && height < 3f;
            if (!onDeck)
            {
                deckTimers.Remove(motor);
                continue;
            }

            deckTimers.TryGetValue(motor, out float timer);
            timer += deltaTime;
            if (timer < 0.7f)
            {
                deckTimers[motor] = timer;
                continue;
            }

            deckTimers.Remove(motor);
            MechBody mech = motor.GetComponent<MechBody>();
            Vector3 back = t < length * 0.5f ? -dir : dir;
            back.y = 0f;
            if (mech != null)
            {
                mech.ShoveRpc(back.normalized * 11f + Vector3.up * 4f, false);
            }

            if (warnTimer <= 0f)
            {
                warnTimer = 4f;
                Company("Off the bridge! It barely holds the train, never mind a mech. Find another way around.");
            }

            if (Networked)
            {
                TrainNet.Instance.ServerCrashFx(motor.transform.position, 0f);
            }
        }
    }

    private void DrawCompanyLine()
    {
        if (companyTimer <= 0f || string.IsNullOrEmpty(companyLine))
        {
            return;
        }

        companyStyle ??= new GUIStyle(GUI.skin.label) { fontSize = 18, fontStyle = FontStyle.Bold, wordWrap = true, alignment = TextAnchor.MiddleLeft };
        companyStyle.normal.textColor = new Color(0.75f, 1f, 0.8f);
        float width = Mathf.Min(760f, Screen.width - 40f);
        Rect area = new Rect((Screen.width - width) * 0.5f, Screen.height - 170f, width, 74f);
        Color old = GUI.color;
        GUI.color = new Color(0f, 0f, 0f, 0.7f * Mathf.Clamp01(companyTimer));
        GUI.DrawTexture(area, Texture2D.whiteTexture);
        GUI.color = new Color(1f, 1f, 1f, Mathf.Clamp01(companyTimer));
        GUI.Label(new Rect(area.x + 12f, area.y + 4f, width - 24f, 66f), "COMPANY RADIO:  " + companyLine, companyStyle);
        GUI.color = old;
    }
}
