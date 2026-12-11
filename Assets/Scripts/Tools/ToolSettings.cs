using UnityEngine;

public static class ToolSettings
{
    public const float DefaultRange = 10f;
    public const float DefaultFreezeSeconds = 1f;
    public const float DefaultIceSeconds = 20f;
    public const float DefaultMeltSeconds = 2.5f;
    public const float DefaultComboSeconds = 1.5f;
    public const float DefaultComboWindow = 0f;

    public static float Range
    {
        get => PlayerPrefs.GetFloat("Tool_Range", DefaultRange);
        set => PlayerPrefs.SetFloat("Tool_Range", Mathf.Clamp(value, 3f, 30f));
    }

    public static float FreezeSeconds
    {
        get => PlayerPrefs.GetFloat("Tool_FreezeSeconds", DefaultFreezeSeconds);
        set => PlayerPrefs.SetFloat("Tool_FreezeSeconds", Mathf.Clamp(value, 0.1f, 10f));
    }

    public static float IceSeconds
    {
        get => PlayerPrefs.GetFloat("Tool_IceSeconds", DefaultIceSeconds);
        set => PlayerPrefs.SetFloat("Tool_IceSeconds", Mathf.Clamp(value, 4f, 120f));
    }

    public static float MeltSeconds
    {
        get => PlayerPrefs.GetFloat("Tool_MeltSeconds", DefaultMeltSeconds);
        set => PlayerPrefs.SetFloat("Tool_MeltSeconds", Mathf.Clamp(value, 0.2f, 15f));
    }

    public static float ComboSeconds
    {
        get => PlayerPrefs.GetFloat("Tool_ComboSeconds", DefaultComboSeconds);
        set => PlayerPrefs.SetFloat("Tool_ComboSeconds", Mathf.Clamp(value, 0.2f, 10f));
    }

    public static float ComboWindow
    {
        get => PlayerPrefs.GetFloat("Tool_ComboWindow", DefaultComboWindow);
        set => PlayerPrefs.SetFloat("Tool_ComboWindow", Mathf.Clamp(value, 0f, 5f));
    }

    public static void ResetToDefaults()
    {
        Range = DefaultRange;
        FreezeSeconds = DefaultFreezeSeconds;
        IceSeconds = DefaultIceSeconds;
        MeltSeconds = DefaultMeltSeconds;
        ComboSeconds = DefaultComboSeconds;
        ComboWindow = DefaultComboWindow;
    }

    public static void DrawControls()
    {
        GUILayout.Space(10f);
        GUILayout.Label("ELEMENT TOOLS (host's values)");
        Range = Slider("Tool beam reach (m)", Range, 3f, 30f, 1f);
        FreezeSeconds = Slider("Seconds of cold to freeze water", FreezeSeconds, 0.1f, 10f, 0.1f);
        IceSeconds = Slider("Seconds ice lasts", IceSeconds, 4f, 120f, 1f);
        MeltSeconds = Slider("Seconds of heat to melt a door", MeltSeconds, 0.2f, 15f, 0.1f);
        ComboSeconds = Slider("Seconds both beams open a combo vault", ComboSeconds, 0.2f, 10f, 0.1f);
        ComboWindow = Slider("Solo combo help (seconds a beam lingers, 0 = needs 2 players)", ComboWindow, 0f, 5f, 0.1f);
    }

    private static float Slider(string label, float value, float min, float max, float step)
    {
        GUILayout.Label(label + ": " + value.ToString(step < 1f ? "0.0" : "0"));
        float result = Mathf.Round(GUILayout.HorizontalSlider(value, min, max) / step) * step;
        return Mathf.Approximately(result, value) ? value : result;
    }
}
