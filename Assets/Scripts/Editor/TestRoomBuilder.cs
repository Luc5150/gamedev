using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class TestRoomBuilder
{
    private const string ScenePath = "Assets/Scenes/TestRoom.unity";

    [MenuItem("Tools/Build Test Room")]
    public static void Build()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
        {
            return;
        }

        if (File.Exists(ScenePath) && !EditorUtility.DisplayDialog("Build Test Room", "TestRoom already exists. Replace it with a fresh one?", "Replace", "Cancel"))
        {
            return;
        }

        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

        GameObject room = new GameObject("Room");
        CreateBlock("Floor", room.transform, new Vector3(0f, -0.5f, 0f), new Vector3(20f, 1f, 20f));
        CreateBlock("Wall_North", room.transform, new Vector3(0f, 2f, 10f), new Vector3(20f, 4f, 1f));
        CreateBlock("Wall_South", room.transform, new Vector3(0f, 2f, -10f), new Vector3(20f, 4f, 1f));
        CreateBlock("Wall_East", room.transform, new Vector3(10f, 2f, 0f), new Vector3(1f, 4f, 20f));
        CreateBlock("Wall_West", room.transform, new Vector3(-10f, 2f, 0f), new Vector3(1f, 4f, 20f));

        GameObject spawns = new GameObject("SpawnPoints");
        CreateSpawnPoint("SpawnPoint_P1", spawns.transform, new Vector3(-2f, 0f, -7f), 0);
        CreateSpawnPoint("SpawnPoint_P2", spawns.transform, new Vector3(2f, 0f, -7f), 1);

        Camera camera = Camera.main;
        if (camera != null)
        {
            camera.transform.position = new Vector3(0f, 14f, -18f);
            camera.transform.rotation = Quaternion.Euler(40f, 0f, 0f);
        }

        EditorSceneManager.SaveScene(scene, ScenePath);
        PutFirstInBuildList(ScenePath);

        Debug.Log("Test room built and saved to " + ScenePath);
    }

    private static void CreateBlock(string name, Transform parent, Vector3 position, Vector3 scale)
    {
        GameObject block = GameObject.CreatePrimitive(PrimitiveType.Cube);
        block.name = name;
        block.transform.SetParent(parent);
        block.transform.position = position;
        block.transform.localScale = scale;
        GameObjectUtility.SetStaticEditorFlags(block, StaticEditorFlags.BatchingStatic);
    }

    private static void CreateSpawnPoint(string name, Transform parent, Vector3 position, int playerIndex)
    {
        GameObject point = new GameObject(name);
        point.transform.SetParent(parent);
        point.transform.position = position;
        point.transform.rotation = Quaternion.identity;

        SpawnPoint spawnPoint = point.AddComponent<SpawnPoint>();
        SerializedObject serialized = new SerializedObject(spawnPoint);
        serialized.FindProperty("playerIndex").intValue = playerIndex;
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }

    public static void PutFirstInBuildList(string scenePath)
    {
        List<EditorBuildSettingsScene> scenes = new List<EditorBuildSettingsScene>();
        scenes.Add(new EditorBuildSettingsScene(scenePath, true));

        foreach (EditorBuildSettingsScene existing in EditorBuildSettings.scenes)
        {
            if (existing.path != scenePath)
            {
                scenes.Add(new EditorBuildSettingsScene(existing.path, false));
            }
        }

        EditorBuildSettings.scenes = scenes.ToArray();
    }
}
