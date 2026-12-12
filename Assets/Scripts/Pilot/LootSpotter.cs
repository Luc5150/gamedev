using UnityEngine;

public class LootSpotter : MonoBehaviour
{
    private const float CheckInterval = 0.1f;
    private const float Reach = 16f;
    private const float Dwell = 0.3f;
    private const float Cooldown = 6f;

    private static readonly RaycastHit[] hits = new RaycastHit[12];

    private PlayerNetwork player;
    private PlayerHealth health;
    private PlayerGear gear;
    private LootItem candidate;
    private float dwellTimer;
    private float checkTimer;
    private int lastSpotId = -1;
    private float lastSpotTime = -100f;

    private void Awake()
    {
        player = GetComponent<PlayerNetwork>();
        health = GetComponent<PlayerHealth>();
        gear = GetComponent<PlayerGear>();
    }

    private void Update()
    {
        if (player == null || !player.IsOwner || ItemNet.Instance == null)
        {
            return;
        }

        if (health != null && health.IsDown)
        {
            candidate = null;
            return;
        }

        checkTimer -= Time.deltaTime;
        if (checkTimer > 0f)
        {
            return;
        }

        checkTimer = CheckInterval;
        Camera view = gear != null ? gear.ActiveCamera : Camera.main;
        if (view == null)
        {
            return;
        }

        LootItem seen = FindLooked(view.transform);
        if (seen != candidate)
        {
            candidate = seen;
            dwellTimer = 0f;
            return;
        }

        if (candidate == null)
        {
            return;
        }

        dwellTimer += CheckInterval;
        if (dwellTimer < Dwell || LootMarker.IsMarked(candidate))
        {
            return;
        }

        if (candidate.Id == lastSpotId && Time.time - lastSpotTime < Cooldown)
        {
            return;
        }

        lastSpotId = candidate.Id;
        lastSpotTime = Time.time;
        ItemNet.Instance.RequestSpot(candidate.Id);
    }

    private LootItem FindLooked(Transform view)
    {
        Vector3 eye = view.position;
        Vector3 forward = view.forward;
        LootItem best = null;
        float bestScore = 0f;
        foreach (LootItem item in ItemNet.Instance.Items)
        {
            if (item == null || item.IsHeld || item.Stowed || item.InCargo || !item.Def.Loot || item.Shape == null)
            {
                continue;
            }

            Vector3 center = item.Shape.bounds.center;
            Vector3 offset = center - eye;
            float distance = offset.magnitude;
            if (distance > Reach || distance < 0.5f)
            {
                continue;
            }

            float radius = Mathf.Max(0.35f, item.Shape.bounds.extents.magnitude);
            float allowed = Mathf.Max(Mathf.Cos(Mathf.Atan2(radius + 0.5f, distance)), Mathf.Cos(25f * Mathf.Deg2Rad));
            float facing = Vector3.Dot(forward, offset / distance);
            if (facing < allowed)
            {
                continue;
            }

            float score = facing * (1f - distance / Reach * 0.5f);
            if (score > bestScore && InSight(eye, center, distance, item))
            {
                bestScore = score;
                best = item;
            }
        }

        return best;
    }

    private bool InSight(Vector3 eye, Vector3 target, float distance, LootItem item)
    {
        Vector3 direction = (target - eye) / distance;
        int count = Physics.RaycastNonAlloc(eye, direction, hits, distance, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
        {
            Collider hit = hits[i].collider;
            if (hit == null || hit.transform.IsChildOf(transform))
            {
                continue;
            }

            LootItem owner = hit.GetComponentInParent<LootItem>();
            if (owner == item || hits[i].distance > distance - 0.3f)
            {
                continue;
            }

            if (owner != null)
            {
                continue;
            }

            return false;
        }

        return true;
    }
}
