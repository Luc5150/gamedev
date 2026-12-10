using System.Collections.Generic;
using UnityEngine;

public class SlimeGoo : MonoBehaviour
{
    private const float Radius = 1.4f;
    private const float Height = 1.2f;
    private const float SlowFactor = 0.45f;

    private static readonly List<SlimeGoo> active = new List<SlimeGoo>();
    private static Material gooMaterial;

    private float lifeLeft;
    private float lifeTotal;
    private Transform visual;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        active.Clear();
    }

    public static float SpeedMultiplierAt(Vector3 position)
    {
        foreach (SlimeGoo goo in active)
        {
            Vector3 offset = position - goo.transform.position;
            if (Mathf.Abs(offset.y) > Height)
            {
                continue;
            }

            offset.y = 0f;
            if (offset.sqrMagnitude <= Radius * Radius)
            {
                return SlowFactor;
            }
        }

        return 1f;
    }

    public static SlimeGoo Create(Vector3 position, float lifetime, Transform parent)
    {
        GameObject root = new GameObject("SlimeGoo");
        root.transform.SetParent(parent, true);
        root.transform.position = position;

        GameObject puddle = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        puddle.name = "Puddle";
        Destroy(puddle.GetComponent<Collider>());
        puddle.transform.SetParent(root.transform, false);
        puddle.transform.localPosition = new Vector3(0f, 0.03f, 0f);
        puddle.transform.localScale = new Vector3(Radius * 2f, 0.02f, Radius * 2f);
        Renderer renderer = puddle.GetComponent<Renderer>();
        if (gooMaterial == null)
        {
            gooMaterial = new Material(renderer.sharedMaterial);
            gooMaterial.name = "SlimeGooGreen";
            gooMaterial.color = new Color(0.35f, 0.85f, 0.2f);
        }

        renderer.sharedMaterial = gooMaterial;

        SlimeGoo goo = root.AddComponent<SlimeGoo>();
        goo.visual = puddle.transform;
        goo.lifeLeft = lifetime;
        goo.lifeTotal = lifetime;
        return goo;
    }

    public void FadeOut()
    {
        lifeLeft = Mathf.Min(lifeLeft, 0.4f);
        lifeTotal = Mathf.Min(lifeTotal, 0.4f);
    }

    private void OnEnable()
    {
        active.Add(this);
    }

    private void OnDisable()
    {
        active.Remove(this);
    }

    private void Update()
    {
        lifeLeft -= Time.deltaTime;
        if (lifeLeft <= 0f)
        {
            Destroy(gameObject);
            return;
        }

        float shrink = Mathf.Clamp01(lifeLeft / Mathf.Min(1.5f, lifeTotal));
        visual.localScale = new Vector3(Radius * 2f * shrink, 0.02f, Radius * 2f * shrink);
    }
}
