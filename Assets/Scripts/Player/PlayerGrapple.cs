using Unity.Netcode;
using UnityEngine;

public class PlayerGrapple : NetworkBehaviour
{
    [SerializeField] private PlayerInputReader input;
    [SerializeField] private Transform aimOrigin;
    [SerializeField] private float range = 30f;
    [SerializeField] private float cooldown = 0f;
    [SerializeField] private float selfPullSpeed = 24f;
    [SerializeField] private float playerPullSpeed = 16f;
    [SerializeField] private float pullTimeLimit = 1.6f;
    [SerializeField] private float partAimTolerance = 1.2f;
    [SerializeField] private Color ropeColor = new Color(0.2f, 0.9f, 1f);

    private static Material ropeMaterial;

    private readonly NetworkVariable<bool> hasGrapple = new NetworkVariable<bool>(false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
    private PlayerMotor motor;
    private LineRenderer rope;
    private float cooldownTimer;
    private float ropeTimer;
    private Vector3 ropeEnd;
    private Transform ropeFollow;
    private bool ropeIsSelfPull;

    public static PlayerGrapple Local { get; private set; }
    public bool HasGrapple => hasGrapple.Value;
    public float Cooldown01 => cooldown > 0f ? Mathf.Clamp01(cooldownTimer / cooldown) : 0f;

    private void Awake()
    {
        motor = GetComponent<PlayerMotor>();
        if (input == null)
        {
            input = GetComponent<PlayerInputReader>();
        }

        if (aimOrigin == null)
        {
            Transform cameraRoot = transform.Find("CameraRoot");
            aimOrigin = cameraRoot != null ? cameraRoot : transform;
        }
    }

    public override void OnNetworkSpawn()
    {
        if (IsOwner)
        {
            Local = this;
        }
    }

    public override void OnNetworkDespawn()
    {
        if (Local == this)
        {
            Local = null;
        }
    }

    public void Give()
    {
        if (IsOwner && !hasGrapple.Value)
        {
            hasGrapple.Value = true;
        }
    }

    private void Update()
    {
        UpdateRope();

        if (!IsSpawned || !IsOwner)
        {
            return;
        }

        if (cooldownTimer > 0f)
        {
            cooldownTimer -= Time.deltaTime;
        }

        if (!hasGrapple.Value || input == null || !input.enabled || motor == null || motor.IsDown || motor.Frozen)
        {
            return;
        }

        if (input.Current.Grapple && cooldownTimer <= 0f)
        {
            Fire();
        }
    }

    private void Fire()
    {
        Vector3 origin = aimOrigin.position;
        Vector3 direction = aimOrigin.forward;

        ShipPartPickup part = FindAimedPart(origin, direction, out float partDistance);
        bool hitSomething = TryRaycast(origin, direction, out RaycastHit hit);
        if (part != null && (!hitSomething || partDistance <= hit.distance + 0.5f))
        {
            cooldownTimer = cooldown;
            Vector3 partPoint = part.transform.position + Vector3.up;
            ShowRope(partPoint, null, 0.35f);
            RopeRpc(partPoint, 0.35f);
            GrabPartRpc(part.NetworkObjectId);
            return;
        }

        if (!hitSomething)
        {
            ShowRope(origin + direction * range, null, 0.2f);
            RopeRpc(origin + direction * range, 0.2f);
            cooldownTimer = cooldown;
            return;
        }

        cooldownTimer = cooldown;
        PlayerGrapple other = hit.collider.GetComponentInParent<PlayerGrapple>();
        if (other != null && other != this)
        {
            ShowRope(hit.point, other.transform, 0.6f);
            RopeRpc(hit.point, 0.6f);
            other.PulledTowardsRpc(transform.position + transform.forward * 1.5f);
            return;
        }

        Vector3 target = hit.point + hit.normal * 0.6f - Vector3.up * 0.9f;
        motor.PullTowards(target, selfPullSpeed, pullTimeLimit);
        ShowRope(hit.point, null, pullTimeLimit);
        ropeIsSelfPull = true;
        RopeRpc(hit.point, pullTimeLimit);
    }

    private bool TryRaycast(Vector3 origin, Vector3 direction, out RaycastHit best)
    {
        best = default;
        float bestDistance = float.MaxValue;
        foreach (RaycastHit hit in Physics.RaycastAll(origin, direction, range, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            if (hit.collider.transform.IsChildOf(transform) || hit.distance >= bestDistance)
            {
                continue;
            }

            bestDistance = hit.distance;
            best = hit;
        }

        return bestDistance < float.MaxValue;
    }

    private ShipPartPickup FindAimedPart(Vector3 origin, Vector3 direction, out float distanceAlongAim)
    {
        distanceAlongAim = 0f;
        ShipPartPickup found = null;
        float bestMiss = partAimTolerance;
        foreach (ShipPartPickup part in ShipPartPickup.All)
        {
            if (part.IsCarried)
            {
                continue;
            }

            Vector3 toPart = part.transform.position + Vector3.up - origin;
            float along = Vector3.Dot(toPart, direction);
            if (along <= 0f || along > range)
            {
                continue;
            }

            float miss = (toPart - direction * along).magnitude;
            if (miss < bestMiss)
            {
                bestMiss = miss;
                found = part;
                distanceAlongAim = along;
            }
        }

        return found;
    }

    [Rpc(SendTo.Server)]
    private void GrabPartRpc(ulong partId)
    {
        ShipPartPickup part = Net.FindSpawned<ShipPartPickup>(partId);
        PlayerNetwork player = GetComponent<PlayerNetwork>();
        if (part == null || player == null || motor.IsDown)
        {
            return;
        }

        if ((part.transform.position - transform.position).magnitude > range + 3f)
        {
            return;
        }

        part.GiveTo(player);
    }

    [Rpc(SendTo.Owner, InvokePermission = RpcInvokePermission.Everyone)]
    private void PulledTowardsRpc(Vector3 point)
    {
        if (motor == null || (point - transform.position).magnitude > range + 5f)
        {
            return;
        }

        motor.PullTowards(point, playerPullSpeed, pullTimeLimit);
    }

    [Rpc(SendTo.NotOwner)]
    private void RopeRpc(Vector3 end, float duration)
    {
        ShowRope(end, null, duration);
    }

    private void ShowRope(Vector3 end, Transform follow, float duration)
    {
        if (rope == null)
        {
            CreateRope();
        }

        GameSounds.PlayAt(GameSounds.GrappleFire, transform.position + Vector3.up * 1.5f, 0.6f, 0.9f);
        if (duration > 0.2f)
        {
            GameSounds.PlayAt(GameSounds.GrappleHook, end, 0.8f, 1f);
        }

        ropeEnd = end;
        ropeFollow = follow;
        ropeTimer = duration;
        ropeIsSelfPull = false;
        rope.enabled = true;
    }

    private void UpdateRope()
    {
        if (rope == null || !rope.enabled)
        {
            return;
        }

        ropeTimer -= Time.deltaTime;
        bool pullEnded = ropeIsSelfPull && motor != null && !motor.IsBeingPulled;
        if (ropeTimer <= 0f || pullEnded)
        {
            rope.enabled = false;
            return;
        }

        Vector3 end = ropeFollow != null ? ropeFollow.position + Vector3.up : ropeEnd;
        rope.SetPosition(0, transform.position + Vector3.up * 1.3f + transform.right * 0.3f);
        rope.SetPosition(1, end);
    }

    private void CreateRope()
    {
        GameObject ropeObject = new GameObject("GrappleRope");
        ropeObject.transform.SetParent(transform, false);
        rope = ropeObject.AddComponent<LineRenderer>();
        rope.positionCount = 2;
        rope.useWorldSpace = true;
        rope.startWidth = 0.06f;
        rope.endWidth = 0.06f;
        rope.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        if (ropeMaterial == null)
        {
            GameObject temporary = GameObject.CreatePrimitive(PrimitiveType.Cube);
            ropeMaterial = new Material(temporary.GetComponent<Renderer>().sharedMaterial);
            Destroy(temporary);
            ropeMaterial.name = "GrappleRopeCyan";
            ropeMaterial.color = ropeColor;
        }

        rope.sharedMaterial = ropeMaterial;
        rope.enabled = false;
    }
}
