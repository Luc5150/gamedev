using UnityEngine;

public static class TrainSettings
{
    public const float DefaultTopSpeed = 5f;
    public const float DefaultAcceleration = 1.2f;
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

    public static int HitDamage
    {
        get => PlayerPrefs.GetInt("Train_HitDamage", DefaultHitDamage);
        set => PlayerPrefs.SetInt("Train_HitDamage", Mathf.Clamp(value, 0, 20));
    }

    public static void ResetToDefaults()
    {
        TopSpeed = DefaultTopSpeed;
        Acceleration = DefaultAcceleration;
        HitDamage = DefaultHitDamage;
    }

    public static void DrawControls()
    {
        GUILayout.Space(10f);
        GUILayout.Label("TEAM TRAIN (host's values, applies right away)");
        TopSpeed = FloatSlider("Train speed (walking is 6.5)", TopSpeed, 1f, 15f, 10f, " m/s");
        Acceleration = FloatSlider("Speed up / slow down", Acceleration, 0.2f, 6f, 10f, " m/s²");
        HitDamage = Mathf.RoundToInt(FloatSlider("Damage when the train hits a monster", HitDamage, 0f, 20f, 1f, string.Empty));
    }

    private static float FloatSlider(string label, float value, float min, float max, float rounding, string unit)
    {
        GUILayout.Label(label + ": " + (rounding > 1f ? value.ToString("0.0") : value.ToString("0")) + unit);
        return Mathf.Round(GUILayout.HorizontalSlider(value, min, max) * rounding) / rounding;
    }
}
