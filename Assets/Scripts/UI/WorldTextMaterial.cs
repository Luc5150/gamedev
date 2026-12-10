using UnityEngine;

public static class WorldTextMaterial
{
    private static Material material;

    public static Material For(Font font)
    {
        if (material != null)
        {
            return material;
        }

        Shader shader = Resources.Load<Shader>("WorldText");
        if (shader == null)
        {
            return font.material;
        }

        material = new Material(shader);
        material.name = "WorldTextDepthTested";
        material.mainTexture = font.material.mainTexture;
        return material;
    }
}
