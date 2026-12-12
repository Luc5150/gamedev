using UnityEngine;
using UnityEngine.Rendering.Universal;

public static class Prims
{
    public const uint ViewLayer = 4u;

    public static void LightLayers(Light light, uint layers = uint.MaxValue)
    {
        light.GetUniversalAdditionalLightData().renderingLayers = layers;
    }

    public static GameObject Make(PrimitiveType type, Transform parent, string name, Vector3 localPosition, Vector3 scale, Material material, bool collider)
    {
        GameObject part = GameObject.CreatePrimitive(type);
        part.name = name;
        if (!collider)
        {
            Object.Destroy(part.GetComponent<Collider>());
        }

        part.transform.SetParent(parent, false);
        part.transform.localPosition = localPosition;
        part.transform.localScale = scale;
        Renderer renderer = part.GetComponent<Renderer>();
        renderer.sharedMaterial = material != null ? material : RuntimeMaterials.Lit(Color.gray, "PrimGrey");
        renderer.renderingLayerMask = uint.MaxValue;
        return part;
    }

    public static GameObject Box(Transform parent, string name, Vector3 localPosition, Vector3 scale, Material material, bool collider = false)
    {
        return Make(PrimitiveType.Cube, parent, name, localPosition, scale, material, collider);
    }

    public static GameObject Ball(Transform parent, string name, Vector3 localPosition, Vector3 scale, Material material, bool collider = false)
    {
        return Make(PrimitiveType.Sphere, parent, name, localPosition, scale, material, collider);
    }

    public static GameObject Tube(Transform parent, string name, Vector3 localPosition, Vector3 scale, Material material, bool collider = false)
    {
        return Make(PrimitiveType.Cylinder, parent, name, localPosition, scale, material, collider);
    }

    public static Light PointLight(Transform parent, Vector3 localPosition, Color color, float range, float intensity)
    {
        GameObject holder = new GameObject("Light");
        holder.transform.SetParent(parent, false);
        holder.transform.localPosition = localPosition;
        Light light = holder.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = color;
        light.range = range;
        light.intensity = intensity;
        light.shadows = LightShadows.None;
        Prims.LightLayers(light);
        return light;
    }

    public static TextMesh Label(Transform parent, string name, Vector3 localPosition, float size, Color color, string text = "")
    {
        GameObject holder = new GameObject(name);
        holder.transform.SetParent(parent, false);
        holder.transform.localPosition = localPosition;
        Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        TextMesh label = holder.AddComponent<TextMesh>();
        label.font = font;
        label.fontSize = 100;
        label.characterSize = size;
        label.anchor = TextAnchor.MiddleCenter;
        label.alignment = TextAlignment.Center;
        label.color = color;
        label.text = text;
        holder.GetComponent<MeshRenderer>().sharedMaterial = WorldTextMaterial.For(font);
        return label;
    }

    public static void FaceCamera(Transform label)
    {
        Camera view = Camera.main;
        if (view != null)
        {
            label.rotation = Quaternion.LookRotation(label.position - view.transform.position);
        }
    }

    public static void SetLayers(Transform root, uint layers)
    {
        foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>(true))
        {
            if (renderer.GetComponent<TextMesh>() == null)
            {
                renderer.renderingLayerMask = layers;
            }
        }
    }
}
