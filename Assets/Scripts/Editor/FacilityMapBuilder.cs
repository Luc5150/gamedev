using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class FacilityMapBuilder
{
    private const string ScenePath = "Assets/Scenes/Facility.unity";
    private const int Columns = 3;
    private const int Rows = 2;
    private const float RoomSize = 20f;
    private const float DoorwayWidth = 4f;
    private const float WallHeight = 4f;
    private const float WallThickness = 1f;

    [MenuItem("Tools/Build Facility Map")]
    public static void Build()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
        {
            return;
        }

        if (File.Exists(ScenePath) && !EditorUtility.DisplayDialog("Build Facility Map", "The Facility map already exists. Replace it with a fresh one?", "Replace", "Cancel"))
        {
            return;
        }

        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        GameObject playerPrefab = PlayerSetup.CreatePlayerPrefab();

        GameObject map = new GameObject("Map");
        BuildFloors(map.transform);
        BuildWalls(map.transform);

        GameObject roomsParent = new GameObject("Rooms");
        GameObject enemiesParent = new GameObject("Enemies");
        GameObject partPointsParent = new GameObject("PartSpawnPoints");
        List<Transform> partPoints = new List<Transform>();
        RoomArea[,] rooms = new RoomArea[Columns, Rows];

        for (int row = 0; row < Rows; row++)
        {
            for (int column = 0; column < Columns; column++)
            {
                int number = row * Columns + column + 1;
                Vector3 center = RoomCenter(column, row);
                bool isStart = column == 0 && row == 0;

                GameObject roomObject = new GameObject("Room_" + number + (isStart ? "_Start" : ""));
                roomObject.transform.SetParent(roomsParent.transform);
                roomObject.transform.position = center;
                RoomArea room = roomObject.AddComponent<RoomArea>();
                SerializedObject roomSerialized = new SerializedObject(room);
                roomSerialized.FindProperty("size").vector3Value = new Vector3(RoomSize, WallHeight, RoomSize);
                roomSerialized.ApplyModifiedPropertiesWithoutUndo();

                Vector3 enemyPosition = isStart ? center + new Vector3(6f, 0f, 6f) : center;
                rooms[column, row] = room;

                GameObject enemy = EnemyTestSetup.CreateEnemy("Enemy_Room_" + number, enemyPosition);
                enemy.transform.SetParent(enemiesParent.transform);

                if (!isStart)
                {
                    GameObject point = new GameObject("Room_" + number);
                    point.transform.SetParent(partPointsParent.transform);
                    point.transform.position = center + new Vector3(-6f, 0f, 6f);
                    partPoints.Add(point.transform);
                }
            }
        }

        BuildDoorways(rooms);

        Vector3 startCenter = RoomCenter(0, 0);

        GameObject spawns = new GameObject("SpawnPoints");
        CreateSpawnPoint("SpawnPoint_P1", spawns.transform, startCenter + new Vector3(-1.5f, 0f, -7f), 0);
        CreateSpawnPoint("SpawnPoint_P2", spawns.transform, startCenter + new Vector3(1.5f, 0f, -7f), 1);

        CreateFlag(startCenter + new Vector3(-6f, 0f, -6f));

        new GameObject("MissionState").AddComponent<MissionState>();

        ShipPartPickup pickup = EnemyTestSetup.CreatePickup("ShipPart", partPoints[0].position);
        GameObject spawnerObject = new GameObject("PartSpawner");
        PartSpawner spawner = spawnerObject.AddComponent<PartSpawner>();
        SerializedObject spawnerSerialized = new SerializedObject(spawner);
        spawnerSerialized.FindProperty("pickup").objectReferenceValue = pickup;
        SerializedProperty pointsProperty = spawnerSerialized.FindProperty("spawnPoints");
        pointsProperty.arraySize = partPoints.Count;
        for (int i = 0; i < partPoints.Count; i++)
        {
            pointsProperty.GetArrayElementAtIndex(i).objectReferenceValue = partPoints[i];
        }
        spawnerSerialized.ApplyModifiedPropertiesWithoutUndo();

        Camera camera = Camera.main;
        if (camera != null)
        {
            camera.transform.position = new Vector3(RoomSize, 45f, -20f);
            camera.transform.rotation = Quaternion.Euler(60f, 0f, 0f);
        }

        PlayerSetup.AddSpawner(playerPrefab);

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene, ScenePath);
        TestRoomBuilder.PutFirstInBuildList(ScenePath);

        Debug.Log("Facility map built and saved to " + ScenePath + ". Press Play to test.");
    }

    private static Vector3 RoomCenter(int column, int row)
    {
        return new Vector3(column * RoomSize, 0f, row * RoomSize);
    }

    private static void BuildDoorways(RoomArea[,] rooms)
    {
        GameObject parent = new GameObject("Doorways");
        float half = RoomSize * 0.5f;

        for (int row = 1; row < Rows; row++)
        {
            for (int column = 0; column < Columns; column++)
            {
                Vector3 position = new Vector3(column * RoomSize, 0f, row * RoomSize - half);
                CreateDoorway(parent.transform, position, rooms[column, row - 1], rooms[column, row]);
            }
        }

        for (int column = 1; column < Columns; column++)
        {
            for (int row = 0; row < Rows; row++)
            {
                Vector3 position = new Vector3(column * RoomSize - half, 0f, row * RoomSize);
                CreateDoorway(parent.transform, position, rooms[column - 1, row], rooms[column, row]);
            }
        }
    }

    private static void CreateDoorway(Transform parent, Vector3 position, RoomArea roomA, RoomArea roomB)
    {
        GameObject doorObject = new GameObject("Doorway_" + roomA.name + "_" + roomB.name);
        doorObject.transform.SetParent(parent);
        doorObject.transform.position = position;
        Doorway door = doorObject.AddComponent<Doorway>();
        SerializedObject serialized = new SerializedObject(door);
        serialized.FindProperty("roomA").objectReferenceValue = roomA;
        serialized.FindProperty("roomB").objectReferenceValue = roomB;
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void BuildFloors(Transform parent)
    {
        for (int row = 0; row < Rows; row++)
        {
            for (int column = 0; column < Columns; column++)
            {
                Vector3 center = RoomCenter(column, row);
                GameObject floor = CreateBlock("Floor_" + (row * Columns + column + 1), parent, center + new Vector3(0f, -0.5f, 0f), new Vector3(RoomSize, 1f, RoomSize));

                if (column == 0 && row == 0)
                {
                    Renderer renderer = floor.GetComponent<Renderer>();
                    renderer.sharedMaterial = GreyboxMaterials.GetOrCreate("FloorStartBlue", new Color(0.55f, 0.65f, 0.85f), renderer);
                }
            }
        }
    }

    private static void BuildWalls(Transform parent)
    {
        float half = RoomSize * 0.5f;
        float wallY = WallHeight * 0.5f;

        for (int row = 0; row <= Rows; row++)
        {
            bool outer = row == 0 || row == Rows;
            float z = row * RoomSize - half;
            for (int column = 0; column < Columns; column++)
            {
                Vector3 center = new Vector3(column * RoomSize, wallY, z);
                BuildWallLine("Wall_H_" + row + "_" + column, parent, center, Vector3.right, outer);
            }
        }

        for (int column = 0; column <= Columns; column++)
        {
            bool outer = column == 0 || column == Columns;
            float x = column * RoomSize - half;
            for (int row = 0; row < Rows; row++)
            {
                Vector3 center = new Vector3(x, wallY, row * RoomSize);
                BuildWallLine("Wall_V_" + column + "_" + row, parent, center, Vector3.forward, outer);
            }
        }
    }

    private static void BuildWallLine(string name, Transform parent, Vector3 center, Vector3 along, bool solid)
    {
        if (solid)
        {
            CreateBlock(name, parent, center, WallScale(along, RoomSize + WallThickness));
            return;
        }

        float pieceLength = (RoomSize - DoorwayWidth) * 0.5f;
        float pieceOffset = DoorwayWidth * 0.5f + pieceLength * 0.5f;
        CreateBlock(name + "_A", parent, center - along * pieceOffset, WallScale(along, pieceLength));
        CreateBlock(name + "_B", parent, center + along * pieceOffset, WallScale(along, pieceLength));
    }

    private static Vector3 WallScale(Vector3 along, float length)
    {
        if (along == Vector3.right)
        {
            return new Vector3(length, WallHeight, WallThickness);
        }

        return new Vector3(WallThickness, WallHeight, length);
    }

    private static GameObject CreateBlock(string name, Transform parent, Vector3 position, Vector3 scale)
    {
        GameObject block = GameObject.CreatePrimitive(PrimitiveType.Cube);
        block.name = name;
        block.transform.SetParent(parent);
        block.transform.position = position;
        block.transform.localScale = scale;
        GameObjectUtility.SetStaticEditorFlags(block, StaticEditorFlags.BatchingStatic);
        return block;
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
}
