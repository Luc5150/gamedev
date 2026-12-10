using System.Collections.Generic;
using UnityEngine;

public static class RoomNavigator
{
    private const float PassThroughDistance = 1.5f;
    private const float StepIntoRoomDistance = 3f;

    public static Vector3 NextPoint(Vector3 from, Vector3 to)
    {
        RoomArea start = RoomArea.Find(from);
        RoomArea goal = RoomArea.Find(to);
        if (start == null || goal == null || start == goal)
        {
            return to;
        }

        Doorway door = FirstDoorwayOnPath(start, goal);
        if (door == null)
        {
            return to;
        }

        Vector3 doorPoint = door.transform.position;
        doorPoint.y = from.y;

        Vector3 toDoor = doorPoint - from;
        toDoor.y = 0f;
        if (toDoor.magnitude > PassThroughDistance)
        {
            return doorPoint;
        }

        Vector3 intoNext = door.Other(start).transform.position - doorPoint;
        intoNext.y = 0f;
        return doorPoint + intoNext.normalized * StepIntoRoomDistance;
    }

    private static Doorway FirstDoorwayOnPath(RoomArea start, RoomArea goal)
    {
        Dictionary<RoomArea, Doorway> cameThrough = new Dictionary<RoomArea, Doorway>();
        Dictionary<RoomArea, RoomArea> cameFrom = new Dictionary<RoomArea, RoomArea>();
        Queue<RoomArea> queue = new Queue<RoomArea>();
        cameFrom[start] = null;
        queue.Enqueue(start);

        while (queue.Count > 0)
        {
            RoomArea current = queue.Dequeue();
            if (current == goal)
            {
                break;
            }

            foreach (Doorway door in Doorway.All)
            {
                if (!door.Connects(current))
                {
                    continue;
                }

                RoomArea next = door.Other(current);
                if (next == null || cameFrom.ContainsKey(next))
                {
                    continue;
                }

                cameFrom[next] = current;
                cameThrough[next] = door;
                queue.Enqueue(next);
            }
        }

        if (!cameFrom.ContainsKey(goal))
        {
            return null;
        }

        RoomArea step = goal;
        while (cameFrom[step] != start)
        {
            step = cameFrom[step];
        }

        return cameThrough[step];
    }
}
