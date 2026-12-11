using UnityEngine;

public class MeshCleanup : MonoBehaviour
{
    private Mesh mesh;

    public void Track(Mesh tracked)
    {
        mesh = tracked;
    }

    private void OnDestroy()
    {
        if (mesh != null)
        {
            Destroy(mesh);
        }
    }
}
