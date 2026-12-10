using UnityEngine;

public class RoomArea : MonoBehaviour
{
    [SerializeField] private Vector3 size = new Vector3(20f, 4f, 20f);

    public bool Contains(Vector3 point)
    {
        Vector3 offset = point - transform.position;
        return Mathf.Abs(offset.x) <= size.x * 0.5f && Mathf.Abs(offset.z) <= size.z * 0.5f;
    }

    private void OnDrawGizmos()
    {
        Gizmos.color = new Color(0.3f, 0.6f, 1f);
        Gizmos.DrawWireCube(transform.position + Vector3.up * size.y * 0.5f, size);
    }
}
