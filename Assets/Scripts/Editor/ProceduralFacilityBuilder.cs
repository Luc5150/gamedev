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
    private const string PartPrefabPath = "Assets/Prefabs/Network/ShipPart.prefab";
    private const string SessionPrefabPath = "Assets/Prefabs/Network/GameSession.prefab";

    [MenuItem("Tools/Build Two Floor Facility")]
    public static void Build()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
        {
            return;
        }

        if (File.Exists(ScenePath) && !EditorUtility.DisplayDialog("Build Two Floor Facility", "The two floor facility scene already exists. Replace it with a fresh one?", "Replace", "Cancel"))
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
        GameObject sessionPrefab = CreateSessionPrefab();

        CreateFlag(new Vector3(-6f, 0f, -6f));

        GameObject generatorObject = new GameObject("FacilityGenerator");
        FacilityGenerator generator = generatorObject.AddComponent<FacilityGenerator>();
        SerializedObject serialized = new SerializedObject(generator);
        serialized.FindProperty("enemyPrefab").objectReferenceValue = enemyPrefab;
        serialized.FindProperty("partPrefab").objectReferenceValue = partPrefab;
        AssignMaterials(serialized);
        serialized.ApplyModifiedPropertiesWithoutUndo();

        Camera camera = Camera.main;
        if (camera != null)
        {
            camera.transform.position = new Vector3(-40f, 25f, -40f);
            camera.transform.rotation = Quaternion.Euler(35f, 0f, 0f);
        }

        CreateNetwork(playerPrefab, sessionPrefab, new[] { enemyPrefab, partPrefab }, camera != null ? camera.gameObject : null);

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

        Object.DestroyImmediate(template);
    }
}
