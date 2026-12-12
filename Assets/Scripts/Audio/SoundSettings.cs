using UnityEngine;

public static class SoundSettings
{
    private const float MonsterBase = 0.5f;

    public static float Master
    {
        get => PlayerPrefs.GetFloat("Sound_Master", 1f);
        set
        {
            PlayerPrefs.SetFloat("Sound_Master", Mathf.Clamp01(value));
            AudioListener.volume = Master;
        }
    }

    public static float Monsters
    {
        get => PlayerPrefs.GetFloat("Sound_Monsters", 1f);
        set => PlayerPrefs.SetFloat("Sound_Monsters", Mathf.Clamp01(value));
    }

    public static float Effects
    {
        get => PlayerPrefs.GetFloat("Sound_Effects", 1f);
        set => PlayerPrefs.SetFloat("Sound_Effects", Mathf.Clamp01(value));
    }

    public static float Voice
    {
        get => PlayerPrefs.GetFloat("Sound_Voice", 1f);
        set => PlayerPrefs.SetFloat("Sound_Voice", Mathf.Clamp01(value));
    }

    public static float MonsterScale => Monsters * MonsterBase;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void ApplyOnStart()
    {
        AudioListener.volume = Master;
    }

    public static void DrawControls()
    {
        GUILayout.Label("SOUND");
        Master = Slider("Master volume", Master);
        Monsters = Slider("Monster volume", Monsters);
        Effects = Slider("Effects volume", Effects);
        Voice = Slider("Voice chat volume", Voice);
    }

    private static float Slider(string label, float value)
    {
        GUILayout.Label(label + ": " + Mathf.RoundToInt(value * 100f) + "%");
        float changed = Mathf.Round(GUILayout.HorizontalSlider(value, 0f, 1f) * 20f) / 20f;
        if (Event.current != null && Event.current.rawType == EventType.MouseUp)
        {
            PlayerPrefs.Save();
        }

        if (!Mathf.Approximately(changed, value))
        {
            return changed;
        }

        return value;
    }
}
