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
        GameObject brutePrefab = CreateBrutePrefab();
        GameObject spiderPrefab = CreateSpiderPrefab();
        GameObject meatballPrefab = CreateMeatballPrefab();
        GameObject grabberPrefab = CreateGrabberPrefab();
        GameObject sessionPrefab = CreateSessionPrefab();

        CreateFlag(new Vector3(-6f, 0f, -6f));

        GameObject generatorObject = new GameObject("FacilityGenerator");
        FacilityGenerator generator = generatorObject.AddComponent<FacilityGenerator>();
        SerializedObject serialized = new SerializedObject(generator);
        serialized.FindProperty("enemyPrefab").objectReferenceValue = enemyPrefab;
        serialized.FindProperty("partPrefab").objectReferenceValue = partPrefab;
        serialized.FindProperty("slimePrefab").objectReferenceValue = slimePrefab;
        serialized.FindProperty("stalkerPrefab").objectReferenceValue = stalkerPrefab;
        serialized.FindProperty("brutePrefab").objectReferenceValue = brutePrefab;
        serialized.FindProperty("spiderPrefab").objectReferenceValue = spiderPrefab;
        serialized.FindProperty("meatballPrefab").objectReferenceValue = meatballPrefab;
        serialized.FindProperty("grabberPrefab").objectReferenceValue = grabberPrefab;
        AssignMaterials(serialized);
        serialized.ApplyModifiedPropertiesWithoutUndo();

        Camera camera = Camera.main;
        if (camera != null)
        {
            camera.transform.position = new Vector3(-40f, 25f, -40f);
            camera.transform.rotation = Quaternion.Euler(35f, 0f, 0f);
        }

        CreateNetwork(playerPrefab, sessionPrefab, new[] { enemyPrefab, partPrefab, slimePrefab, stalkerPrefab, brutePrefab, spiderPrefab, meatballPrefab, grabberPrefab }, camera != null ? camera.gameObject : null);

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
        session.AddComponent<ItemNet>();
        session.AddComponent<HazardNet>();
        session.AddComponent<ShopNet>();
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

        Color dark = new Color(0.12f, 0.1f, 0.16f);
        Color eyes = new Color(1f, 0.9f, 0.2f);
        Transform root = stalker.transform;
        Transform torso = Pivot("Torso", root, new Vector3(0f, 1.5f, 0f));
        Renderer bodyRenderer = Shape(PrimitiveType.Cube, "Chest", torso, new Vector3(0f, 0.24f, 0f), new Vector3(0.5f, 0.45f, 0.28f), Quaternion.identity, "StalkerDark", dark);
        Shape(PrimitiveType.Cube, "Neck", torso, new Vector3(0f, 0.53f, 0f), new Vector3(0.09f, 0.14f, 0.09f), Quaternion.identity, "StalkerDark", dark);
        Shape(PrimitiveType.Cube, "Head", torso, new Vector3(0f, 0.88f, 0.03f), new Vector3(0.26f, 0.58f, 0.3f), Quaternion.Euler(8f, 0f, 0f), "StalkerDark", dark);
        foreach (float side in new[] { -0.07f, 0.07f })
        {
            Shape(PrimitiveType.Cube, "Eye", torso, new Vector3(side, 0.98f, 0.2f), new Vector3(0.07f, 0.04f, 0.04f), Quaternion.identity, "StalkerEyesYellow", eyes);
        }

        foreach (float side in new[] { -1f, 1f })
        {
            string tag = side < 0f ? "L" : "R";
            Transform hip = Pivot("LegPivot" + tag, root, new Vector3(side * 0.14f, 1.5f, 0f));
            Shape(PrimitiveType.Cube, "Thigh", hip, new Vector3(0f, -0.37f, 0f), new Vector3(0.13f, 0.76f, 0.13f), Quaternion.identity, "StalkerDark", dark);
            Transform knee = Pivot("KneePivot" + tag, hip, new Vector3(0f, -0.75f, 0f));
            Shape(PrimitiveType.Cube, "Shin", knee, new Vector3(0f, -0.35f, 0f), new Vector3(0.11f, 0.7f, 0.11f), Quaternion.identity, "StalkerDark", dark);
            Shape(PrimitiveType.Cube, "Foot", knee, new Vector3(0f, -0.72f, 0.07f), new Vector3(0.14f, 0.06f, 0.3f), Quaternion.identity, "StalkerDark", dark);
            Transform shoulder = Pivot("ArmPivot" + tag, torso, new Vector3(side * 0.31f, 0.44f, 0f));
            Shape(PrimitiveType.Cube, "UpperArm", shoulder, new Vector3(0f, -0.3f, 0f), new Vector3(0.09f, 0.62f, 0.09f), Quaternion.identity, "StalkerDark", dark);
            Transform elbow = Pivot("ElbowPivot" + tag, shoulder, new Vector3(0f, -0.6f, 0f));
            Shape(PrimitiveType.Cube, "Forearm", elbow, new Vector3(0f, -0.3f, 0f), new Vector3(0.08f, 0.62f, 0.08f), Quaternion.identity, "StalkerDark", dark);
            Shape(PrimitiveType.Cube, "Hand", elbow, new Vector3(0f, -0.68f, 0.02f), new Vector3(0.1f, 0.2f, 0.06f), Quaternion.identity, "StalkerDark", dark);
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

    private static GameObject StartEnemy(string name, float height, float radius, float mass)
    {
        GameObject enemy = new GameObject(name);
        enemy.AddComponent<NetworkObject>();
        CapsuleCollider collider = enemy.AddComponent<CapsuleCollider>();
        collider.height = height;
        collider.radius = radius;
        collider.center = new Vector3(0f, height * 0.5f, 0f);
        Rigidbody body = enemy.AddComponent<Rigidbody>();
        body.mass = mass;
        return enemy;
    }

    private static Transform Pivot(string name, Transform parent, Vector3 position)
    {
        Transform pivot = new GameObject(name).transform;
        pivot.SetParent(parent, false);
        pivot.localPosition = position;
        return pivot;
    }

    private static Renderer Shape(PrimitiveType type, string name, Transform parent, Vector3 position, Vector3 scale, Quaternion rotation, string materialName, Color color)
    {
        GameObject part = GameObject.CreatePrimitive(type);
        part.name = name;
        part.transform.SetParent(parent, false);
        part.transform.localPosition = position;
        part.transform.localRotation = rotation;
        part.transform.localScale = scale;
        Object.DestroyImmediate(part.GetComponent<Collider>());
        Renderer renderer = part.GetComponent<Renderer>();
        renderer.sharedMaterial = GreyboxMaterials.GetOrCreate(materialName, color, renderer);
        return renderer;
    }

    private static GameObject FinishEnemy(GameObject enemy, Renderer colorSource, int health, int points, float normalSpeed, float alertSpeed, string path)
    {
        EnemyChaser chaser = enemy.AddComponent<EnemyChaser>();
        chaser.SetSpeedFractions(normalSpeed, alertSpeed);
        EnemyHealth enemyHealth = enemy.AddComponent<EnemyHealth>();
        SerializedObject healthSerialized = new SerializedObject(enemyHealth);
        healthSerialized.FindProperty("popColorSource").objectReferenceValue = colorSource;
        healthSerialized.FindProperty("maxHealth").intValue = health;
        healthSerialized.FindProperty("pointsForKill").intValue = points;
        healthSerialized.ApplyModifiedPropertiesWithoutUndo();
        enemy.AddComponent<EnemyContactDamage>();
        NetworkTransform networkTransform = enemy.AddComponent<NetworkTransform>();
        networkTransform.AuthorityMode = NetworkTransform.AuthorityModes.Server;
        NetworkPrefabTools.SyncYawAndPositionOnly(networkTransform);
        return NetworkPrefabTools.SavePrefab(enemy, path);
    }

    private static GameObject CreateBrutePrefab()
    {
        GameObject brute = StartEnemy("Brute", 3.2f, 0.9f, 4f);
        Color skin = new Color(0.45f, 0.32f, 0.22f);
        Color hide = new Color(0.3f, 0.22f, 0.15f);
        Color club = new Color(0.32f, 0.22f, 0.12f);
        Transform root = brute.transform;
        Transform torso = Pivot("Torso", root, new Vector3(0f, 1.25f, 0f));
        torso.localRotation = Quaternion.Euler(14f, 0f, 0f);
        Renderer body = Shape(PrimitiveType.Cube, "Belly", torso, new Vector3(0f, 0.42f, 0f), new Vector3(1.45f, 0.85f, 1.1f), Quaternion.identity, "BruteSkin", skin);
        Shape(PrimitiveType.Cube, "Chest", torso, new Vector3(0f, 1.12f, 0.08f), new Vector3(1.85f, 0.8f, 1.2f), Quaternion.identity, "BruteSkin", skin);
        Shape(PrimitiveType.Cube, "Loincloth", torso, new Vector3(0f, 0.05f, 0.1f), new Vector3(1.5f, 0.35f, 1.15f), Quaternion.identity, "BruteHide", hide);
        Shape(PrimitiveType.Cube, "Head", torso, new Vector3(0f, 1.68f, 0.5f), new Vector3(0.6f, 0.5f, 0.6f), Quaternion.identity, "BruteSkin", skin);
        Shape(PrimitiveType.Cube, "Brow", torso, new Vector3(0f, 1.84f, 0.8f), new Vector3(0.66f, 0.13f, 0.14f), Quaternion.identity, "BruteDark", new Color(0.12f, 0.08f, 0.06f));
        Shape(PrimitiveType.Cube, "Jaw", torso, new Vector3(0f, 1.48f, 0.72f), new Vector3(0.52f, 0.2f, 0.3f), Quaternion.identity, "BruteSkin", skin);
        foreach (float side in new[] { -1f, 1f })
        {
            string tag = side < 0f ? "L" : "R";
            Transform hip = Pivot("LegPivot" + tag, root, new Vector3(side * 0.45f, 1.25f, 0f));
            Shape(PrimitiveType.Cube, "Thigh", hip, new Vector3(0f, -0.3f, 0f), new Vector3(0.5f, 0.66f, 0.55f), Quaternion.identity, "BruteSkin", skin);
            Transform knee = Pivot("KneePivot" + tag, hip, new Vector3(0f, -0.6f, 0.04f));
            Shape(PrimitiveType.Cube, "Shin", knee, new Vector3(0f, -0.28f, 0f), new Vector3(0.42f, 0.56f, 0.45f), Quaternion.identity, "BruteSkin", skin);
            Shape(PrimitiveType.Cube, "Foot", knee, new Vector3(0f, -0.57f, 0.12f), new Vector3(0.5f, 0.18f, 0.78f), Quaternion.identity, "BruteHide", hide);
        }

        Transform leftShoulder = Pivot("ArmPivotL", torso, new Vector3(-1.08f, 1.3f, 0.1f));
        Shape(PrimitiveType.Cube, "UpperArm", leftShoulder, new Vector3(0f, -0.4f, 0f), new Vector3(0.42f, 0.82f, 0.42f), Quaternion.identity, "BruteSkin", skin);
        Transform leftElbow = Pivot("ElbowPivotL", leftShoulder, new Vector3(0f, -0.8f, 0f));
        Shape(PrimitiveType.Cube, "Forearm", leftElbow, new Vector3(0f, -0.4f, 0f), new Vector3(0.46f, 0.8f, 0.46f), Quaternion.identity, "BruteSkin", skin);
        Shape(PrimitiveType.Cube, "Fist", leftElbow, new Vector3(0f, -0.92f, 0f), new Vector3(0.52f, 0.42f, 0.52f), Quaternion.identity, "BruteSkin", skin);
        GameObject pivot = new GameObject("ClubPivot");
        pivot.transform.SetParent(brute.transform, false);
        pivot.transform.localPosition = new Vector3(1.05f, 2.35f, 0.25f);
        Shape(PrimitiveType.Cube, "ArmR", pivot.transform, new Vector3(0f, -0.25f, 0.45f), new Vector3(0.45f, 0.45f, 1.0f), Quaternion.identity, "BruteSkin", skin);
        Shape(PrimitiveType.Cube, "Club", pivot.transform, new Vector3(0f, -0.25f, 1.45f), new Vector3(0.32f, 0.32f, 1.2f), Quaternion.identity, "BruteClub", club);
        Shape(PrimitiveType.Cube, "ClubHead", pivot.transform, new Vector3(0f, -0.25f, 2.25f), new Vector3(0.7f, 0.7f, 0.7f), Quaternion.Euler(0f, 0f, 45f), "BruteClub", club);
        brute.AddComponent<BruteEnemy>();
        return FinishEnemy(brute, body, 40, 5, 0.55f, 0.8f, "Assets/Prefabs/Brute.prefab");
    }

    private static GameObject CreateSpiderPrefab()
    {
        GameObject spider = StartEnemy("Spider", 1.6f, 0.9f, 2f);
        Color shell = new Color(0.16f, 0.13f, 0.12f);
        GameObject bodyRoot = new GameObject("Body");
        bodyRoot.transform.SetParent(spider.transform, false);
        bodyRoot.transform.localPosition = new Vector3(0f, 0.9f, 0f);
        Renderer body = Shape(PrimitiveType.Sphere, "Abdomen", bodyRoot.transform, new Vector3(0f, 0.1f, -0.7f), new Vector3(1.7f, 1.1f, 1.9f), Quaternion.identity, "SpiderShell", shell);
        Shape(PrimitiveType.Sphere, "Head", bodyRoot.transform, new Vector3(0f, 0f, 0.55f), new Vector3(0.95f, 0.75f, 0.95f), Quaternion.identity, "SpiderShell", shell);
        foreach (float side in new[] { -0.18f, 0.18f })
        {
            Shape(PrimitiveType.Sphere, "Eye", bodyRoot.transform, new Vector3(side, 0.15f, 0.98f), Vector3.one * 0.14f, Quaternion.identity, "SpiderEyesRed", new Color(1f, 0.1f, 0.1f));
        }

        for (int i = 0; i < 8; i++)
        {
            float side = i < 4 ? -1f : 1f;
            float z = 0.5f - (i % 4) * 0.4f;
            Shape(PrimitiveType.Cube, "Leg", bodyRoot.transform, new Vector3(side * 1.05f, -0.2f, z), new Vector3(1.5f, 0.1f, 0.1f), Quaternion.Euler(0f, side * (20f - (i % 4) * 14f), side * -35f), "SpiderShell", shell);
        }

        spider.AddComponent<SpiderEnemy>();
        return FinishEnemy(spider, body, 12, 4, 0.5f, 0.8f, "Assets/Prefabs/Spider.prefab");
    }

    private static GameObject CreateMeatballPrefab()
    {
        GameObject meatball = StartEnemy("Meatball", 1.7f, 0.85f, 3f);
        GameObject ballRoot = new GameObject("Ball");
        ballRoot.transform.SetParent(meatball.transform, false);
        ballRoot.transform.localPosition = new Vector3(0f, 0.85f, 0f);
        Renderer body = Shape(PrimitiveType.Sphere, "Meat", ballRoot.transform, Vector3.zero, Vector3.one * 1.7f, Quaternion.identity, "MeatballBrown", new Color(0.45f, 0.22f, 0.12f));
        for (int i = 0; i < 10; i++)
        {
            Quaternion around = Quaternion.Euler(i * 37f, i * 71f, 0f);
            Shape(PrimitiveType.Cube, "Noodle", ballRoot.transform, around * new Vector3(0f, 0f, 0.9f), new Vector3(0.07f, 0.07f, 0.9f), around, "MeatballNoodle", new Color(0.95f, 0.85f, 0.5f));
        }

        meatball.AddComponent<MeatballEnemy>();
        return FinishEnemy(meatball, body, 16, 3, 0.4f, 0.6f, "Assets/Prefabs/Meatball.prefab");
    }

    private static GameObject CreateGrabberPrefab()
    {
        GameObject grabber = new GameObject("CeilingGrabber");
        grabber.AddComponent<NetworkObject>();
        grabber.AddComponent<CeilingGrabber>();
        return NetworkPrefabTools.SavePrefab(grabber, "Assets/Prefabs/CeilingGrabber.prefab");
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
