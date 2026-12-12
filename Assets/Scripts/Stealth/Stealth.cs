using System.Collections.Generic;
using UnityEngine;

public static class Stealth
{
    public struct Noise
    {
        public Vector3 Position;
        public float Radius;
        public float Time;
    }

    private const float NoiseLifetime = 1.5f;
    private const float BaseSight = 15f;
    private const float LampSight = 26f;
    private const float LitAreaBonus = 6f;

    private static readonly List<Noise> noises = new List<Noise>();
    private static readonly List<Vector3> distractions = new List<Vector3>();
    private static readonly List<Vector4> brightSpots = new List<Vector4>();
    private static readonly List<Transform> movingLights = new List<Transform>();
    private static readonly List<float> distractionTimes = new List<float>();

    public static float DeepPerception = 1.45f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        noises.Clear();
        distractions.Clear();
        distractionTimes.Clear();
        brightSpots.Clear();
        movingLights.Clear();
    }

    public static void AddBrightSpot(Vector3 position, float radius)
    {
        brightSpots.Add(new Vector4(position.x, position.y, position.z, radius));
    }

    public static void ClearBrightSpots()
    {
        brightSpots.Clear();
    }

    public static void AddMovingLight(Transform light)
    {
        if (light != null && !movingLights.Contains(light))
        {
            movingLights.Add(light);
        }
    }

    public static bool InBrightLight(Vector3 position)
    {
        foreach (Vector4 spot in brightSpots)
        {
            float dx = spot.x - position.x;
            float dy = spot.y - position.y;
            float dz = spot.z - position.z;
            if (dx * dx + dy * dy + dz * dz <= spot.w * spot.w)
            {
                return true;
            }
        }

        for (int i = movingLights.Count - 1; i >= 0; i--)
        {
            if (movingLights[i] == null)
            {
                movingLights.RemoveAt(i);
                continue;
            }

            Light lit = movingLights[i].GetComponent<Light>();
            if (!movingLights[i].gameObject.activeInHierarchy || lit != null && !lit.enabled)
            {
                continue;
            }

            if ((movingLights[i].position - position).sqrMagnitude <= 49f)
            {
                return true;
            }
        }

        return false;
    }

    public static event System.Action<Vector3, float> NoiseMade;

    public static void MakeNoise(Vector3 position, float radius)
    {
        if (!Net.IsServer || radius <= 0.1f)
        {
            return;
        }

        NoiseMade?.Invoke(position, radius);

        float now = UnityEngine.Time.time;
        for (int i = noises.Count - 1; i >= 0; i--)
        {
            if (now - noises[i].Time > NoiseLifetime)
            {
                noises.RemoveAt(i);
            }
        }

        if (noises.Count > 64)
        {
            noises.RemoveAt(0);
        }

        noises.Add(new Noise { Position = position, Radius = radius, Time = now });
    }

    public static void Distract(Vector3 position)
    {
        if (!Net.IsServer)
        {
            return;
        }

        distractions.Add(position);
        distractionTimes.Add(UnityEngine.Time.time);
        if (distractions.Count > 8)
        {
            distractions.RemoveAt(0);
            distractionTimes.RemoveAt(0);
        }
    }

    public static bool TryGetDistraction(Vector3 listener, float range, out Vector3 point)
    {
        point = Vector3.zero;
        float now = UnityEngine.Time.time;
        for (int i = distractions.Count - 1; i >= 0; i--)
        {
            if (now - distractionTimes[i] > 0.4f)
            {
                distractions.RemoveAt(i);
                distractionTimes.RemoveAt(i);
                continue;
            }

            if ((distractions[i] - listener).sqrMagnitude <= range * range)
            {
                point = distractions[i];
                return true;
            }
        }

        return false;
    }

    public static bool TryHear(Vector3 listener, float hearing, float since, out Vector3 point, out float strength)
    {
        point = Vector3.zero;
        strength = 0f;
        float now = UnityEngine.Time.time;
        bool found = false;
        foreach (Noise noise in noises)
        {
            if (now - noise.Time > since)
            {
                continue;
            }

            float reach = noise.Radius * hearing;
            float distance = Vector3.Distance(listener, noise.Position);
            if (distance > reach)
            {
                continue;
            }

            float loudness = 1f - distance / reach;
            if (loudness > strength)
            {
                strength = loudness;
                point = noise.Position;
                found = true;
            }
        }

        return found;
    }

    public static float Perception(Vector3 enemyPosition)
    {
        FacilityGenerator generator = FacilityGenerator.Instance;
        bool deep = generator != null && generator.Layout != null && generator.Layout.IsDeep(enemyPosition);
        float value = (deep ? DeepPerception : 1f) * (1f + 0.08f * (FacilityGenerator.CurrentLevel - 1));
        if (MissionState.Instance != null && MissionState.Instance.PartCollected)
        {
            value *= 1.15f;
        }

        return value;
    }

    public static float SightRange(PlayerMotor player)
    {
        PlayerGear gear = player.Gear;
        float range = gear != null && gear.LampOn ? LampSight : BaseSight;
        if (player.Velocity.sqrMagnitude > 64f)
        {
            range += 3f;
        }

        if (InBrightLight(player.transform.position))
        {
            range += LitAreaBonus;
        }

        return range;
    }

    public static Vector3 Chest(PlayerMotor player)
    {
        return player.transform.position + Vector3.up * 1.3f;
    }

    public static bool Visible(PlayerMotor player)
    {
        return player != null && player.isActiveAndEnabled && !player.IsGhost && !player.IsDown && !player.Tethered && (TeamTrain.Current == null || !TeamTrain.Current.InHidingCrate(player.transform.position));
    }

    public static bool CanSee(Vector3 eye, Vector3 forward, float halfAngle, PlayerMotor player, float perception, Transform self)
    {
        if (!Visible(player))
        {
            return false;
        }

        Vector3 target = Chest(player);
        Vector3 toTarget = target - eye;
        float distance = toTarget.magnitude;
        float range = SightRange(player) * perception;
        if (distance > range || distance < 0.01f)
        {
            return false;
        }

        if (distance > 3f)
        {
            Vector3 flat = new Vector3(toTarget.x, 0f, toTarget.z);
            Vector3 flatForward = new Vector3(forward.x, 0f, forward.z);
            if (flat.sqrMagnitude > 0.01f && flatForward.sqrMagnitude > 0.01f && Vector3.Angle(flatForward, flat) > halfAngle)
            {
                return false;
            }
        }

        return ClearLine(eye, target, self, player.transform);
    }

    public static bool ClearLine(Vector3 from, Vector3 to, Transform self, Transform other)
    {
        Vector3 direction = to - from;
        float distance = direction.magnitude;
        if (distance < 0.01f)
        {
            return true;
        }

        RaycastHit[] hits = Physics.RaycastAll(from, direction / distance, distance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        foreach (RaycastHit hit in hits)
        {
            Transform hitTransform = hit.collider.transform;
            if ((self != null && hitTransform.IsChildOf(self)) || (other != null && hitTransform.IsChildOf(other)))
            {
                continue;
            }

            if (hit.collider.GetComponentInParent<PlayerMotor>() != null || hit.collider.GetComponentInParent<EnemyHealth>() != null || hit.collider.attachedRigidbody != null && !hit.collider.attachedRigidbody.isKinematic)
            {
                continue;
            }

            if (hit.collider.GetComponentInParent<LootItem>() != null)
            {
                continue;
            }

            return false;
        }

        return true;
    }

    public static PlayerMotor MostIsolated()
    {
        PlayerMotor best = null;
        float bestGap = -1f;
        foreach (PlayerMotor player in PlayerMotor.All)
        {
            if (!Visible(player))
            {
                continue;
            }

            float nearest = 999f;
            foreach (PlayerMotor other in PlayerMotor.All)
            {
                if (other != player && Visible(other))
                {
                    nearest = Mathf.Min(nearest, Vector3.Distance(other.transform.position, player.transform.position));
                }
            }

            if (nearest > bestGap)
            {
                bestGap = nearest;
                best = player;
            }
        }

        return best;
    }
}
