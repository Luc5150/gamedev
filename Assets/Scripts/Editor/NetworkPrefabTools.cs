using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEditor;
using UnityEngine;

public static class NetworkPrefabTools
{
    public static void SyncYawAndPositionOnly(NetworkTransform networkTransform)
    {
        networkTransform.SyncRotAngleX = false;
        networkTransform.SyncRotAngleZ = false;
        networkTransform.SyncScaleX = false;
        networkTransform.SyncScaleY = false;
        networkTransform.SyncScaleZ = false;
    }

    public static GameObject SavePrefab(GameObject source, string path)
    {
        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(source, path);
        Object.DestroyImmediate(source);
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
        prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        EnsureNetworkId(prefab, path);
        return prefab;
    }

    private static void EnsureNetworkId(GameObject prefab, string path)
    {
        NetworkObject networkObject = prefab != null ? prefab.GetComponent<NetworkObject>() : null;
        if (networkObject == null)
        {
            return;
        }

        SerializedObject serialized = new SerializedObject(networkObject);
        SerializedProperty hash = serialized.FindProperty("GlobalObjectIdHash");
        if (hash == null || hash.uintValue != 0)
        {
            return;
        }

        string guid = AssetDatabase.AssetPathToGUID(path);
        uint value = 2166136261;
        foreach (char character in guid)
        {
            value = (value ^ character) * 16777619;
        }

        hash.uintValue = value == 0 ? 1u : value;
        serialized.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(prefab);
        AssetDatabase.SaveAssets();
    }
}
