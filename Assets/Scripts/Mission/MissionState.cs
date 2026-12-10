using System;
using UnityEngine;

public class MissionState : MonoBehaviour
{
    public static MissionState Instance { get; private set; }

    public bool PartCollected { get; private set; }
    public int PartsDelivered { get; private set; }

    public event Action PartCollectedChanged;
    public event Action PartDelivered;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Debug.LogWarning("There is more than one MissionState in the scene. Removing the extra one.");
            Destroy(this);
            return;
        }

        Instance = this;
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }

    public void CollectPart()
    {
        if (PartCollected)
        {
            return;
        }

        PartCollected = true;
        Debug.Log("Ship part collected. Enemies are now faster! Bring it back to the flag.");
        PartCollectedChanged?.Invoke();
    }

    public bool DeliverPart()
    {
        if (!PartCollected)
        {
            return false;
        }

        PartCollected = false;
        PartsDelivered++;
        Debug.Log("Ship part delivered! Total delivered: " + PartsDelivered + ". Enemies are back to normal speed.");
        PartCollectedChanged?.Invoke();
        PartDelivered?.Invoke();
        return true;
    }
}
