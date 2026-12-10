using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class PlayerSetup
{
    private const string PrefabFolder = "Assets/Prefabs";
    private const string PrefabPath = "Assets/Prefabs/Player.prefab";
    private const string ScenePath = "Assets/Scenes/TestRoom.unity";
    private const string SpawnerName = "PlayerSpawner";

    [MenuItem("Tools/Set Up Player")]
    public static void SetUp()
    {
        SetUpAndReport();
    }

    public static bool SetUpAndReport()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
        {
            return false;
        }

        GameObject prefab = CreatePlayerPrefab();

        if (!File.Exists(ScenePath))
        {
            TestRoomBuilder.Build();
        }

        Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

        foreach (GameObject root in scene.GetRootGameObjects())
        {
            if (root.name == SpawnerName)
            {
                Object.DestroyImmediate(root);
            }
        }

        AddSpawner(prefab);

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);

        Selection.activeObject = prefab;
        Debug.Log("Player prefab saved to " + PrefabPath + " and PlayerSpawner added to TestRoom. Press Play to test.");
        return true;
    }

    public static void AddSpawner(GameObject prefab)
    {
        GameObject spawner = new GameObject(SpawnerName);
        LocalPlayerSpawner spawnerComponent = spawner.AddComponent<LocalPlayerSpawner>();
        SerializedObject serialized = new SerializedObject(spawnerComponent);
        serialized.FindProperty("playerPrefab").objectReferenceValue = prefab;
        Camera sceneCamera = Camera.main;
        serialized.FindProperty("sceneCamera").objectReferenceValue = sceneCamera != null ? sceneCamera.gameObject : null;
        serialized.FindProperty("playerIndex").intValue = 0;
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }

    public static GameObject CreatePlayerPrefab()
    {
        if (!AssetDatabase.IsValidFolder(PrefabFolder))
        {
            AssetDatabase.CreateFolder("Assets", "Prefabs");
        }

        GameObject player = new GameObject("Player");

        CharacterController controller = player.AddComponent<CharacterController>();
        controller.height = 2f;
        controller.radius = 0.4f;
        controller.center = new Vector3(0f, 1f, 0f);
        controller.slopeLimit = 50f;
        controller.stepOffset = 0.4f;
        controller.skinWidth = 0.05f;

        GameObject body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        body.name = "Body";
        body.transform.SetParent(player.transform, false);
        body.transform.localPosition = new Vector3(0f, 1f, 0f);
        body.transform.localScale = new Vector3(0.8f, 1f, 0.8f);
        Object.DestroyImmediate(body.GetComponent<Collider>());

        GameObject cameraRoot = new GameObject("CameraRoot");
        cameraRoot.transform.SetParent(player.transform, false);
        cameraRoot.transform.localPosition = new Vector3(0f, 1.7f, 0f);
        cameraRoot.tag = "MainCamera";
        Camera camera = cameraRoot.AddComponent<Camera>();
        camera.fieldOfView = 80f;
        camera.nearClipPlane = 0.05f;
        cameraRoot.AddComponent<AudioListener>();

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

        PlayerHealth health = player.AddComponent<PlayerHealth>();
        PlayerHud hud = player.AddComponent<PlayerHud>();
        SerializedObject hudSerialized = new SerializedObject(hud);
        hudSerialized.FindProperty("health").objectReferenceValue = health;
        hudSerialized.ApplyModifiedPropertiesWithoutUndo();

        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(player, PrefabPath);
        Object.DestroyImmediate(player);
        return prefab;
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
