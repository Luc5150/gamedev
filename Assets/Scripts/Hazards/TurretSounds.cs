using UnityEngine;

public static class TurretSounds
{
    private const int SampleRate = 44100;

    private static AudioClip warning;
    private static AudioClip shot;
    private static AudioClip powerDown;

    public static AudioClip Warning
    {
        get
        {
            if (warning == null)
            {
                warning = BuildWarning();
            }

            return warning;
        }
    }

    public static AudioClip Shot
    {
        get
        {
            if (shot == null)
            {
                shot = BuildSweep("TurretShot", 0.15f, 1100f, 250f, 0.5f);
            }

            return shot;
        }
    }

    public static AudioClip PowerDown
    {
        get
        {
            if (powerDown == null)
            {
                powerDown = BuildSweep("TurretPowerDown", 0.5f, 500f, 60f, 0.4f);
            }

            return powerDown;
        }
    }

    private static AudioClip BuildWarning()
    {
        float length = 1f;
        float[] beepStarts = { 0f, 0.4f, 0.7f, 0.88f };
        float beepLength = 0.1f;
        float pitch = 1250f;
        float[] data = new float[Mathf.CeilToInt(length * SampleRate)];

        foreach (float start in beepStarts)
        {
            int first = Mathf.FloorToInt(start * SampleRate);
            int count = Mathf.FloorToInt(beepLength * SampleRate);
            for (int i = 0; i < count && first + i < data.Length; i++)
            {
                float time = (float)i / SampleRate;
                float envelope = Mathf.Min(1f, i / 200f) * Mathf.Min(1f, (count - i) / 400f);
                data[first + i] = Mathf.Sin(2f * Mathf.PI * pitch * time) * envelope * 0.45f;
            }
        }

        AudioClip clip = AudioClip.Create("TurretWarning", data.Length, 1, SampleRate, false);
        clip.SetData(data, 0);
        return clip;
    }

    private static AudioClip BuildSweep(string clipName, float length, float startPitch, float endPitch, float volume)
    {
        float[] data = new float[Mathf.CeilToInt(length * SampleRate)];
        float phase = 0f;

        for (int i = 0; i < data.Length; i++)
        {
            float progress = (float)i / data.Length;
            float pitch = Mathf.Lerp(startPitch, endPitch, progress);
            phase += 2f * Mathf.PI * pitch / SampleRate;
            float square = Mathf.Sign(Mathf.Sin(phase)) * 0.35f + Mathf.Sin(phase) * 0.65f;
            data[i] = square * (1f - progress) * volume;
        }

        AudioClip clip = AudioClip.Create(clipName, data.Length, 1, SampleRate, false);
        clip.SetData(data, 0);
        return clip;
    }
}
