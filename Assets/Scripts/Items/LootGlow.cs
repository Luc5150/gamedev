using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

public class LootGlow : MonoBehaviour
{
    public const float Duration = 5f;
    private const float FadeIn = 0.25f;
    private const float FadeOut = 1.6f;

    private LootItem item;
    private readonly List<GameObject> shells = new List<GameObject>();
    private Material shellMaterial;
    private Light halo;
    private Color color;
    private float timer;
    private float length;

    public bool Glowing => timer > 0f;

    public static bool IsGlowing(LootItem item)
    {
        return item != null && item.TryGetComponent(out LootGlow glow) && glow.Glowing;
    }

    public static void Show(LootItem item, Color color, float seconds = Duration)
    {
        if (item == null || item.Visual == null)
        {
            return;
        }

        if (!item.TryGetComponent(out LootGlow glow))
        {
            glow = item.gameObject.AddComponent<LootGlow>();
            glow.item = item;
            glow.Build();
        }

        glow.Begin(color, seconds);
    }

    private void Build()
    {
        shellMaterial = HazeKit.Make("LootGlow", Color.black, false, true, null);
        foreach (MeshFilter filter in item.Visual.GetComponentsInChildren<MeshFilter>(true))
        {
            if (filter.sharedMesh == null || !filter.TryGetComponent(out MeshRenderer source))
            {
                continue;
            }

            Vector3 size = source.bounds.size;
            float smallest = Mathf.Max(0.02f, Mathf.Min(size.x, Mathf.Min(size.y, size.z)));
            float grow = 1f + Mathf.Clamp(0.06f / smallest, 0.04f, 0.3f);
            GameObject shell = new GameObject("GlowShell");
            shell.transform.SetParent(filter.transform, false);
            shell.transform.localScale = Vector3.one * grow;
            shell.AddComponent<MeshFilter>().sharedMesh = filter.sharedMesh;
            MeshRenderer renderer = shell.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = shellMaterial;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            shells.Add(shell);
        }

        GameObject light = new GameObject("GlowHalo");
        light.transform.SetParent(transform, false);
        light.transform.position = item.Shape != null ? item.Shape.bounds.center : transform.position;
        halo = light.AddComponent<Light>();
        halo.type = LightType.Point;
        halo.range = 3.2f;
        halo.shadows = LightShadows.None;
        halo.renderingLayerMask = -1;
        SetShown(false);
    }

    private void Begin(Color tint, float seconds)
    {
        color = tint;
        length = Mathf.Max(FadeIn + FadeOut, seconds);
        timer = length;
        halo.color = tint;
        SetShown(true);
        Apply();
    }

    private void Update()
    {
        if (timer <= 0f)
        {
            return;
        }

        timer -= Time.deltaTime;
        if (timer <= 0f || item == null || item.IsHeld || item.Stowed)
        {
            timer = 0f;
            SetShown(false);
            return;
        }

        Apply();
    }

    private void Apply()
    {
        float elapsed = length - timer;
        float fade = Mathf.Min(Mathf.Clamp01(elapsed / FadeIn), Mathf.Clamp01(timer / FadeOut));
        float breathe = 0.8f + 0.2f * Mathf.Sin(elapsed * 4.5f);
        float strength = fade * breathe;
        shellMaterial.SetColor("_Color", new Color(color.r * 0.45f * strength, color.g * 0.45f * strength, color.b * 0.45f * strength, 1f));
        halo.intensity = 1.4f * strength;
    }

    private void SetShown(bool shown)
    {
        foreach (GameObject shell in shells)
        {
            if (shell != null)
            {
                shell.SetActive(shown);
            }
        }

        if (halo != null)
        {
            halo.enabled = shown;
        }
    }

    private void OnDestroy()
    {
        if (shellMaterial != null)
        {
            Destroy(shellMaterial);
        }
    }
}
