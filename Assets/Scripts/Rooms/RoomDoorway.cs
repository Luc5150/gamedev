using UnityEngine;

public class RoomDoorway : MonoBehaviour
{
    [Tooltip("How wide the opening is, in metres.")]
    public float Width = 4.5f;

    private void OnDrawGizmos()
    {
        Gizmos.matrix = transform.localToWorldMatrix;
        Gizmos.color = new Color(0.3f, 1f, 0.4f);
        float half = Width * 0.5f;
        const float height = 4f;
        Gizmos.DrawLine(new Vector3(-half, 0f, 0f), new Vector3(-half, height, 0f));
        Gizmos.DrawLine(new Vector3(half, 0f, 0f), new Vector3(half, height, 0f));
        Gizmos.DrawLine(new Vector3(-half, height, 0f), new Vector3(half, height, 0f));
        Gizmos.DrawLine(new Vector3(0f, 0.2f, 0f), new Vector3(0f, 0.2f, 2.5f));
        Gizmos.DrawLine(new Vector3(-0.5f, 0.2f, 2f), new Vector3(0f, 0.2f, 2.5f));
        Gizmos.DrawLine(new Vector3(0.5f, 0.2f, 2f), new Vector3(0f, 0.2f, 2.5f));
    }
}
