using System.IO;
using Unity.Netcode;
using Unity.Netcode.Components;
using Unity.Netcode.Transports.UTP;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class ProceduralFacilityBuilder
{
    public const string ScenePath = "Assets/Scenes/FacilityTwoFloors.unity";
    private const string NetworkFolder = "Assets/Prefabs/Network";
    private const string EnemyPrefabPath = "Assets/Prefabs/Enemy.prefab";
    private const string SlimePrefabPath = "Assets/Prefabs/Slime.prefab";
    private const string StalkerPrefabPath = "Assets/Prefabs/Stalker.prefab";
    private const string PartPrefabPath = "Assets/Prefabs/Network/ShipPart.prefab";
    private const string SessionPrefabPath = "Assets/Prefabs/Network/GameSession.prefab";

    [MenuItem("Tools/Build Two Floor Facility")]
    public static void Build()
    {
        Build(true);
    }

    public static void Build(bool askFirst)
    {
        if (!askFirst)
        {
            EditorSceneManager.SaveOpenScenes();
        }
        else if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
        {
            return;
        }

        if (askFirst && File.Exists(ScenePath) && !EditorUtility.DisplayDialog("Build Two Floor Facility", "The two floor facility scene already exists. Replace it with a fresh one?", "Replace", "Cancel"))
        {
            return;
        }

        if (!AssetDatabase.IsValidFolder("Assets/Prefabs"))
        {
            AssetDatabase.CreateFolder("Assets", "Prefabs");
        }

        if (!AssetDatabase.IsValidFolder(NetworkFolder))
        {
            AssetDatabase.CreateFolder("Assets/Prefabs", "Network");
        }

        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

        GameObject playerPrefab = PlayerSetup.CreatePlayerPrefab();
        GameObject enemyPrefab = CreateEnemyPrefab();
        GameObject partPrefab = CreatePartPrefab();
        GameObject slimePrefab = CreateSlimePrefab();
        GameObject stalkerPrefab = CreateStalkerPrefab();
        GameObject sessionPrefab = CreateSessionPrefab();

        CreateFlag(new Vector3(-6f, 0f, -6f));

        GameObject generatorObject = new GameObject("FacilityGenerator");
        FacilityGenerator generator = generatorObject.AddComponent<FacilityGenerator>();
        SerializedObject serialized = new SerializedObject(generator);
        serialized.FindProperty("enemyPrefab").objectReferenceValue = enemyPrefab;
        serialized.FindProperty("partPrefab").objectReferenceValue = partPrefab;
        serialized.FindProperty("slimePrefab").objectReferenceValue = slimePrefab;
        serialized.FindProperty("stalkerPrefab").objectReferenceValue = stalkerPrefab;
        AssignMaterials(serialized);
        serialized.ApplyModifiedPropertiesWithoutUndo();

        Camera camera = Camera.main;
        if (camera != null)
        {
            camera.transform.position = new Vector3(-40f, 25f, -40f);
            camera.transform.rotation = Quaternion.Euler(35f, 0f, 0f);
        }

        CreateNetwork(playerPrefab, sessionPrefab, new[] { enemyPrefab, partPrefab, slimePrefab, stalkerPrefab }, camera != null ? camera.gameObject : null);

        Selection.activeGameObject = generatorObject;
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene, ScenePath);
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };

        Debug.Log("Multiplayer facility scene saved to " + ScenePath + ". Press Play, then click Host a game.");
    }

    private static void CreateNetwork(GameObject playerPrefab, GameObject sessionPrefab, GameObject[] spawnables, GameObject sceneCamera)
    {
        GameObject networkObject = new GameObject("Network");
        NetworkManager manager = networkObject.AddComponent<NetworkManager>();
        UnityTransport transport = networkObject.AddComponent<UnityTransport>();

        if (manager.NetworkConfig == null)
        {
            manager.NetworkConfig = new NetworkConfig();
        }

        manager.NetworkConfig.NetworkTransport = transport;
        manager.NetworkConfig.PlayerPrefab = playerPrefab;
        manager.NetworkConfig.ConnectionApproval = true;
        manager.NetworkConfig.EnableSceneManagement = false;
        EditorUtility.SetDirty(manager);

        NetworkMenu menu = networkObject.AddComponent<NetworkMenu>();
        SerializedObject serialized = new SerializedObject(menu);
        serialized.FindProperty("playerPrefab").objectReferenceValue = playerPrefab;
        serialized.FindProperty("sessionPrefab").objectReferenceValue = sessionPrefab;
        serialized.FindProperty("sceneCamera").objectReferenceValue = sceneCamera;
        SerializedProperty list = serialized.FindProperty("spawnablePrefabs");
        list.arraySize = spawnables.Length;
        for (int i = 0; i < spawnables.Length; i++)
        {
            list.GetArrayElementAtIndex(i).objectReferenceValue = spawnables[i];
        }

        serialized.ApplyModifiedPropertiesWithoutUndo();
    }

    private static GameObject CreateSessionPrefab()
    {
        GameObject session = new GameObject("GameSession");
        session.AddComponent<NetworkObject>();
        session.AddComponent<MissionState>();
        session.AddComponent<RunDirector>();
        session.AddComponent<ElementalNet>();
        session.AddComponent<TrainNet>();
        return NetworkPrefabTools.SavePrefab(session, SessionPrefabPath);
    }

    private static GameObject CreateEnemyPrefab()
    {
        GameObject enemy = new GameObject("Enemy");
        enemy.AddComponent<NetworkObject>();

        CapsuleCollider collider = enemy.AddComponent<CapsuleCollider>();
        collider.height = 2f;
        collider.radius = 0.5f;
        collider.center = new Vector3(0f, 1f, 0f);

        Rigidbody body = enemy.AddComponent<Rigidbody>();
        body.mass = 1f;

        GameObject visual = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        visual.name = "Body";
        visual.transform.SetParent(enemy.transform, false);
        visual.transform.localPosition = new Vector3(0f, 1f, 0f);
        Object.DestroyImmediate(visual.GetComponent<Collider>());
        Renderer bodyRenderer = visual.GetComponent<Renderer>();
        bodyRenderer.sharedMaterial = GreyboxMaterials.GetOrCreate("EnemyRed", new Color(0.85f, 0.1f, 0.1f), bodyRenderer);

        GameObject face = GameObject.CreatePrimitive(PrimitiveType.Cube);
        face.name = "Face";
        face.transform.SetParent(enemy.transform, false);
        face.transform.localPosition = new Vector3(0f, 1.5f, 0.45f);
        face.transform.localScale = new Vector3(0.6f, 0.15f, 0.15f);
        Object.DestroyImmediate(face.GetComponent<Collider>());
        Renderer faceRenderer = face.GetComponent<Renderer>();
        faceRenderer.sharedMaterial = GreyboxMaterials.GetOrCreate("EnemyFaceBlack", new Color(0.05f, 0.05f, 0.05f), faceRenderer);

        enemy.AddComponent<EnemyChaser>();
        EnemyHealth health = enemy.AddComponent<EnemyHealth>();
        SerializedObject healthSerialized = new SerializedObject(health);
        healthSerialized.FindProperty("popColorSource").objectReferenceValue = bodyRenderer;
        healthSerialized.ApplyModifiedPropertiesWithoutUndo();
        enemy.AddComponent<EnemyContactDamage>();

        NetworkTransform networkTransform = enemy.AddComponent<NetworkTransform>();
        networkTransform.AuthorityMode = NetworkTransform.AuthorityModes.Server;
        NetworkPrefabTools.SyncYawAndPositionOnly(networkTransform);

        return NetworkPrefabTools.SavePrefab(enemy, EnemyPrefabPath);
    }

    private static GameObject CreateSlimePrefab()
    {
        GameObject slime = new GameObject("Slime");
        slime.AddComponent<NetworkObject>();

        CapsuleCollider collider = slime.AddComponent<CapsuleCollider>();
        collider.height = 1.4f;
        collider.radius = 0.7f;
        collider.center = new Vector3(0f, 0.7f, 0f);

        Rigidbody body = slime.AddComponent<Rigidbody>();
        body.mass = 1f;

        GameObject visual = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        visual.name = "Body";
        visual.transform.SetParent(slime.transform, false);
        visual.transform.localPosition = new Vector3(0f, 0.65f, 0f);
        visual.transform.localScale = new Vector3(1.5f, 1.3f, 1.5f);
        Object.DestroyImmediate(visual.GetComponent<Collider>());
        Renderer bodyRenderer = visual.GetComponent<Renderer>();
        bodyRenderer.sharedMaterial = GreyboxMaterials.GetOrCreate("SlimeGreen", new Color(0.3f, 0.85f, 0.2f), bodyRenderer);

        foreach (float side in new[] { -0.25f, 0.25f })
        {
            GameObject eye = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            eye.name = "Eye";
            eye.transform.SetParent(visual.transform, false);
            eye.transform.localPosition = new Vector3(side, 0.15f, 0.45f);
            eye.transform.localScale = new Vector3(0.15f, 0.18f, 0.1f);
            Object.DestroyImmediate(eye.GetComponent<Collider>());
            Renderer eyeRenderer = eye.GetComponent<Renderer>();
            eyeRenderer.sharedMaterial = GreyboxMaterials.GetOrCreate("EnemyFaceBlack", new Color(0.05f, 0.05f, 0.05f), eyeRenderer);
        }

        EnemyChaser chaser = slime.AddComponent<EnemyChaser>();
        SerializedObject chaserSerialized = new SerializedObject(chaser);
        chaserSerialized.FindProperty("normalSpeedFraction").floatValue = 0.35f;
        chaserSerialized.FindProperty("alertSpeedFraction").floatValue = 0.6f;
        chaserSerialized.ApplyModifiedPropertiesWithoutUndo();

        EnemyHealth health = slime.AddComponent<EnemyHealth>();
        SerializedObject healthSerialized = new SerializedObject(health);
        healthSerialized.FindProperty("popColorSource").objectReferenceValue = bodyRenderer;
        healthSerialized.FindProperty("maxHealth").intValue = 4;
        healthSerialized.ApplyModifiedPropertiesWithoutUndo();
        slime.AddComponent<EnemyContactDamage>();

        SlimeEnemy slimeEnemy = slime.AddComponent<SlimeEnemy>();
        SerializedObject slimeSerialized = new SerializedObject(slimeEnemy);
        slimeSerialized.FindProperty("visual").objectReferenceValue = visual.transform;
        slimeSerialized.ApplyModifiedPropertiesWithoutUndo();

        NetworkTransform networkTransform = slime.AddComponent<NetworkTransform>();
        networkTransform.AuthorityMode = NetworkTransform.AuthorityModes.Server;
        NetworkPrefabTools.SyncYawAndPositionOnly(networkTransform);

        return NetworkPrefabTools.SavePrefab(slime, SlimePrefabPath);
    }

    private static GameObject CreateStalkerPrefab()
    {
        GameObject stalker = new GameObject("Stalker");
        stalker.AddComponent<NetworkObject>();

        CapsuleCollider collider = stalker.AddComponent<CapsuleCollider>();
        collider.height = 2.6f;
        collider.radius = 0.4f;
        collider.center = new Vector3(0f, 1.3f, 0f);

        Rigidbody body = stalker.AddComponent<Rigidbody>();
        body.mass = 1f;

        GameObject visual = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        visual.name = "Body";
        visual.transform.SetParent(stalker.transform, false);
        visual.transform.localPosition = new Vector3(0f, 1.3f, 0f);
        visual.transform.localScale = new Vector3(0.6f, 1.3f, 0.6f);
        Object.DestroyImmediate(visual.GetComponent<Collider>());
        Renderer bodyRenderer = visual.GetComponent<Renderer>();
        bodyRenderer.sharedMaterial = GreyboxMaterials.GetOrCreate("StalkerDark", new Color(0.12f, 0.1f, 0.16f), bodyRenderer);

        foreach (float side in new[] { -0.12f, 0.12f })
        {
            GameObject eye = GameObject.CreatePrimitive(PrimitiveType.Cube);
            eye.name = "Eye";
            eye.transform.SetParent(stalker.transform, false);
            eye.transform.localPosition = new Vector3(side, 2.25f, 0.27f);
            eye.transform.localScale = new Vector3(0.1f, 0.05f, 0.05f);
            Object.DestroyImmediate(eye.GetComponent<Collider>());
            Renderer eyeRenderer = eye.GetComponent<Renderer>();
            eyeRenderer.sharedMaterial = GreyboxMaterials.GetOrCreate("StalkerEyesYellow", new Color(1f, 0.9f, 0.2f), eyeRenderer);
        }

        foreach (float side in new[] { -0.4f, 0.4f })
        {
            GameObject arm = GameObject.CreatePrimitive(PrimitiveType.Cube);
            arm.name = "Arm";
            arm.transform.SetParent(stalker.transform, false);
            arm.transform.localPosition = new Vector3(side, 1.3f, 0.1f);
            arm.transform.localScale = new Vector3(0.12f, 1.4f, 0.12f);
            Object.DestroyImmediate(arm.GetComponent<Collider>());
            arm.GetComponent<Renderer>().sharedMaterial = bodyRenderer.sharedMaterial;
        }

        stalker.AddComponent<EnemyChaser>();
        EnemyHealth health = stalker.AddComponent<EnemyHealth>();
        SerializedObject healthSerialized = new SerializedObject(health);
        healthSerialized.FindProperty("popColorSource").objectReferenceValue = bodyRenderer;
        healthSerialized.FindProperty("pointsForKill").intValue = 3;
        healthSerialized.ApplyModifiedPropertiesWithoutUndo();

        EnemyContactDamage contact = stalker.AddComponent<EnemyContactDamage>();
        SerializedObject contactSerialized = new SerializedObject(contact);
        contactSerialized.FindProperty("damage").intValue = 2;
        contactSerialized.FindProperty("heightReach").floatValue = 2.4f;
        contactSerialized.ApplyModifiedPropertiesWithoutUndo();

        stalker.AddComponent<StalkerEnemy>();

        NetworkTransform networkTransform = stalker.AddComponent<NetworkTransform>();
        networkTransform.AuthorityMode = NetworkTransform.AuthorityModes.Server;
        NetworkPrefabTools.SyncYawAndPositionOnly(networkTransform);

        return NetworkPrefabTools.SavePrefab(stalker, StalkerPrefabPath);
    }

    private static GameObject CreatePartPrefab()
    {
        GameObject part = new GameObject("ShipPart");
        part.AddComponent<NetworkObject>();

        GameObject visual = GameObject.CreatePrimitive(PrimitiveType.Cube);
        visual.name = "Visual";
        visual.transform.SetParent(part.transform, false);
        visual.transform.localPosition = new Vector3(0f, 1f, 0f);
        visual.transform.localScale = new Vector3(0.6f, 0.6f, 0.6f);
        visual.transform.localRotation = Quaternion.Euler(45f, 0f, 45f);
        Object.DestroyImmediate(visual.GetComponent<Collider>());
        Renderer renderer = visual.GetComponent<Renderer>();
        renderer.sharedMaterial = GreyboxMaterials.GetOrCreate("ShipPartYellow", new Color(1f, 0.85f, 0.1f), renderer);

        ShipPartPickup pickup = part.AddComponent<ShipPartPickup>();
        SerializedObject serialized = new SerializedObject(pickup);
        serialized.FindProperty("visual").objectReferenceValue = visual.transform;
        serialized.ApplyModifiedPropertiesWithoutUndo();

        return NetworkPrefabTools.SavePrefab(part, PartPrefabPath);
    }

    private static void CreateFlag(Vector3 position)
    {
        GameObject flag = new GameObject("ReturnFlag");
        flag.transform.position = position;

        GameObject pole = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        pole.name = "Pole";
        pole.transform.SetParent(flag.transform, false);
        pole.transform.localPosition = new Vector3(0f, 1.5f, 0f);
        pole.transform.localScale = new Vector3(0.15f, 1.5f, 0.15f);
        Renderer poleRenderer = pole.GetComponent<Renderer>();
        poleRenderer.sharedMaterial = GreyboxMaterials.GetOrCreate("FlagPoleWhite", new Color(0.9f, 0.9f, 0.9f), poleRenderer);

        GameObject cloth = GameObject.CreatePrimitive(PrimitiveType.Cube);
        cloth.name = "Cloth";
        cloth.transform.SetParent(flag.transform, false);
        cloth.transform.localPosition = new Vector3(0.65f, 2.6f, 0f);
        cloth.transform.localScale = new Vector3(1.2f, 0.8f, 0.05f);
        Object.DestroyImmediate(cloth.GetComponent<Collider>());
        Renderer clothRenderer = cloth.GetComponent<Renderer>();
        clothRenderer.sharedMaterial = GreyboxMaterials.GetOrCreate("FlagGreen", new Color(0.1f, 0.8f, 0.2f), clothRenderer);

        flag.AddComponent<ReturnFlag>();
    }

    private static void AssignMaterials(SerializedObject serialized)
    {
        GameObject template = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Renderer renderer = template.GetComponent<Renderer>();

        serialized.FindProperty("floorMaterial").objectReferenceValue = GreyboxMaterials.GetOrCreate("FloorGrey", new Color(0.6f, 0.6f, 0.6f), renderer);
        serialized.FindProperty("upperFloorMaterial").objectReferenceValue = GreyboxMaterials.GetOrCreate("FloorUpperTeal", new Color(0.5f, 0.68f, 0.66f), renderer);
        serialized.FindProperty("startFloorMaterial").objectReferenceValue = GreyboxMaterials.GetOrCreate("FloorStartBlue", new Color(0.55f, 0.65f, 0.85f), renderer);
        serialized.FindProperty("wallMaterial").objectReferenceValue = GreyboxMaterials.GetOrCreate("WallLightGrey", new Color(0.82f, 0.82f, 0.82f), renderer);
        serialized.FindProperty("rampMaterial").objectReferenceValue = GreyboxMaterials.GetOrCreate("RampOrange", new Color(0.95f, 0.55f, 0.15f), renderer);
        serialized.FindProperty("crateMaterial").objectReferenceValue = GreyboxMaterials.GetOrCreate("CrateBrown", new Color(0.5f, 0.35f, 0.2f), renderer);
        serialized.FindProperty("sideItemMaterial").objectReferenceValue = GreyboxMaterials.GetOrCreate("SideItemCyan", new Color(0.1f, 0.9f, 0.95f), renderer);
        serialized.FindProperty("rockMaterial").objectReferenceValue = GreyboxMaterials.GetOrCreate("MoonRock", new Color(0.38f, 0.37f, 0.42f), renderer);
        serialized.FindProperty("rockCeilingMaterial").objectReferenceValue = GreyboxMaterials.GetOrCreate("MoonRockCeiling", new Color(0.29f, 0.28f, 0.33f), renderer);
        serialized.FindProperty("surfaceMaterial").objectReferenceValue = GreyboxMaterials.GetOrCreate("MoonSurfaceDust", new Color(0.62f, 0.62f, 0.66f), renderer);

        Material crystal = GreyboxMaterials.GetOrCreate("CrystalGlow", new Color(0.3f, 0.95f, 1f), renderer);
        crystal.EnableKeyword("_EMISSION");
        crystal.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
        crystal.SetColor("_EmissionColor", new Color(0.3f, 0.95f, 1f) * 1.6f);
        EditorUtility.SetDirty(crystal);
        AssetDatabase.SaveAssets();
        serialized.FindProperty("crystalMaterial").objectReferenceValue = crystal;

        Object.DestroyImmediate(template);
    }
}
