using UnityEngine;

public enum RoomMarkerKind
{
    Loot,
    Monster,
    Light
}

public class RoomMarker : MonoBehaviour
{
    public RoomMarkerKind Kind = RoomMarkerKind.Loot;

    [Tooltip("Light spots only: the colour of the light.")]
    public Color LightColor = new Color(1f, 0.75f, 0.45f);

    [Tooltip("Light spots only: how far the light reaches, in metres.")]
    public float LightRange = 12f;

    [Tooltip("Light spots only: how bright the light is.")]
    public float LightBrightness = 2.5f;

    private void OnDrawGizmos()
    {
        Vector3 at = transform.position;
        switch (Kind)
        {
            case RoomMarkerKind.Loot:
                Gizmos.color = new Color(1f, 0.85f, 0.2f);
                Gizmos.DrawCube(at + Vector3.up * 0.3f, new Vector3(0.6f, 0.6f, 0.6f));
                break;
            case RoomMarkerKind.Monster:
                Gizmos.color = new Color(1f, 0.2f, 0.2f);
                Gizmos.DrawSphere(at + Vector3.up * 1f, 0.7f);
                Gizmos.DrawWireCube(at + Vector3.up * 1f, new Vector3(1.4f, 2f, 1.4f));
                break;
            case RoomMarkerKind.Light:
                Gizmos.color = LightColor;
                Gizmos.DrawSphere(at, 0.35f);
                Gizmos.color = new Color(LightColor.r, LightColor.g, LightColor.b, 0.25f);
                Gizmos.DrawWireSphere(at, LightRange);
                break;
        }
    }
}
