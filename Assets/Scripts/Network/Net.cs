using Unity.Netcode;

public static class Net
{
    public static bool IsServer
    {
        get
        {
            NetworkManager manager = NetworkManager.Singleton;
            return manager != null && manager.IsServer;
        }
    }

    public static bool IsActive
    {
        get
        {
            NetworkManager manager = NetworkManager.Singleton;
            return manager != null && manager.IsListening;
        }
    }

    public static T FindSpawned<T>(ulong networkObjectId) where T : UnityEngine.Component
    {
        NetworkManager manager = NetworkManager.Singleton;
        if (manager == null || manager.SpawnManager == null)
        {
            return null;
        }

        if (manager.SpawnManager.SpawnedObjects.TryGetValue(networkObjectId, out NetworkObject networkObject) && networkObject != null)
        {
            return networkObject.GetComponent<T>();
        }

        return null;
    }
}
