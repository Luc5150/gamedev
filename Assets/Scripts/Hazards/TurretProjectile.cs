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
        GameObject shell = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        shell.name = "Rivet";
        shell.transform.position = position;
        shell.transform.rotation = Quaternion.LookRotation(velocity.sqrMagnitude > 0.01f ? velocity : Vector3.forward) * Quaternion.Euler(90f, 0f, 0f);
        shell.transform.localScale = new Vector3(0.12f, 0.3f, 0.12f);
        Destroy(shell.GetComponent<Collider>());
        if (material != null)
        {
            shell.GetComponent<Renderer>().sharedMaterial = material;
        }

        Light glow = shell.AddComponent<Light>();
        glow.type = LightType.Point;
        glow.color = new Color(1f, 0.25f, 0.15f);
        glow.range = 3f;
        glow.intensity = 2f;
        glow.shadows = LightShadows.None;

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
                transform.position = nearest.Value.point - step.normalized * 0.12f;
                Light glow = GetComponent<Light>();
                if (glow != null)
                {
                    glow.intensity = 0.6f;
                    glow.range = 1.2f;
                }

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
        if (enemy != null)
        {
            enemy.TakeDamage(2);
            EnemyChaser chaser = enemy.GetComponent<EnemyChaser>();
            if (chaser != null)
            {
                chaser.Knockback(new Vector3(direction.x, 0.3f, direction.z) * 4f);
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

        Vector3 flat = new Vector3(direction.x, 0f, direction.z);
        if (flat.sqrMagnitude < 0.01f)
        {
            flat = player.transform.forward;
        }

        flat.Normalize();
        Vector3 chest = player.transform.position + Vector3.up * 1.2f;
        RaycastHit[] hits = Physics.RaycastAll(chest, flat, 3.5f, ~0, QueryTriggerInteraction.Ignore);
        RaycastHit? nearest = null;
        foreach (RaycastHit hit in hits)
        {
            if (hit.collider.transform.IsChildOf(player.transform) || (owner != null && hit.collider.transform.IsChildOf(owner)))
            {
                continue;
            }

            if (nearest == null || hit.distance < nearest.Value.distance)
            {
                nearest = hit;
            }
        }

        if (nearest == null)
        {
            MechBody mech = player.GetComponent<MechBody>();
            if (mech != null)
            {
                mech.ServerHitFrom(transform.position - direction * 2f, DevSettings.EnemyShove * 0.6f);
            }

            return;
        }

        RaycastHit pinHit = nearest.Value;
        PlayerCarry friend = pinHit.collider.GetComponentInParent<PlayerCarry>();
        if (friend != null)
        {
            if (friend.IsTethered && friend.TetherKind == PlayerCarry.TetherRivetFriend)
            {
                return;
            }

            Vector3 local = friend.transform.InverseTransformDirection(-flat * 1.1f);
            carry.ServerTether(friend.NetworkObject, new Vector3(local.x, 0f, local.z), PlayerCarry.TetherRivetFriend);
            SynthSounds.PlayAt("thud", chest, 0.8f, 0.7f, 25f);
            return;
        }

        EnemyHealth enemy = pinHit.collider.GetComponentInParent<EnemyHealth>();
        if (enemy != null)
        {
            NetworkObject enemyObject = enemy.GetComponent<NetworkObject>();
            if (enemyObject != null)
            {
                Vector3 local = enemy.transform.InverseTransformDirection(-flat * 1.3f);
                carry.ServerTether(enemyObject, new Vector3(local.x, 0f, local.z), PlayerCarry.TetherRivetEnemy);
                SynthSounds.PlayAt("thud", chest, 0.8f, 0.7f, 25f);
            }

            return;
        }

        Vector3 point = player.transform.position + flat * Mathf.Max(0f, pinHit.distance - 0.55f);
        carry.ServerTetherPoint(point, PlayerCarry.TetherRivetWall);
        SynthSounds.PlayAt("thud", chest, 0.9f, 0.6f, 25f);
    }
}
