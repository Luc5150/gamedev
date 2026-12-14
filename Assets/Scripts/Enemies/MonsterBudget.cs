using System.Collections.Generic;
using UnityEngine;

public enum MonsterKind
{
    Chaser,
    Slime,
    Meatball,
    Stalker,
    Spider,
    Brute,
    Grabber,
    Snatcher
}

public class MonsterBudget : MonoBehaviour
{
    private const float FirstWake = 70f;
    private const float NoiseHurry = 0.6f;

    private readonly List<MonsterKind> planned = new List<MonsterKind>();
    private FacilityGenerator generator;
    private int level;
    private int woken;
    private float timer;
    private float quietLeft;

    public static MonsterBudget Instance { get; private set; }
    public int Planned => planned.Count;
    public int Woken => woken;
    public float NextIn => woken >= planned.Count ? 0f : timer;

    public static int Cost(MonsterKind kind)
    {
        switch (kind)
        {
            case MonsterKind.Brute: return 3;
            case MonsterKind.Stalker: return 2;
            case MonsterKind.Spider: return 2;
            default: return 1;
        }
    }

    public static int Power(int level)
    {
        float raw = (4f + 2.5f * (Mathf.Max(1, level) - 1)) * DevSettings.MonsterBudgetPercent / 100f;
        return Mathf.Max(0, Mathf.RoundToInt(raw));
    }

    public static int MaxAwake(int level)
    {
        int cap = Mathf.Min(8, 3 + Mathf.Max(1, level));
        return Mathf.Max(0, Mathf.RoundToInt(cap * Mathf.Max(1f, DevSettings.MonsterBudgetPercent / 100f)));
    }

    public static string CountHint(int level)
    {
        int power = Power(level);
        int cap = MaxAwake(level);
        int low = Mathf.Min(cap, Mathf.CeilToInt(power / 2.2f));
        int high = Mathf.Min(cap, power);
        return low == high ? low.ToString() : low + "-" + high;
    }

    private static int TypeCap(MonsterKind kind)
    {
        switch (kind)
        {
            case MonsterKind.Slime: return DevSettings.Slimes;
            case MonsterKind.Meatball: return DevSettings.Meatballs;
            case MonsterKind.Stalker: return DevSettings.Stalkers;
            case MonsterKind.Spider: return DevSettings.Spiders;
            case MonsterKind.Brute: return DevSettings.Brutes;
            case MonsterKind.Grabber: return DevSettings.Grabbers;
            case MonsterKind.Snatcher: return 2;
            default: return DevSettings.RedEnemies;
        }
    }

    private static float Weight(MonsterKind kind, int level)
    {
        switch (kind)
        {
            case MonsterKind.Chaser: return 3f;
            case MonsterKind.Slime: return 1.6f;
            case MonsterKind.Meatball: return 1.4f;
            case MonsterKind.Stalker: return level >= 2 ? 1.2f : 0.5f;
            case MonsterKind.Spider: return 1.1f;
            case MonsterKind.Grabber: return 0.9f;
            case MonsterKind.Snatcher: return 0.5f;
            default: return level >= 2 ? 0.6f + 0.25f * level : 0.35f;
        }
    }

    public static MonsterBudget Begin(FacilityGenerator owner, int levelNumber)
    {
        MonsterBudget budget = new GameObject("MonsterBudget").AddComponent<MonsterBudget>();
        budget.generator = owner;
        budget.level = Mathf.Max(1, levelNumber);
        budget.Plan();
        return budget;
    }

    private void OnEnable()
    {
        Instance = this;
        Stealth.NoiseMade += OnNoise;
    }

    private void OnDisable()
    {
        Stealth.NoiseMade -= OnNoise;
        if (Instance == this)
        {
            Instance = null;
        }
    }

    private void Plan()
    {
        planned.Clear();
        int power = Power(level);
        int cap = MaxAwake(level);
        Dictionary<MonsterKind, int> counts = new Dictionary<MonsterKind, int>();
        MonsterKind[] kinds = (MonsterKind[])System.Enum.GetValues(typeof(MonsterKind));
        while (power > 0 && planned.Count < cap)
        {
            float total = 0f;
            foreach (MonsterKind kind in kinds)
            {
                if (Allowed(kind, power, counts))
                {
                    total += PlanWeight(kind, counts);
                }
            }

            if (total <= 0f)
            {
                break;
            }

            float roll = Random.value * total;
            MonsterKind pick = MonsterKind.Chaser;
            foreach (MonsterKind kind in kinds)
            {
                if (!Allowed(kind, power, counts))
                {
                    continue;
                }

                pick = kind;
                roll -= PlanWeight(kind, counts);
                if (roll <= 0f)
                {
                    break;
                }
            }

            planned.Add(pick);
            counts[pick] = (counts.TryGetValue(pick, out int had) ? had : 0) + 1;
            power -= Cost(pick);
        }

        for (int i = planned.Count - 1; i > 0; i--)
        {
            int swap = Random.Range(0, i + 1);
            (planned[i], planned[swap]) = (planned[swap], planned[i]);
        }

        List<MonsterKind> firsts = new List<MonsterKind>();
        List<MonsterKind> repeats = new List<MonsterKind>();
        foreach (MonsterKind kind in planned)
        {
            if (firsts.Contains(kind))
            {
                repeats.Add(kind);
            }
            else
            {
                firsts.Add(kind);
            }
        }

        firsts.Sort((a, b) => GroundFirst(a).CompareTo(GroundFirst(b)));
        repeats.Sort((a, b) => Cost(a).CompareTo(Cost(b)));
        planned.Clear();
        planned.AddRange(firsts);
        planned.AddRange(repeats);
        timer = FirstWake;
        woken = 0;
        Debug.Log("Monster budget for level " + level + ": " + Power(level) + " power, " + planned.Count + " monsters will wake up over time (" + string.Join(", ", planned) + ").");
    }

    private float PlanWeight(MonsterKind kind, Dictionary<MonsterKind, int> counts)
    {
        int had = counts.TryGetValue(kind, out int value) ? value : 0;
        float weight = Weight(kind, level);
        if (had > 0)
        {
            weight *= had == 1 ? 0.15f : 0.05f;
        }
        else if (level <= 2 && Cost(kind) <= 2 && kind != MonsterKind.Grabber && kind != MonsterKind.Snatcher)
        {
            weight = Mathf.Max(weight, 1.4f);
        }

        return weight;
    }

    private static int GroundFirst(MonsterKind kind)
    {
        int track = kind == MonsterKind.Grabber || kind == MonsterKind.Snatcher ? 10 : 0;
        return track + Cost(kind);
    }

    private static bool Allowed(MonsterKind kind, int power, Dictionary<MonsterKind, int> counts)
    {
        int had = counts.TryGetValue(kind, out int value) ? value : 0;
        return Cost(kind) <= power && had < TypeCap(kind);
    }

    public static int LiveCount()
    {
        int count = 0;
        foreach (EnemyHealth health in FindObjectsByType<EnemyHealth>(FindObjectsSortMode.None))
        {
            if (!health.IsDead)
            {
                count++;
            }
        }

        return count + FindObjectsByType<CeilingGrabber>(FindObjectsSortMode.None).Length;
    }

    public bool CanSplit()
    {
        return LiveCount() < MaxAwake(level) + 2;
    }

    public void PartTaken(Vector3 position)
    {
        if (!Net.IsServer)
        {
            return;
        }

        timer = Mathf.Min(timer, 3f);
        Stealth.MakeNoise(position, 70f);
    }

    private static bool PartCarried()
    {
        foreach (ShipPartPickup part in ShipPartPickup.All)
        {
            if (part != null && part.IsCarried)
            {
                return true;
            }
        }

        return false;
    }

    private float Gap()
    {
        if (PartCarried())
        {
            return Random.Range(20f, 35f);
        }

        float shrink = Mathf.Clamp01((level - 1) / 4f);
        return Random.Range(Mathf.Lerp(85f, 55f, shrink), Mathf.Lerp(130f, 90f, shrink));
    }

    private void OnNoise(Vector3 position, float radius)
    {
        if (woken >= planned.Count || quietLeft > 0f || radius < 8f)
        {
            return;
        }

        timer -= Mathf.Min(6f, radius * NoiseHurry * 0.25f);
        quietLeft = 2f;
    }

    private void Update()
    {
        if (!Net.IsServer || generator == null || !generator.HasGenerated)
        {
            return;
        }

        quietLeft -= Time.deltaTime;
        if (woken >= planned.Count)
        {
            return;
        }

        timer -= Time.deltaTime;
        if (timer > 0f)
        {
            return;
        }

        if (generator.SpawnBudgetMonster(planned[woken]))
        {
            woken++;
            timer = Gap();
        }
        else
        {
            timer = 3f;
        }
    }
}
