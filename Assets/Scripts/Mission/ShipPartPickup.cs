using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

public class ShipPartPickup : NetworkBehaviour
{
    private const ulong NoCarrier = ulong.MaxValue;

    private static readonly List<ShipPartPickup> all = new List<ShipPartPickup>();

    [SerializeField] private float spinSpeed = 90f;
    [SerializeField] private float bobHeight = 0.2f;
    [SerializeField] private float bobSpeed = 2f;
    [SerializeField] private Transform visual;
    [SerializeField] private float carriedScale = 0.5f;

    private readonly NetworkVariable<Vector3> restPosition = new NetworkVariable<Vector3>(Vector3.zero);
    private readonly NetworkVariable<ulong> carrierId = new NetworkVariable<ulong>(NoCarrier);

    private Vector3 visualStartPosition;
    private Vector3 visualStartScale;
    private bool flying;
    private Vector3 flightVelocity;
    private Vector3 flightPosition;

    public static IReadOnlyList<ShipPartPickup> All => all;

    public PlayerMotor Carrier
    {
        get
        {
            if (carrierId.Value == NoCarrier)
            {
                return null;
            }

            PlayerNetwork player = Net.FindSpawned<PlayerNetwork>(carrierId.Value);
            return player != null ? player.Motor : null;
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetList()
    {
        all.Clear();
    }

    private void Awake()
    {
        if (visual == null)
        {
            visual = transform;
        }

        visualStartPosition = visual.localPosition;
        visualStartScale = visual.localScale;
    }

    public override void OnNetworkSpawn()
    {
        if (!all.Contains(this))
        {
            all.Add(this);
        }
    }

    public override void OnNetworkDespawn()
    {
        all.Remove(this);
    }

    private void Update()
    {
        if (!IsSpawned)
        {
            return;
        }

        visual.Rotate(0f, spinSpeed * Time.deltaTime, 0f, Space.World);

        if (IsServer)
        {
            ServerUpdate();
        }

        if (carrierId.Value != NoCarrier)
        {
            visual.localPosition = Vector3.zero;
            visual.localScale = visualStartScale * carriedScale;
            return;
        }

        transform.position = restPosition.Value;
        visual.localScale = visualStartScale;
        visual.localPosition = visualStartPosition + Vector3.up * Mathf.Sin(Time.time * bobSpeed) * bobHeight;
    }

    private void LateUpdate()
    {
        PlayerMotor carrier = Carrier;
        if (carrier == null)
        {
            return;
        }

        Transform holder = carrier.transform;
        PlayerGear gear = carrier.Gear;
        Transform eyes = holder.Find("CameraRoot");
        if (carrier.IsLocallyControlled && eyes != null && (gear == null || !gear.ThirdPerson))
        {
            transform.position = eyes.TransformPoint(new Vector3(0f, -0.55f, 0.85f)) + Vector3.down * 0.2f;
            return;
        }

        transform.position = holder.position + holder.rotation * new Vector3(0f, 0.85f, 0.75f);
    }

    public void ServerThrow(Vector3 origin, Vector3 velocity)
    {
        if (!IsServer)
        {
            return;
        }

        carrierId.Value = NoCarrier;
        flying = true;
        flightPosition = origin;
        flightVelocity = velocity;
        restPosition.Value = origin + Vector3.down;
        if (MissionState.Instance != null)
        {
            MissionState.Instance.DropPart();
        }
    }

    private void StepFlight()
    {
        float deltaTime = Time.deltaTime;
        Vector3 next = flightPosition + flightVelocity * deltaTime;
        flightVelocity += Vector3.down * 20f * deltaTime;
        Vector3 step = next - flightPosition;
        if (Physics.SphereCast(flightPosition, 0.3f, step.normalized, out RaycastHit hit, step.magnitude + 0.05f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) && hit.collider.GetComponentInParent<PlayerMotor>() == null)
        {
            flying = false;
            Vector3 landing = hit.point;
            if (Physics.Raycast(hit.point + Vector3.up * 0.6f, Vector3.down, out RaycastHit ground, 30f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                landing = ground.point;
            }

            Stealth.MakeNoise(landing, 14f);
            PlaceAt(landing);
            return;
        }

        flightPosition = next;
        restPosition.Value = next + Vector3.down;
        if (next.y < CavernLayout.BottomLimit - 20f)
        {
            flying = false;
            PlaceAt(FacilityGenerator.Instance != null ? FacilityGenerator.Instance.RandomPartPoint(next) : next);
        }
    }

    private void ServerUpdate()
    {
        if (flying)
        {
            StepFlight();
            return;
        }

        if (carrierId.Value != NoCarrier)
        {
            PlayerMotor carrier = Carrier;
            if (carrier == null || carrier.IsDown)
            {
                Drop(carrier != null ? carrier.transform.position : transform.position);
            }

            return;
        }
    }

    public bool IsCarried => carrierId.Value != NoCarrier;

    public void GiveTo(PlayerNetwork player)
    {
        if (!IsServer || IsCarried || player == null || player.Motor == null || player.Motor.IsDown || player.Motor.IsGhost)
        {
            return;
        }

        flying = false;
        carrierId.Value = player.NetworkObjectId;
        if (MonsterBudget.Instance != null)
        {
            MonsterBudget.Instance.PartTaken(player.transform.position);
        }

        if (MissionState.Instance != null)
        {
            MissionState.Instance.CollectPart();
        }
    }

    public void PlaceAt(Vector3 position)
    {
        if (!IsServer)
        {
            return;
        }

        flying = false;
        carrierId.Value = NoCarrier;
        restPosition.Value = position;
        transform.position = position;
    }

    public void Deliver()
    {
        if (!IsServer)
        {
            return;
        }

        Vector3 next = FacilityGenerator.Instance != null ? FacilityGenerator.Instance.RandomPartPoint(restPosition.Value) : restPosition.Value;
        PlaceAt(next);
    }

    private void Drop(Vector3 position)
    {
        if (Physics.Raycast(position + Vector3.up * 0.5f, Vector3.down, out RaycastHit hit, 30f, ~0, QueryTriggerInteraction.Ignore))
        {
            position.y = hit.point.y;
        }

        PlaceAt(position);
        if (MissionState.Instance != null)
        {
            MissionState.Instance.DropPart();
        }
    }
}
