using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerVoice : NetworkBehaviour
{
    public const int SampleRate = 12000;
    public const int FrameSamples = 240;
    public const byte ModeTalk = 0;
    public const byte ModeWhisper = 1;
    public const byte ModeWalkie = 2;

    private const float TalkRange = 26f;
    private const float WhisperRange = 7f;
    private const float MegaphoneRange = 48f;
    private const float GhostToLivingSeconds = 8f;
    private const float Gate = 0.012f;

    public static bool Muted;
    public static float OutputVolume = 1f;

    private class Stream
    {
        public readonly Queue<float> Samples = new Queue<float>();
        public AudioSource Source;
        public bool Started;
        public float Crackle;
    }

    private Stream proximity;
    private Stream radio;
    private InputAction whisperAction;
    private InputAction walkieAction;
    private InputAction muteAction;
    private string device;
    private AudioClip micClip;
    private int micRate;
    private int readPosition;
    private readonly List<float> pending = new List<float>();
    private readonly float[] readBuffer = new float[4096];
    private float resamplePhase;
    private float holdOpen;
    private PlayerHealth health;
    private PlayerCarry carry;
    private float downSince = -1f;
    private float lastHeard = -10f;
    private byte lastMode;
    private System.Random noise = new System.Random(7);
    private GUIStyle style;

    public bool Speaking => Time.time - lastHeard < 0.25f;
    public byte LastMode => lastMode;

    private void Awake()
    {
        health = GetComponent<PlayerHealth>();
        carry = GetComponent<PlayerCarry>();
        whisperAction = new InputAction("Whisper", InputActionType.Button, "<Keyboard>/z");
        walkieAction = new InputAction("Walkie", InputActionType.Button, "<Keyboard>/v");
        muteAction = new InputAction("Mute", InputActionType.Button, "<Keyboard>/m");
    }

    public override void OnNetworkSpawn()
    {
        if (IsOwner)
        {
            whisperAction.Enable();
            walkieAction.Enable();
            muteAction.Enable();
            Muted = PlayerPrefs.GetInt("Voice_Muted", 0) == 1;
            StartMicrophone();
            return;
        }

        proximity = MakeStream("VoiceProximity", true);
        radio = MakeStream("VoiceRadio", false);
        AudioHighPassFilter high = radio.Source.gameObject.AddComponent<AudioHighPassFilter>();
        high.cutoffFrequency = 320f;
        AudioLowPassFilter low = radio.Source.gameObject.AddComponent<AudioLowPassFilter>();
        low.cutoffFrequency = 3600f;
    }

    public override void OnNetworkDespawn()
    {
        whisperAction.Disable();
        walkieAction.Disable();
        muteAction.Disable();
        if (IsOwner && !string.IsNullOrEmpty(device))
        {
            Microphone.End(device);
        }
    }

    public override void OnDestroy()
    {
        whisperAction.Dispose();
        walkieAction.Dispose();
        muteAction.Dispose();
        base.OnDestroy();
    }

    private Stream MakeStream(string name, bool spatial)
    {
        GameObject holder = new GameObject(name);
        holder.transform.SetParent(transform, false);
        holder.transform.localPosition = Vector3.up * 2f;
        Stream stream = new Stream();
        AudioSource source = holder.AddComponent<AudioSource>();
        source.clip = AudioClip.Create(name, SampleRate, 1, SampleRate, true, data => Fill(stream, data));
        source.loop = true;
        source.spatialBlend = spatial ? 1f : 0f;
        source.rolloffMode = AudioRolloffMode.Linear;
        source.minDistance = 2f;
        source.maxDistance = TalkRange;
        source.dopplerLevel = 0f;
        source.Play();
        stream.Source = source;
        return stream;
    }

    private static void Fill(Stream stream, float[] data)
    {
        lock (stream.Samples)
        {
            if (!stream.Started && stream.Samples.Count >= FrameSamples * 3)
            {
                stream.Started = true;
            }

            for (int i = 0; i < data.Length; i++)
            {
                if (stream.Started && stream.Samples.Count > 0)
                {
                    data[i] = stream.Samples.Dequeue();
                }
                else
                {
                    stream.Started = false;
                    data[i] = 0f;
                }
            }
        }
    }

    private void StartMicrophone()
    {
        if (Microphone.devices.Length == 0)
        {
            Debug.Log("Voice chat: no microphone found.");
            return;
        }

        device = Microphone.devices[0];
        Microphone.GetDeviceCaps(device, out int min, out int max);
        micRate = (min == 0 && max == 0) ? 24000 : Mathf.Clamp(24000, min, max);
        micClip = Microphone.Start(device, true, 1, micRate);
        readPosition = 0;
        Debug.Log("Voice chat: using microphone " + device + " at " + micRate + " Hz.");
    }

    private void Update()
    {
        if (!IsSpawned)
        {
            return;
        }

        if (IsOwner)
        {
            if ((muteAction.WasPressedThisFrame() || GamepadInput.Mute))
            {
                Muted = !Muted;
                PlayerPrefs.SetInt("Voice_Muted", Muted ? 1 : 0);
            }

            CaptureAndSend();
            return;
        }

        UpdateListening();
    }

    private byte CurrentMode()
    {
        if (walkieAction.IsPressed() || GamepadInput.WalkieHeld)
        {
            return ModeWalkie;
        }

        return whisperAction.IsPressed() || GamepadInput.WhisperHeld ? ModeWhisper : ModeTalk;
    }

    private void CaptureAndSend()
    {
        if (micClip == null)
        {
            return;
        }

        int position = Microphone.GetPosition(device);
        int total = micClip.samples;
        int available = (position - readPosition + total) % total;
        if (available <= 0)
        {
            return;
        }

        available = Mathf.Min(available, readBuffer.Length);
        float[] chunk = available == readBuffer.Length ? readBuffer : new float[available];
        micClip.GetData(chunk, readPosition);
        readPosition = (readPosition + available) % total;
        float step = (float)micRate / SampleRate;
        while (resamplePhase < available)
        {
            pending.Add(chunk[(int)resamplePhase]);
            resamplePhase += step;
        }

        resamplePhase -= available;
        byte mode = CurrentMode();
        bool pushToTalk = mode != ModeTalk;
        while (pending.Count >= FrameSamples)
        {
            float energy = 0f;
            for (int i = 0; i < FrameSamples; i++)
            {
                energy += pending[i] * pending[i];
            }

            float rms = Mathf.Sqrt(energy / FrameSamples);
            if (rms > Gate)
            {
                holdOpen = 0.3f;
            }

            bool send = !Muted || pushToTalk;
            if (send && (holdOpen > 0f || pushToTalk && rms > Gate * 0.5f))
            {
                byte[] frame = new byte[FrameSamples];
                for (int i = 0; i < FrameSamples; i++)
                {
                    frame[i] = Encode(pending[i]);
                }

                VoiceRpc(frame, mode);
                lastHeard = Time.time;
                lastMode = mode;
                if (IsServer)
                {
                    ServerVoiceNoise(mode, rms);
                }
            }

            holdOpen -= FrameSamples / (float)SampleRate;
            pending.RemoveRange(0, FrameSamples);
        }
    }

    [Rpc(SendTo.NotMe, InvokePermission = RpcInvokePermission.Owner, Delivery = RpcDelivery.Unreliable)]
    private void VoiceRpc(byte[] frame, byte mode)
    {
        if (frame == null || frame.Length != FrameSamples)
        {
            return;
        }

        lastHeard = Time.time;
        lastMode = mode;
        if (IsServer)
        {
            float energy = 0f;
            for (int i = 0; i < frame.Length; i += 4)
            {
                float sample = Decode(frame[i]);
                energy += sample * sample;
            }

            ServerVoiceNoise(mode, Mathf.Sqrt(energy / (frame.Length / 4f)));
        }

        Receive(frame, mode);
    }

    private void ServerVoiceNoise(byte mode, float rms)
    {
        if (mode == ModeWhisper || health != null && (health.IsGhost || health.IsDown))
        {
            return;
        }

        float loud = Mathf.Clamp01(rms * 8f);
        float radius = (Megaphone() ? 30f : 9f) * (0.5f + loud);
        Stealth.MakeNoise(transform.position + Vector3.up, radius);
    }

    private bool Megaphone()
    {
        LootItem active = carry != null ? carry.ActiveItem() : null;
        return active != null && active.Kind == ItemKind.Megaphone;
    }

    private bool SpeakerGone => health != null && (health.IsGhost || health.IsDown);

    private static bool ListenerGone()
    {
        PlayerNetwork local = PlayerNetwork.Local;
        PlayerHealth listener = local != null ? local.GetComponent<PlayerHealth>() : null;
        return listener != null && (listener.IsGhost || listener.IsDown);
    }

    private void Receive(byte[] frame, byte mode)
    {
        if (proximity == null)
        {
            return;
        }

        bool speakerGone = SpeakerGone;
        bool listenerGone = ListenerGone();
        Stream target = mode == ModeWalkie && !speakerGone ? radio : proximity;
        float gain = OutputVolume;
        if (speakerGone)
        {
            if (!listenerGone && (downSince < 0f || Time.time - downSince > GhostToLivingSeconds))
            {
                return;
            }

            target = radio;
            gain *= listenerGone ? 1f : 0.45f;
        }
        else if (mode != ModeWalkie && Megaphone())
        {
            gain *= 1.6f;
        }

        bool crackle = target == radio && !speakerGone;
        lock (target.Samples)
        {
            for (int i = 0; i < frame.Length; i++)
            {
                float sample = Decode(frame[i]) * gain;
                if (crackle)
                {
                    target.Crackle = Mathf.Lerp(target.Crackle, (float)noise.NextDouble() * 2f - 1f, 0.6f);
                    sample = Mathf.Clamp(sample * 1.3f, -0.8f, 0.8f) + target.Crackle * 0.018f + (noise.NextDouble() < 0.002 ? 0.12f : 0f);
                }

                target.Samples.Enqueue(Mathf.Clamp(sample, -1f, 1f));
            }

            while (target.Samples.Count > SampleRate / 3)
            {
                target.Samples.Dequeue();
            }
        }
    }

    private void UpdateListening()
    {
        bool gone = SpeakerGone;
        if (gone && downSince < 0f)
        {
            downSince = Time.time;
        }
        else if (!gone)
        {
            downSince = -1f;
        }

        if (proximity == null)
        {
            return;
        }

        bool megaphone = Megaphone();
        float range = lastMode == ModeWhisper ? WhisperRange : megaphone ? MegaphoneRange : TalkRange;
        proximity.Source.maxDistance = range;
        proximity.Source.spatialBlend = 1f;
        proximity.Source.volume = SoundSettings.Voice;
        radio.Source.volume = SoundSettings.Voice;
    }

    private void OnGUI()
    {
        if (!IsOwner)
        {
            return;
        }

        if (style == null)
        {
            style = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 13 };
        }

        string text;
        if (micClip == null)
        {
            text = "No microphone found";
        }
        else if (walkieAction.IsPressed() || GamepadInput.WalkieHeld)
        {
            text = "WALKIE: everyone hears you";
        }
        else if (whisperAction.IsPressed())
        {
            text = "Whispering (monsters can't hear)";
        }
        else
        {
            text = Muted ? "Mic muted (M)   hold Z whisper   hold V walkie" : (Speaking ? "Talking nearby (monsters can hear)" : "Mic open (M mutes)   hold Z whisper   hold V walkie");
        }

        style.normal.textColor = Speaking ? new Color(0.6f, 1f, 0.7f) : new Color(1f, 1f, 1f, 0.6f);
        GUI.Label(new Rect(Screen.width * 0.5f - 240f, Screen.height - 28f, 480f, 22f), text, style);
    }

    private static byte Encode(float value)
    {
        int sample = Mathf.Clamp((int)(value * 32767f), -32767, 32767);
        int sign = sample < 0 ? 0x80 : 0;
        if (sample < 0)
        {
            sample = -sample;
        }

        sample = Mathf.Min(sample + 132, 32635);
        int exponent = 7;
        for (int mask = 0x4000; (sample & mask) == 0 && exponent > 0; mask >>= 1)
        {
            exponent--;
        }

        int mantissa = (sample >> (exponent + 3)) & 0x0F;
        return (byte)~(sign | (exponent << 4) | mantissa);
    }

    private static float Decode(byte value)
    {
        int u = ~value & 0xFF;
        int sign = u & 0x80;
        int exponent = (u >> 4) & 0x07;
        int mantissa = u & 0x0F;
        int sample = ((mantissa << 3) + 132) << exponent;
        sample -= 132;
        return (sign != 0 ? -sample : sample) / 32768f;
    }
}
