using System.Collections.Generic;
using UnityEngine;

public class HandRoom : MonoBehaviour
{
    public const float MaxSize = 70f;

    [Tooltip("How high the cave roof is above the room floor, in metres.")]
    public float CeilingHeight = 9f;

    [HideInInspector]
    public List<Vector3> Outline = new List<Vector3>();

    public HandRoomData ToData()
    {
        HandRoomData data = new HandRoomData
        {
            Name = name,
            Ceiling = Mathf.Max(HandRoomData.MinCeiling, CeilingHeight)
        };

        foreach (Vector3 point in Outline)
        {
            data.Outline.Add(new Vector2(point.x, point.z));
        }

        foreach (RoomArea area in GetComponentsInChildren<RoomArea>(true))
        {
            HandRoomArea entry = new HandRoomArea { Kind = area.Kind, Height = Mathf.Max(0.2f, area.Height) };
            foreach (Vector3 point in area.Outline)
            {
                Vector3 world = area.transform.TransformPoint(new Vector3(point.x, 0f, point.z));
                Vector3 local = transform.InverseTransformPoint(world);
                entry.Outline.Add(new Vector2(local.x, local.z));
            }

            data.Areas.Add(entry);
        }

        foreach (RoomDoorway doorway in GetComponentsInChildren<RoomDoorway>(true))
        {
            Vector3 local = transform.InverseTransformPoint(doorway.transform.position);
            Vector3 facing = transform.InverseTransformDirection(doorway.transform.forward);
            Vector2 outward = new Vector2(facing.x, facing.z);
            data.Doors.Add(new HandRoomDoor
            {
                Local = new Vector2(local.x, local.z),
                Outward = outward.sqrMagnitude > 0.0001f ? outward.normalized : Vector2.right,
                Width = Mathf.Clamp(doorway.Width, 2.5f, 12f)
            });
        }

        data.FinishBounds();
        return data;
    }

    public static List<Vector3> Circle(float radius, int corners)
    {
        List<Vector3> points = new List<Vector3>();
        for (int i = 0; i < corners; i++)
        {
            float angle = (i + 0.5f) * Mathf.PI * 2f / corners;
            points.Add(new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius));
        }

        return points;
    }

    public void PrepareForPlay(List<Vector3> lootSpots, List<Vector3> monsterSpots, List<RoomMarker> lights)
    {
        foreach (RoomMarker marker in GetComponentsInChildren<RoomMarker>(true))
        {
            switch (marker.Kind)
            {
                case RoomMarkerKind.Loot:
                    lootSpots.Add(marker.transform.position);
                    break;
                case RoomMarkerKind.Monster:
                    monsterSpots.Add(marker.transform.position);
                    break;
                case RoomMarkerKind.Light:
                    lights.Add(marker);
                    break;
            }
        }

        foreach (RoomArea area in GetComponentsInChildren<RoomArea>(true))
        {
            Destroy(area);
        }

        foreach (RoomDoorway doorway in GetComponentsInChildren<RoomDoorway>(true))
        {
            Destroy(doorway.gameObject);
        }
    }

    private void OnDrawGizmos()
    {
        if (Outline.Count < 2)
        {
            return;
        }

        Gizmos.matrix = transform.localToWorldMatrix;
        Gizmos.color = new Color(1f, 1f, 1f, 0.35f);
        for (int i = 0; i < Outline.Count; i++)
        {
            Vector3 a = Outline[i] + Vector3.up * CeilingHeight;
            Vector3 b = Outline[(i + 1) % Outline.Count] + Vector3.up * CeilingHeight;
            Gizmos.DrawLine(a, b);
        }
    }
}
