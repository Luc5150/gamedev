using System.Collections.Generic;
using UnityEngine;

public partial class FacilityGenerator
{
    public static readonly List<Vector3> HandLootSpots = new List<Vector3>();
    private readonly Dictionary<CavernChamber, List<Vector3>> handMonsterSpots = new Dictionary<CavernChamber, List<Vector3>>();

    private void BuildHandRooms()
    {
        HandLootSpots.Clear();
        handMonsterSpots.Clear();
        foreach (HandPlacement placement in Layout.HandPlacements)
        {
            HandRoom prefab = HandRoomLibrary.Prefab(placement.Data.Index);
            if (prefab == null || placement.Chamber == null)
            {
                continue;
            }

            Vector3 origin = new Vector3(placement.Origin.x, placement.Floor, placement.Origin.y);
            GameObject copy = Instantiate(prefab.gameObject, origin, Quaternion.Euler(0f, placement.Yaw, 0f), geometryRoot);
            copy.name = "HandRoom_" + prefab.name;
            HandRoom room = copy.GetComponent<HandRoom>();
            List<Vector3> monsters = new List<Vector3>();
            List<RoomMarker> lights = new List<RoomMarker>();
            room.PrepareForPlay(HandLootSpots, monsters, lights);
            handMonsterSpots[placement.Chamber] = monsters;
            foreach (RoomMarker marker in lights)
            {
                AddLight(marker.transform.position, marker.LightColor, Mathf.Max(1f, marker.LightRange), Mathf.Max(0f, marker.LightBrightness));
            }

            foreach (RoomMarker marker in copy.GetComponentsInChildren<RoomMarker>(true))
            {
                Destroy(marker.gameObject);
            }

            foreach (Light light in copy.GetComponentsInChildren<Light>(true))
            {
                Prims.LightLayers(light);
                caveLights.Add(light);
                caveLightBase.Add(light.intensity);
            }

            foreach (Renderer renderer in copy.GetComponentsInChildren<Renderer>(true))
            {
                renderer.renderingLayerMask = CaveLightLayer;
            }

            Vector2 center = placement.Chamber.Center;
            AddKeepClear(center, Mathf.Max(placement.Data.Size.x, placement.Data.Size.y) * 0.5f);
        }
    }

    private void AddHandEnemySpots(CavernChamber chamber, string label)
    {
        if (!handMonsterSpots.TryGetValue(chamber, out List<Vector3> spots))
        {
            return;
        }

        foreach (Vector3 spot in spots)
        {
            AddEnemySpot(spot, label);
        }
    }
}
