using System.Collections.Generic;
using UnityEngine;

public static class SynthSounds
{
    private const int Rate = 22050;
    private static readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();

    public static AudioClip Get(string name)
    {
        if (clips.TryGetValue(name, out AudioClip clip) && clip != null)
        {
            return clip;
        }

        clip = Build(name);
        clips[name] = clip;
        return clip;
    }

    public static void PlayMonsterAt(string name, Vector3 position, float volume, float pitch = 1f, float maxDistance = 35f)
    {
        Spawn(name, position, volume * SoundSettings.MonsterScale, pitch, maxDistance);
    }

    public static void PlayAt(string name, Vector3 position, float volume, float pitch = 1f, float maxDistance = 35f)
    {
        Spawn(name, position, volume * SoundSettings.Effects, pitch, maxDistance);
    }

    private static void Spawn(string name, Vector3 position, float volume, float pitch, float maxDistance)
    {
        AudioClip clip = Get(name);
        if (clip == null)
        {
            return;
        }

        GameObject holder = new GameObject("Synth_" + name);
        holder.transform.position = position;
        AudioSource source = holder.AddComponent<AudioSource>();
        source.clip = clip;
        source.spatialBlend = 1f;
        source.rolloffMode = AudioRolloffMode.Linear;
        source.minDistance = 2f;
        source.maxDistance = maxDistance;
        source.dopplerLevel = 0f;
        source.volume = volume;
        source.pitch = pitch;
        source.Play();
        Object.Destroy(holder, clip.length / Mathf.Max(0.1f, pitch) + 0.2f);
    }

    public static void Play2D(string name, float volume, float pitch = 1f)
    {
        AudioClip clip = Get(name);
        if (clip == null)
        {
            return;
        }

        GameObject holder = new GameObject("Synth2D_" + name);
        AudioSource source = holder.AddComponent<AudioSource>();
        source.clip = clip;
        source.spatialBlend = 0f;
        source.volume = volume * SoundSettings.Effects;
        source.pitch = pitch;
        source.Play();
        Object.Destroy(holder, clip.length / Mathf.Max(0.1f, pitch) + 0.2f);
    }

    public static AudioSource Loop(GameObject owner, string name, float maxDistance)
    {
        AudioSource source = owner.AddComponent<AudioSource>();
        source.clip = Get(name);
        source.loop = true;
        source.spatialBlend = 1f;
        source.rolloffMode = AudioRolloffMode.Linear;
        source.minDistance = 1.5f;
        source.maxDistance = maxDistance;
        source.dopplerLevel = 0f;
        source.volume = 0f;
        source.Play();
        return source;
    }

    private static AudioClip Build(string name)
    {
        switch (name)
        {
            case "growl": return Make(name, 0.9f, (t, n) => Noise(n) * 0.5f * Mathf.Sin(t * 70f + Mathf.Sin(t * 9f) * 3f) * Envelope(t, 0.9f, 0.1f, 0.4f));
            case "notice": return Make(name, 0.6f, (t, n) => (Mathf.Sin(t * Mathf.PI * 2f * Mathf.Lerp(180f, 90f, t / 0.6f)) * 0.5f + Noise(n) * 0.25f) * Envelope(t, 0.6f, 0.02f, 0.3f));
            case "click": return Make(name, 0.12f, (t, n) => Noise(n) * Mathf.Exp(-t * 60f));
            case "chitter": return Make(name, 0.7f, (t, n) => Noise(n) * 0.6f * (Mathf.Sin(t * 180f) > 0.3f ? 1f : 0.1f) * Envelope(t, 0.7f, 0.02f, 0.2f));
            case "breath": return Make(name, 2.4f, (t, n) => Noise(n) * 0.25f * Mathf.Pow(Mathf.Max(0f, Mathf.Sin(t * Mathf.PI / 1.2f)), 2f));
            case "rumble": return Make(name, 2f, (t, n) => Smooth(n, 0.02f) * 0.9f * Envelope(t, 2f, 0.3f, 0.8f));
            case "crack": return Make(name, 0.5f, (t, n) => Noise(n) * Mathf.Exp(-t * 10f));
            case "thud": return Make(name, 0.4f, (t, n) => (Mathf.Sin(t * Mathf.PI * 2f * 55f) + Noise(n) * 0.4f) * Mathf.Exp(-t * 9f));
            case "boom": return Make(name, 1.2f, (t, n) => (Smooth(n, 0.05f) * 1.2f + Mathf.Sin(t * Mathf.PI * 2f * 40f)) * Mathf.Exp(-t * 3.5f));
            case "beep": return Make(name, 0.12f, (t, n) => Mathf.Sin(t * Mathf.PI * 2f * 1400f) * 0.5f * Envelope(t, 0.12f, 0.005f, 0.02f));
            case "chirp": return Make(name, 0.25f, (t, n) => Mathf.Sin(t * Mathf.PI * 2f * Mathf.Lerp(900f, 1800f, t / 0.25f)) * 0.4f * Envelope(t, 0.25f, 0.01f, 0.08f));
            case "sparkle": return Make(name, 0.8f, (t, n) => Mathf.Sin(t * Mathf.PI * 2f * (1200f + 600f * Mathf.Sin(t * 30f))) * 0.3f * Mathf.Exp(-t * 3f));
            case "trainhorn": return Make(name, 1.6f, (t, n) => (Mathf.Sign(Mathf.Sin(t * Mathf.PI * 2f * 185f)) * 0.22f + Mathf.Sign(Mathf.Sin(t * Mathf.PI * 2f * 233f)) * 0.18f + Mathf.Sin(t * Mathf.PI * 2f * 277f) * 0.15f) * Envelope(t, 1.6f, 0.05f, 0.35f));
            case "honk": return Make(name, 0.8f, (t, n) => Mathf.Sign(Mathf.Sin(t * Mathf.PI * 2f * 330f)) * 0.35f * Envelope(t, 0.8f, 0.02f, 0.1f));
            case "hum": return Make(name, 1f, (t, n) => (Mathf.Sin(t * Mathf.PI * 2f * 110f) * 0.4f + Mathf.Sin(t * Mathf.PI * 2f * 220f) * 0.2f));
            case "ring": return Make(name, 3f, (t, n) => Mathf.Sin(t * Mathf.PI * 2f * 3200f) * 0.25f * Mathf.Exp(-t * 0.9f));
            case "flash": return Make(name, 0.6f, (t, n) => Noise(n) * Mathf.Exp(-t * 6f));
            case "drip": return Make(name, 0.3f, (t, n) => Mathf.Sin(t * Mathf.PI * 2f * Mathf.Lerp(1600f, 500f, t / 0.3f)) * 0.35f * Mathf.Exp(-t * 14f));
            case "whoosh": return Make(name, 0.6f, (t, n) => Smooth(n, 0.2f) * Envelope(t, 0.6f, 0.2f, 0.3f));
            case "zap": return Make(name, 0.4f, (t, n) => (Noise(n) * 0.5f + Mathf.Sign(Mathf.Sin(t * 900f)) * 0.3f) * Mathf.Exp(-t * 5f));
            case "drone": return Make(name, 4f, (t, n) => Smooth(n, 0.01f) * 0.6f + Mathf.Sin(t * Mathf.PI * 2f * 55f) * 0.15f + Mathf.Sin(t * Mathf.PI * 2f * 82.5f) * 0.08f);
            case "coin": return Make(name, 0.35f, (t, n) => Mathf.Sin(t * Mathf.PI * 2f * (t < 0.08f ? 990f : 1320f)) * 0.35f * Envelope(t, 0.35f, 0.005f, 0.2f));
            case "pop": return Make(name, 0.2f, (t, n) => Mathf.Sin(t * Mathf.PI * 2f * Mathf.Lerp(500f, 150f, t / 0.2f)) * 0.5f * Mathf.Exp(-t * 18f));
            case "anvil": return Make(name, 1.4f, (t, n) => ((Mathf.Sin(t * Mathf.PI * 2f * 523f) * 0.35f + Mathf.Sin(t * Mathf.PI * 2f * 1371f) * 0.25f + Mathf.Sin(t * Mathf.PI * 2f * 2219f) * 0.15f) * Mathf.Exp(-t * 3.2f) + Noise(n) * 0.6f * Mathf.Exp(-t * 40f)) * (1f + 0.3f * Mathf.Sin(t * 38f)));
            case "boing": return Make(name, 0.7f, (t, n) => Mathf.Sin(t * Mathf.PI * 2f * (160f + 90f * Mathf.Sin(t * 26f) * Mathf.Exp(-t * 3f))) * 0.45f * Envelope(t, 0.7f, 0.01f, 0.3f));
            case "shatter": return Make(name, 0.9f, (t, n) => (Noise(n) * (Mathf.Sin(t * 260f) > 0.6f ? 0.9f : 0.35f) + Mathf.Sin(t * Mathf.PI * 2f * 2600f) * 0.15f) * Mathf.Exp(-t * 5f));
            case "creak": return Make(name, 1.3f, (t, n) => (Mathf.Sign(Mathf.Sin(t * Mathf.PI * 2f * (70f + 25f * Mathf.Sin(t * 5f)))) * 0.25f + Noise(n) * 0.1f) * (Mathf.Sin(t * 47f) > -0.2f ? 1f : 0.3f) * Envelope(t, 1.3f, 0.15f, 0.4f));
            case "clatter": return Make(name, 0.5f, (t, n) => Noise(n) * 0.6f * (Mathf.Sin(t * 120f) > 0.2f ? 1f : 0.2f) * Mathf.Exp(-t * 7f));
            case "company": return Make(name, 0.9f, (t, n) => (Mathf.Sin(t * Mathf.PI * 2f * (t < 0.3f ? 660f : (t < 0.6f ? 880f : 550f))) * 0.3f + Noise(n) * 0.08f) * Envelope(t, 0.9f, 0.01f, 0.1f));
            case "radio": return Make(name, 0.18f, (t, n) => Noise(n) * 0.35f * Envelope(t, 0.18f, 0.01f, 0.05f));
            case "heave": return Make(name, 0.55f, (t, n) => (Mathf.Sign(Mathf.Sin(t * Mathf.PI * 2f * Mathf.Lerp(48f, 80f, t / 0.55f))) * 0.18f + Mathf.Sin(t * Mathf.PI * 2f * Mathf.Lerp(96f, 150f, t / 0.55f)) * 0.2f + Smooth(n, 0.08f) * 0.12f) * Envelope(t, 0.55f, 0.06f, 0.22f));
            case "setdown": return Make(name, 0.45f, (t, n) => (Mathf.Sin(t * Mathf.PI * 2f * Mathf.Lerp(70f, 38f, t / 0.45f)) * 0.8f + Noise(n) * 0.35f * Mathf.Exp(-t * 30f)) * Mathf.Exp(-t * 8f));
            default: return null;
        }
    }

    private static float noiseState;
    private static uint seed = 1234567u;

    private static float Noise(int n)
    {
        seed = seed * 1664525u + 1013904223u;
        return ((seed >> 8) / 8388608f) - 1f;
    }

    private static float Smooth(int n, float amount)
    {
        noiseState = Mathf.Lerp(noiseState, Noise(n), amount);
        return noiseState * 3f;
    }

    private static float Envelope(float t, float length, float attack, float release)
    {
        float a = attack > 0f ? Mathf.Clamp01(t / attack) : 1f;
        float r = release > 0f ? Mathf.Clamp01((length - t) / release) : 1f;
        return a * r;
    }

    private static AudioClip Make(string name, float length, System.Func<float, int, float> wave)
    {
        int count = Mathf.CeilToInt(length * Rate);
        float[] data = new float[count];
        noiseState = 0f;
        for (int i = 0; i < count; i++)
        {
            data[i] = Mathf.Clamp(wave(i / (float)Rate, i), -1f, 1f);
        }

        AudioClip clip = AudioClip.Create("Synth_" + name, count, 1, Rate, false);
        clip.SetData(data, 0);
        return clip;
    }
}
