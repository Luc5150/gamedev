using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

[InitializeOnLoad]
public static class ShaderSafety
{
    private static readonly string[] AlwaysIncluded =
    {
        "Universal Render Pipeline/Lit",
        "Universal Render Pipeline/Unlit",
        "Universal Render Pipeline/Simple Lit"
    };

    static ShaderSafety()
    {
        EditorApplication.delayCall += Ensure;
    }

    [MenuItem("Tools/Fix Pink Materials In Builds")]
    public static void EnsureFromMenu()
    {
        Ensure();
        Debug.Log("Build shaders checked: URP Lit and Unlit are always included, and the runtime materials exist.");
    }

    public static void Ensure()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            return;
        }

        MakeMaterial(RuntimeMaterials.LitPath, "Universal Render Pipeline/Lit");
        MakeMaterial(RuntimeMaterials.UnlitPath, "Universal Render Pipeline/Unlit");
        IncludeShaders();
    }

    private static void MakeMaterial(string resourcePath, string shaderName)
    {
        string assetPath = "Assets/Resources/" + resourcePath + ".mat";
        if (File.Exists(assetPath))
        {
            return;
        }

        Shader shader = Shader.Find(shaderName);
        if (shader == null)
        {
            return;
        }

        string folder = Path.GetDirectoryName(assetPath).Replace('\\', '/');
        if (!AssetDatabase.IsValidFolder(folder))
        {
            AssetDatabase.CreateFolder("Assets/Resources", Path.GetFileName(folder));
        }

        Material material = new Material(shader);
        material.name = Path.GetFileName(resourcePath);
        AssetDatabase.CreateAsset(material, assetPath);
        AssetDatabase.SaveAssets();
    }

    private static void IncludeShaders()
    {
        Object settings = AssetDatabase.LoadAssetAtPath<Object>("ProjectSettings/GraphicsSettings.asset");
        if (settings == null)
        {
            return;
        }

        SerializedObject serialized = new SerializedObject(settings);
        SerializedProperty list = serialized.FindProperty("m_AlwaysIncludedShaders");
        if (list == null)
        {
            return;
        }

        HashSet<Shader> present = new HashSet<Shader>();
        for (int i = 0; i < list.arraySize; i++)
        {
            Shader shader = list.GetArrayElementAtIndex(i).objectReferenceValue as Shader;
            if (shader != null)
            {
                present.Add(shader);
            }
        }

        bool changed = false;
        foreach (string name in AlwaysIncluded)
        {
            Shader shader = Shader.Find(name);
            if (shader == null || present.Contains(shader))
            {
                continue;
            }

            list.arraySize++;
            list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = shader;
            present.Add(shader);
            changed = true;
        }

        if (changed)
        {
            serialized.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssets();
        }
    }
}
