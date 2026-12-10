using System;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

public class PlayerHealth : NetworkBehaviour
{
    private static readonly List<PlayerHealth> all = new List<PlayerHealth>();

    [SerializeField] private int maxHits = 5;
    [SerializeField] private float invincibleTime = 1f;
    [SerializeField] private Transform bodyVisual;

    private readonly NetworkVariable<int> hitsLeft = new NetworkVariable<int>(5);
    private readonly NetworkVariable<bool> ghost = new NetworkVariable<bool>(false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
    private float invincibleTimer;
    private PlayerMotor motor;
    private Vector3 bodyStandingPosition;
    private Quaternion bodyStandingRotation;

    public static IReadOnlyList<PlayerHealth> All => all;
    public int MaxHits => maxHits;
    public int HitsLeft => hitsLeft.Value;
    public bool IsDown => hitsLeft.Value <= 0;
    public bool IsInvincible => invincibleTimer > 0f;
    public bool IsGhost => ghost.Value;

    public void SetGhost(bool value)
    {
        if (IsOwner && IsSpawned)
        {
            ghost.Value = value;
        }
    }

    public event Action Changed;
    public event Action Damaged;
    public event Action Downed;
    public event Action Revived;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetList()
    {
        all.Clear();
    }

    private void Awake()
    {
        motor = GetComponent<PlayerMotor>();
        if (bodyVisual != null)
        {
            bodyStandingPosition = bodyVisual.localPosition;
            bodyStandingRotation = bodyVisual.localRotation;
        }
    }

    public override void OnNetworkSpawn()
    {
        if (!all.Contains(this))
        {
            all.Add(this);
        }

        hitsLeft.OnValueChanged += OnHitsChanged;

        if (IsServer)
        {
            hitsLeft.Value = maxHits;
        }

        ShowDowned(IsDown);
        Changed?.Invoke();
    }

    public override void OnNetworkDespawn()
    {
        hitsLeft.OnValueChanged -= OnHitsChanged;
        all.Remove(this);
    }

    private void Update()
    {
        if (invincibleTimer > 0f)
        {
            invincibleTimer -= Time.deltaTime;
        }
    }

    public bool TakeHit(int amount)
    {
        if (!IsServer || !IsSpawned || IsDown || IsGhost || IsInvincible || amount <= 0)
        {
            return false;
        }

        invincibleTimer = invincibleTime;
        hitsLeft.Value = Mathf.Max(0, hitsLeft.Value - amount);
        return true;
    }

    public void Kill()
    {
        if (!IsServer || IsDown || IsGhost)
        {
            return;
        }

        hitsLeft.Value = 0;
    }

    public void ReviveFull()
    {
        if (!IsServer || !IsSpawned)
        {
            return;
        }

        invincibleTimer = invincibleTime;
        hitsLeft.Value = maxHits;
    }

    public void ReviveFromDown()
    {
        if (!IsServer || !IsSpawned || !IsDown)
        {
            return;
        }

        invincibleTimer = invincibleTime * 2f;
        hitsLeft.Value = Mathf.Max(1, Mathf.CeilToInt(maxHits * 0.5f));
    }

    private void OnHitsChanged(int previous, int current)
    {
        if (current < previous)
        {
            Damaged?.Invoke();
        }

        if (current <= 0 && previous > 0)
        {
            ShowDowned(true);
            Debug.Log(name + " is down.");
            Downed?.Invoke();

            if (IsServer && MissionState.Instance != null)
            {
                MissionState.Instance.ReportPlayerDown();
            }
        }
        else if (current > 0 && previous <= 0)
        {
            ShowDowned(false);
            Revived?.Invoke();
        }

        Changed?.Invoke();
    }

    private void ShowDowned(bool down)
    {
        if (motor != null)
        {
            motor.Frozen = down;
        }

        if (bodyVisual == null)
        {
            return;
        }

        if (down)
        {
            bodyVisual.localPosition = new Vector3(bodyStandingPosition.x, 0.45f, bodyStandingPosition.z);
            bodyVisual.localRotation = Quaternion.Euler(90f, 0f, 0f);
        }
        else
        {
            bodyVisual.localPosition = bodyStandingPosition;
            bodyVisual.localRotation = bodyStandingRotation;
        }
    }
}
