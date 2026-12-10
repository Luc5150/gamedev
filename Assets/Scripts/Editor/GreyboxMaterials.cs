using UnityEditor;
using UnityEngine;

public static class GreyboxMaterials
{
    private const string Folder = "Assets/Materials";

    public static Material GetOrCreate(string name, Color color, Renderer template)
    {
        if (!AssetDatabase.IsValidFolder(Folder))
        {
            AssetDatabase.CreateFolder("Assets", "Materials");
        }

        string path = Folder + "/" + name + ".mat";
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            material = new Material(template.sharedMaterial);
            AssetDatabase.CreateAsset(material, path);
        }

        material.color = color;
        EditorUtility.SetDirty(material);
        AssetDatabase.SaveAssets();
        return material;
    }
}
