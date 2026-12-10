using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

public class MissionState : MonoBehaviour
{
    [SerializeField] private int pointsPerPart = 5;
    [SerializeField] private float resetDelay = 2f;
    [SerializeField] private int scoreToReturnToShip = 1;

    private bool resetting;
    private bool runEnding;

    public static MissionState Instance { get; private set; }

    public bool PartCollected { get; private set; }
    public int PartsDelivered { get; private set; }
    public int Score { get; private set; }
    public int ScoreToFinishRun => scoreToReturnToShip;
    public bool RunGoalReached => Score >= scoreToReturnToShip;

    public event Action PartCollectedChanged;
    public event Action PartDelivered;
    public event Action ScoreChanged;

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
        AddScore(pointsPerPart);
        return true;
    }

    public void AddScore(int amount)
    {
        if (amount <= 0)
        {
            return;
        }

        Score += amount;
        ScoreChanged?.Invoke();
    }

    public void CompleteRun()
    {
        if (runEnding || resetting)
        {
            return;
        }

        runEnding = true;
        RunCounter.AddCompletedRun();
        Debug.Log("Run complete with " + Score + " points! Runs completed so far: " + RunCounter.Completed + ". Back to the ship.");
        ResetGameNow();
    }

    public void ReportPlayerDown()
    {
        if (resetting || runEnding)
        {
            return;
        }

        foreach (PlayerHealth player in PlayerHealth.All)
        {
            if (!player.IsDown)
            {
                return;
            }
        }

        resetting = true;
        Debug.Log("Everyone is down. Resetting the game in " + resetDelay + " seconds.");
        StartCoroutine(ResetAfterDelay());
    }

    private IEnumerator ResetAfterDelay()
    {
        yield return new WaitForSeconds(resetDelay);
        ResetGameNow();
    }

    public static void ResetGameNow()
    {
        SceneManager.LoadScene(SceneManager.GetActiveScene().path);
    }
}
