using UnityEngine;

public class DeathPop : MonoBehaviour
{
    [SerializeField] private int pieceCount = 14;
    [SerializeField] private float pieceSize = 0.25f;
    [SerializeField] private float minSpeed = 4f;
    [SerializeField] private float maxSpeed = 9f;
    [SerializeField] private float lifetime = 1.2f;

    private Transform[] pieces;
    private float age;

    public static void Spawn(Vector3 center, Material material)
    {
        GameObject root = new GameObject("DeathPop");
        root.transform.position = center;
        root.AddComponent<DeathPop>().Burst(material);
    }

    private void Burst(Material material)
    {
        pieces = new Transform[pieceCount];
        for (int i = 0; i < pieceCount; i++)
        {
            GameObject piece = GameObject.CreatePrimitive(PrimitiveType.Cube);
            piece.name = "Piece";
            piece.transform.SetParent(transform, false);
            piece.transform.localPosition = Random.insideUnitSphere * 0.4f;
            piece.transform.localRotation = Random.rotation;
            piece.transform.localScale = Vector3.one * pieceSize;
            if (material != null)
            {
                piece.GetComponent<Renderer>().sharedMaterial = material;
            }

            Rigidbody body = piece.AddComponent<Rigidbody>();
            body.mass = 0.1f;
            Vector3 direction = Random.onUnitSphere;
            direction.y = Mathf.Abs(direction.y) + 0.3f;
            body.linearVelocity = direction.normalized * Random.Range(minSpeed, maxSpeed);
            body.angularVelocity = Random.insideUnitSphere * 15f;
            pieces[i] = piece.transform;
        }
    }

    private void Update()
    {
        age += Time.deltaTime;
        float shrink = Mathf.Clamp01(1f - (age - lifetime * 0.5f) / (lifetime * 0.5f));
        foreach (Transform piece in pieces)
        {
            if (piece != null)
            {
                piece.localScale = Vector3.one * pieceSize * shrink;
            }
        }

        if (age >= lifetime)
        {
            Destroy(gameObject);
        }
    }
}
