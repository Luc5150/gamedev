using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

public static class RoomOutlineHandles
{
    public const float Snap = 0.25f;

    public static bool Edit(Object owner, Transform frame, List<Vector3> points, float height, Color color)
    {
        if (points.Count < 2)
        {
            return false;
        }

        Event current = Event.current;
        bool deleting = current.control || current.command;
        Vector3 lift = Vector3.up * height;
        Vector3[] line = new Vector3[points.Count + 1];
        for (int i = 0; i <= points.Count; i++)
        {
            line[i] = frame.TransformPoint(points[i % points.Count] + lift);
        }

        Handles.color = color;
        Handles.DrawAAPolyLine(4f, line);
        for (int i = 0; i < points.Count; i++)
        {
            Vector3 world = line[i];
            float size = HandleUtility.GetHandleSize(world) * 0.09f;
            if (deleting)
            {
                Handles.color = new Color(1f, 0.25f, 0.25f);
                if (points.Count > 3 && Handles.Button(world, Quaternion.identity, size, size, Handles.SphereHandleCap))
                {
                    Undo.RecordObject(owner, "Remove corner");
                    points.RemoveAt(i);
                    EditorUtility.SetDirty(owner);
                    return true;
                }

                continue;
            }

            Handles.color = Color.white;
            EditorGUI.BeginChangeCheck();
            Handles.FreeMoveHandle(world, size, Vector3.zero, Handles.SphereHandleCap);
            if (EditorGUI.EndChangeCheck())
            {
                Ray ray = HandleUtility.GUIPointToWorldRay(current.mousePosition);
                Plane plane = new Plane(frame.up, world);
                if (plane.Raycast(ray, out float distance))
                {
                    Vector3 local = frame.InverseTransformPoint(ray.GetPoint(distance)) - lift;
                    Undo.RecordObject(owner, "Move corner");
                    points[i] = new Vector3(Round(local.x), 0f, Round(local.z));
                    EditorUtility.SetDirty(owner);
                    return true;
                }
            }
        }

        if (deleting)
        {
            return false;
        }

        Handles.color = new Color(0.4f, 1f, 0.5f);
        for (int i = 0; i < points.Count; i++)
        {
            Vector3 a = points[i];
            Vector3 b = points[(i + 1) % points.Count];
            Vector3 middle = frame.TransformPoint((a + b) * 0.5f + lift);
            float size = HandleUtility.GetHandleSize(middle) * 0.05f;
            if (Handles.Button(middle, Quaternion.identity, size, size * 1.5f, Handles.SphereHandleCap))
            {
                Undo.RecordObject(owner, "Add corner");
                points.Insert(i + 1, (a + b) * 0.5f);
                EditorUtility.SetDirty(owner);
                return true;
            }
        }

        return false;
    }

    public static bool HeightArrow(Object owner, Vector3 world, Vector3 up, ref float value, float scale, float min)
    {
        float size = HandleUtility.GetHandleSize(world) * 0.9f;
        Handles.color = new Color(1f, 0.9f, 0.3f);
        EditorGUI.BeginChangeCheck();
        Vector3 moved = Handles.Slider(world, up * Mathf.Sign(scale == 0f ? 1f : scale), size, Handles.ArrowHandleCap, Snap);
        if (!EditorGUI.EndChangeCheck())
        {
            return false;
        }

        float change = Vector3.Dot(moved - world, up) * scale;
        Undo.RecordObject(owner, "Change height");
        value = Mathf.Max(min, Round(value + change));
        EditorUtility.SetDirty(owner);
        return true;
    }

    public static Vector3 Middle(List<Vector3> points)
    {
        Vector3 sum = Vector3.zero;
        foreach (Vector3 point in points)
        {
            sum += point;
        }

        return points.Count > 0 ? sum / points.Count : Vector3.zero;
    }

    public static float Round(float value)
    {
        return Mathf.Round(value / Snap) * Snap;
    }

    public static void Hint(string text)
    {
        Handles.BeginGUI();
        GUIStyle style = new GUIStyle(GUI.skin.box) { alignment = TextAnchor.UpperLeft, wordWrap = true, fontSize = 12 };
        style.normal.textColor = Color.white;
        GUI.Box(new Rect(10f, 10f, 360f, 92f), text, style);
        Handles.EndGUI();
    }
}
