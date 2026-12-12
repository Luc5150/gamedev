using System.Collections.Generic;
using UnityEngine;

public class HazardFx : MonoBehaviour
{
    private class PopupEntry
    {
        public string Text;
        public Color Color;
        public float Timer;
    }

    private static HazardFx instance;

    private float flash;
    private float deafen;
    private float shakeCooldown;
    private readonly List<PopupEntry> popups = new List<PopupEntry>();
    private Texture2D white;
    private GUIStyle popupStyle;

    private static HazardFx Instance
    {
        get
        {
            if (instance == null)
            {
                instance = new GameObject("HazardFx").AddComponent<HazardFx>();
                DontDestroyOnLoad(instance.gameObject);
            }

            return instance;
        }
    }

    public static void Flash(float strength)
    {
        HazardFx fx = Instance;
        fx.flash = Mathf.Max(fx.flash, Mathf.Clamp01(strength) * 4.5f);
        fx.deafen = Mathf.Max(fx.deafen, Mathf.Clamp01(strength) * 5f);
        SynthSounds.Play2D("ring", 0.35f * Mathf.Clamp01(strength));
    }

    public static void Shake(float strength, float seconds)
    {
        if (PlayerGear.Local != null)
        {
            PlayerGear.Local.Shake(strength, seconds);
        }
    }

    public static void Popup(string text, Color color)
    {
        HazardFx fx = Instance;
        fx.popups.Add(new PopupEntry { Text = text, Color = color, Timer = 2.8f });
        if (fx.popups.Count > 3)
        {
            fx.popups.RemoveAt(0);
        }
    }

    private void Update()
    {
        float deltaTime = Time.unscaledDeltaTime;
        flash = Mathf.Max(0f, flash - deltaTime);
        deafen = Mathf.Max(0f, deafen - deltaTime);
        AudioListener.volume = SoundSettings.Master * (deafen > 0f ? Mathf.Lerp(1f, 0.08f, Mathf.Clamp01(deafen / 2.5f)) : 1f);
        for (int i = popups.Count - 1; i >= 0; i--)
        {
            popups[i].Timer -= deltaTime;
            if (popups[i].Timer <= 0f)
            {
                popups.RemoveAt(i);
            }
        }
    }

    private void OnGUI()
    {
        if (flash > 0f)
        {
            if (white == null)
            {
                white = Texture2D.whiteTexture;
            }

            Color previous = GUI.color;
            GUI.color = new Color(1f, 1f, 0.95f, Mathf.Clamp01(flash / 2f));
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), white);
            GUI.color = previous;
        }

        if (popups.Count == 0)
        {
            return;
        }

        if (popupStyle == null)
        {
            popupStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 26, fontStyle = FontStyle.Bold };
        }

        for (int i = 0; i < popups.Count; i++)
        {
            PopupEntry popup = popups[i];
            popupStyle.normal.textColor = new Color(popup.Color.r, popup.Color.g, popup.Color.b, Mathf.Clamp01(popup.Timer));
            GUI.Label(new Rect(0f, Screen.height * 0.22f + i * 34f, Screen.width, 34f), popup.Text, popupStyle);
        }
    }
}
