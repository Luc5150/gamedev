using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

public class ShipPartPickup : NetworkBehaviour
{
    private const ulong NoCarrier = ulong.MaxValue;

    private static readonly List<ShipPartPickup> all = new List<ShipPartPickup>();

    [SerializeField] private float pickupRadius = 1.5f;
    [SerializeField] private float pickupHeight = 2f;
    [SerializeField] private float spinSpeed = 90f;
    [SerializeField] private float bobHeight = 0.2f;
    [SerializeField] private float bobSpeed = 2f;
    [SerializeField] private Transform visual;
    [SerializeField] private float carriedScale = 0.5f;
    [SerializeField] private Vector3 carryOffset = new Vector3(0f, 0.3f, 1f);

    private readonly NetworkVariable<Vector3> restPosition = new NetworkVariable<Vector3>(Vector3.zero);
    private readonly NetworkVariable<ulong> carrierId = new NetworkVariable<ulong>(NoCarrier);

    private Vector3 visualStartPosition;
    private Vector3 visualStartScale;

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
        transform.position = holder.position + holder.rotation * carryOffset;
    }

    private void ServerUpdate()
    {
        if (carrierId.Value != NoCarrier)
        {
            PlayerMotor carrier = Carrier;
            if (carrier == null || carrier.IsDown)
            {
                Drop(carrier != null ? carrier.transform.position : transform.position);
            }

            return;
        }

        foreach (PlayerNetwork player in PlayerNetwork.All)
        {
            PlayerMotor motor = player.Motor;
            if (motor == null || motor.IsDown || motor.IsGhost)
            {
                continue;
            }

            Vector3 offset = motor.transform.position - restPosition.Value;
            float heightDifference = Mathf.Abs(offset.y);
            offset.y = 0f;
            if (offset.magnitude <= pickupRadius && heightDifference <= pickupHeight)
            {
                carrierId.Value = player.NetworkObjectId;
                if (MissionState.Instance != null)
                {
                    MissionState.Instance.CollectPart();
                }

                return;
            }
        }
    }

    public bool IsCarried => carrierId.Value != NoCarrier;

    public void GiveTo(PlayerNetwork player)
    {
        if (!IsServer || IsCarried || player == null || player.Motor == null || player.Motor.IsDown || player.Motor.IsGhost)
        {
            return;
        }

        carrierId.Value = player.NetworkObjectId;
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
