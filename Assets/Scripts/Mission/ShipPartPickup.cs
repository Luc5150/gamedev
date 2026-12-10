using System.Collections.Generic;
using UnityEngine;

public class ShipPartPickup : MonoBehaviour
{
    private static readonly List<ShipPartPickup> all = new List<ShipPartPickup>();

    [SerializeField] private float pickupRadius = 1.5f;
    [SerializeField] private float pickupHeight = 2f;
    [SerializeField] private float spinSpeed = 90f;
    [SerializeField] private float bobHeight = 0.2f;
    [SerializeField] private float bobSpeed = 2f;
    [SerializeField] private Transform visual;
    [SerializeField] private float carriedScale = 0.5f;
    [SerializeField] private Vector3 carryOffset = new Vector3(0f, 0.3f, 1f);

    private Vector3 visualStartPosition;
    private Vector3 visualStartScale;
    private PlayerMotor carrier;
    private bool isCarried;

    public static IReadOnlyList<ShipPartPickup> All => all;
    public PlayerMotor Carrier => isCarried ? carrier : null;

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

    private void OnEnable()
    {
        if (!all.Contains(this))
        {
            all.Add(this);
        }
    }

    private void OnDisable()
    {
        all.Remove(this);
    }

    private void Update()
    {
        visual.Rotate(0f, spinSpeed * Time.deltaTime, 0f, Space.World);

        if (isCarried)
        {
            if (carrier == null)
            {
                Drop();
            }

            return;
        }

        visual.localPosition = visualStartPosition + Vector3.up * Mathf.Sin(Time.time * bobSpeed) * bobHeight;

        foreach (PlayerMotor player in PlayerMotor.All)
        {
            Vector3 offset = player.transform.position - transform.position;
            float heightDifference = Mathf.Abs(offset.y);
            offset.y = 0f;
            if (offset.magnitude <= pickupRadius && heightDifference <= pickupHeight)
            {
                Collect(player);
                return;
            }
        }
    }

    private void LateUpdate()
    {
        if (!isCarried || carrier == null)
        {
            return;
        }

        Transform holder = carrier.transform;
        transform.position = holder.position + holder.rotation * carryOffset;
    }

    public void PlaceAt(Vector3 position)
    {
        isCarried = false;
        carrier = null;
        transform.position = position;
        visual.localPosition = visualStartPosition;
        visual.localScale = visualStartScale;
        gameObject.SetActive(true);
    }

    public void Deliver()
    {
        isCarried = false;
        carrier = null;
        gameObject.SetActive(false);
    }

    private void Collect(PlayerMotor player)
    {
        if (MissionState.Instance != null)
        {
            MissionState.Instance.CollectPart();
        }
        else
        {
            Debug.LogWarning("ShipPartPickup was collected but there is no MissionState in the scene.");
        }

        carrier = player;
        isCarried = true;
        visual.localPosition = Vector3.zero;
        visual.localScale = visualStartScale * carriedScale;
    }

    private void Drop()
    {
        isCarried = false;
        carrier = null;
        Vector3 position = transform.position;
        if (Physics.Raycast(position + Vector3.up * 0.5f, Vector3.down, out RaycastHit hit, 30f, ~0, QueryTriggerInteraction.Ignore))
        {
            position.y = hit.point.y;
        }

        transform.position = position;
        visual.localScale = visualStartScale;
    }
}
