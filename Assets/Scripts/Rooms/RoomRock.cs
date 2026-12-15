using UnityEngine;

[ExecuteAlways]
[RequireComponent(typeof(MeshFilter))]
public class RoomRock : MonoBehaviour
{
    [Tooltip("Change this number to get a different rock shape.")]
    public int Shape;

    private void OnEnable()
    {
        Apply();
    }

    private void OnValidate()
    {
        Apply();
    }

    public void Apply()
    {
        Mesh mesh = SoftShapes.Rock(Shape);
        GetComponent<MeshFilter>().sharedMesh = mesh;
        if (TryGetComponent(out MeshCollider hull))
        {
            hull.sharedMesh = mesh;
        }
    }
}
