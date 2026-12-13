using System.Collections.Generic;
using UnityEngine;

public partial class TeamTrain
{
    private const float SaleSeconds = 2.5f;
    private const float RespawnSeconds = 2.5f;
    private const float PadRadius = 1.9f;
    private const float BoardRange = 8f;
    private const float PlungeSpeed = 13f;
    private const float PlungeAcceleration = 9f;
    private const int MaxSeats = 6;
    private const int VipBonus = 20;
    private const float PassengerDwellSeconds = 1.5f;
    private const float PassengerGiveUpSeconds = 8f;

    private static readonly Color TicketPaper = new Color(0.96f, 0.9f, 0.74f);
    private static readonly Color TicketStub = new Color(0.86f, 0.74f, 0.52f);
    private static readonly Color TicketInk = new Color(0.32f, 0.18f, 0.1f);

    public class Barrier
    {
        public Vector3 World;
        public float S;
        public bool OnTrack;
        public bool Station;
        public bool Vip;
        public int RequiredMass;
        public bool Latched;
        public Transform Mover;
        public Renderer Lamp;
        public float Open01;
        public Vector3 Pad;
        public bool HasPad;
        public bool Event;
        public bool Surprise;
    }

    private class Passenger
    {
        public Vector3 Spot;
        public Transform Figure;
        public bool Boarded;
        public float S;
        public float BoardedAt = -100f;
        public float HeldFor;
        public bool Skipped;
    }

    private TrainTrack mainTrack;
    private TrainTrack knownTrack;
    public TrainTrack MainTrack => mainTrack;
    public TrainTrack KnownTrack => knownTrack;
    private int activeRoute;
    private int localRoute;
    private float junctionMain;
    private float junctionKnown;
    private float topEndMain;
    private float stationMain;
    private float stationKnown;
    private float chuteGateKnown;
    private float chuteEndKnown;
    private float stowedMass;
    private float saleTimer;
    private float departTimer;
    private const float DepartSeconds = 75f;
    private StationShop stationShop;

    public float DepartSecondsLeft => Networked ? TrainNet.Instance.DepartLeft : Mathf.Max(0f, departTimer);

    public void ServerDepartSoon()
    {
        if (!StationOpen || departSent || departTimer <= 4f)
        {
            return;
        }

        departTimer = 4f;
        Company("All aboard! Next level in a few seconds.");
    }
    private bool localStationOpen;
    private bool localNet;
    private bool departSent;
    private bool netShown;
    private int localBoarded;
    private readonly List<Barrier> barriers = new List<Barrier>();
    private readonly List<Passenger> passengers = new List<Passenger>();
    private readonly List<Transform> seatFigures = new List<Transform>();
    private readonly List<GameObject> netPieces = new List<GameObject>();
    private readonly Dictionary<PlayerHealth, float> padTimers = new Dictionary<PlayerHealth, float>();
    private Barrier stationBarrier;
    private Lever routeLever;
    private GUIStyle ticketBig;
    private GUIStyle ticketSmall;

    public float StowedMass => stowedMass;
    public int Route => activeRoute;
    public bool StationOpen => Networked ? TrainNet.Instance.StationOpen : localStationOpen;
    public bool NetOn => Networked ? TrainNet.Instance.NetOn : localNet;
    public int BoardedMask => Networked ? TrainNet.Instance.BoardedMask : localBoarded;
    private int WantedRoute => Networked ? TrainNet.Instance.RouteIndex : localRoute;

    private bool OnPlunge(int direction)
    {
        return activeRoute == 1 && direction < 0 && position < chuteGateKnown && position > chuteEndKnown;
    }

    private bool VipAboard => passengers.Count == 0 || (BoardedMask & 1) != 0;

    private void SetupRoutes(TrainTrack known)
    {
        mainTrack = track;
        knownTrack = known;
        junctionMain = mainTrack.NearestS(layout.JunctionPoint);
        topEndMain = mainTrack.NearestS(layout.TopEndPoint);
        stationMain = mainTrack.NearestS(layout.StationStopPoint);
        if (knownTrack != null)
        {
            junctionKnown = knownTrack.NearestS(layout.JunctionPoint);
            stationKnown = knownTrack.NearestS(layout.StationStopPoint);
            chuteGateKnown = knownTrack.NearestS(layout.ChuteGatePoint);
            chuteEndKnown = knownTrack.NearestS(layout.ChuteEndPoint);
        }

        activeRoute = 0;
        bufferClosed = false;
        bufferS = Mathf.Max(RearMargin + 1f, junctionMain - 12f);
        ApplyRouteLimits();
    }

    private bool bufferClosed;
    private float bufferS;
    private Transform bufferDrop;
    private float bufferDrop01;

    private void AutoRoute()
    {
        if (knownTrack == null)
        {
            return;
        }

        if (!bufferClosed && activeRoute == 0 && position > junctionMain + 2f)
        {
            bufferClosed = true;
            ApplyRouteLimits();
            if (bufferDrop != null)
            {
                SynthSounds.PlayAt("thud", bufferDrop.position, 1f, 0.6f, 60f);
                SynthSounds.PlayAt("rumble", bufferDrop.position, 0.8f, 1f, 60f);
            }
        }

        if (!IsAuthority)
        {
            return;
        }

        int wanted = WantedRoute;
        int direction = Direction;
        if (wanted == 0 && activeRoute == 0 && bufferClosed && direction < 0 && position <= junctionMain + 0.5f)
        {
            SetRoute(1);
        }
        else if (wanted == 1 && activeRoute == 1 && direction > 0 && position >= junctionKnown + 5f)
        {
            SetRoute(0);
        }
    }

    private void SetRoute(int route)
    {
        if (Networked)
        {
            TrainNet.Instance.ServerSetRoute(route);
        }
        else
        {
            localRoute = route;
        }
    }

    private void BuildBufferStop(Material trim, Material stripe)
    {
        Vector3 point = mainTrack.PointAt(bufferS);
        Vector3 tangent = mainTrack.TangentAt(bufferS);
        tangent.y = 0f;
        GameObject root = new GameObject("BufferStop");
        root.transform.SetParent(transform, false);
        root.transform.SetPositionAndRotation(point, Quaternion.LookRotation(tangent.sqrMagnitude > 0.001f ? tangent.normalized : Vector3.forward, Vector3.up));
        GameObject drop = new GameObject("BufferDrop");
        drop.transform.SetParent(root.transform, false);
        bufferDrop = drop.transform;
        Part(bufferDrop, "BufferBeam", new Vector3(0f, 0.9f, 0f), new Vector3(3.6f, 0.7f, 0.6f), stripe, true);
        Part(bufferDrop, "BufferPostL", new Vector3(-1.4f, 0.5f, -0.6f), new Vector3(0.35f, 1f, 1.6f), trim, true);
        Part(bufferDrop, "BufferPostR", new Vector3(1.4f, 0.5f, -0.6f), new Vector3(0.35f, 1f, 1.6f), trim, true);
        Part(bufferDrop, "BufferPadL", new Vector3(-1f, 0.95f, 0.35f), new Vector3(0.45f, 0.45f, 0.3f), trim, false);
        Part(bufferDrop, "BufferPadR", new Vector3(1f, 0.95f, 0.35f), new Vector3(0.45f, 0.45f, 0.3f), trim, false);
        Part(bufferDrop, "BufferLamp", new Vector3(0f, 1.45f, 0f), new Vector3(0.35f, 0.35f, 0.35f), StateMaterial(false), false);
        bufferDrop01 = 0f;
        bufferDrop.localPosition = Vector3.up * 6f;
        ApplyLayers(root.transform, FacilityGenerator.CaveLightLayer);
    }

    private void AnimateBufferStop(float deltaTime)
    {
        if (bufferDrop == null)
        {
            return;
        }

        float wanted = bufferClosed ? 1f : 0f;
        if (Mathf.Approximately(bufferDrop01, wanted))
        {
            return;
        }

        bufferDrop01 = Mathf.MoveTowards(bufferDrop01, wanted, deltaTime * 1.4f);
        float eased = bufferDrop01 * bufferDrop01;
        bufferDrop.localPosition = Vector3.up * 6f * (1f - eased);
    }

    private void ApplyRouteLimits()
    {
        if (activeRoute == 0)
        {
            minPosition = bufferClosed ? bufferS + 1.5f : RearMargin;
            maxPosition = track.Length - TrainLength - 0.6f;
        }
        else
        {
            minPosition = 0.6f;
            maxPosition = track.Length - FrontMargin - TrainLength;
        }

        foreach (Barrier barrier in barriers)
        {
            float s = track.NearestS(barrier.World);
            barrier.S = s;
            barrier.OnTrack = (track.PointAt(s) - barrier.World).sqrMagnitude < 4f;
        }
    }

    public bool CanSwitchRoute()
    {
        if (knownTrack == null || Running || Mathf.Abs(speed) > 0.05f)
        {
            return false;
        }

        return activeRoute == 0 ? position >= junctionMain + 1f && position + TrainLength <= topEndMain - 1f : position >= junctionKnown + 1f;
    }

    private void SyncRoute()
    {
        int wanted = WantedRoute;
        if (wanted == activeRoute || knownTrack == null)
        {
            return;
        }

        position = wanted == 1 ? position - junctionMain + junctionKnown : position - junctionKnown + junctionMain;
        pendingCorrection = 0f;
        track = wanted == 1 ? knownTrack : mainTrack;
        activeRoute = wanted;
        ApplyRouteLimits();
        position = Mathf.Clamp(position, minPosition, maxPosition);
        SynthSounds.PlayAt("click", cars[LocoCar].position, 1f, 0.7f, 40f);
    }

    public void RequestRouteSwitch()
    {
        if (Networked)
        {
            TrainNet.Instance.SwitchRouteRpc();
            return;
        }

        if (!Net.IsActive && CanSwitchRoute())
        {
            localRoute = 1 - localRoute;
        }
    }

    private bool BarrierOpen(Barrier barrier)
    {
        if (barrier.Event)
        {
            return EventBarrierOpen(barrier);
        }

        if (barrier.Station)
        {
            return StationOpen;
        }

        if (barrier.Vip)
        {
            return VipAboard;
        }

        if (!barrier.Latched && stowedMass + 0.01f >= barrier.RequiredMass)
        {
            barrier.Latched = true;
        }

        return barrier.Latched;
    }

    private float BackwardLimit(bool ignoreSurprise = false)
    {
        float limit = minPosition;
        foreach (Barrier barrier in barriers)
        {
            if (!barrier.OnTrack || (ignoreSurprise && barrier.Surprise) || BarrierOpen(barrier))
            {
                continue;
            }

            float stop = barrier.S + GateClearance;
            if (position >= stop - 0.5f)
            {
                limit = Mathf.Max(limit, stop);
            }
        }

        return Mathf.Min(limit, maxPosition);
    }

    private float ForwardLimit(bool ignoreSurprise = false)
    {
        float limit = maxPosition;
        foreach (Barrier barrier in barriers)
        {
            if (!barrier.OnTrack || (ignoreSurprise && barrier.Surprise) || BarrierOpen(barrier))
            {
                continue;
            }

            float stop = barrier.S - GateClearance - TrainLength;
            if (position <= stop + 0.5f)
            {
                limit = Mathf.Min(limit, stop);
            }
        }

        return Mathf.Max(minPosition, limit);
    }

    public Barrier NextClosedBarrier(int direction)
    {
        Barrier best = null;
        float bestDistance = float.MaxValue;
        foreach (Barrier barrier in barriers)
        {
            if (!barrier.OnTrack || BarrierOpen(barrier))
            {
                continue;
            }

            float distance = direction > 0 ? barrier.S - (position + TrainLength) : position - barrier.S;
            if (distance > -1f && distance < bestDistance)
            {
                bestDistance = distance;
                best = barrier;
            }
        }

        return best;
    }

    public int NextTollMass()
    {
        Barrier best = null;
        float bestDistance = float.MaxValue;
        int direction = Direction;
        foreach (Barrier barrier in barriers)
        {
            if (!barrier.OnTrack || barrier.Station || barrier.Vip || barrier.Event || BarrierOpen(barrier))
            {
                continue;
            }

            float distance = direction > 0 ? barrier.S - (position + TrainLength) : position - barrier.S;
            if (distance > -1f && distance < bestDistance)
            {
                bestDistance = distance;
                best = barrier;
            }
        }

        if (best == null)
        {
            foreach (Barrier barrier in barriers)
            {
                if (!barrier.Station && !barrier.Vip && !barrier.Event && !BarrierOpen(barrier) && (best == null || barrier.RequiredMass < best.RequiredMass))
                {
                    best = barrier;
                }
            }
        }

        return best != null ? best.RequiredMass : -1;
    }

    private void BuildStops(int seed)
    {
        barriers.Clear();
        passengers.Clear();
        int level = Mathf.Max(1, FacilityGenerator.CurrentLevel);
        int count = level >= 5 ? 3 : (level >= 3 ? 2 : 1);
        count = Mathf.Min(count, layout.PassengerPoints.Count);
        List<float> stopS = new List<float>();
        for (int i = 0; i < count; i++)
        {
            stopS.Add(mainTrack.NearestS(layout.PassengerPoints[i]));
        }

        float baseMass = 55f + 50f * (level - 1);
        Material trim = ElementalPuzzles.Tinted(TrimColor, "Train_Trim");
        Material stripe = ElementalPuzzles.Tinted(new Color(0.95f, 0.75f, 0.15f), "Train_GateStripe");
        Material platform = ElementalPuzzles.Tinted(new Color(0.5f, 0.48f, 0.44f), "Train_Platform");
        for (int i = 0; i < stopS.Count; i++)
        {
            float s = stopS[i];
            Vector3 point = mainTrack.PointAt(s);
            Vector3 right = mainTrack.FlatRightAt(s);
            Vector3 spot = point + right * 3.4f;
            Quaternion facing = Quaternion.LookRotation(mainTrack.TangentAt(s));
            float deckTop = PlatformTop(mainTrack, s, 3.4f, 1.1f, 3.5f, point.y + 0.6f);
            spot.y = deckTop - 0.6f;
            float deckBottom = point.y - 0.4f;
            GameObject deck = Part(transform, "PassengerPlatform", new Vector3(spot.x, (deckTop + deckBottom) * 0.5f, spot.z), new Vector3(2.2f, deckTop - deckBottom, 7f), platform, true);
            deck.transform.rotation = Quaternion.LookRotation(new Vector3(mainTrack.TangentAt(s).x, 0f, mainTrack.TangentAt(s).z));
            ApplyLayers(deck.transform, FacilityGenerator.CaveLightLayer);
            Passenger passenger = new Passenger { Spot = spot + Vector3.up * 0.6f, S = s };
            passenger.Figure = BuildPassengerFigure(transform, seed + i * 17);
            passenger.Figure.position = passenger.Spot;
            passenger.Figure.rotation = Quaternion.LookRotation(-right);
            passengers.Add(passenger);

            float tollS = mainTrack.NearestS(layout.TollPoints[i]);
            if (tollS > junctionMain + 4f)
            {
                int rank = 0;
                foreach (float other in stopS)
                {
                    if (other < s - 0.1f)
                    {
                        rank++;
                    }
                }

                int mass = Mathf.RoundToInt(baseMass * (1f + 0.6f * rank) / 5f) * 5;
                barriers.Add(BuildBooth(mainTrack, tollS, mass, trim, stripe));
            }
        }

        if (stationMain > 0f)
        {
            stationBarrier = BuildStationGate(mainTrack, stationMain, trim, stripe);
            barriers.Add(stationBarrier);
        }

        Material vipStripe = ElementalPuzzles.Tinted(new Color(0.65f, 0.35f, 1f), "Train_VipStripe");
        Barrier vipMain = BuildStationGate(mainTrack, mainTrack.NearestS(layout.VipGatePoint), trim, vipStripe);
        vipMain.Station = false;
        vipMain.Vip = true;
        barriers.Add(vipMain);
        if (knownTrack != null)
        {
            Barrier vipKnown = BuildStationGate(knownTrack, chuteGateKnown, trim, vipStripe);
            vipKnown.Station = false;
            vipKnown.Vip = true;
            barriers.Add(vipKnown);
        }

        if (knownTrack != null)
        {
            BuildBufferStop(trim, stripe);
        }

        BuildStationPlatform(mainTrack, mainTrack.NearestS(layout.Mouth.FloorPoint(layout.Mouth.Center)), platform, new Color(0.35f, 1f, 0.45f));
        BuildStationPlatform(mainTrack, stationMain - 9f, platform, new Color(1f, 0.6f, 0.2f));
        BuildStationShop();
        BuildSeats();
        BuildNet();
        BuildEvent(seed, trim, stripe);
        ApplyRouteLimits();
    }

    private Barrier BuildBooth(TrainTrack rail, float s, int mass, Material trim, Material stripe)
    {
        Vector3 point = rail.PointAt(s);
        Vector3 tangent = rail.TangentAt(s);
        tangent.y = 0f;
        Vector3 right = rail.FlatRightAt(s);
        GameObject root = new GameObject("TollBooth");
        root.transform.SetParent(transform, false);
        root.transform.SetPositionAndRotation(point, Quaternion.LookRotation(tangent.sqrMagnitude > 0.001f ? tangent.normalized : Vector3.forward, Vector3.up));
        Barrier barrier = new Barrier { World = point, RequiredMass = mass };

        Part(root.transform, "BoothCabin", new Vector3(3.4f, 1.3f, 0f), new Vector3(1.6f, 2.6f, 1.8f), trim, true);
        Part(root.transform, "BoothRoof", new Vector3(3.4f, 2.7f, 0f), new Vector3(2f, 0.2f, 2.2f), stripe, false);
        Part(root.transform, "BoothWindow", new Vector3(2.58f, 1.6f, 0f), new Vector3(0.05f, 0.7f, 1.1f), ElementalPuzzles.Tinted(new Color(0.55f, 0.8f, 0.9f), "Train_BoothGlass"), false);
        Part(root.transform, "GatePost", new Vector3(-2.6f, 0.9f, 0f), new Vector3(0.35f, 1.8f, 0.35f), trim, true);
        GameObject mover = new GameObject("BarrierPivot");
        mover.transform.SetParent(root.transform, false);
        mover.transform.localPosition = new Vector3(2.5f, 1.75f, 0f);
        Part(mover.transform, "BarrierArm", new Vector3(-2.5f, 0f, 0f), new Vector3(4.8f, 0.22f, 0.22f), stripe, false);
        barrier.Mover = mover.transform;
        barrier.Lamp = Part(root.transform, "GateLamp", new Vector3(2.6f, 2.05f, -0.95f), new Vector3(0.3f, 0.3f, 0.3f), StateMaterial(false), false).GetComponent<Renderer>();

        Vector3 pad = point - right * 4.4f;
        pad.y = layout.SampleFloor(new Vector2(pad.x, pad.z));
        barrier.Pad = pad;
        barrier.HasPad = true;
        Material padGlow = RuntimeMaterials.Glow(new Color(0.55f, 0.35f, 1f), "Train_RespawnPad", 1.6f);
        GameObject disc = Prims.Tube(transform, "RespawnPad", pad + Vector3.up * 0.06f, new Vector3(2.6f, 0.06f, 2.6f), padGlow, true);
        disc.transform.position = pad + Vector3.up * 0.06f;
        GameObject ring = Prims.Tube(transform, "RespawnRing", pad + Vector3.up * 0.12f, new Vector3(3.1f, 0.03f, 3.1f), trim);
        ring.transform.position = pad + Vector3.up * 0.03f;
        Light glow = Prims.PointLight(disc.transform, Vector3.up * 8f, new Color(0.6f, 0.4f, 1f), 7f, 1.4f);
        Prims.LightLayers(glow);
        ApplyLayers(root.transform, FacilityGenerator.CaveLightLayer);
        ApplyLayers(disc.transform, FacilityGenerator.CaveLightLayer);
        ApplyLayers(ring.transform, FacilityGenerator.CaveLightLayer);
        return barrier;
    }

    private Barrier BuildStationGate(TrainTrack rail, float s, Material trim, Material stripe)
    {
        Vector3 point = rail.PointAt(s);
        Vector3 tangent = rail.TangentAt(s);
        tangent.y = 0f;
        GameObject root = new GameObject("StationGate");
        root.transform.SetParent(transform, false);
        root.transform.SetPositionAndRotation(point, Quaternion.LookRotation(tangent.sqrMagnitude > 0.001f ? tangent.normalized : Vector3.forward, Vector3.up));
        Barrier barrier = new Barrier { World = point, Station = true };
        foreach (float x in new[] { -2.4f, 2.4f })
        {
            Part(root.transform, "StationPost", new Vector3(x, 2.4f, 0f), new Vector3(0.4f, 4.8f, 0.4f), trim, true);
        }

        Part(root.transform, "StationBeam", new Vector3(0f, 4.9f, 0f), new Vector3(5.4f, 0.4f, 0.5f), stripe, false);
        GameObject mover = new GameObject("StationBar");
        mover.transform.SetParent(root.transform, false);
        Part(mover.transform, "StationBarPanel", new Vector3(0f, 1.2f, 0f), new Vector3(4.4f, 0.3f, 0.3f), stripe, true);
        Part(mover.transform, "StationBarPanel", new Vector3(0f, 2.2f, 0f), new Vector3(4.4f, 0.3f, 0.3f), stripe, true);
        barrier.Mover = mover.transform;
        barrier.Lamp = Part(root.transform, "GateLamp", new Vector3(0f, 4.4f, -0.4f), new Vector3(0.5f, 0.5f, 0.2f), StateMaterial(false), false).GetComponent<Renderer>();
        ApplyLayers(root.transform, FacilityGenerator.CaveLightLayer);
        return barrier;
    }

    private float PlatformTop(TrainTrack rail, float s, float lateral, float halfLateral, float halfAlong, float wanted)
    {
        float top = wanted;
        if (layout == null)
        {
            return top;
        }
        for (float a = -halfAlong; a <= halfAlong + 0.01f; a += halfAlong * 0.5f)
        {
            Vector3 p = rail.PointAt(Mathf.Clamp(s + a, 0f, rail.Length));
            Vector3 r = rail.FlatRightAt(Mathf.Clamp(s + a, 0f, rail.Length));
            foreach (float l in new[] { lateral - halfLateral, lateral, lateral + halfLateral })
            {
                Vector3 q = p + r * l;
                Vector2 flat = new Vector2(q.x, q.z);
                if (layout.IsOpenAt(flat))
                {
                    top = Mathf.Max(top, layout.SampleFloor(flat) + 0.08f);
                }
            }
        }
        return Mathf.Min(top, wanted + 1.6f);
    }

    private void BuildStationPlatform(TrainTrack rail, float centerS, Material platform, Color lampColor)
    {
        Material lamp = RuntimeMaterials.Glow(lampColor, "Train_StationLamp" + lampColor.r.ToString("F1"), 2f);
        Material trim = ElementalPuzzles.Tinted(TrimColor, "Train_Trim");
        foreach (float side in new[] { -1f, 1f })
        {
            for (float offset = -8f; offset <= 8f; offset += 4f)
            {
                float s = Mathf.Clamp(centerS + offset, 0f, rail.Length);
                Vector3 point = rail.PointAt(s);
                Vector3 right = rail.FlatRightAt(s);
                Vector3 tangent = rail.TangentAt(s);
                tangent.y = 0f;
                Quaternion facing = Quaternion.LookRotation(tangent.sqrMagnitude > 0.001f ? tangent.normalized : Vector3.forward);
                GameObject slab = Part(transform, "StationPlatform", point + right * side * 3.3f + Vector3.up * 0.45f, new Vector3(2f, 0.9f, 4.05f), platform, true);
                slab.transform.rotation = facing;
                ApplyLayers(slab.transform, FacilityGenerator.CaveLightLayer);
                if (Mathf.Abs(offset) < 0.1f || Mathf.Abs(offset) > 7.9f)
                {
                    Vector3 basePoint = point + right * side * 4f + Vector3.up * 0.9f;
                    GameObject post = Part(transform, "StationLampPost", basePoint + Vector3.up * 1.6f, new Vector3(0.18f, 3.2f, 0.18f), trim, true);
                    GameObject bulb = Part(transform, "StationLamp", basePoint + Vector3.up * 3.3f, new Vector3(0.45f, 0.3f, 0.45f), lamp, false);
                    Light light = Prims.PointLight(bulb.transform, Vector3.zero, lampColor, 11f, 1.8f);
                    Prims.LightLayers(light);
                    ApplyLayers(post.transform, FacilityGenerator.CaveLightLayer);
                    ApplyLayers(bulb.transform, FacilityGenerator.CaveLightLayer);
                }
            }
        }
    }

    private void BuildStationShop()
    {
        if (stationMain <= 20f)
        {
            return;
        }

        float kioskS = stationMain - 13f;
        float departS = stationMain - 5f;
        Vector3 kioskPoint = mainTrack.PointAt(kioskS);
        Vector3 departPoint = mainTrack.PointAt(departS);
        Vector3 kioskRight = mainTrack.FlatRightAt(kioskS);
        Vector3 departRight = mainTrack.FlatRightAt(departS);
        Vector3 kioskSpot = kioskPoint + kioskRight * 3.75f + Vector3.up * 0.9f;
        Vector3 departSpot = departPoint + departRight * 3.4f + Vector3.up * 0.9f;
        Quaternion kioskFacing = Quaternion.LookRotation(kioskRight, Vector3.up);
        Quaternion departFacing = Quaternion.LookRotation(departRight, Vector3.up);
        stationShop = StationShop.Create(transform, kioskSpot, kioskFacing, departSpot, departFacing);
    }

    public Vector3 StationShopSpot => stationShop != null ? stationShop.transform.position : Vector3.zero;

    private static Transform BuildPassengerFigure(Transform parent, int seed)
    {
        System.Random random = new System.Random(seed);
        Color[] suits = { new Color(0.55f, 0.15f, 0.2f), new Color(0.15f, 0.3f, 0.6f), new Color(0.2f, 0.45f, 0.25f), new Color(0.45f, 0.3f, 0.6f) };
        Color suit = suits[random.Next(suits.Length)];
        GameObject root = new GameObject("Passenger");
        root.transform.SetParent(parent, false);
        Material cloth = RuntimeMaterials.Lit(suit, "Passenger_Suit" + suit.r.ToString("F2"));
        Material skin = RuntimeMaterials.Lit(new Color(0.7f, 0.85f, 0.55f), "Passenger_Skin");
        Material hat = RuntimeMaterials.Lit(new Color(0.08f, 0.08f, 0.09f), "Passenger_Hat");
        Material eye = RuntimeMaterials.Glow(new Color(1f, 0.95f, 0.6f), "Passenger_Eye", 1.5f);
        Prims.Tube(root.transform, "Body", new Vector3(0f, 0.38f, 0f), new Vector3(0.5f, 0.38f, 0.42f), cloth);
        Prims.Ball(root.transform, "Head", new Vector3(0f, 0.95f, 0f), new Vector3(0.42f, 0.38f, 0.42f), skin);
        Prims.Ball(root.transform, "Eye", new Vector3(-0.09f, 0.98f, 0.18f), Vector3.one * 0.07f, eye);
        Prims.Ball(root.transform, "Eye", new Vector3(0.09f, 0.98f, 0.18f), Vector3.one * 0.07f, eye);
        Prims.Tube(root.transform, "HatBrim", new Vector3(0f, 1.12f, 0f), new Vector3(0.5f, 0.02f, 0.5f), hat);
        Prims.Tube(root.transform, "HatTop", new Vector3(0f, 1.3f, 0f), new Vector3(0.3f, 0.18f, 0.3f), hat);
        Prims.Box(root.transform, "Suitcase", new Vector3(0.36f, 0.2f, 0.05f), new Vector3(0.12f, 0.3f, 0.4f), RuntimeMaterials.Lit(new Color(0.45f, 0.28f, 0.15f), "Passenger_Case"));
        foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>(true))
        {
            renderer.renderingLayerMask = FacilityGenerator.CaveLightLayer;
        }

        return root.transform;
    }

    private void BuildSeats()
    {
        Transform car = cars[PassengerCar];
        for (int i = 0; i < MaxSeats; i++)
        {
            float side = i % 2 == 0 ? -1f : 1f;
            float z = -1.1f + (i / 2) * 1.1f;
            Transform figure = BuildPassengerFigure(car, 1000 + i * 7);
            figure.localPosition = new Vector3(side * 0.62f, FloorTop + 0.02f, z);
            figure.localRotation = Quaternion.LookRotation(new Vector3(side, 0f, 0f));
            figure.localScale = new Vector3(0.9f, 0.72f, 0.9f);
            figure.gameObject.SetActive(false);
            seatFigures.Add(figure);
        }
    }

    private void BuildNet()
    {
        for (int c = 0; c < CarCount; c++)
        {
            BuildNetFor(c);
        }
    }

    private void BuildNetFor(int c)
    {
        Material rope = ElementalPuzzles.Tinted(new Color(0.85f, 0.78f, 0.55f), "Train_Net");
        int first = netPieces.Count;
        Transform car = cars[c];
        float half = CarLength * 0.5f;
        float height = c == LocoCar ? (handcar ? FloorTop + 2.4f : 3.7f) : FloorTop + 1.9f;
        for (int i = 0; i < 5; i++)
        {
            float x = -CarWidth * 0.5f + CarWidth * i / 4f;
            float y = height - Mathf.Abs(x) * 0.35f;
            netPieces.Add(Part(car, "NetRope", new Vector3(x, y, 0f), new Vector3(0.05f, 0.05f, CarLength + 0.2f), rope, false));
        }

        for (float z = -half + 0.3f; z <= half - 0.2f; z += 0.9f)
        {
            GameObject cross = Part(car, "NetRope", new Vector3(0f, height - 0.25f, z), new Vector3(CarWidth + 0.2f, 0.05f, 0.05f), rope, false);
            netPieces.Add(cross);
        }

        foreach (float side in new[] { -1f, 1f })
        {
            netPieces.Add(Part(car, "NetSide", new Vector3(side * (CarWidth * 0.5f + 0.05f), (FloorTop + height) * 0.5f, 0f), new Vector3(0.04f, height - FloorTop, CarLength), rope, false));
        }

        for (int i = first; i < netPieces.Count; i++)
        {
            netPieces[i].GetComponent<Renderer>().renderingLayerMask = FacilityGenerator.CaveLightLayer;
            netPieces[i].SetActive(netShown);
        }
    }

    private bool HoldsFor(Passenger passenger)
    {
        if (passenger.Skipped)
        {
            return false;
        }

        return !passenger.Boarded || Time.time - passenger.BoardedAt < PassengerDwellSeconds;
    }

    private static float RawPassengerStop(Passenger passenger)
    {
        return passenger.S - (CarLength + CarGap) - CarLength * 0.5f;
    }

    private float PassengerStopPosition(Passenger passenger)
    {
        return Mathf.Clamp(RawPassengerStop(passenger), minPosition, maxPosition);
    }

    private float PassengerHoldLimit(int direction)
    {
        float limit = direction > 0 ? float.MaxValue : float.MinValue;
        if (activeRoute != 0)
        {
            return limit;
        }

        foreach (Passenger passenger in passengers)
        {
            if (!HoldsFor(passenger))
            {
                continue;
            }

            float raw = RawPassengerStop(passenger);
            if (raw < minPosition || raw > maxPosition)
            {
                continue;
            }

            float stop = PassengerStopPosition(passenger);
            if (direction > 0 && position <= stop + 0.5f)
            {
                limit = Mathf.Min(limit, stop);
            }
            else if (direction < 0 && position >= stop - 0.5f)
            {
                limit = Mathf.Max(limit, stop);
            }
        }

        return limit;
    }

    private bool PassengerHoldActive()
    {
        if (activeRoute != 0 || Mathf.Abs(speed) > 0.05f)
        {
            return false;
        }

        foreach (Passenger passenger in passengers)
        {
            if (HoldsFor(passenger) && Mathf.Abs(position - PassengerStopPosition(passenger)) < 0.6f)
            {
                return true;
            }
        }

        return false;
    }

    private void UpdateStops(float deltaTime)
    {
        bool net = NetOn;
        if (net != netShown)
        {
            netShown = net;
            foreach (GameObject piece in netPieces)
            {
                piece.SetActive(net);
            }

            if (net)
            {
                SynthSounds.PlayAt("whoosh", cars[PassengerCar].position + Vector3.up * 3f, 1f, 0.8f, 50f);
                SynthSounds.PlayAt("thud", cars[PassengerCar].position, 0.8f, 1.2f, 40f);
            }
        }

        int mask = BoardedMask;
        for (int i = 0; i < passengers.Count; i++)
        {
            Passenger passenger = passengers[i];
            bool boarded = (mask & (1 << i)) != 0;
            if (boarded != passenger.Boarded)
            {
                passenger.Boarded = boarded;
                passenger.Figure.gameObject.SetActive(!boarded);
                if (boarded)
                {
                    passenger.BoardedAt = Time.time;
                    SynthSounds.PlayAt("chirp", passenger.Spot + Vector3.up, 0.8f, 1f, 30f);
                }
            }

            bool waiting = !boarded && !passenger.Skipped && activeRoute == 0 && Mathf.Abs(speed) < 0.05f && Mathf.Abs(position - PassengerStopPosition(passenger)) < 0.6f;
            passenger.HeldFor = waiting ? passenger.HeldFor + deltaTime : 0f;
            if (passenger.HeldFor > PassengerGiveUpSeconds)
            {
                passenger.Skipped = true;
            }

            if (!boarded)
            {
                passenger.Figure.position = passenger.Spot + Vector3.up * Mathf.Abs(Mathf.Sin(Time.time * 2.4f + i)) * 0.08f;
            }
        }

        int seated = Mathf.Min(MaxSeats, (RunDirector.Instance != null ? RunDirector.Instance.Vips : 0) + CountBits(mask));
        for (int i = 0; i < seatFigures.Count; i++)
        {
            bool show = i < seated;
            if (seatFigures[i].gameObject.activeSelf != show)
            {
                seatFigures[i].gameObject.SetActive(show);
            }
        }

        if (!IsAuthority)
        {
            return;
        }

        TryBoardPassengers(mask);
        TrySell(deltaTime);
        TryDepart(deltaTime);
        TryNet();
        TryRespawns(deltaTime);
    }

    public static int CountBits(int mask)
    {
        int count = 0;
        while (mask != 0)
        {
            count += mask & 1;
            mask >>= 1;
        }

        return count;
    }

    private void TryBoardPassengers(int mask)
    {
        if (Mathf.Abs(speed) > 0.1f)
        {
            return;
        }

        Vector3 seat = cars[PassengerCar].position;
        for (int i = 0; i < passengers.Count; i++)
        {
            if ((mask & (1 << i)) != 0)
            {
                continue;
            }

            Vector3 offset = passengers[i].Spot - seat;
            offset.y = 0f;
            if (offset.magnitude <= BoardRange)
            {
                if (Networked)
                {
                    TrainNet.Instance.ServerBoard(i);
                }
                else
                {
                    localBoarded |= 1 << i;
                }
            }
        }
    }

    private void TrySell(float deltaTime)
    {
        if (stationBarrier == null || !stationBarrier.OnTrack || StationOpen)
        {
            saleTimer = 0f;
            return;
        }

        bool touching = activeRoute == 0 ? position >= stationBarrier.S - GateClearance - TrainLength - 1f : position <= stationBarrier.S + GateClearance + 1f;
        if (!touching || Mathf.Abs(speed) > 0.05f)
        {
            saleTimer = 0f;
            return;
        }

        saleTimer += deltaTime;
        if (saleTimer < SaleSeconds)
        {
            return;
        }

        saleTimer = 0f;
        departTimer = DepartSeconds;
        int vips = (RunDirector.Instance != null ? RunDirector.Instance.Vips : 0) + CountBits(BoardedMask);
        int earned = Mathf.RoundToInt(stowedMass) + vips * VipBonus;
        if (MissionState.Instance != null)
        {
            MissionState.Instance.AddScore(earned);
        }

        if (ItemNet.Instance != null)
        {
            ItemNet.Instance.ServerSellCargo();
        }

        ServerAwardTrainPart();

        if (Networked)
        {
            TrainNet.Instance.ServerOpenStation(Mathf.RoundToInt(stowedMass), earned);
        }
        else
        {
            localStationOpen = true;
            localNet = false;
            ClearCargo();
        }
    }

    private void TryDepart(float deltaTime)
    {
        if (!StationOpen || departSent)
        {
            return;
        }

        departTimer -= deltaTime;
        if (Networked)
        {
            TrainNet.Instance.ServerSetDepartLeft(Mathf.Max(0, Mathf.CeilToInt(departTimer)));
        }

        if (departTimer > 0f)
        {
            return;
        }

        departSent = true;
        if (RunDirector.Instance != null && RunDirector.Instance.IsSpawned)
        {
            RunDirector.Instance.ServerPlunge(CountBits(BoardedMask));
        }
    }

    private void TryNet()
    {
        if (NetOn || !(Running || Mathf.Abs(speed) > 0.3f) || !OnPlunge(Direction))
        {
            return;
        }

        if (Networked)
        {
            TrainNet.Instance.ServerNetOn();
        }
        else
        {
            localNet = true;
        }
    }

    public void ClearCargo()
    {
        stowedMass = 0f;
        stowedOre = 0;
        stowedItems = 0;
    }

    private void TryRespawns(float deltaTime)
    {
        foreach (PlayerHealth player in PlayerHealth.All)
        {
            if (player == null || !player.IsDown || player.IsGhost)
            {
                padTimers.Remove(player);
                continue;
            }

            bool onPad = false;
            bool byRider = false;
            Vector3 padSpot = Vector3.zero;
            PlayerHealth rider = player.SpectateTarget;
            foreach (Barrier barrier in barriers)
            {
                if (!barrier.HasPad)
                {
                    continue;
                }

                Vector3 offset = player.transform.position - barrier.Pad;
                if (Mathf.Abs(offset.y) < 2.5f && new Vector2(offset.x, offset.z).magnitude < PadRadius)
                {
                    onPad = true;
                    padSpot = barrier.Pad;
                    break;
                }

                if (rider != null && !rider.IsDown)
                {
                    Vector3 riderOffset = rider.transform.position - barrier.Pad;
                    if (Mathf.Abs(riderOffset.y) < 2.5f && new Vector2(riderOffset.x, riderOffset.z).magnitude < PadRadius)
                    {
                        onPad = true;
                        byRider = true;
                        padSpot = barrier.Pad;
                        break;
                    }
                }
            }

            if (!onPad)
            {
                padTimers.Remove(player);
                continue;
            }

            padTimers.TryGetValue(player, out float timer);
            timer += deltaTime;
            if (timer >= RespawnSeconds)
            {
                padTimers.Remove(player);
                player.ReviveFull();
                if (byRider)
                {
                    PlayerCarry carry = player.GetComponent<PlayerCarry>();
                    if (carry != null)
                    {
                        carry.TeleportRpc(padSpot + Vector3.up * 0.4f);
                    }
                }
                if (TrainNet.Instance != null && TrainNet.Instance.IsSpawned)
                {
                    TrainNet.Instance.ServerRespawnPop(player.transform.position);
                }

                continue;
            }

            padTimers[player] = timer;
        }
    }

    private void AnimateBarriers(float deltaTime)
    {
        goLamp ??= StateMaterial(true);
        stopLamp ??= StateMaterial(false);
        foreach (Barrier barrier in barriers)
        {
            if (barrier.Event)
            {
                continue;
            }

            bool open = BarrierOpen(barrier);
            float before = barrier.Open01;
            barrier.Open01 = Mathf.MoveTowards(barrier.Open01, open ? 1f : 0f, deltaTime * (barrier.Station ? 0.6f : 0.8f));
            if (before <= 0f && barrier.Open01 > 0f)
            {
                SynthSounds.PlayAt(barrier.Station ? "rumble" : "coin", barrier.Mover.position, 0.9f, 1f, 60f);
            }

            if (barrier.Station)
            {
                barrier.Mover.localPosition = Vector3.down * 2.6f * barrier.Open01;
            }
            else
            {
                barrier.Mover.localRotation = Quaternion.Euler(0f, 0f, -82f * barrier.Open01);
            }

            Material lamp = open ? goLamp : stopLamp;
            if (barrier.Lamp.sharedMaterial != lamp)
            {
                barrier.Lamp.sharedMaterial = lamp;
            }
        }
    }

    private bool LocalRunActive()
    {
        return PlayerNetwork.Local != null && RunDirector.Instance != null && RunDirector.Instance.RunInProgress;
    }

    private void OnGUI()
    {
        if (!LocalRunActive() || GuideConsole.IsOpen)
        {
            return;
        }

        DrawCompanyLine();

        if (StationOpen && !NetOn)
        {
            ScreenPrompt.Show("Cargo sold!  Station shop is open on the platform.  Next level in " + Mathf.CeilToInt(DepartSecondsLeft) + " s (or press the green DEPART button)", new Color(1f, 0.85f, 0.4f));
        }

        ticketBig ??= new GUIStyle(GUI.skin.label) { fontSize = 26, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleRight, wordWrap = false, clipping = TextClipping.Overflow };
        ticketSmall ??= new GUIStyle(GUI.skin.label) { fontSize = 12, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
        ticketBig.normal.textColor = TicketInk;
        ticketSmall.normal.textColor = TicketInk;

        const float width = 190f;
        const float height = 104f;
        const float stub = 40f;
        Rect area = new Rect(Screen.width - width - 16f, 44f, width, height);
        Color old = GUI.color;
        GUI.color = TicketPaper;
        GUI.DrawTexture(new Rect(area.x + stub, area.y, width - stub, height), Texture2D.whiteTexture);
        GUI.color = TicketStub;
        GUI.DrawTexture(new Rect(area.x, area.y, stub, height), Texture2D.whiteTexture);
        GUI.color = TicketInk;
        for (float y = area.y + 4f; y < area.yMax - 4f; y += 9f)
        {
            GUI.DrawTexture(new Rect(area.x + stub - 1.5f, y, 3f, 4f), Texture2D.whiteTexture);
        }

        GUI.color = new Color(0.12f, 0.1f, 0.1f);
        GUI.DrawTexture(new Rect(area.x + stub - 7f, area.y - 7f, 14f, 14f), Texture2D.whiteTexture);
        GUI.DrawTexture(new Rect(area.x + stub - 7f, area.yMax - 7f, 14f, 14f), Texture2D.whiteTexture);
        GUI.color = old;

        string vertical = "M\nA\nS\nS";
        GUI.Label(new Rect(area.x, area.y + 8f, stub, height - 16f), vertical, ticketSmall);
        int needed = NextTollMass();
        GUI.Label(new Rect(area.x + stub, area.y + 8f, width - stub - 14f, height - 30f), Mathf.RoundToInt(stowedMass) + " / " + (needed > 0 ? needed.ToString() : "-"), ticketBig);
        int vips = (RunDirector.Instance != null ? RunDirector.Instance.Vips : 0) + CountBits(BoardedMask);
        if (vips > 0)
        {
            ticketSmall.alignment = TextAnchor.MiddleLeft;
            GUI.Label(new Rect(area.x + stub + 8f, area.yMax - 20f, 80f, 16f), "VIP x" + vips, ticketSmall);
            ticketSmall.alignment = TextAnchor.MiddleCenter;
        }
    }
}
