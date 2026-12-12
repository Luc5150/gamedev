using System.Collections.Generic;
using UnityEngine;

public static class RuntimeMaterials
{
    public const string LitPath = "Runtime/RuntimeLit";
    public const string UnlitPath = "Runtime/RuntimeUnlit";

    private static Material litSource;
    private static Material unlitSource;
    private static readonly Dictionary<string, Material> cache = new Dictionary<string, Material>();

    public static Material Lit(Color color, string name)
    {
        return Make(color, name, false, 0f);
    }

    public static Material Glow(Color color, string name, float strength)
    {
        return Make(color, name, false, strength);
    }

    public static Material Unlit(Color color, string name)
    {
        return Make(color, name, true, 0f);
    }

    public static Material Ghost(Color color, string name, float alpha)
    {
        string key = name + "_G";
        if (cache.TryGetValue(key, out Material cached) && cached != null)
        {
            return cached;
        }

        Material source = UnlitSource();
        Material material = source != null ? new Material(source) : new Material(Shader.Find("Hidden/InternalErrorShader"));
        material.name = name;
        color.a = alpha;
        material.color = color;
        if (material.HasProperty("_BaseColor"))
        {
            material.SetColor("_BaseColor", color);
        }

        if (material.HasProperty("_Surface"))
        {
            material.SetFloat("_Surface", 1f);
            material.SetFloat("_Blend", 0f);
        }

        material.SetOverrideTag("RenderType", "Transparent");
        material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        if (material.HasProperty("_SrcBlend"))
        {
            material.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        }

        if (material.HasProperty("_ZWrite"))
        {
            material.SetFloat("_ZWrite", 0f);
        }

        material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        cache[key] = material;
        return material;
    }

    private static Material Make(Color color, string name, bool unlit, float glow)
    {
        string key = name + (unlit ? "_U" : "_L");
        if (cache.TryGetValue(key, out Material cached) && cached != null)
        {
            return cached;
        }

        Material source = unlit ? UnlitSource() : LitSource();
        Material material = source != null ? new Material(source) : new Material(Shader.Find("Hidden/InternalErrorShader"));
        material.name = name;
        color.a = 1f;
        material.color = color;
        if (material.HasProperty("_BaseColor"))
        {
            material.SetColor("_BaseColor", color);
        }

        if (glow > 0f)
        {
            material.EnableKeyword("_EMISSION");
            material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            material.SetColor("_EmissionColor", color * glow);
        }

        cache[key] = material;
        return material;
    }

    private static Material LitSource()
    {
        if (litSource == null)
        {
            litSource = Resources.Load<Material>(LitPath);
            if (litSource == null)
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Lit");
                litSource = shader != null ? new Material(shader) : null;
            }
        }

        return litSource;
    }

    private static Material UnlitSource()
    {
        if (unlitSource == null)
        {
            unlitSource = Resources.Load<Material>(UnlitPath);
            if (unlitSource == null)
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
                unlitSource = shader != null ? new Material(shader) : LitSource();
            }
        }

        return unlitSource;
    }
}
