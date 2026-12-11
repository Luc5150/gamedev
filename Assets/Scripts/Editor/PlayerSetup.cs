using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEditor;
using UnityEngine;

public static class PlayerSetup
{
    private const string PrefabFolder = "Assets/Prefabs";
    private const string PrefabPath = "Assets/Prefabs/Player.prefab";

    public static GameObject CreatePlayerPrefab()
    {
        if (!AssetDatabase.IsValidFolder(PrefabFolder))
        {
            AssetDatabase.CreateFolder("Assets", "Prefabs");
        }

        GameObject player = new GameObject("Player");
        player.AddComponent<NetworkObject>();

        CharacterController controller = player.AddComponent<CharacterController>();
        controller.height = 2f;
        controller.radius = 0.4f;
        controller.center = new Vector3(0f, 1f, 0f);
        controller.slopeLimit = 50f;
        controller.stepOffset = 0.4f;
        controller.skinWidth = 0.05f;

        GameObject mech = new GameObject("Mech");
        mech.transform.SetParent(player.transform, false);

        GameObject body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        body.name = "Body";
        body.transform.SetParent(mech.transform, false);
        body.transform.localPosition = new Vector3(0f, 1.25f, 0f);
        body.transform.localScale = new Vector3(0.85f, 0.55f, 0.75f);
        Object.DestroyImmediate(body.GetComponent<Collider>());

        CreateMechPart("LegL", PrimitiveType.Cube, mech.transform, new Vector3(-0.22f, 0.4f, 0f), new Vector3(0.24f, 0.8f, 0.3f), "MechDark", MechDark);
        CreateMechPart("LegR", PrimitiveType.Cube, mech.transform, new Vector3(0.22f, 0.4f, 0f), new Vector3(0.24f, 0.8f, 0.3f), "MechDark", MechDark);
        CreateMechPart("Pilot", PrimitiveType.Sphere, mech.transform, new Vector3(0f, 1.92f, 0.05f), new Vector3(0.34f, 0.34f, 0.34f), "AlienGreen", new Color(0.45f, 0.9f, 0.35f));
        CreateMechPart("EyeL", PrimitiveType.Cube, mech.transform, new Vector3(-0.07f, 1.96f, 0.2f), new Vector3(0.06f, 0.08f, 0.05f), "AlienEye", new Color(0.05f, 0.05f, 0.05f));
        CreateMechPart("EyeR", PrimitiveType.Cube, mech.transform, new Vector3(0.07f, 1.96f, 0.2f), new Vector3(0.06f, 0.08f, 0.05f), "AlienEye", new Color(0.05f, 0.05f, 0.05f));

        Transform leftArm = CreateMechArm("ArmL", mech.transform, -0.56f, "MechToolHand", new Color(0.2f, 0.75f, 0.8f));
        Transform rightArm = CreateMechArm("ArmR", mech.transform, 0.56f, "MechFist", new Color(0.75f, 0.45f, 0.2f));

        GameObject cameraRoot = new GameObject("CameraRoot");
        cameraRoot.transform.SetParent(player.transform, false);
        cameraRoot.transform.localPosition = new Vector3(0f, 1.7f, 0f);
        cameraRoot.tag = "MainCamera";
        Camera camera = cameraRoot.AddComponent<Camera>();
        camera.fieldOfView = 80f;
        camera.nearClipPlane = 0.05f;
        AudioListener listener = cameraRoot.AddComponent<AudioListener>();

        PlayerInputReader input = player.AddComponent<PlayerInputReader>();

        PlayerLook look = player.AddComponent<PlayerLook>();
        SerializedObject lookSerialized = new SerializedObject(look);
        lookSerialized.FindProperty("input").objectReferenceValue = input;
        lookSerialized.FindProperty("cameraRoot").objectReferenceValue = cameraRoot.transform;
        lookSerialized.ApplyModifiedPropertiesWithoutUndo();

        PlayerMotor motor = player.AddComponent<PlayerMotor>();
        SerializedObject motorSerialized = new SerializedObject(motor);
        motorSerialized.FindProperty("input").objectReferenceValue = input;
        motorSerialized.ApplyModifiedPropertiesWithoutUndo();

        GameObject weaponPivot = new GameObject("WeaponPivot");
        weaponPivot.transform.SetParent(cameraRoot.transform, false);
        weaponPivot.transform.localPosition = new Vector3(0.4f, -0.35f, 0.45f);
        weaponPivot.transform.localRotation = Quaternion.Euler(-40f, -15f, 0f);

        GameObject bat = new GameObject("Bat");
        bat.transform.SetParent(weaponPivot.transform, false);
        CreateWeaponPart("Stick", bat.transform, new Vector3(0f, 0f, 0.45f), new Vector3(0.08f, 0.08f, 0.9f), "BatBrown", new Color(0.45f, 0.28f, 0.12f));

        GameObject club = new GameObject("Club");
        club.transform.SetParent(weaponPivot.transform, false);
        CreateWeaponPart("Handle", club.transform, new Vector3(0f, 0f, 0.3f), new Vector3(0.07f, 0.07f, 0.6f), "WeaponHandleDark", new Color(0.15f, 0.15f, 0.18f));
        CreateWeaponPart("Head", club.transform, new Vector3(0f, 0f, 0.8f), new Vector3(0.2f, 0.2f, 0.45f), "ClubSteelBlue", new Color(0.35f, 0.55f, 0.85f));

        GameObject hammer = new GameObject("Hammer");
        hammer.transform.SetParent(weaponPivot.transform, false);
        CreateWeaponPart("Handle", hammer.transform, new Vector3(0f, 0f, 0.45f), new Vector3(0.08f, 0.08f, 0.9f), "WeaponHandleDark", new Color(0.15f, 0.15f, 0.18f));
        CreateWeaponPart("Head", hammer.transform, new Vector3(0f, 0f, 0.95f), new Vector3(0.6f, 0.3f, 0.3f), "HammerPurple", new Color(0.6f, 0.2f, 0.85f));
        club.SetActive(false);
        hammer.SetActive(false);

        PlayerMelee melee = player.AddComponent<PlayerMelee>();
        SerializedObject meleeSerialized = new SerializedObject(melee);
        meleeSerialized.FindProperty("input").objectReferenceValue = input;
        meleeSerialized.FindProperty("aimOrigin").objectReferenceValue = cameraRoot.transform;
        meleeSerialized.FindProperty("weaponPivot").objectReferenceValue = weaponPivot.transform;
        SerializedProperty visuals = meleeSerialized.FindProperty("tierVisuals");
        visuals.arraySize = 3;
        visuals.GetArrayElementAtIndex(0).objectReferenceValue = bat;
        visuals.GetArrayElementAtIndex(1).objectReferenceValue = club;
        visuals.GetArrayElementAtIndex(2).objectReferenceValue = hammer;
        meleeSerialized.ApplyModifiedPropertiesWithoutUndo();

        PlayerGrapple grapple = player.AddComponent<PlayerGrapple>();
        SerializedObject grappleSerialized = new SerializedObject(grapple);
        grappleSerialized.FindProperty("input").objectReferenceValue = input;
        grappleSerialized.FindProperty("aimOrigin").objectReferenceValue = cameraRoot.transform;
        grappleSerialized.ApplyModifiedPropertiesWithoutUndo();

        PlayerTools tools = player.AddComponent<PlayerTools>();
        SerializedObject toolsSerialized = new SerializedObject(tools);
        toolsSerialized.FindProperty("input").objectReferenceValue = input;
        toolsSerialized.FindProperty("aimOrigin").objectReferenceValue = cameraRoot.transform;
        toolsSerialized.ApplyModifiedPropertiesWithoutUndo();

        PlayerHealth health = player.AddComponent<PlayerHealth>();

        MechBody mechBody = player.AddComponent<MechBody>();
        SerializedObject mechSerialized = new SerializedObject(mechBody);
        mechSerialized.FindProperty("mechRoot").objectReferenceValue = mech.transform;
        mechSerialized.FindProperty("leftArm").objectReferenceValue = leftArm;
        mechSerialized.FindProperty("rightArm").objectReferenceValue = rightArm;
        mechSerialized.ApplyModifiedPropertiesWithoutUndo();

        player.AddComponent<PlayerGear>();
        player.AddComponent<PlayerCarry>();
        player.AddComponent<PlayerVoice>();

        PlayerRevive revive = player.AddComponent<PlayerRevive>();
        SerializedObject reviveSerialized = new SerializedObject(revive);
        reviveSerialized.FindProperty("input").objectReferenceValue = input;
        reviveSerialized.ApplyModifiedPropertiesWithoutUndo();

        PlayerHud hud = player.AddComponent<PlayerHud>();
        SerializedObject hudSerialized = new SerializedObject(hud);
        hudSerialized.FindProperty("health").objectReferenceValue = health;
        hudSerialized.ApplyModifiedPropertiesWithoutUndo();

        NetworkTransform networkTransform = player.AddComponent<NetworkTransform>();
        networkTransform.AuthorityMode = NetworkTransform.AuthorityModes.Owner;
        NetworkPrefabTools.SyncYawAndPositionOnly(networkTransform);

        PlayerNetwork playerNetwork = player.AddComponent<PlayerNetwork>();
        Behaviour[] localOnly = { input, look, hud, camera, listener };
        SerializedObject networkSerialized = new SerializedObject(playerNetwork);
        SerializedProperty parts = networkSerialized.FindProperty("localOnlyParts");
        parts.arraySize = localOnly.Length;
        for (int i = 0; i < localOnly.Length; i++)
        {
            parts.GetArrayElementAtIndex(i).objectReferenceValue = localOnly[i];
            localOnly[i].enabled = false;
        }

        networkSerialized.ApplyModifiedPropertiesWithoutUndo();

        return NetworkPrefabTools.SavePrefab(player, PrefabPath);
    }

    private static readonly Color MechDark = new Color(0.22f, 0.22f, 0.25f);

    private static Transform CreateMechArm(string name, Transform parent, float x, string handMaterial, Color handColor)
    {
        GameObject arm = new GameObject(name);
        arm.transform.SetParent(parent, false);
        arm.transform.localPosition = new Vector3(x, 1.5f, 0f);
        CreateMechPart("Arm", PrimitiveType.Cube, arm.transform, new Vector3(0f, -0.38f, 0.05f), new Vector3(0.2f, 0.85f, 0.22f), "MechDark", MechDark);
        CreateMechPart("Hand", PrimitiveType.Cube, arm.transform, new Vector3(0f, -0.85f, 0.08f), new Vector3(0.26f, 0.18f, 0.3f), handMaterial, handColor);
        return arm.transform;
    }

    private static void CreateMechPart(string name, PrimitiveType shape, Transform parent, Vector3 position, Vector3 scale, string materialName, Color color)
    {
        GameObject part = GameObject.CreatePrimitive(shape);
        part.name = name;
        part.transform.SetParent(parent, false);
        part.transform.localPosition = position;
        part.transform.localScale = scale;
        Object.DestroyImmediate(part.GetComponent<Collider>());
        Renderer renderer = part.GetComponent<Renderer>();
        renderer.sharedMaterial = GreyboxMaterials.GetOrCreate(materialName, color, renderer);
    }

    private static void CreateWeaponPart(string name, Transform parent, Vector3 position, Vector3 scale, string materialName, Color color)
    {
        GameObject part = GameObject.CreatePrimitive(PrimitiveType.Cube);
        part.name = name;
        part.transform.SetParent(parent, false);
        part.transform.localPosition = position;
        part.transform.localScale = scale;
        Object.DestroyImmediate(part.GetComponent<Collider>());
        Renderer renderer = part.GetComponent<Renderer>();
        renderer.sharedMaterial = GreyboxMaterials.GetOrCreate(materialName, color, renderer);
    }
}
