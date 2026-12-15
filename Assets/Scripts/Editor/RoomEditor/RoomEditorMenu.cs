using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

public static class RoomEditorMenu
{
    private const string SceneFolder = "Assets/Rooms";
    private const string PrefabFolder = "Assets/Resources/Rooms";
    private const string Menu = "Tools/Room Editor/";

    [MenuItem(Menu + "New Room", false, 0)]
    public static void NewRoom()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
        {
            return;
        }

        string roomName = NextName();
        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        GameObject sun = new GameObject("Editor Light (not saved in the room)");
        Light light = sun.AddComponent<Light>();
        light.type = LightType.Directional;
        light.intensity = 1.2f;
        sun.transform.rotation = Quaternion.Euler(55f, -35f, 0f);
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.45f, 0.45f, 0.5f);

        GameObject root = new GameObject(roomName);
        HandRoom room = root.AddComponent<HandRoom>();
        room.Outline = HandRoom.Circle(12f, 10);
        foreach (string group in new[] { "Areas", "Doorways", "Spots", "Props" })
        {
            new GameObject(group).transform.SetParent(root.transform, false);
        }

        AddDoorwayAt(room, new Vector3(12f, 0f, 0f));
        AddDoorwayAt(room, new Vector3(-12f, 0f, 0f));
        Selection.activeGameObject = root;
        EnsureFolder(SceneFolder);
        EditorSceneManager.SaveScene(scene, SceneFolder + "/" + roomName + ".unity");
        if (SceneView.lastActiveSceneView != null)
        {
            SceneView.lastActiveSceneView.LookAt(Vector3.zero, Quaternion.Euler(60f, 0f, 0f), 30f);
        }
    }

    [MenuItem(Menu + "Save Room", false, 1)]
    public static void SaveRoom()
    {
        HandRoom room = FindRoom();
        if (room == null)
        {
            EditorUtility.DisplayDialog("Save Room", "There is no room in this scene. Use Tools > Room Editor > New Room first.", "OK");
            return;
        }

        HandRoomData data = room.ToData();
        if (data.Outline.Count < 3)
        {
            EditorUtility.DisplayDialog("Save Room", "The room shape needs at least 3 corners.", "OK");
            return;
        }

        if (data.Doors.Count == 0)
        {
            EditorUtility.DisplayDialog("Save Room", "The room needs at least one doorway (Tools > Room Editor > Add Doorway), otherwise nobody can get in.", "OK");
            return;
        }

        if (data.Size.x > HandRoom.MaxSize || data.Size.y > HandRoom.MaxSize)
        {
            EditorUtility.DisplayDialog("Save Room", "The room is " + data.Size.x.ToString("0") + " x " + data.Size.y.ToString("0") + " m. The biggest a room can be is " + HandRoom.MaxSize.ToString("0") + " m each way. Make it a bit smaller.", "OK");
            return;
        }

        foreach (RoomDoorway doorway in room.GetComponentsInChildren<RoomDoorway>(true))
        {
            Undo.RecordObject(doorway.transform, "Snap doorway");
            SnapDoorway(room, doorway.transform);
        }

        List<RoomRock> rocks = new List<RoomRock>(room.GetComponentsInChildren<RoomRock>(true));
        foreach (RoomRock rock in rocks)
        {
            rock.GetComponent<MeshFilter>().sharedMesh = null;
            if (rock.TryGetComponent(out MeshCollider hull))
            {
                hull.sharedMesh = null;
            }
        }

        EnsureFolder(PrefabFolder);
        string prefabPath = PrefabFolder + "/" + room.name + ".prefab";
        PrefabUtility.SaveAsPrefabAsset(room.gameObject, prefabPath, out bool saved);
        foreach (RoomRock rock in rocks)
        {
            rock.Apply();
        }

        Scene scene = room.gameObject.scene;
        EnsureFolder(SceneFolder);
        string scenePath = string.IsNullOrEmpty(scene.path) ? SceneFolder + "/" + room.name + ".unity" : scene.path;
        EditorSceneManager.SaveScene(scene, scenePath);
        AssetDatabase.SaveAssets();
        EditorUtility.DisplayDialog("Save Room", saved ? "Saved \"" + room.name + "\". New levels will now use it (up to " + CavernLayout.MaxHandRoomsPerLevel + " of your rooms per level)." : "Saving failed. Check the Console for the reason.", "OK");
    }

    [MenuItem(Menu + "Add Raised Floor", false, 20)]
    private static void AddRaised()
    {
        AddArea(RoomAreaKind.Raised, 2.5f);
    }

    [MenuItem(Menu + "Add Sunken Floor", false, 21)]
    private static void AddSunken()
    {
        AddArea(RoomAreaKind.Sunken, 2f);
    }

    [MenuItem(Menu + "Add Pit", false, 22)]
    private static void AddPit()
    {
        AddArea(RoomAreaKind.Pit, 8f);
    }

    [MenuItem(Menu + "Add Rock Pillar", false, 23)]
    private static void AddPillar()
    {
        AddArea(RoomAreaKind.RockPillar, 0f);
    }

    [MenuItem(Menu + "Add Low Ceiling", false, 24)]
    private static void AddLowCeiling()
    {
        AddArea(RoomAreaKind.LowCeiling, 3.5f);
    }

    [MenuItem(Menu + "Add Doorway", false, 40)]
    private static void AddDoorway()
    {
        HandRoom room = RoomOrWarn();
        if (room != null)
        {
            Selection.activeGameObject = AddDoorwayAt(room, room.transform.InverseTransformPoint(DropPoint(room)));
        }
    }

    [MenuItem(Menu + "Add Loot Spot", false, 41)]
    private static void AddLoot()
    {
        AddMarker(RoomMarkerKind.Loot, "Loot Spot", 0f);
    }

    [MenuItem(Menu + "Add Monster Spot", false, 42)]
    private static void AddMonster()
    {
        AddMarker(RoomMarkerKind.Monster, "Monster Spot", 0f);
    }

    [MenuItem(Menu + "Add Light", false, 43)]
    private static void AddLightSpot()
    {
        AddMarker(RoomMarkerKind.Light, "Light Spot", 3.5f);
    }

    [MenuItem(Menu + "Props/Rock", false, 60)]
    private static void PropRock()
    {
        Place(RoomProps.Rock(new Vector3(1.6f, 1.1f, 1.4f)));
    }

    [MenuItem(Menu + "Props/Boulder", false, 61)]
    private static void PropBoulder()
    {
        Place(RoomProps.Rock(new Vector3(3.6f, 2.8f, 3.2f)));
    }

    [MenuItem(Menu + "Props/Rock Wall Piece", false, 62)]
    private static void PropRockWall()
    {
        Place(RoomProps.Rock(new Vector3(6f, 4.5f, 2.5f)));
    }

    [MenuItem(Menu + "Props/Stalagmite", false, 63)]
    private static void PropStalagmite()
    {
        Place(RoomProps.Rock(new Vector3(0.9f, 3.2f, 0.9f)));
    }

    [MenuItem(Menu + "Props/Crate", false, 64)]
    private static void PropCrate()
    {
        Place(RoomProps.Crate());
    }

    [MenuItem(Menu + "Props/Crate Stack", false, 65)]
    private static void PropCrateStack()
    {
        Place(RoomProps.CrateStack());
    }

    [MenuItem(Menu + "Props/Barrel", false, 66)]
    private static void PropBarrel()
    {
        Place(RoomProps.Barrel());
    }

    [MenuItem(Menu + "Props/Shelf", false, 67)]
    private static void PropShelf()
    {
        Place(RoomProps.Shelf());
    }

    [MenuItem(Menu + "Props/Workbench", false, 68)]
    private static void PropBench()
    {
        Place(RoomProps.Workbench());
    }

    [MenuItem(Menu + "Props/Lamp Post", false, 69)]
    private static void PropLamp()
    {
        Place(RoomProps.LampPost());
    }

    [MenuItem(Menu + "Props/Hanging Lamp", false, 70)]
    private static void PropHangingLamp()
    {
        HandRoom room = RoomOrWarn();
        if (room != null)
        {
            Place(RoomProps.HangingLamp(room.CeilingHeight));
        }
    }

    [MenuItem(Menu + "Props/Ladder", false, 71)]
    private static void PropLadder()
    {
        Place(RoomProps.Ladder(4f));
    }

    private static string NextName()
    {
        for (int i = 1; ; i++)
        {
            string candidate = "MyRoom" + i;
            if (!System.IO.File.Exists(SceneFolder + "/" + candidate + ".unity") && !System.IO.File.Exists(PrefabFolder + "/" + candidate + ".prefab"))
            {
                return candidate;
            }
        }
    }

    private static void EnsureFolder(string path)
    {
        string[] parts = path.Split('/');
        string current = parts[0];
        for (int i = 1; i < parts.Length; i++)
        {
            string next = current + "/" + parts[i];
            if (!AssetDatabase.IsValidFolder(next))
            {
                AssetDatabase.CreateFolder(current, parts[i]);
            }

            current = next;
        }
    }

    private static HandRoom FindRoom()
    {
        if (Selection.activeGameObject != null)
        {
            HandRoom selected = Selection.activeGameObject.GetComponentInParent<HandRoom>();
            if (selected != null)
            {
                return selected;
            }
        }

        return Object.FindFirstObjectByType<HandRoom>();
    }

    private static HandRoom RoomOrWarn()
    {
        HandRoom room = FindRoom();
        if (room == null)
        {
            EditorUtility.DisplayDialog("Room Editor", "Open a room first: Tools > Room Editor > New Room, or double-click a room scene in Assets/Rooms.", "OK");
        }

        return room;
    }

    private static Transform Group(HandRoom room, string groupName)
    {
        Transform group = room.transform.Find(groupName);
        if (group == null)
        {
            group = new GameObject(groupName).transform;
            group.SetParent(room.transform, false);
            Undo.RegisterCreatedObjectUndo(group.gameObject, "Add group");
        }

        return group;
    }

    private static Vector3 DropPoint(HandRoom room)
    {
        SceneView view = SceneView.lastActiveSceneView;
        Vector3 local = Vector3.zero;
        if (view != null)
        {
            local = room.transform.InverseTransformPoint(view.pivot);
        }

        HandRoomData data = room.ToData();
        Vector2 flat = new Vector2(local.x, local.z);
        if (!HandRoomData.Inside(data.Outline, flat))
        {
            flat = data.Middle;
        }

        data.Sample(flat, out float floor, out _);
        return room.transform.TransformPoint(new Vector3(RoomOutlineHandles.Round(flat.x), floor, RoomOutlineHandles.Round(flat.y)));
    }

    private static void AddArea(RoomAreaKind kind, float height)
    {
        HandRoom room = RoomOrWarn();
        if (room == null)
        {
            return;
        }

        GameObject holder = new GameObject(ObjectNames.NicifyVariableName(kind.ToString()));
        Undo.RegisterCreatedObjectUndo(holder, "Add area");
        holder.transform.SetParent(Group(room, "Areas"), false);
        Vector3 drop = DropPoint(room);
        holder.transform.position = new Vector3(drop.x, room.transform.position.y, drop.z);
        RoomArea area = holder.AddComponent<RoomArea>();
        area.Kind = kind;
        area.Height = height;
        area.Outline = HandRoom.Circle(kind == RoomAreaKind.RockPillar ? 1.6f : 4f, 8);
        Selection.activeGameObject = holder;
    }

    private static void AddMarker(RoomMarkerKind kind, string label, float lift)
    {
        HandRoom room = RoomOrWarn();
        if (room == null)
        {
            return;
        }

        GameObject holder = new GameObject(label);
        Undo.RegisterCreatedObjectUndo(holder, "Add spot");
        holder.transform.SetParent(Group(room, "Spots"), false);
        holder.transform.position = DropPoint(room) + Vector3.up * lift;
        RoomMarker marker = holder.AddComponent<RoomMarker>();
        marker.Kind = kind;
        Selection.activeGameObject = holder;
    }

    private static GameObject AddDoorwayAt(HandRoom room, Vector3 local)
    {
        GameObject holder = new GameObject("Doorway");
        Undo.RegisterCreatedObjectUndo(holder, "Add doorway");
        holder.transform.SetParent(Group(room, "Doorways"), false);
        holder.transform.localPosition = local;
        holder.AddComponent<RoomDoorway>();
        SnapDoorway(room, holder.transform);
        return holder;
    }

    private static void SnapDoorway(HandRoom room, Transform doorway)
    {
        List<Vector3> outline = room.Outline;
        if (outline.Count < 3)
        {
            return;
        }

        Vector3 local = room.transform.InverseTransformPoint(doorway.position);
        Vector2 point = new Vector2(local.x, local.z);
        float best = float.MaxValue;
        Vector2 snapped = point;
        Vector2 normal = Vector2.right;
        for (int i = 0; i < outline.Count; i++)
        {
            Vector2 a = new Vector2(outline[i].x, outline[i].z);
            Vector2 b = new Vector2(outline[(i + 1) % outline.Count].x, outline[(i + 1) % outline.Count].z);
            Vector2 ab = b - a;
            float t = ab.sqrMagnitude > 0.0001f ? Mathf.Clamp01(Vector2.Dot(point - a, ab) / ab.sqrMagnitude) : 0f;
            Vector2 closest = a + ab * t;
            float distance = (closest - point).sqrMagnitude;
            if (distance < best)
            {
                best = distance;
                snapped = closest;
                normal = new Vector2(ab.y, -ab.x).normalized;
            }
        }

        List<Vector2> flat = new List<Vector2>();
        foreach (Vector3 corner in outline)
        {
            flat.Add(new Vector2(corner.x, corner.z));
        }

        if (HandRoomData.Inside(flat, snapped + normal * 0.5f))
        {
            normal = -normal;
        }

        doorway.position = room.transform.TransformPoint(new Vector3(snapped.x, 0f, snapped.y));
        doorway.rotation = room.transform.rotation * Quaternion.LookRotation(new Vector3(normal.x, 0f, normal.y), Vector3.up);
    }

    private static void Place(GameObject prop)
    {
        HandRoom room = FindRoom();
        if (room == null)
        {
            Object.DestroyImmediate(prop);
            RoomOrWarn();
            return;
        }

        Undo.RegisterCreatedObjectUndo(prop, "Add prop");
        prop.transform.SetParent(Group(room, "Props"), true);
        prop.transform.position = DropPoint(room);
        prop.transform.rotation = room.transform.rotation;
        Selection.activeGameObject = prop;
    }
}
