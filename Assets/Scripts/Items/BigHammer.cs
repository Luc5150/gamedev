using UnityEngine;

public class BigHammer : MonoBehaviour
{
    private const float FreezeSeconds = 0.55f;
    private const int Pieces = 14;

    private float timer;
    private bool shattered;
    private Vector3 push;

    public static void FreezeAndShatter(Vector3 point, Vector3 direction)
    {
        GameObject root = new GameObject("FrozenHammerHead");
        Vector3 flat = direction.sqrMagnitude > 0.001f ? direction.normalized : Vector3.forward;
        root.transform.SetPositionAndRotation(point - flat * 0.25f, Quaternion.LookRotation(flat, Vector3.up) * Quaternion.Euler(0f, 90f, 0f));
        Material head = RuntimeMaterials.Lit(new Color(0.32f, 0.33f, 0.36f), "Item_HammerHead");
        Material band = RuntimeMaterials.Glow(new Color(1f, 0.85f, 0.25f), "Item_HammerBand", 0.6f);
        Prims.Box(root.transform, "HammerHead", Vector3.zero, new Vector3(0.62f, 0.36f, 0.36f), head);
        Prims.Box(root.transform, "HammerBand", Vector3.zero, new Vector3(0.2f, 0.38f, 0.38f), band);
        Prims.Box(root.transform, "HammerFace", new Vector3(0.33f, 0f, 0f), new Vector3(0.05f, 0.3f, 0.3f), band);
        Prims.Box(root.transform, "HammerFace", new Vector3(-0.33f, 0f, 0f), new Vector3(0.05f, 0.3f, 0.3f), band);
        BigHammer fx = root.AddComponent<BigHammer>();
        fx.push = flat;
    }

    public static void Stars(Vector3 point)
    {
        Material star = RuntimeMaterials.Glow(new Color(1f, 0.95f, 0.4f), "Hammer_Star", 3f);
        for (int i = 0; i < 6; i++)
        {
            float angle = i * Mathf.PI * 2f / 6f;
            GameObject bit = Prims.Ball(null, "HammerStar", point + new Vector3(Mathf.Cos(angle), 0.3f, Mathf.Sin(angle)) * 0.6f, Vector3.one * 0.14f, star);
            Rigidbody body = bit.AddComponent<Rigidbody>();
            body.useGravity = false;
            body.linearVelocity = new Vector3(Mathf.Cos(angle), 1.2f, Mathf.Sin(angle)) * 1.6f;
            Destroy(bit, 0.9f);
        }
    }

    private void Update()
    {
        timer += Time.deltaTime;
        if (!shattered && timer >= FreezeSeconds)
        {
            Shatter();
        }

        if (shattered && timer > FreezeSeconds + 4f)
        {
            Destroy(gameObject);
        }
    }

    private void Shatter()
    {
        shattered = true;
        SynthSounds.PlayAt("shatter", transform.position, 1f, 1f, 40f);
        Material head = RuntimeMaterials.Lit(new Color(0.32f, 0.33f, 0.36f), "Item_HammerHead");
        Material band = RuntimeMaterials.Glow(new Color(1f, 0.85f, 0.25f), "Item_HammerBand", 0.6f);
        foreach (Transform child in transform)
        {
            child.gameObject.SetActive(false);
        }

        for (int i = 0; i < Pieces; i++)
        {
            Vector3 offset = new Vector3(Random.Range(-0.28f, 0.28f), Random.Range(-0.15f, 0.15f), Random.Range(-0.15f, 0.15f));
            float size = Random.Range(0.07f, 0.16f);
            GameObject piece = Prims.Box(null, "HammerShard", transform.TransformPoint(offset), Vector3.one * size, i % 4 == 0 ? band : head, true);
            piece.transform.rotation = Random.rotation;
            Rigidbody body = piece.AddComponent<Rigidbody>();
            body.mass = 0.2f;
            body.linearVelocity = (-push * 1.5f + Random.insideUnitSphere * 3.2f + Vector3.up * 2.2f);
            body.angularVelocity = Random.insideUnitSphere * 12f;
            Destroy(piece, Random.Range(2.5f, 3.8f));
        }
    }
}
