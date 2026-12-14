using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public partial class TeamTrain
{
    public const int UpgradeHorn = 1;
    public const int UpgradeFloodlights = 2;
    public const int UpgradeHidingCrate = 4;
    public const int UpgradeBunting = 8;
    public const int UpgradeDuck = 16;
    public const int UpgradePlant = 32;
    public const int UpgradeLamp = 64;
    public const int UpgradeBayMedium = 128;
    public const int UpgradeBayLarge = 256;

    private const float HornRange = 30f;
    private int builtUpgrades = -1;
    private readonly List<GameObject> upgradeParts = new List<GameObject>();
    private float hornCooldown;

    public static int OwnedUpgrades => ShopNet.Instance != null ? ShopNet.Instance.TrainUpgrades : 0;

    public bool InHidingCrate(Vector3 world)
    {
        if ((builtUpgrades & UpgradeHidingCrate) == 0 || cars[PassengerCar] == null)
        {
            return false;
        }

        Vector3 local = cars[PassengerCar].InverseTransformPoint(world) - CrateCenter;
        return Mathf.Abs(local.x) < 0.75f && Mathf.Abs(local.z) < 1.05f && local.y > -0.4f && local.y < 0.9f;
    }

    private static Vector3 CrateCenter => new Vector3(0f, FloorTop, -CarLength * 0.5f + 1.4f);

    private void UpdateUpgrades(float deltaTime)
    {
        int owned = OwnedUpgrades;
        if (owned != builtUpgrades)
        {
            BuildUpgrades(owned);
        }

        hornCooldown -= deltaTime;
        if ((builtUpgrades & UpgradeHorn) == 0 || !((Keyboard.current != null && Keyboard.current.jKey.wasPressedThisFrame) || GamepadInput.Horn) || PlayerInputReader.ExtraMenuOpen)
        {
            return;
        }

        PlayerNetwork local = PlayerNetwork.Local;
        if (local == null || !IsAboard(local.transform.position) || hornCooldown > 0f)
        {
            return;
        }

        hornCooldown = 4f;
        if (TrainNet.Instance != null && TrainNet.Instance.IsSpawned)
        {
            TrainNet.Instance.HornRpc();
        }
        else
        {
            PlayHorn();
            ServerHorn();
        }
    }

    public void PlayHorn()
    {
        if (cars[LocoCar] == null)
        {
            return;
        }

        Vector3 at = cars[LocoCar].TransformPoint(new Vector3(0f, FloorTop + (handcar ? 1.2f : 2.6f), CarLength * 0.5f));
        SynthSounds.PlayAt("trainhorn", at, 1f, 1f, 120f);
    }

    public void ServerHorn()
    {
        if (cars[LocoCar] == null)
        {
            return;
        }

        Vector3 at = cars[LocoCar].position;
        Stealth.MakeNoise(at, 45f);
        foreach (CeilingGrabber grabber in FindObjectsByType<CeilingGrabber>(FindObjectsSortMode.None))
        {
            if (grabber != null && Vector3.Distance(grabber.transform.position, at) < HornRange)
            {
                grabber.ServerScare();
            }
        }
    }

    private void BuildUpgrades(int owned)
    {
        foreach (GameObject part in upgradeParts)
        {
            if (part != null)
            {
                Destroy(part);
            }
        }

        upgradeParts.Clear();
        builtUpgrades = owned;
        if (cars[LocoCar] == null)
        {
            return;
        }

        Transform loco = cars[LocoCar];
        Transform passenger = cars[PassengerCar];
        Transform cargo = cars[CargoIndex];
        float half = CarLength * 0.5f;

        if ((owned & UpgradeHorn) != 0)
        {
            Material brass = RuntimeMaterials.Lit(new Color(0.85f, 0.68f, 0.25f), "Train_Horn");
            GameObject horn = Group(loco, "Horn");
            if (handcar)
            {
                Prims.Tube(horn.transform, "HornPipeL", new Vector3(-1.35f, FloorTop + 0.35f, half - 0.25f), new Vector3(0.2f, 0.35f, 0.2f), brass);
                Prims.Tube(horn.transform, "HornPipeR", new Vector3(1.35f, FloorTop + 0.4f, half - 0.25f), new Vector3(0.16f, 0.4f, 0.16f), brass);
            }
            else
            {
                Prims.Tube(horn.transform, "HornPipeL", new Vector3(-0.35f, FloorTop + 2.55f, half - 0.6f), new Vector3(0.22f, 0.35f, 0.22f), brass);
                Prims.Tube(horn.transform, "HornPipeR", new Vector3(0.35f, FloorTop + 2.6f, half - 0.6f), new Vector3(0.18f, 0.45f, 0.18f), brass);
            }
        }

        if ((owned & UpgradeFloodlights) != 0)
        {
            Material lamp = RuntimeMaterials.Glow(new Color(1f, 0.95f, 0.8f), "Train_Flood", 2.5f);
            GameObject lights = Group(loco, "Floodlights");
            Floodlight(lights.transform, new Vector3(0f, FloorTop + (handcar ? 0.75f : 2.2f), half + 0.05f), Vector3.forward, lamp);
            GameObject rear = Group(cargo, "RearFloodlight");
            Floodlight(rear.transform, new Vector3(0f, FloorTop + 1.6f, -half - 0.05f), Vector3.back, lamp);
        }

        if ((owned & UpgradeHidingCrate) != 0)
        {
            Material wood = RuntimeMaterials.Lit(new Color(0.45f, 0.32f, 0.2f), "Train_Crate");
            Material lid = RuntimeMaterials.Ghost(new Color(0.3f, 0.22f, 0.14f), "Train_CrateLid", 0.85f);
            GameObject crate = Group(passenger, "HidingCrate");
            Vector3 c = CrateCenter;
            Part(crate.transform, "CrateL", c + new Vector3(-0.8f, 0.5f, 0f), new Vector3(0.1f, 1f, 2.2f), wood, true);
            Part(crate.transform, "CrateR", c + new Vector3(0.8f, 0.5f, 0f), new Vector3(0.1f, 1f, 2.2f), wood, true);
            Part(crate.transform, "CrateBack", c + new Vector3(0f, 0.5f, -1.1f), new Vector3(1.7f, 1f, 0.1f), wood, true);
            Part(crate.transform, "CrateFront", c + new Vector3(0f, 0.3f, 1.1f), new Vector3(1.7f, 0.6f, 0.1f), wood, true);
            Part(crate.transform, "CrateLid", c + new Vector3(0f, 1.02f, -0.2f), new Vector3(1.7f, 0.06f, 1.8f), lid, false);
        }

        if ((owned & UpgradeBunting) != 0)
        {
            GameObject bunting = Group(loco, "Bunting");
            Color[] colors = { new Color(1f, 0.3f, 0.3f), new Color(1f, 0.85f, 0.25f), new Color(0.3f, 0.7f, 1f), new Color(0.4f, 1f, 0.5f) };
            for (int i = 0; i < 9; i++)
            {
                float z = Mathf.Lerp(-half + 0.4f, half - 0.4f, i / 8f);
                Material flag = RuntimeMaterials.Lit(colors[i % colors.Length], "Train_Flag" + (i % colors.Length));
                float flagY = handcar ? FloorTop - 0.2f : FloorTop + 2.1f - Mathf.Sin(i / 8f * Mathf.PI) * 0.25f;
                GameObject piece = Part(bunting.transform, "Flag", new Vector3(CarWidth * 0.5f + 0.02f, flagY, z), new Vector3(0.02f, 0.3f, 0.3f), flag, false);
                piece.transform.localRotation = Quaternion.Euler(45f, 0f, 0f);
            }
        }

        if ((owned & UpgradeDuck) != 0)
        {
            Material yellow = RuntimeMaterials.Lit(new Color(1f, 0.85f, 0.15f), "Train_Duck");
            Material beak = RuntimeMaterials.Lit(new Color(1f, 0.5f, 0.1f), "Train_DuckBeak");
            GameObject duck = Group(loco, "RubberDuck");
            Vector3 seat = handcar ? new Vector3(-0.8f, -2.55f, -5.45f) : Vector3.zero;
            Prims.Ball(duck.transform, "DuckBody", seat + new Vector3(0.8f, FloorTop + 2.75f, half - 1.2f), new Vector3(0.5f, 0.38f, 0.62f), yellow);
            Prims.Ball(duck.transform, "DuckHead", seat + new Vector3(0.8f, FloorTop + 3.08f, half - 1f), Vector3.one * 0.3f, yellow);
            Prims.Box(duck.transform, "DuckBeak", seat + new Vector3(0.8f, FloorTop + 3.05f, half - 0.82f), new Vector3(0.14f, 0.06f, 0.14f), beak);
        }

        if ((owned & UpgradePlant) != 0)
        {
            Material pot = RuntimeMaterials.Lit(new Color(0.7f, 0.35f, 0.2f), "Train_Pot");
            Material leaf = RuntimeMaterials.Lit(new Color(0.25f, 0.65f, 0.25f), "Train_Leaf");
            GameObject plant = Group(passenger, "PottedPlant");
            Prims.Tube(plant.transform, "Pot", new Vector3(CarWidth * 0.5f - 0.35f, FloorTop + 0.25f, half - 0.6f), new Vector3(0.4f, 0.25f, 0.4f), pot);
            Prims.Ball(plant.transform, "Leaves", new Vector3(CarWidth * 0.5f - 0.35f, FloorTop + 0.8f, half - 0.6f), new Vector3(0.6f, 0.7f, 0.6f), leaf);
        }

        foreach (GameObject part in upgradeParts)
        {
            Prims.SetLayers(part.transform, FacilityGenerator.CaveLightLayer);
        }
    }

    private GameObject Group(Transform car, string name)
    {
        GameObject group = new GameObject("Upgrade_" + name);
        group.transform.SetParent(car, false);
        upgradeParts.Add(group);
        return group;
    }

    private static void Floodlight(Transform parent, Vector3 localPosition, Vector3 facing, Material lamp)
    {
        GameObject housing = Prims.Box(parent, "FloodLamp", localPosition, new Vector3(0.7f, 0.35f, 0.12f), lamp);
        GameObject beam = new GameObject("FloodBeam");
        beam.transform.SetParent(parent, false);
        beam.transform.localPosition = localPosition + facing * 0.2f;
        beam.transform.localRotation = Quaternion.LookRotation(facing + Vector3.down * 0.12f);
        Light light = beam.AddComponent<Light>();
        light.type = LightType.Spot;
        light.spotAngle = 70f;
        light.range = 38f;
        light.intensity = 7f;
        light.color = new Color(1f, 0.95f, 0.82f);
        light.shadows = LightShadows.None;
        Prims.LightLayers(light);
        housing.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }
}
