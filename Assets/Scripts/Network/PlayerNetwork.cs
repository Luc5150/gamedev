using System.Collections.Generic;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEngine;

public class PlayerNetwork : NetworkBehaviour
{
    private static readonly List<PlayerNetwork> all = new List<PlayerNetwork>();
    private static readonly Color[] PlayerColors =
    {
        new Color(0.25f, 0.5f, 1f),
        new Color(1f, 0.55f, 0.15f),
        new Color(0.3f, 0.85f, 0.35f),
        new Color(0.7f, 0.35f, 0.95f),
        new Color(1f, 0.9f, 0.2f),
        new Color(1f, 0.45f, 0.7f)
    };

    [SerializeField] private Behaviour[] localOnlyParts;

    private const float FallLimit = -30f;

    private readonly NetworkVariable<int> playerIndex = new NetworkVariable<int>(-1);
    private readonly NetworkVariable<bool> sliding = new NetworkVariable<bool>(false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
    private PlayerMotor motor;
    private NetworkTransform networkTransform;
    private Renderer bodyRenderer;

    public static PlayerNetwork Local { get; private set; }
    public static IReadOnlyList<PlayerNetwork> All => all;
    public int PlayerIndex => Mathf.Max(0, playerIndex.Value);
    public PlayerMotor Motor => motor;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        all.Clear();
        Local = null;
    }

    private void Awake()
    {
        motor = GetComponent<PlayerMotor>();
        networkTransform = GetComponent<NetworkTransform>();
        Transform body = transform.Find("Body");
        bodyRenderer = body != null ? body.GetComponent<Renderer>() : null;
    }

    public override void OnNetworkSpawn()
    {
        if (!all.Contains(this))
        {
            all.Add(this);
        }

        if (IsServer)
        {
            playerIndex.Value = NextFreeIndex();
        }

        playerIndex.OnValueChanged += OnIndexChanged;
        sliding.OnValueChanged += OnSlidingChanged;
        RefreshName();

        bool mine = IsOwner;
        motor.SetLocallyControlled(mine);
        foreach (Behaviour part in localOnlyParts)
        {
            if (part != null)
            {
                part.enabled = mine;
            }
        }

        if (mine)
        {
            Local = this;
            Pose spot = CurrentSpawnSpot();
            motor.Teleport(spot.position, spot.rotation.eulerAngles.y);
        }
    }

    private void Update()
    {
        if (!IsSpawned || !IsOwner)
        {
            return;
        }

        if (transform.position.y < FallLimit)
        {
            MoveToSpawn();
        }

        if (motor != null && sliding.Value != motor.IsSliding)
        {
            sliding.Value = motor.IsSliding;
        }
    }

    public override void OnNetworkDespawn()
    {
        playerIndex.OnValueChanged -= OnIndexChanged;
        sliding.OnValueChanged -= OnSlidingChanged;
        all.Remove(this);
        if (Local == this)
        {
            Local = null;
        }
    }

    public static int NextFreeIndex()
    {
        for (int index = 0; index < 64; index++)
        {
            bool taken = false;
            foreach (PlayerNetwork player in all)
            {
                if (player.playerIndex.Value == index)
                {
                    taken = true;
                    break;
                }
            }

            if (!taken)
            {
                return index;
            }
        }

        return all.Count;
    }

    public void MoveToSpawn()
    {
        if (!IsOwner)
        {
            return;
        }

        Pose spot = CurrentSpawnSpot();
        motor.Teleport(spot.position, spot.rotation.eulerAngles.y);
        if (networkTransform != null && networkTransform.IsSpawned && networkTransform.CanCommitToTransform)
        {
            networkTransform.Teleport(transform.position, transform.rotation, transform.localScale);
        }
    }

    private Pose CurrentSpawnSpot()
    {
        bool inRun = RunDirector.Instance != null && RunDirector.Instance.RunInProgress;
        if (inRun && FacilityGenerator.Instance != null && FacilityGenerator.Instance.HasGenerated)
        {
            return FacilityGenerator.StartSpot(PlayerIndex);
        }

        return ShipHub.SpotFor(PlayerIndex);
    }

    private void OnSlidingChanged(bool previous, bool current)
    {
        Transform body = bodyRenderer != null ? bodyRenderer.transform : null;
        if (body == null || motor == null || motor.IsDown || IsOwner)
        {
            return;
        }

        body.localPosition = current ? new Vector3(0f, 0.55f, -0.2f) : new Vector3(0f, 1f, 0f);
        body.localRotation = current ? Quaternion.Euler(-65f, 0f, 0f) : Quaternion.identity;
    }

    private void OnIndexChanged(int previous, int current)
    {
        RefreshName();
    }

    private void RefreshName()
    {
        gameObject.name = "Player_" + (PlayerIndex + 1) + (IsOwner ? "_You" : string.Empty);
        if (bodyRenderer != null)
        {
            bodyRenderer.material.color = PlayerColors[PlayerIndex % PlayerColors.Length];
        }
    }
}
