using System.Collections.Generic;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEngine;
using UnityEngine.InputSystem;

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

    public static Color ColorFor(int index)
    {
        return PlayerColors[Mathf.Abs(index) % PlayerColors.Length];
    }

    [SerializeField] private Behaviour[] localOnlyParts;

    private const float FallLimit = -30f;

    private readonly NetworkVariable<int> playerIndex = new NetworkVariable<int>(-1);
    private readonly NetworkVariable<bool> sliding = new NetworkVariable<bool>(false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
    private readonly NetworkVariable<bool> crouching = new NetworkVariable<bool>(false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
    private readonly NetworkVariable<bool> onFoot = new NetworkVariable<bool>(false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
    private readonly NetworkVariable<Vector4> parkedMech = new NetworkVariable<Vector4>(Vector4.zero, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
    private PlayerMotor motor;
    private NetworkTransform networkTransform;
    private Renderer bodyRenderer;

    public static PlayerNetwork Local { get; private set; }
    public static IReadOnlyList<PlayerNetwork> All => all;
    public int PlayerIndex => Mathf.Max(0, playerIndex.Value);
    public PlayerMotor Motor => motor;
    public bool SlidingSynced => sliding.Value;
    public bool CrouchingSynced => crouching.Value;
    public bool OnFootSynced => onFoot.Value;
    public Vector4 ParkedMechSynced => parkedMech.Value;

    public void SetOnFoot(bool value, Vector4 parked)
    {
        if (!IsOwner || !IsSpawned)
        {
            return;
        }

        parkedMech.Value = parked;
        onFoot.Value = value;
    }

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
        Transform body = transform.Find("Mech/Body");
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

    public void ToggleFreeCam()
    {
        PlayerHealth health = GetComponent<PlayerHealth>();
        if (IsOwner && health != null)
        {
            health.SetGhost(!health.IsGhost);
        }
    }

    private void OnGUI()
    {
        if (!IsSpawned || !IsOwner || motor == null || !motor.IsGhost)
        {
            return;
        }

        float scale = Mathf.Max(1f, Screen.height / 720f);
        GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
        float width = Screen.width / scale;
        GUI.Label(new Rect(width * 0.5f - 200f, 40f, 400f, 30f), "FREE CAM (N to exit)  WASD fly, Space up, Ctrl down, Shift fast");
    }

    private void Update()
    {
        if (!IsSpawned || !IsOwner)
        {
            return;
        }

        if (Keyboard.current != null && Keyboard.current.nKey.wasPressedThisFrame)
        {
            ToggleFreeCam();
        }

        if (transform.position.y < FallLimit && (motor == null || !motor.IsGhost))
        {
            MoveToSpawn();
        }

        if (motor != null && sliding.Value != motor.IsSliding)
        {
            sliding.Value = motor.IsSliding;
        }

        if (motor != null && crouching.Value != motor.IsCrouching)
        {
            crouching.Value = motor.IsCrouching;
        }
    }

    public override void OnNetworkDespawn()
    {
        playerIndex.OnValueChanged -= OnIndexChanged;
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

    public void TeleportOwner(Vector3 position)
    {
        if (!IsOwner)
        {
            return;
        }

        motor.Teleport(position, transform.eulerAngles.y);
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
