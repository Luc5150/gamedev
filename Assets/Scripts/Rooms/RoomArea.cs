using System.Collections.Generic;
using UnityEngine;

public class RoomArea : MonoBehaviour
{
    [Tooltip("Raised = a higher floor. Sunken = a lower floor. Pit = a deep hole. Rock Pillar = solid rock. Low Ceiling = the roof comes down.")]
    public RoomAreaKind Kind = RoomAreaKind.Raised;

    [Tooltip("Raised: how high. Sunken and Pit: how deep. Low Ceiling: how high the roof is. In metres.")]
    public float Height = 3f;

    [HideInInspector]
    public List<Vector3> Outline = new List<Vector3>();

    public float HandleHeight
    {
        get
        {
            switch (Kind)
            {
                case RoomAreaKind.Sunken:
                case RoomAreaKind.Pit:
                    return -Height;
                case RoomAreaKind.RockPillar:
                    return 0f;
                default:
                    return Height;
            }
        }
    }

    public Color Tint
    {
        get
        {
            switch (Kind)
            {
                case RoomAreaKind.Raised:
                    return new Color(1f, 0.8f, 0.35f);
                case RoomAreaKind.Sunken:
                    return new Color(0.4f, 0.7f, 1f);
                case RoomAreaKind.Pit:
                    return new Color(1f, 0.3f, 0.3f);
                case RoomAreaKind.RockPillar:
                    return new Color(0.75f, 0.75f, 0.75f);
                default:
                    return new Color(0.7f, 0.45f, 1f);
            }
        }
    }

    private void OnDrawGizmos()
    {
        if (Outline.Count < 2)
        {
            return;
        }

        Gizmos.matrix = transform.localToWorldMatrix;
        Gizmos.color = Tint;
        float y = Kind == RoomAreaKind.LowCeiling ? Height : HandleHeight;
        for (int i = 0; i < Outline.Count; i++)
        {
            Vector3 a = Outline[i];
            Vector3 b = Outline[(i + 1) % Outline.Count];
            Gizmos.DrawLine(a + Vector3.up * y, b + Vector3.up * y);
            Gizmos.DrawLine(a, b);
        }
    }
}
