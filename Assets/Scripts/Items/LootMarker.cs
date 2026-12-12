using System.Collections.Generic;
using UnityEngine;

public class LootMarker : MonoBehaviour
{
    public const float Duration = 5f;
    private const float FadeIn = 0.2f;
    private const float FadeOut = 1.2f;
    private const float Focus = 0.4f;
    private const int TextureSize = 128;

    private class Mark
    {
        public LootItem Item;
        public Color Color;
        public float Length;
        public float Timer;
        public float Spin;
    }

    private static LootMarker instance;
    private static Texture2D irisTexture;
    private readonly List<Mark> marks = new List<Mark>();

    public static bool IsMarked(LootItem item)
    {
        if (instance == null || item == null)
        {
            return false;
        }

        foreach (Mark mark in instance.marks)
        {
            if (mark.Item == item && mark.Timer > 0f)
            {
                return true;
            }
        }

        return false;
    }

    public static void Show(LootItem item, Color color, float seconds = Duration)
    {
        if (item == null)
        {
            return;
        }

        if (instance == null)
        {
            instance = new GameObject("LootMarkers").AddComponent<LootMarker>();
        }

        instance.Add(item, color, seconds);
    }

    private void Add(LootItem item, Color color, float seconds)
    {
        Mark mark = marks.Find(existing => existing.Item == item);
        if (mark == null)
        {
            mark = new Mark { Item = item, Spin = Random.Range(0f, 360f) };
            marks.Add(mark);
        }

        color.a = 1f;
        mark.Color = color;
        mark.Length = Mathf.Max(FadeIn + FadeOut, seconds);
        mark.Timer = mark.Length;
    }

    private void Update()
    {
        for (int i = marks.Count - 1; i >= 0; i--)
        {
            Mark mark = marks[i];
            mark.Timer -= Time.deltaTime;
            mark.Spin += Time.deltaTime * 25f;
            if (mark.Timer <= 0f || mark.Item == null || mark.Item.IsHeld || mark.Item.Stowed)
            {
                marks.RemoveAt(i);
            }
        }
    }

    private void OnGUI()
    {
        if (Event.current.type != EventType.Repaint || marks.Count == 0)
        {
            return;
        }

        Camera view = ViewCamera();
        if (view == null)
        {
            return;
        }

        Texture2D texture = Iris();
        Matrix4x4 savedMatrix = GUI.matrix;
        Color savedColor = GUI.color;
        GUI.depth = 20;
        foreach (Mark mark in marks)
        {
            if (!ScreenCircle(view, mark.Item, out Vector2 center, out float radius))
            {
                continue;
            }

            float elapsed = mark.Length - mark.Timer;
            float fade = Mathf.Min(Mathf.Clamp01(elapsed / FadeIn), Mathf.Clamp01(mark.Timer / FadeOut));
            float settle = Mathf.Clamp01(elapsed / Focus);
            float squeeze = Mathf.Lerp(2.4f, 1f, 1f - (1f - settle) * (1f - settle) * (1f - settle));
            float breathe = 1f + 0.05f * Mathf.Sin(elapsed * 3.2f);
            float size = radius * 2f * squeeze * breathe;
            Color tint = mark.Color;
            tint.a = fade * 0.9f;
            GUI.matrix = Matrix4x4.identity;
            GUIUtility.RotateAroundPivot(mark.Spin, center);
            GUI.color = tint;
            GUI.DrawTexture(new Rect(center.x - size * 0.5f, center.y - size * 0.5f, size, size), texture);
        }

        GUI.matrix = savedMatrix;
        GUI.color = savedColor;
    }

    private static Camera ViewCamera()
    {
        if (PlayerGear.Local != null)
        {
            Camera active = PlayerGear.Local.ActiveCamera;
            if (active != null && active.isActiveAndEnabled)
            {
                return active;
            }
        }

        return Camera.main;
    }

    private static bool ScreenCircle(Camera view, LootItem item, out Vector2 center, out float radius)
    {
        center = Vector2.zero;
        radius = 0f;
        Bounds bounds = item.Shape != null && item.Shape.enabled ? item.Shape.bounds : new Bounds(item.transform.position, Vector3.one * 0.5f);
        Vector3 middle = view.WorldToScreenPoint(bounds.center);
        if (middle.z <= 0.1f)
        {
            return false;
        }

        float extent = 0f;
        Vector3 size = bounds.extents;
        for (int i = 0; i < 8; i++)
        {
            Vector3 corner = bounds.center + new Vector3((i & 1) == 0 ? -size.x : size.x, (i & 2) == 0 ? -size.y : size.y, (i & 4) == 0 ? -size.z : size.z);
            Vector3 point = view.WorldToScreenPoint(corner);
            if (point.z <= 0.1f)
            {
                continue;
            }

            extent = Mathf.Max(extent, Vector2.Distance(new Vector2(point.x, point.y), new Vector2(middle.x, middle.y)));
        }

        radius = Mathf.Clamp(extent * 1.3f, Screen.height * 0.035f, Screen.height * 0.3f);
        center = new Vector2(middle.x, Screen.height - middle.y);
        return center.x > -radius && center.x < Screen.width + radius && center.y > -radius && center.y < Screen.height + radius;
    }

    private static Texture2D Iris()
    {
        if (irisTexture != null)
        {
            return irisTexture;
        }

        irisTexture = new Texture2D(TextureSize, TextureSize, TextureFormat.RGBA32, false);
        irisTexture.wrapMode = TextureWrapMode.Clamp;
        irisTexture.filterMode = FilterMode.Bilinear;
        Color[] pixels = new Color[TextureSize * TextureSize];
        float half = TextureSize * 0.5f;
        for (int y = 0; y < TextureSize; y++)
        {
            for (int x = 0; x < TextureSize; x++)
            {
                float dx = (x + 0.5f - half) / half;
                float dy = (y + 0.5f - half) / half;
                float distance = Mathf.Sqrt(dx * dx + dy * dy);
                float angle = Mathf.Atan2(dy, dx);
                float rim = Band(distance, 0.9f, 0.96f, 0.025f);
                float inner = Band(distance, 0.66f, 0.7f, 0.02f);
                float fibre = 0.5f + 0.5f * Mathf.Sin(angle * 28f + Mathf.Sin(angle * 5f) * 1.4f);
                float fibres = Band(distance, 0.7f, 0.9f, 0.03f) * Mathf.Lerp(0.15f, 0.75f, fibre * fibre);
                float notch = Mathf.Abs(Mathf.Sin(angle * 1.5f)) < 0.08f ? 0f : 1f;
                float alpha = Mathf.Clamp01(rim * notch + inner * 0.8f + fibres);
                pixels[y * TextureSize + x] = new Color(1f, 1f, 1f, alpha);
            }
        }

        irisTexture.SetPixels(pixels);
        irisTexture.Apply();
        return irisTexture;
    }

    private static float Band(float value, float from, float to, float soft)
    {
        return Mathf.Clamp01((value - from + soft) / soft) * Mathf.Clamp01((to + soft - value) / soft);
    }

    private void OnDestroy()
    {
        if (instance == this)
        {
            instance = null;
        }
    }
}
