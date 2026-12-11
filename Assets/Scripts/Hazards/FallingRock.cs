using UnityEngine;

public class FallingRock : MonoBehaviour
{
    private float delay;
    private float floorY;
    private float velocity;
    private float size;
    private Transform rock;
    private Transform shadow;
    private bool landed;

    public static void Spawn(Transform parent, Vector3 floorPoint, float ceilingY, float rockSize, float waitSeconds)
    {
        GameObject root = new GameObject("FallingRock");
        root.transform.SetParent(parent, false);
        root.transform.position = floorPoint;
        FallingRock falling = root.AddComponent<FallingRock>();
        falling.delay = waitSeconds;
        falling.floorY = floorPoint.y;
        falling.size = rockSize;
        Material shade = RuntimeMaterials.Unlit(new Color(0.05f, 0.04f, 0.04f), "Hazard_RockShadow");
        falling.shadow = Prims.Tube(root.transform, "Shadow", new Vector3(0f, 0.04f, 0f), new Vector3(rockSize * 1.3f, 0.005f, rockSize * 1.3f), shade).transform;
        Material stone = RuntimeMaterials.Lit(new Color(0.36f, 0.34f, 0.33f), "Hazard_Rock");
        GameObject ball = Prims.Ball(root.transform, "Rock", new Vector3(0f, Mathf.Max(3f, ceilingY - floorPoint.y - rockSize * 0.5f), 0f), new Vector3(rockSize, rockSize * 0.8f, rockSize * 0.9f), stone);
        ball.transform.localRotation = Quaternion.Euler(Random.Range(0f, 360f), Random.Range(0f, 360f), 0f);
        falling.rock = ball.transform;
        SynthSounds.PlayAt("crack", floorPoint + Vector3.up * 6f, 0.7f, Random.Range(0.85f, 1.15f), 40f);
    }

    private void Update()
    {
        if (landed)
        {
            return;
        }

        float deltaTime = Time.deltaTime;
        if (delay > 0f)
        {
            delay -= deltaTime;
            float pulse = 1f + Mathf.Sin(Time.time * 18f) * 0.08f;
            shadow.localScale = new Vector3(size * 1.3f * pulse, 0.005f, size * 1.3f * pulse);
            return;
        }

        velocity += 28f * deltaTime;
        Vector3 local = rock.localPosition;
        local.y -= velocity * deltaTime;
        float rest = size * 0.38f;
        if (local.y <= rest)
        {
            local.y = rest;
            landed = true;
            rock.localPosition = local;
            Destroy(shadow.gameObject);
            SphereCollider shape = rock.gameObject.AddComponent<SphereCollider>();
            shape.radius = 0.45f;
            SynthSounds.PlayAt("thud", transform.position + Vector3.up, 1f, Random.Range(0.6f, 0.8f), 45f);
            if (!Net.IsActive || Net.IsServer)
            {
                HazardNet.ServerRockImpact(transform.position, size);
            }

            if (PlayerGear.Local != null && Vector3.Distance(PlayerGear.Local.transform.position, transform.position) < 18f)
            {
                HazardFx.Shake(0.6f, 0.25f);
            }

            return;
        }

        rock.localPosition = local;
    }
}
