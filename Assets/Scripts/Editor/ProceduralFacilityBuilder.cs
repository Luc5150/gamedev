using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class ProceduralFacilityBuilder
{
    private const string ScenePath = "Assets/Scenes/FacilityTwoFloors.unity";
    private const string EnemyPrefabPath = "Assets/Prefabs/Enemy.prefab";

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

        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        GameObject playerPrefab = PlayerSetup.CreatePlayerPrefab();
        GameObject enemyPrefab = CreateEnemyPrefab();

        GameObject spawns = new GameObject("SpawnPoints");
        FacilityMapBuilder.CreateSpawnPoint("SpawnPoint_P1", spawns.transform, new Vector3(-1.5f, 0f, -7f), 0);
        FacilityMapBuilder.CreateSpawnPoint("SpawnPoint_P2", spawns.transform, new Vector3(1.5f, 0f, -7f), 1);
        FacilityMapBuilder.CreateFlag(new Vector3(-6f, 0f, -6f));

        new GameObject("MissionState").AddComponent<MissionState>();
        ShipPartPickup pickup = EnemyTestSetup.CreatePickup("ShipPart", new Vector3(0f, -20f, 0f));

        GameObject generatorObject = new GameObject("FacilityGenerator");
        FacilityGenerator generator = generatorObject.AddComponent<FacilityGenerator>();
        SerializedObject serialized = new SerializedObject(generator);
        serialized.FindProperty("enemyPrefab").objectReferenceValue = enemyPrefab;
        serialized.FindProperty("pickup").objectReferenceValue = pickup;
        AssignMaterials(serialized);
        serialized.ApplyModifiedPropertiesWithoutUndo();

        Camera camera = Camera.main;
        if (camera != null)
        {
            camera.transform.position = new Vector3(FacilityGenerator.CellSize, 60f, -30f);
            camera.transform.rotation = Quaternion.Euler(60f, 0f, 0f);
        }

        PlayerSetup.AddSpawner(playerPrefab);

        Selection.activeGameObject = generatorObject;
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene, ScenePath);
        TestRoomBuilder.PutFirstInBuildList(ScenePath);

        Debug.Log("Two floor facility scene saved to " + ScenePath + ". Press Play: a new layout is built every time.");
    }

    private static GameObject CreateEnemyPrefab()
    {
        GameObject enemy = EnemyTestSetup.CreateEnemy("Enemy", Vector3.zero);
        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(enemy, EnemyPrefabPath);
        Object.DestroyImmediate(enemy);
        return prefab;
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
