using System;
using UnityEngine;

public class MissionState : MonoBehaviour
{
    public static MissionState Instance { get; private set; }

    public bool PartCollected { get; private set; }

    public event Action PartCollectedChanged;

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
        Debug.Log("Ship part collected. Enemies are now faster!");
        PartCollectedChanged?.Invoke();
    }
}
