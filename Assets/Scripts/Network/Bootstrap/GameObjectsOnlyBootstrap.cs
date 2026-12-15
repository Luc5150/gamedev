using Unity.Netcode;
using UnityEngine.Scripting;

[Preserve]
public class GameObjectsOnlyBootstrap : ClientServerBootstrap
{
    public override bool Initialize(string defaultWorldName)
    {
        AutoConnectPort = 0;
        CreateLocalWorld(defaultWorldName);
        return true;
    }
}
