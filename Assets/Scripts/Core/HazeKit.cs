using System.Collections.Generic;
using UnityEngine;

public static class HazeKit
{
    private static Shader shader;
    private static Texture2D dot;
    private static readonly List<Light> lamps = new List<Light>();

    public static IReadOnlyList<Light> Lamps => lamps;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        lamps.Clear();
    }

    public static void AddLamp(Light lamp)
    {
        if (lamp != null && !lamps.Contains(lamp))
        {
            lamps.Add(lamp);
        }
    }

    public static void RemoveLamp(Light lamp)
    {
        lamps.Remove(lamp);
        lamps.RemoveAll(item => item == null);
    }

    public static Material Make(string name, Color color, bool vertexColor, bool cullFront, Texture texture)
    {
        if (shader == null)
        {
            shader = Resources.Load<Shader>("HazeGlow");
        }

        if (shader == null)
        {
            return new Material(RuntimeMaterials.Ghost(color, name, 0.25f));
        }

        Material material = new Material(shader);

        material.name = name;
        material.SetColor("_Color", color);
        material.SetFloat("_UseVertexColor", vertexColor ? 1f : 0f);
        material.SetFloat("_Cull", cullFront ? 1f : 0f);
        if (texture != null)
        {
            material.SetTexture("_MainTex", texture);
        }

        return material;
    }

    public static Texture2D SoftDot()
    {
        if (dot != null)
        {
            return dot;
        }

        const int size = 32;
        dot = new Texture2D(size, size, TextureFormat.RGBA32, false);
        dot.wrapMode = TextureWrapMode.Clamp;
        dot.name = "HazeDot";
        Color[] pixels = new Color[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = (x + 0.5f) / size * 2f - 1f;
                float dy = (y + 0.5f) / size * 2f - 1f;
                float fade = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                pixels[y * size + x] = new Color(1f, 1f, 1f, fade * fade);
            }
        }

        dot.SetPixels(pixels);
        dot.Apply();
        return dot;
    }

    public static float SpotLight(Light light, Vector3 point)
    {
        if (light == null || !light.enabled || !light.gameObject.activeInHierarchy)
        {
            return 0f;
        }

        Vector3 offset = point - light.transform.position;
        float distance = offset.magnitude;
        if (distance >= light.range || distance < 0.05f)
        {
            return 0f;
        }

        float reach = 1f - distance / light.range;
        float amount = reach * reach * light.intensity;
        if (light.type != LightType.Spot)
        {
            return amount;
        }

        float facing = Vector3.Dot(light.transform.forward, offset / distance);
        float outer = Mathf.Cos(light.spotAngle * 0.5f * Mathf.Deg2Rad);
        float inner = Mathf.Cos(light.innerSpotAngle * 0.5f * Mathf.Deg2Rad);
        float cone = Mathf.Clamp01((facing - outer) / Mathf.Max(0.001f, inner - outer));
        return amount * cone * cone;
    }
}
