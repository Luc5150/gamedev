using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

public partial class HazardNet : NetworkBehaviour
{
    public const string LevelsKey = "Stats_LevelsPlayed";
    public const string PlaytimeKey = "Stats_PlaytimeSeconds";
    public const string MysteryModeKey = "Dev_MysteryMode";
    public const float LureRadius = 12f;
    public const int WebStrength = 12;

    private const float MineTrigger = 1.1f;
    private const float MineFuse = 0.7f;

    private static readonly string[] MysteryNames =
    {
        "SPEED BOOST!", "LOW GRAVITY!", "FULL REPAIR!", "FREE CRYSTAL!", "CONFETTI! +3", "KABOOM!", "LAUNCHED!", "WHOOPS, TELEPORTED!", "SIREN! EVERYTHING HEARD THAT"
    };

    private class Web
    {
        public GameObject Root;
        public int Progress;
        public Vector3 Normal;
    }

    public static HazardNet Instance { get; private set; }

    private readonly Dictionary<ulong, Web> webs = new Dictionary<ulong, Web>();
    private int caveInRun = -1;
    private float playtimeSave;
    private Transform effectsRoot;

    public static int MysteryMode
    {
        get => PlayerPrefs.GetInt(MysteryModeKey, 0);
        set => PlayerPrefs.SetInt(MysteryModeKey, Mathf.Clamp(value, 0, 2));
    }

    public static int LevelsPlayed => PlayerPrefs.GetInt(LevelsKey, 0);
    public static float PlaytimeSeconds => PlayerPrefs.GetFloat(PlaytimeKey, 0f);

    public static bool MysterySafe
    {
        get
        {
            int mode = MysteryMode;
            if (mode == 1)
            {
                return true;
            }

            if (mode == 2)
            {
                return false;
            }

            return LevelsPlayed < 2 || PlaytimeSeconds < 1800f;
        }
    }

    public static void CountLevelPlayed()
    {
        PlayerPrefs.SetInt(LevelsKey, LevelsPlayed + 1);
        PlayerPrefs.Save();
    }

    private void Awake()
    {
        Instance = this;
    }

    public override void OnNetworkSpawn()
    {
        Instance = this;
        ListenForDoors();
    }

    public override void OnNetworkDespawn()
    {
        StopListeningForDoors();
        if (Instance == this)
        {
            Instance = null;
        }

        ClearWebs();
    }

    private Transform EffectsRoot
    {
        get
        {
            if (effectsRoot == null)
            {
                effectsRoot = new GameObject("HazardEffects").transform;
                FacilityGenerator generator = FacilityGenerator.Instance;
                if (generator != null)
                {
                    effectsRoot.SetParent(generator.transform, false);
                }
            }

            return effectsRoot;
        }
    }

    public void ClearRun()
    {
        ClearWebs();
        ResetCaveDoors();
        if (effectsRoot != null)
        {
            Destroy(effectsRoot.gameObject);
            effectsRoot = null;
        }
    }

    private void ClearWebs()
    {
        foreach (Web web in webs.Values)
        {
            if (web.Root != null)
            {
                Destroy(web.Root);
            }
        }

        webs.Clear();
    }

    private void Update()
    {
        if (!IsSpawned || !IsServer)
        {
            return;
        }

        bool inRun = RunDirector.Instance != null && RunDirector.Instance.RunInProgress;
        if (inRun)
        {
            playtimeSave += Time.unscaledDeltaTime;
            if (playtimeSave >= 10f)
            {
                PlayerPrefs.SetFloat(PlaytimeKey, PlaytimeSeconds + playtimeSave);
                playtimeSave = 0f;
            }
        }

        UpdateMines();
        UpdateLasers();
        UpdateWebs();
        UpdateChases();
        UpdateRockfall(inRun);
    }

    private float rockfallTimer = 70f;

    private void UpdateRockfall(bool inRun)
    {
        FacilityGenerator generator = FacilityGenerator.Instance;
        if (!inRun || generator == null || generator.Layout == null)
        {
            rockfallTimer = 70f;
            return;
        }

        rockfallTimer -= Time.deltaTime;
        if (rockfallTimer > 0f)
        {
            return;
        }

        rockfallTimer = Random.Range(40f, 90f);
        CavernLayout layout = generator.Layout;
        for (int attempt = 0; attempt < 50; attempt++)
        {
            Vector2 point = new Vector2(Random.Range(0f, CavernLayout.Width), Random.Range(0f, CavernLayout.Depth));
            if (!layout.IsOpenAt(point))
            {
                continue;
            }

            float floor = layout.SampleFloor(point);
            float ceiling = layout.SampleCeiling(point);
            Vector3 at = new Vector3(point.x, floor, point.y);
            if (ceiling - floor < 4.5f || ceiling > CavernLayout.RockTop - 0.5f || generator.NearStation(point, 30f))
            {
                continue;
            }

            RockfallRpc(at, ceiling, Random.Range(2.2f, 3.2f));
            return;
        }
    }

    [Rpc(SendTo.Everyone)]
    private void RockfallRpc(Vector3 at, float ceiling, float size)
    {
        SynthSounds.PlayAt("rumble", at + Vector3.up * 4f, 0.8f, 0.7f, 60f);
        FallingRock.Spawn(EffectsRoot, at, ceiling, size, 1.8f);
        if (PlayerNetwork.Local != null && Vector3.Distance(PlayerNetwork.Local.transform.position, at) < 30f)
        {
            HazardFx.Shake(0.35f, 1.2f);
        }
    }

    private void UpdateChases()
    {
        ItemNet items = ItemNet.Instance;
        if (items == null)
        {
            return;
        }

        foreach (BoulderChase chase in BoulderChase.All)
        {
            if (chase == null || chase.Triggered)
            {
                continue;
            }

            LootItem relic = items.Find(chase.RelicId);
            if (relic != null && (relic.IsHeld || (relic.transform.position - chase.RelicSpot).sqrMagnitude > 1.2f))
            {
                ChaseRpc(chase.Index);
            }
        }
    }

    [Rpc(SendTo.Everyone)]
    private void ChaseRpc(int index)
    {
        foreach (BoulderChase chase in BoulderChase.All)
        {
            if (chase != null && chase.Index == index)
            {
                chase.Trigger();
            }
        }
    }

    private void UpdateMines()
    {
        IReadOnlyList<Mine> mines = Mine.All;
        for (int m = mines.Count - 1; m >= 0; m--)
        {
            Mine mine = mines[m];
            if (mine == null || !mine.Armed)
            {
                continue;
            }

            if (mine.FuseTimer >= 0f)
            {
                mine.FuseTimer -= Time.deltaTime;
                if (mine.FuseTimer <= 0f)
                {
                    mine.FuseTimer = -1f;
                    ServerExplode(mine.transform.position, 4.5f, 2);
                    MineDoneRpc(mine.Index, -1);
                }

                continue;
            }

            foreach (PlayerHealth player in PlayerHealth.All)
            {
                if (player == null || player.IsGhost)
                {
                    continue;
                }

                Vector3 offset = player.transform.position - mine.transform.position;
                if (Mathf.Abs(offset.y) > 1.2f)
                {
                    continue;
                }

                offset.y = 0f;
                if (offset.magnitude > MineTrigger)
                {
                    continue;
                }

                if (mine.Mystery)
                {
                    ServerMystery(mine, player);
                }
                else
                {
                    mine.FuseTimer = MineFuse;
                    MineArmRpc(mine.Index);
                    Stealth.MakeNoise(mine.transform.position, 8f);
                }

                break;
            }
        }
    }

    private void ServerMystery(Mine mine, PlayerHealth player)
    {
        bool safe = MysterySafe;
        int effect = safe || Random.value > 0.35f ? Random.Range(0, 5) : Random.Range(5, 9);
        Vector3 at = mine.transform.position;
        PlayerGear gear = player.GetComponent<PlayerGear>();
        PlayerCarry carry = player.GetComponent<PlayerCarry>();
        MechBody mech = player.GetComponent<MechBody>();
        switch (effect)
        {
            case 0:
                if (gear != null)
                {
                    gear.BuffRpc(0, 15f);
                }

                break;
            case 1:
                if (gear != null)
                {
                    gear.BuffRpc(1, 15f);
                }

                break;
            case 2:
                player.ReviveFull();
                if (mech != null)
                {
                    mech.ServerRepair();
                }

                break;
            case 3:
                if (ItemNet.Instance != null)
                {
                    ItemNet.Instance.ServerSpawnGear(ItemKind.Crystal, null, at + Vector3.up * 0.8f);
                }

                break;
            case 4:
                if (MissionState.Instance != null)
                {
                    MissionState.Instance.AddScore(3);
                }

                break;
            case 5:
                ServerExplode(at, 4.5f, 2);
                break;
            case 6:
                if (mech != null)
                {
                    mech.ShoveRpc(Vector3.up * 24f + Random.insideUnitSphere * 4f, true);
                }

                break;
            case 7:
                if (carry != null)
                {
                    carry.TeleportRpc(RandomPointNear(player.transform.position));
                }

                break;
            case 8:
                Stealth.MakeNoise(at, 50f);
                Stealth.Distract(at);
                break;
        }

        MineDoneRpc(mine.Index, effect);
    }

    public static Vector3 RandomPointNear(Vector3 position)
    {
        FacilityGenerator generator = FacilityGenerator.Instance;
        if (generator == null || generator.Layout == null)
        {
            return position;
        }

        return generator.RandomFloorPoint(generator.Layout.IsDeep(position), new System.Random(Random.Range(1, int.MaxValue))) + Vector3.up * 0.3f;
    }

    [Rpc(SendTo.Everyone)]
    private void MineArmRpc(int index)
    {
        Mine mine = FindMine(index);
        if (mine != null)
        {
            mine.FuseTimer = MineFuse;
            SynthSounds.PlayAt("click", mine.transform.position, 1f, 1.3f, 20f);
            SynthSounds.PlayAt("beep", mine.transform.position, 0.8f, 1.6f, 25f);
        }
    }

    [Rpc(SendTo.Everyone)]
    private void MineDoneRpc(int index, int effect)
    {
        Mine mine = FindMine(index);
        if (mine == null)
        {
            return;
        }

        Vector3 at = mine.transform.position;
        mine.Disarm();
        if (effect < 0 || effect == 5)
        {
            BoomEffect(at);
        }
        else
        {
            SynthSounds.PlayAt(effect == 8 ? "honk" : "sparkle", at + Vector3.up, 1f, effect == 8 ? 0.7f : 1f, effect == 8 ? 80f : 30f);
            SynthSounds.PlayAt("pop", at + Vector3.up, 0.8f, 1.2f, 25f);
            SpawnBurst(at + Vector3.up * 0.6f, effect == 4 ? new Color(1f, 0.85f, 0.2f) : new Color(0.75f, 0.35f, 1f), effect == 4 ? 26 : 10);
        }

        if (effect >= 0 && PlayerNetwork.Local != null && Vector3.Distance(PlayerNetwork.Local.transform.position, at) < 6f)
        {
            HazardFx.Popup("MYSTERY MINE: " + MysteryNames[Mathf.Clamp(effect, 0, MysteryNames.Length - 1)], effect >= 5 ? new Color(1f, 0.4f, 0.3f) : new Color(0.8f, 0.55f, 1f));
        }
    }

    private static Mine FindMine(int index)
    {
        foreach (Mine mine in Mine.All)
        {
            if (mine != null && mine.Index == index)
            {
                return mine;
            }
        }

        return null;
    }

    public void ServerDynamite(Vector3 at)
    {
        if (!IsServer)
        {
            return;
        }

        ServerExplode(at, Dynamite.Radius, 2);
        DynamiteRpc(at);
    }

    [Rpc(SendTo.Everyone)]
    private void DynamiteRpc(Vector3 at)
    {
        BoomEffect(at);
        SpawnBurst(at + Vector3.up, new Color(0.55f, 0.5f, 0.45f), 18);
        if (FacilityGenerator.Instance != null)
        {
            FacilityGenerator.Instance.Blast(at, Dynamite.Radius);
        }
    }

    public void ServerExplode(Vector3 at, float radius, int damage)
    {
        if (!IsServer)
        {
            return;
        }

        Stealth.MakeNoise(at, 34f);
        foreach (PlayerHealth player in PlayerHealth.All)
        {
            if (player == null || player.IsGhost)
            {
                continue;
            }

            Vector3 offset = player.transform.position + Vector3.up - at;
            float distance = offset.magnitude;
            if (distance > radius)
            {
                continue;
            }

            player.TakeHit(distance < radius * 0.55f ? damage : 1);
            MechBody mech = player.GetComponent<MechBody>();
            if (mech != null)
            {
                Vector3 away = offset.sqrMagnitude > 0.01f ? offset.normalized : Vector3.up;
                away.y = Mathf.Max(0.5f, away.y);
                mech.ShoveRpc(away.normalized * Mathf.Lerp(18f, 8f, distance / radius), true);
                mech.ServerHitFrom(at, 0f);
            }
        }

        foreach (EnemyHealth enemy in FindObjectsByType<EnemyHealth>(FindObjectsSortMode.None))
        {
            if (enemy != null && !enemy.IsDead && Vector3.Distance(enemy.transform.position, at) < radius)
            {
                enemy.TakeDamage(6);
                EnemyChaser chaser = enemy.GetComponent<EnemyChaser>();
                if (chaser != null)
                {
                    chaser.Knockback((enemy.transform.position - at).normalized * 10f + Vector3.up * 6f);
                }
            }
        }
    }

    private void BoomEffect(Vector3 at)
    {
        SynthSounds.PlayAt("boom", at + Vector3.up, 1f, Random.Range(0.9f, 1.05f), 70f);
        SpawnBurst(at + Vector3.up * 0.5f, new Color(1f, 0.55f, 0.15f), 16);
        GameObject flash = new GameObject("BoomLight");
        flash.transform.SetParent(EffectsRoot, false);
        flash.transform.position = at + Vector3.up;
        Light light = flash.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = new Color(1f, 0.6f, 0.25f);
        light.range = 14f;
        light.intensity = 6f;
        Prims.LightLayers(light);
        Destroy(flash, 0.25f);
        if (PlayerNetwork.Local != null && Vector3.Distance(PlayerNetwork.Local.transform.position, at) < 20f)
        {
            HazardFx.Shake(1.4f, 0.4f);
        }
    }

    private void SpawnBurst(Vector3 at, Color color, int count)
    {
        Material material = RuntimeMaterials.Glow(color, "Hazard_Burst_" + ColorUtility.ToHtmlStringRGB(color), 2f);
        for (int i = 0; i < count; i++)
        {
            GameObject bit = Prims.Box(EffectsRoot, "Burst", Vector3.zero, Vector3.one * Random.Range(0.08f, 0.16f), material, true);
            bit.transform.position = at + Random.insideUnitSphere * 0.3f;
            bit.layer = 2;
            Rigidbody body = bit.AddComponent<Rigidbody>();
            body.mass = 0.05f;
            body.linearVelocity = Random.insideUnitSphere * 5f + Vector3.up * 5f;
            Destroy(bit, Random.Range(1.2f, 2.2f));
        }
    }

    private void UpdateLasers()
    {
        foreach (LaserTrap trap in LaserTrap.All)
        {
            if (trap == null || !trap.Dangerous)
            {
                continue;
            }

            foreach (PlayerHealth player in PlayerHealth.All)
            {
                if (player == null || player.IsGhost || player.IsDown)
                {
                    continue;
                }

                if (trap.Slices(player.transform.position))
                {
                    player.Kill();
                    SliceRpc(player.NetworkObjectId, trap.transform.position + Vector3.up * trap.BeamHeight);
                    if (MissionState.Instance != null)
                    {
                        MissionState.Instance.ReportPlayerDown();
                    }
                }
            }
        }
    }

    [Rpc(SendTo.Everyone)]
    private void SliceRpc(ulong playerId, Vector3 at)
    {
        SynthSounds.PlayAt("zap", at, 1f, 0.7f, 50f);
        SynthSounds.PlayAt("crack", at, 0.8f, 1.4f, 40f);
        MechBody mech = Net.FindSpawned<MechBody>(playerId);
        if (mech != null)
        {
            mech.SliceVisual();
        }
    }

    public void ServerPartGrabbed(Vector3 at)
    {
        FacilityGenerator generator = FacilityGenerator.Instance;
        if (!IsServer || generator == null || caveInRun == generator.RunNumber)
        {
            return;
        }

        caveInRun = generator.RunNumber;
        CaveInRpc(at, Random.Range(1, int.MaxValue));
    }

    [Rpc(SendTo.Everyone)]
    private void CaveInRpc(Vector3 at, int seed)
    {
        FacilityGenerator generator = FacilityGenerator.Instance;
        if (generator == null || generator.Layout == null)
        {
            return;
        }

        CavernLayout layout = generator.Layout;
        System.Random random = new System.Random(seed);
        SynthSounds.PlayAt("rumble", at + Vector3.up * 4f, 1f, 0.8f, 90f);
        if (PlayerNetwork.Local != null && Vector3.Distance(PlayerNetwork.Local.transform.position, at) < 45f)
        {
            HazardFx.Shake(0.9f, 2.2f);
            HazardFx.Popup("THE CAVE IS COLLAPSING!", new Color(1f, 0.7f, 0.35f));
        }

        int placed = 0;
        for (int attempt = 0; attempt < 60 && placed < 16; attempt++)
        {
            float angle = (float)random.NextDouble() * Mathf.PI * 2f;
            float distance = 3f + (float)random.NextDouble() * 20f;
            Vector2 point = new Vector2(at.x + Mathf.Cos(angle) * distance, at.z + Mathf.Sin(angle) * distance);
            float size = 0.9f + (float)random.NextDouble() * 0.9f;
            float delay = 1.1f + placed * 0.22f + (float)random.NextDouble() * 0.4f;
            if (!layout.IsOpenAt(point) || generator.InTrainCorridor(point, 1.5f))
            {
                continue;
            }

            float floor = layout.SampleFloor(point);
            float ceiling = layout.SampleCeiling(point);
            if (ceiling - floor < 4f || ceiling > CavernLayout.RockTop - 0.5f)
            {
                continue;
            }

            FallingRock.Spawn(EffectsRoot, new Vector3(point.x, floor, point.y), ceiling, size, delay);
            placed++;
        }
    }

    public static void ServerRockImpact(Vector3 at, float size)
    {
        Stealth.MakeNoise(at, 22f);
        foreach (PlayerHealth player in PlayerHealth.All)
        {
            if (player == null || player.IsGhost || player.IsDown)
            {
                continue;
            }

            Vector3 offset = player.transform.position - at;
            offset.y = 0f;
            if (offset.magnitude < size * 0.6f + 0.6f && Mathf.Abs(player.transform.position.y - at.y) < 2.5f)
            {
                bool crush = size >= 2f;
                player.TakeHit(crush ? 3 : 1);
                MechBody mech = player.GetComponent<MechBody>();
                if (mech != null)
                {
                    if (crush)
                    {
                        mech.PancakeRpc(3f);
                    }

                    mech.ShoveRpc((offset.sqrMagnitude > 0.01f ? offset.normalized : Vector3.forward) * (crush ? 3f : 7f) + Vector3.up * 2f, true);
                }
            }
        }

        if (size < 2f)
        {
            return;
        }

        foreach (EnemyHealth enemy in Object.FindObjectsByType<EnemyHealth>(FindObjectsSortMode.None))
        {
            if (enemy == null || enemy.IsDead)
            {
                continue;
            }

            Vector3 offset = enemy.transform.position - at;
            float height = offset.y;
            offset.y = 0f;
            if (offset.magnitude < size * 0.6f + 0.8f && height > -1.5f && height < 4f)
            {
                enemy.TakeDamage(50);
            }
        }
    }

    public void ServerLureFlash(Vector3 at, PlayerCarry holder)
    {
        if (!IsServer)
        {
            return;
        }

        Stealth.MakeNoise(at, 30f);
        FlashRpc(at);
        if (holder != null)
        {
            holder.TeleportRpc(RandomPointNear(holder.transform.position));
        }
    }

    [Rpc(SendTo.Everyone)]
    private void FlashRpc(Vector3 at)
    {
        SynthSounds.PlayAt("flash", at, 1f, 1f, 50f);
        GameObject flash = new GameObject("LureFlash");
        flash.transform.SetParent(EffectsRoot, false);
        flash.transform.position = at + Vector3.up;
        Light light = flash.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = new Color(0.85f, 1f, 0.9f);
        light.range = LureRadius * 1.6f;
        light.intensity = 10f;
        Prims.LightLayers(light);
        Destroy(flash, 0.3f);
        PlayerNetwork local = PlayerNetwork.Local;
        if (local == null)
        {
            return;
        }

        float distance = Vector3.Distance(local.transform.position + Vector3.up, at);
        if (distance <= LureRadius)
        {
            HazardFx.Flash(Mathf.Lerp(1f, 0.55f, distance / LureRadius));
        }
    }

    public void ServerWebPlayer(PlayerCarry victim, Vector3 wallPoint, Vector3 wallNormal, Vector3[] trail)
    {
        if (!IsServer || victim == null)
        {
            return;
        }

        Vector3 hold = wallPoint + wallNormal * 0.7f;
        victim.ServerTetherPoint(hold, PlayerCarry.TetherWeb);
        WebRpc(victim.NetworkObjectId, hold, wallNormal, trail);
    }

    [Rpc(SendTo.Everyone)]
    private void WebRpc(ulong victimId, Vector3 hold, Vector3 normal, Vector3[] trail)
    {
        RemoveWeb(victimId);
        GameObject root = new GameObject("Web_" + victimId);
        root.transform.SetParent(EffectsRoot, false);
        Material silk = RuntimeMaterials.Lit(new Color(0.92f, 0.92f, 0.88f), "Hazard_Web");
        Material glow = RuntimeMaterials.Glow(new Color(0.75f, 0.9f, 0.8f), "Hazard_WebGlow", 1.2f);
        GameObject cocoon = Prims.Ball(root.transform, "Cocoon", Vector3.zero, new Vector3(1.5f, 2.6f, 1.5f), silk);
        cocoon.transform.position = hold + Vector3.up * 1.1f + normal * 0.1f;
        foreach (Renderer renderer in cocoon.GetComponentsInChildren<Renderer>())
        {
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        cocoon.transform.localScale = new Vector3(1.65f, 2.7f, 1.65f);
        Prims.Box(root.transform, "Anchor", Vector3.zero, new Vector3(2.4f, 0.12f, 0.12f), silk).transform.position = hold + Vector3.up * 1.6f - normal * 0.5f;
        if (trail != null && trail.Length > 1)
        {
            LineRenderer line = root.AddComponent<LineRenderer>();
            line.positionCount = trail.Length;
            line.SetPositions(trail);
            line.widthMultiplier = 0.07f;
            line.sharedMaterial = glow;
            line.numCapVertices = 2;
            for (int i = 0; i < trail.Length; i += 3)
            {
                Prims.Ball(root.transform, "WebBlob", Vector3.zero, Vector3.one * 0.35f, glow).transform.position = trail[i];
            }
        }

        cocoon.SetActive(PlayerNetwork.Local == null || PlayerNetwork.Local.NetworkObjectId != victimId);
        webs[victimId] = new Web { Root = root, Normal = normal };
        SynthSounds.PlayAt("chitter", hold, 1f, 1.1f, 40f);
        if (PlayerNetwork.Local != null && PlayerNetwork.Local.NetworkObjectId == victimId)
        {
            HazardFx.Popup("WEBBED! Mash Space or wait for a teammate", new Color(0.85f, 1f, 0.9f));
        }
    }

    public void ServerWebWiggle(PlayerCarry victim)
    {
        AddWebProgress(victim, 1);
    }

    public void ServerWebCut(PlayerCarry victim)
    {
        AddWebProgress(victim, 2);
    }

    private void AddWebProgress(PlayerCarry victim, int amount)
    {
        if (!IsServer || victim == null || victim.TetherKind != PlayerCarry.TetherWeb)
        {
            return;
        }

        if (!webs.TryGetValue(victim.NetworkObjectId, out Web web))
        {
            victim.ServerRelease(Vector3.zero, false);
            return;
        }

        web.Progress += amount;
        if (web.Progress >= WebStrength)
        {
            victim.ServerRelease(web.Normal * 3f + Vector3.up * 2f, false);
            ClearWebRpc(victim.NetworkObjectId);
        }
    }

    private void UpdateWebs()
    {
        if (webs.Count == 0)
        {
            return;
        }

        List<ulong> stale = null;
        foreach (KeyValuePair<ulong, Web> pair in webs)
        {
            PlayerCarry victim = Net.FindSpawned<PlayerCarry>(pair.Key);
            if (victim == null || victim.TetherKind != PlayerCarry.TetherWeb)
            {
                stale ??= new List<ulong>();
                stale.Add(pair.Key);
            }
        }

        if (stale != null)
        {
            foreach (ulong id in stale)
            {
                ClearWebRpc(id);
            }
        }
    }

    [Rpc(SendTo.Everyone)]
    private void ClearWebRpc(ulong victimId)
    {
        if (webs.ContainsKey(victimId))
        {
            SynthSounds.PlayAt("pop", webs[victimId].Root != null ? webs[victimId].Root.transform.position : Vector3.zero, 0.7f, 0.8f, 20f);
        }

        RemoveWeb(victimId);
    }

    private void RemoveWeb(ulong victimId)
    {
        if (webs.TryGetValue(victimId, out Web web))
        {
            if (web.Root != null)
            {
                Destroy(web.Root);
            }

            webs.Remove(victimId);
        }
    }

    public void ServerSound(string sound, Vector3 at, float volume, float pitch, float range)
    {
        if (IsServer)
        {
            SoundRpc(sound, at, volume, pitch, range);
        }
    }

    [Rpc(SendTo.Everyone)]
    private void SoundRpc(string sound, Vector3 at, float volume, float pitch, float range)
    {
        SynthSounds.PlayAt(sound, at, volume, pitch, range);
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    public void DevRivetGunRpc(RpcParams rpcParams = default)
    {
        PlayerCarry carry = ItemNet.CarryOf(rpcParams.Receive.SenderClientId);
        if (carry == null)
        {
            return;
        }

        Vector3 forward = carry.transform.forward;
        forward.y = 0f;
        forward = forward.sqrMagnitude > 0.01f ? forward.normalized : Vector3.forward;
        Vector3 spot = carry.transform.position + forward * 9f + Vector3.up * 2f;
        if (Physics.Raycast(spot, Vector3.down, out RaycastHit hit, 8f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            spot = hit.point;
        }
        else
        {
            spot = carry.transform.position + forward * 9f;
        }

        SpawnRivetGunRpc(spot, Quaternion.LookRotation(-forward));
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    public void DevSummonRpc(byte kind, RpcParams rpcParams = default)
    {
        PlayerCarry carry = ItemNet.CarryOf(rpcParams.Receive.SenderClientId);
        if (carry == null || FacilityGenerator.Instance == null)
        {
            return;
        }

        Vector3 forward = carry.transform.forward;
        forward.y = 0f;
        forward = forward.sqrMagnitude > 0.01f ? forward.normalized : Vector3.forward;
        FacilityGenerator.Instance.SpawnDevMonster((MonsterKind)kind, carry.transform.position + forward * 10f, Quaternion.LookRotation(-forward));
    }

    [Rpc(SendTo.Everyone)]
    private void SpawnRivetGunRpc(Vector3 at, Quaternion facing)
    {
        if (FacilityGenerator.Instance != null)
        {
            FacilityGenerator.Instance.AddDevTurret(at, facing);
        }
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    public void DevStalkerStrikeRpc(RpcParams rpcParams = default)
    {
        PlayerCarry carry = ItemNet.CarryOf(rpcParams.Receive.SenderClientId);
        PlayerMotor player = carry != null ? carry.GetComponent<PlayerMotor>() : null;
        if (player == null)
        {
            return;
        }

        StalkerEnemy best = null;
        float bestDistance = float.MaxValue;
        foreach (StalkerEnemy stalker in StalkerEnemy.All)
        {
            if (stalker == null || !stalker.Alive)
            {
                continue;
            }

            float distance = Vector3.Distance(stalker.transform.position, player.transform.position);
            if (distance < bestDistance)
            {
                best = stalker;
                bestDistance = distance;
            }
        }

        if (best != null)
        {
            best.DevStrike(player);
        }
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    public void DevSpiderAttackRpc(RpcParams rpcParams = default)
    {
        PlayerCarry carry = ItemNet.CarryOf(rpcParams.Receive.SenderClientId);
        PlayerMotor player = carry != null ? carry.GetComponent<PlayerMotor>() : null;
        if (player == null)
        {
            return;
        }

        SpiderEnemy best = null;
        float bestDistance = float.MaxValue;
        foreach (SpiderEnemy spider in SpiderEnemy.All)
        {
            EnemyHealth spiderHealth = spider != null ? spider.GetComponent<EnemyHealth>() : null;
            if (spider == null || spiderHealth != null && spiderHealth.IsDead)
            {
                continue;
            }

            float distance = Vector3.Distance(spider.transform.position, player.transform.position);
            if (distance < bestDistance)
            {
                best = spider;
                bestDistance = distance;
            }
        }

        if (best != null)
        {
            best.DevAttack(player);
        }
    }

    public static void BuildLevelHazards(FacilityGenerator generator, CavernLayout layout, System.Random random, Transform parent)
    {
        Transform root = new GameObject("Hazards").transform;
        root.SetParent(parent, false);
        int chaseIndex = 0;
        foreach (KitRoom room in layout.Rooms)
        {
            if (room.Template == RoomTemplate.BoulderChase)
            {
                BoulderChase.Create(chaseIndex++, room, layout, root);
            }
        }

        int mineIndex = 0;
        foreach (bool deep in new[] { false, true })
        {
            int explosive = (deep ? 5 : 3) + (FacilityGenerator.CurrentLevel - 1) / (deep ? 1 : 2);
            int mystery = deep ? 2 : 2;
            for (int i = 0; i < explosive + mystery; i++)
            {
                Vector3 point = generator.RandomFloorPoint(deep, random);
                if (point == Vector3.zero || generator.InTrainCorridor(new Vector2(point.x, point.z), 1f) || generator.NearStart(point, 18f) || CaveDoor.NearDoor(point, 4f))
                {
                    continue;
                }

                Mine.Create(mineIndex++, i >= explosive, point, root);
            }
        }

        List<CavernTunnel> candidates = new List<CavernTunnel>();
        foreach (CavernTunnel tunnel in layout.Tunnels)
        {
            if (!tunnel.Cliff && !tunnel.Rift && !tunnel.Rail && tunnel.Length > 16f && tunnel.Headroom >= 4f && !CaveDoor.HasDoor(tunnel))
            {
                candidates.Add(tunnel);
            }
        }

        int laserIndex = 0;
        foreach (bool deep in new[] { false, true })
        {
            int wanted = deep ? 2 : 1;
            for (int attempt = 0; attempt < 20 && wanted > 0 && candidates.Count > 0; attempt++)
            {
                CavernTunnel tunnel = candidates[random.Next(candidates.Count)];
                float s = tunnel.Length * (0.35f + 0.3f * (float)random.NextDouble());
                Vector2 point = tunnel.PointAt(s);
                if (layout.IsDeep(point) != deep || generator.InTrainCorridor(point, 3f))
                {
                    continue;
                }

                float floor = tunnel.FloorAt(s);
                if (Mathf.Abs(layout.SampleFloor(point) - floor) > 0.4f || tunnel.RampProgress(s) > 0.01f && tunnel.RampProgress(s) < 0.99f)
                {
                    continue;
                }

                Vector2 direction = tunnel.DirectionAt(s);
                LaserTrap.Create(laserIndex++, new Vector3(point.x, floor, point.y), new Vector3(direction.x, 0f, direction.y), tunnel.Width, tunnel.CeilingAt(s) - floor, root);
                candidates.Remove(tunnel);
                wanted--;
            }
        }
    }
}
