using System.Collections.Generic;
using UnityEngine;

public static class HandRoomLibrary
{
    public const string Folder = "Rooms";

    private static readonly List<HandRoom> prefabs = new List<HandRoom>();

    public static List<HandRoomData> Load()
    {
        prefabs.Clear();
        prefabs.AddRange(Resources.LoadAll<HandRoom>(Folder));
        prefabs.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
        List<HandRoomData> rooms = new List<HandRoomData>();
        for (int i = 0; i < prefabs.Count; i++)
        {
            HandRoomData data = prefabs[i].ToData();
            if (data.Outline.Count < 3 || data.Doors.Count == 0 || data.Size.x > HandRoom.MaxSize || data.Size.y > HandRoom.MaxSize)
            {
                continue;
            }

            data.Index = i;
            rooms.Add(data);
        }

        return rooms;
    }

    public static HandRoom Prefab(int index)
    {
        return index >= 0 && index < prefabs.Count ? prefabs[index] : null;
    }
}
