using UnityEngine;

public class TurretProjectile : MonoBehaviour
{
    private const float Radius = 0.2f;

    private Vector3 velocity;
    private Transform owner;
    private int damage;
    private float lifeTimer;

    public static void Launch(Vector3 position, Vector3 velocity, Transform owner, int damage, Material material)
    {
        GameObject shell = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        shell.name = "TurretShot";
        shell.transform.position = position;
        shell.transform.localScale = Vector3.one * Radius * 2f;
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
            PlayerHealth player = nearest.Value.collider.GetComponentInParent<PlayerHealth>();
            if (player != null && damage > 0 && Net.IsServer)
            {
                if (player.TakeHit(damage))
                {
                    MechBody mech = player.GetComponent<MechBody>();
                    if (mech != null)
                    {
                        mech.ServerHitFrom(transform.position - velocity.normalized * 2f, DevSettings.EnemyShove * 0.6f);
                    }
                }
            }

            Destroy(gameObject);
            return;
        }

        transform.position += step;
    }
}
