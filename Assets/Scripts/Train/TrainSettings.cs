using UnityEngine;

public static class TrainSettings
{
    public const float DefaultTopSpeed = 5f;
    public const float DefaultAcceleration = 1.2f;
    public const int DefaultOreValue = 3;
    public const float DefaultOreWeight = 40f;
    public const float DefaultGrip = 500f;
    public const int DefaultHitDamage = 4;

    public static float TopSpeed
    {
        get => PlayerPrefs.GetFloat("Train_TopSpeed", DefaultTopSpeed);
        set => PlayerPrefs.SetFloat("Train_TopSpeed", Mathf.Clamp(value, 1f, 15f));
    }

    public static float Acceleration
    {
        get => PlayerPrefs.GetFloat("Train_Acceleration", DefaultAcceleration);
        set => PlayerPrefs.SetFloat("Train_Acceleration", Mathf.Clamp(value, 0.2f, 6f));
    }

    public static int OreValue
    {
        get => PlayerPrefs.GetInt("Train_OreValue", DefaultOreValue);
        set => PlayerPrefs.SetInt("Train_OreValue", Mathf.Clamp(value, 0, 20));
    }

    public static float OreWeight
    {
        get => PlayerPrefs.GetFloat("Train_OreWeight", DefaultOreWeight);
        set => PlayerPrefs.SetFloat("Train_OreWeight", Mathf.Clamp(value, 5f, 150f));
    }

    public static float Grip
    {
        get => PlayerPrefs.GetFloat("Train_Grip", DefaultGrip);
        set => PlayerPrefs.SetFloat("Train_Grip", Mathf.Clamp(value, 100f, 2000f));
    }

    public static int HitDamage
    {
        get => PlayerPrefs.GetInt("Train_HitDamage", DefaultHitDamage);
        set => PlayerPrefs.SetInt("Train_HitDamage", Mathf.Clamp(value, 0, 20));
    }

    public static void ResetToDefaults()
    {
        TopSpeed = DefaultTopSpeed;
        Acceleration = DefaultAcceleration;
        OreValue = DefaultOreValue;
        OreWeight = DefaultOreWeight;
        Grip = DefaultGrip;
        HitDamage = DefaultHitDamage;
    }

    public static void DrawControls()
    {
        GUILayout.Space(10f);
        GUILayout.Label("TEAM TRAIN (host's values)");
        TopSpeed = FloatSlider("Top speed", TopSpeed, 1f, 15f, 10f, " m/s");
        Acceleration = FloatSlider("Speed up / slow down", Acceleration, 0.2f, 6f, 10f, " m/s²");
        OreWeight = FloatSlider("Ore weight", OreWeight, 5f, 150f, 1f, " kg");
        Grip = FloatSlider("Drag strength per player", Grip, 100f, 2000f, 0.1f, " N");
        OreValue = Mathf.RoundToInt(FloatSlider("Points per ore in the cargo car", OreValue, 0f, 20f, 1f, string.Empty));
        HitDamage = Mathf.RoundToInt(FloatSlider("Damage when the train hits a monster", HitDamage, 0f, 20f, 1f, string.Empty));
    }

    private static float FloatSlider(string label, float value, float min, float max, float rounding, string unit)
    {
        GUILayout.Label(label + ": " + (rounding > 1f ? value.ToString("0.0") : value.ToString("0")) + unit);
        return Mathf.Round(GUILayout.HorizontalSlider(value, min, max) * rounding) / rounding;
    }
}
