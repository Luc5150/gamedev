using System;
using System.Collections.Generic;
using UnityEngine;

public class PlayerHealth : MonoBehaviour
{
    private static readonly List<PlayerHealth> all = new List<PlayerHealth>();

    [SerializeField] private int maxHits = 5;
    [SerializeField] private float invincibleTime = 1f;

    private float invincibleTimer;

    public static IReadOnlyList<PlayerHealth> All => all;
    public int MaxHits => maxHits;
    public int HitsLeft { get; private set; }
    public bool IsDown => HitsLeft <= 0;
    public bool IsInvincible => invincibleTimer > 0f;

    public event Action Damaged;
    public event Action Downed;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetList()
    {
        all.Clear();
    }

    private void Awake()
    {
        HitsLeft = maxHits;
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
        if (invincibleTimer > 0f)
        {
            invincibleTimer -= Time.deltaTime;
        }
    }

    public bool TakeHit(int amount)
    {
        if (IsDown || IsInvincible || amount <= 0)
        {
            return false;
        }

        HitsLeft = Mathf.Max(0, HitsLeft - amount);
        invincibleTimer = invincibleTime;
        Damaged?.Invoke();

        if (IsDown)
        {
            GoDown();
        }

        return true;
    }

    private void GoDown()
    {
        PlayerMotor motor = GetComponent<PlayerMotor>();
        if (motor != null)
        {
            motor.enabled = false;
        }

        PlayerMelee melee = GetComponent<PlayerMelee>();
        if (melee != null)
        {
            melee.enabled = false;
        }

        Debug.Log(name + " is down.");
        Downed?.Invoke();

        if (MissionState.Instance != null)
        {
            MissionState.Instance.ReportPlayerDown();
        }
        else
        {
            MissionState.ResetGameNow();
        }
    }
}
