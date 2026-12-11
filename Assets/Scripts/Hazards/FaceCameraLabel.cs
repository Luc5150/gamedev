using UnityEngine;

public class FaceCameraLabel : MonoBehaviour
{
    private void LateUpdate()
    {
        Prims.FaceCamera(transform);
    }
}
