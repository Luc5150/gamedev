using System.Collections.Generic;
using System.Text;
using UnityEngine;

public class PlayerStats : MonoBehaviour
{
    private static readonly string[] ColorNames = { "Blue", "Orange", "Green", "Purple", "Yellow", "Pink" };
    private static readonly List<PlayerStats> all = new List<PlayerStats>();

    private PlayerHealth health;
    private PlayerNetwork network;
    private PlayerMotor motor;
    private Vector3 lastPosition;
    private bool wasDown;

    public float MassLoaded;
    public int Kills;
    public int Downs;
    public float Walked;
    public float RideSeconds;
    public int Blasts;

    public static IReadOnlyList<PlayerStats> All => all;

    private void Awake()
    {
        health = GetComponent<PlayerHealth>();
        network = GetComponent<PlayerNetwork>();
        motor = GetComponent<PlayerMotor>();
    }

    private void OnEnable()
    {
        all.Add(this);
        lastPosition = transform.position;
    }

    private void OnDisable()
    {
        all.Remove(this);
    }

    public string DisplayName
    {
        get
        {
            int index = network != null ? network.PlayerIndex : 0;
            return ColorNames[index % ColorNames.Length] + " (P" + (index + 1) + ")";
        }
    }

    public static PlayerStats For(ulong playerObjectId)
    {
        foreach (PlayerStats stats in all)
        {
            if (stats != null && stats.network != null && stats.network.NetworkObjectId == playerObjectId)
            {
                return stats;
            }
        }

        return null;
    }

    public static PlayerStats For(GameObject player)
    {
        return player != null ? player.GetComponent<PlayerStats>() : null;
    }

    private void Update()
    {
        if (!Net.IsServer && Net.IsActive)
        {
            return;
        }

        bool inRun = RunDirector.Instance != null && RunDirector.Instance.RunInProgress;
        Vector3 position = transform.position;
        if (inRun)
        {
            Vector3 step = position - lastPosition;
            step.y = 0f;
            float distance = step.magnitude;
            TeamTrain train = TeamTrain.Current;
            bool riding = train != null && train.IsAboard(position);
            if (riding)
            {
                RideSeconds += Time.deltaTime;
            }
            else if (distance < 3f)
            {
                Walked += distance;
            }
        }

        lastPosition = position;
        bool down = health != null && health.IsDown;
        if (down && !wasDown && inRun)
        {
            Downs++;
        }

        wasDown = down;
    }

    public static void ServerResetAll()
    {
        foreach (PlayerStats stats in all)
        {
            stats.MassLoaded = 0f;
            stats.Kills = 0;
            stats.Downs = 0;
            stats.Walked = 0f;
            stats.RideSeconds = 0f;
            stats.Blasts = 0;
        }
    }

    private delegate float Measure(PlayerStats stats);

    private static PlayerStats Top(Measure measure, float minimum)
    {
        PlayerStats best = null;
        float bestValue = minimum;
        foreach (PlayerStats stats in all)
        {
            if (stats == null)
            {
                continue;
            }

            float value = measure(stats);
            if (value > bestValue)
            {
                bestValue = value;
                best = stats;
            }
        }

        return best;
    }

    public static string ServerBuildAwards()
    {
        if (all.Count == 0)
        {
            return string.Empty;
        }

        StringBuilder text = new StringBuilder();
        HashSet<PlayerStats> named = new HashSet<PlayerStats>();
        void Add(PlayerStats who, string title, string why)
        {
            if (who == null)
            {
                return;
            }

            named.Add(who);
            text.Append(who.DisplayName).Append('|').Append(title).Append('|').Append(why).Append('\n');
        }

        PlayerStats massive = Top(s => s.MassLoaded, 0.5f);
        Add(massive, "MOST MASSIVE", massive != null ? "loaded " + Mathf.RoundToInt(massive.MassLoaded) + " kg onto the train" : string.Empty);
        PlayerStats hunter = Top(s => s.Kills, 0f);
        Add(hunter, "MONSTER HUNTER", hunter != null ? "took down " + hunter.Kills + (hunter.Kills == 1 ? " monster" : " monsters") : string.Empty);
        PlayerStats slacker = Top(s => s.Downs + (s.MassLoaded < 1f ? 0.5f : 0f), 0.4f);
        Add(slacker, "SLACKER", slacker != null ? (slacker.Downs > 0 ? "went down " + slacker.Downs + (slacker.Downs == 1 ? " time" : " times") : "loaded nothing at all") : string.Empty);
        PlayerStats explorer = Top(s => s.Walked, 60f);
        Add(explorer, "CAVE EXPLORER", explorer != null ? "wandered " + Mathf.RoundToInt(explorer.Walked) + " m on foot" : string.Empty);
        PlayerStats potato = Top(s => s.RideSeconds, 45f);
        Add(potato, "TRAIN POTATO", potato != null ? "rode the train for " + Mathf.RoundToInt(potato.RideSeconds) + " s" : string.Empty);
        PlayerStats boomer = Top(s => s.Blasts, 0f);
        Add(boomer, "DEMOLITION EXPERT", boomer != null ? "lit " + boomer.Blasts + " dynamite" : string.Empty);
        foreach (PlayerStats stats in all)
        {
            if (stats != null && !named.Contains(stats))
            {
                Add(stats, "PASSENGER", "was definitely there");
            }
        }

        return text.ToString();
    }
}
