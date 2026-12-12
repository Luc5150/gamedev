using System.Collections.Generic;
using UnityEngine;

public static class GameSounds
{
    public static readonly string[] Footsteps = { "footstep_concrete_000", "footstep_concrete_001", "footstep_concrete_002", "footstep_concrete_003", "footstep_concrete_004" };
    public static readonly string[] EnemyHits = { "impactPunch_heavy_000", "impactPunch_heavy_001", "impactPunch_heavy_002" };
    public static readonly string[] PlayerHurts = { "impactMetal_heavy_000", "impactMetal_heavy_001" };
    public const string GrappleFire = "laserRetro_002";
    public const string GrappleHook = "impactMetal_light_000";
    public const string TrainEngine = "spaceEngineLow_000";
    public const string TrainLever = "impactMetal_000";

    private const string Folder = "Sounds/";
    private const float NearDistance = 3f;
    private const float FarDistance = 35f;

    private static readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
    private static int lastPick = -1;

    public static AudioClip Clip(string name)
    {
        if (!clips.TryGetValue(name, out AudioClip clip))
        {
            clip = Resources.Load<AudioClip>(Folder + name);
            clips[name] = clip;
        }

        return clip;
    }

    public static void PlayAt(string name, Vector3 position, float volume, float pitch)
    {
        AudioClip clip = Clip(name);
        if (clip == null)
        {
            return;
        }

        GameObject holder = new GameObject("Sound_" + name);
        holder.transform.position = position;
        AudioSource source = holder.AddComponent<AudioSource>();
        Configure(source, clip);
        source.volume = volume * SoundSettings.Effects;
        source.pitch = pitch;
        source.Play();
        Object.Destroy(holder, clip.length / Mathf.Max(0.1f, pitch) + 0.2f);
    }

    public static void PlayRandomAt(string[] names, Vector3 position, float volume, float pitchLow, float pitchHigh)
    {
        if (names == null || names.Length == 0)
        {
            return;
        }

        int pick = Random.Range(0, names.Length);
        if (names.Length > 1 && pick == lastPick)
        {
            pick = (pick + 1) % names.Length;
        }

        lastPick = pick;
        PlayAt(names[pick], position, volume, Random.Range(pitchLow, pitchHigh));
    }

    public static AudioSource AddLoop(GameObject owner, string name)
    {
        AudioClip clip = Clip(name);
        if (clip == null || owner == null)
        {
            return null;
        }

        AudioSource source = owner.AddComponent<AudioSource>();
        Configure(source, clip);
        source.loop = true;
        source.volume = 0f;
        source.Play();
        return source;
    }

    private static void Configure(AudioSource source, AudioClip clip)
    {
        source.clip = clip;
        source.playOnAwake = false;
        source.spatialBlend = 1f;
        source.rolloffMode = AudioRolloffMode.Linear;
        source.minDistance = NearDistance;
        source.maxDistance = FarDistance;
        source.dopplerLevel = 0f;
    }
}
