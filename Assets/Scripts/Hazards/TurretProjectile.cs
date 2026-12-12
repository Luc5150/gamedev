using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

public class TurretProjectile : MonoBehaviour
{
    private const float Radius = 0.15f;
    private static readonly Dictionary<ulong, int> lastVolleyDamaged = new Dictionary<ulong, int>();

    private Vector3 velocity;
    private Transform owner;
    private int damage;
    private float lifeTimer;
    private int volleyKey = -1;

    public static void Launch(Vector3 position, Vector3 velocity, Transform owner, int damage, Material material)
    {
        Launch(position, velocity, owner, damage, material, -1);
    }

    public static void Launch(Vector3 position, Vector3 velocity, Transform owner, int damage, Material material, int volleyKey)
    {
        GameObject shell = new GameObject("Rivet");
        shell.transform.position = position;
        shell.transform.rotation = Quaternion.LookRotation(velocity.sqrMagnitude > 0.01f ? velocity : Vector3.forward);
        Material steel = RuntimeMaterials.Lit(new Color(0.62f, 0.63f, 0.66f), "RivetSteel");
        Material capMetal = RuntimeMaterials.Lit(new Color(0.42f, 0.43f, 0.46f), "RivetCap");
        GameObject shaft = Prims.Tube(shell.transform, "Shaft", new Vector3(0f, 0f, 0.05f), new Vector3(0.09f, 0.14f, 0.09f), steel);
        shaft.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        GameObject cap = Prims.Tube(shell.transform, "Head", new Vector3(0f, 0f, -0.1f), new Vector3(0.22f, 0.035f, 0.22f), capMetal);
        cap.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        foreach (Collider part in shell.GetComponentsInChildren<Collider>())
        {
            Destroy(part);
        }

        foreach (Renderer part in shell.GetComponentsInChildren<Renderer>())
        {
            part.renderingLayerMask = uint.MaxValue;
        }

        TrailRenderer trail = shell.AddComponent<TrailRenderer>();
        trail.time = 0.06f;
        trail.startWidth = 0.05f;
        trail.endWidth = 0f;
        trail.sharedMaterial = steel;
        trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        TurretProjectile projectile = shell.AddComponent<TurretProjectile>();
        projectile.velocity = velocity;
        projectile.owner = owner;
        projectile.damage = damage;
        projectile.lifeTimer = 4f;
        projectile.volleyKey = volleyKey;
    }

    private void Update()
    {
        lifeTimer -= Time.deltaTime;
        if (lifeTimer <= 0f)
        {
            Destroy(gameObject);
            return;
        }

        Vector3 step = velocity * Time.deltaTime;
        if (step.sqrMagnitude < 0.000001f)
        {
            return;
        }

        RaycastHit[] hits = Physics.SphereCastAll(transform.position, Radius, step.normalized, step.magnitude, ~0, QueryTriggerInteraction.Ignore);
        RaycastHit? nearest = null;
        foreach (RaycastHit hit in hits)
        {
            if (owner != null && hit.collider.transform.IsChildOf(owner))
            {
                continue;
            }

            if (nearest == null || hit.distance < nearest.Value.distance)
            {
                nearest = hit;
            }
        }

        if (nearest != null)
        {
            if (Net.IsServer && damage > 0)
            {
                ServerImpact(nearest.Value);
            }

            Collider struck = nearest.Value.collider;
            if (struck.GetComponentInParent<PlayerHealth>() == null && struck.GetComponentInParent<EnemyHealth>() == null)
            {
                transform.position = nearest.Value.point - step.normalized * 0.05f;

                enabled = false;
                Destroy(gameObject, 15f);
                return;
            }

            Destroy(gameObject);
            return;
        }

        transform.position += step;
    }

    private void ServerImpact(RaycastHit hit)
    {
        Vector3 direction = velocity.normalized;
        PlayerHealth player = hit.collider.GetComponentInParent<PlayerHealth>();
        if (player != null)
        {
            HitPlayer(player, direction);
            return;
        }

        EnemyHealth enemy = hit.collider.GetComponentInParent<EnemyHealth>();
        if (enemy != null && !enemy.IsDead)
        {
            EnemyChaser chaser = enemy.GetComponent<EnemyChaser>();
            if (chaser != null)
            {
                RivetFlight.LaunchEnemy(chaser, direction, owner);
            }
        }
    }

    private void HitPlayer(PlayerHealth player, Vector3 direction)
    {
        ulong id = player.NetworkObjectId;
        bool alreadyHit = volleyKey >= 0 && lastVolleyDamaged.TryGetValue(id, out int key) && key == volleyKey;
        if (!alreadyHit)
        {
            if (volleyKey >= 0)
            {
                lastVolleyDamaged[id] = volleyKey;
            }

            player.TakeHit(damage);
            Turret turret = owner != null ? owner.GetComponent<Turret>() : null;
            if (turret != null)
            {
                turret.IgnorePlayer(player);
            }
        }

        if (player.IsDown || player.IsGhost)
        {
            return;
        }

        PlayerCarry carry = player.GetComponent<PlayerCarry>();
        if (carry == null || carry.IsTethered)
        {
            return;
        }

        RivetFlight.Launch(carry, direction, owner);
    }
}
