using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(HandRoom))]
public class HandRoomInspector : Editor
{
    public override void OnInspectorGUI()
    {
        EditorGUILayout.HelpBox("This is your room. In the Scene view: drag the white dots to change the room's shape, click a small green dot to add a corner, hold Ctrl and click a dot to remove it. Drag the yellow arrow to change how high the roof is. Add floors, pits, doorways, spots and props from Tools > Room Editor.", MessageType.Info);
        DrawDefaultInspector();
        HandRoom room = (HandRoom)target;
        EditorGUILayout.Space();
        if (GUILayout.Button("Reset shape to a circle"))
        {
            Undo.RecordObject(room, "Reset shape");
            room.Outline = HandRoom.Circle(12f, 10);
            EditorUtility.SetDirty(room);
        }

        if (GUILayout.Button("Save Room"))
        {
            RoomEditorMenu.SaveRoom();
        }
    }

    private void OnSceneGUI()
    {
        HandRoom room = (HandRoom)target;
        RoomOutlineHandles.Edit(room, room.transform, room.Outline, 0f, Color.white);
        Vector3 top = room.transform.TransformPoint(RoomOutlineHandles.Middle(room.Outline) + Vector3.up * room.CeilingHeight);
        float ceiling = room.CeilingHeight;
        if (RoomOutlineHandles.HeightArrow(room, top, room.transform.up, ref ceiling, 1f, HandRoomData.MinCeiling))
        {
            room.CeilingHeight = ceiling;
        }

        RoomOutlineHandles.Hint("ROOM SHAPE\nDrag white dots = move a corner\nClick green dots = add a corner\nCtrl + click a dot = remove a corner\nYellow arrow = roof height (" + room.CeilingHeight.ToString("0.0") + " m)");
    }
}

[CustomEditor(typeof(RoomArea))]
public class RoomAreaInspector : Editor
{
    public override void OnInspectorGUI()
    {
        EditorGUILayout.HelpBox("This area changes the floor inside its outline. Pick what it is below, then drag its dots in the Scene view to shape it and the yellow arrow to set how high or deep it goes. Move the whole area with the normal Move tool.", MessageType.Info);
        DrawDefaultInspector();
    }

    private void OnSceneGUI()
    {
        RoomArea area = (RoomArea)target;
        float level = area.Kind == RoomAreaKind.RockPillar ? 0f : area.HandleHeight;
        RoomOutlineHandles.Edit(area, area.transform, area.Outline, level, area.Tint);
        if (area.Kind != RoomAreaKind.RockPillar)
        {
            Vector3 handle = area.transform.TransformPoint(RoomOutlineHandles.Middle(area.Outline) + Vector3.up * level);
            float height = area.Height;
            float scale = area.Kind == RoomAreaKind.Sunken || area.Kind == RoomAreaKind.Pit ? -1f : 1f;
            if (RoomOutlineHandles.HeightArrow(area, handle, area.transform.up, ref height, scale, 0.25f))
            {
                area.Height = height;
            }
        }

        RoomOutlineHandles.Hint(area.Kind.ToString().ToUpper() + " AREA\nDrag white dots = move a corner\nClick green dots = add a corner\nCtrl + click a dot = remove a corner\nYellow arrow = " + (area.Kind == RoomAreaKind.RockPillar ? "none (pillars go floor to roof)" : "height (" + area.Height.ToString("0.0") + " m)"));
    }
}
