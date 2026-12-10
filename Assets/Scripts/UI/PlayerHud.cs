using UnityEngine;
using UnityEngine.UI;

public class PlayerHud : MonoBehaviour
{
    [SerializeField] private PlayerHealth health;
    [SerializeField] private Color fullColor = new Color(0.2f, 0.85f, 0.3f);
    [SerializeField] private Color emptyColor = new Color(0.15f, 0.15f, 0.15f, 0.8f);
    [SerializeField] private Color flashColor = new Color(1f, 0f, 0f, 0.45f);
    [SerializeField] private float flashFadeTime = 0.4f;

    private Image[] segments;
    private Image flash;
    private Text scoreText;
    private MissionState mission;
    private float flashTimer;

    private void Awake()
    {
        if (health == null)
        {
            health = GetComponent<PlayerHealth>();
        }
    }

    private void Start()
    {
        BuildHud();

        if (health != null)
        {
            health.Damaged += OnDamaged;
            health.Downed += OnDowned;
        }

        mission = MissionState.Instance;
        if (mission != null)
        {
            mission.ScoreChanged += RefreshScore;
        }

        RefreshHealth();
        RefreshScore();
    }

    private void OnDestroy()
    {
        if (health != null)
        {
            health.Damaged -= OnDamaged;
            health.Downed -= OnDowned;
        }

        if (mission != null)
        {
            mission.ScoreChanged -= RefreshScore;
        }
    }

    private void Update()
    {
        if (flash == null || health == null || health.IsDown || flashTimer <= 0f)
        {
            return;
        }

        flashTimer -= Time.deltaTime;
        Color color = flashColor;
        color.a = flashColor.a * Mathf.Clamp01(flashTimer / flashFadeTime);
        flash.color = color;
    }

    private void OnDamaged()
    {
        flashTimer = flashFadeTime;
        flash.color = flashColor;
        RefreshHealth();
    }

    private void OnDowned()
    {
        Color color = flashColor;
        color.a = 0.6f;
        flash.color = color;
    }

    private void RefreshHealth()
    {
        if (health == null || segments == null)
        {
            return;
        }

        for (int i = 0; i < segments.Length; i++)
        {
            segments[i].color = i < health.HitsLeft ? fullColor : emptyColor;
        }
    }

    private void RefreshScore()
    {
        if (scoreText == null)
        {
            return;
        }

        int score = mission != null ? mission.Score : 0;
        scoreText.text = "Score: " + score;
    }

    private void BuildHud()
    {
        GameObject canvasObject = new GameObject("HUD");
        canvasObject.transform.SetParent(transform, false);
        Canvas canvas = canvasObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        CanvasScaler scaler = canvasObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        flash = CreateImage("DamageFlash", canvasObject.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        flash.color = Color.clear;
        flash.raycastTarget = false;

        int count = health != null ? health.MaxHits : 5;
        float segmentWidth = 60f;
        float gap = 8f;
        float barWidth = count * segmentWidth + (count + 1) * gap;
        Image background = CreateImage("HealthBar", canvasObject.transform, Vector2.zero, Vector2.zero, new Vector2(40f, 40f), new Vector2(40f + barWidth, 40f + 36f));
        background.color = new Color(0f, 0f, 0f, 0.5f);

        segments = new Image[count];
        for (int i = 0; i < count; i++)
        {
            float left = gap + i * (segmentWidth + gap);
            segments[i] = CreateImage("Segment_" + (i + 1), background.transform, Vector2.zero, Vector2.zero, new Vector2(left, gap), new Vector2(left + segmentWidth, 36f - gap));
        }

        GameObject textObject = new GameObject("Score");
        textObject.transform.SetParent(canvasObject.transform, false);
        RectTransform textRect = textObject.AddComponent<RectTransform>();
        textRect.anchorMin = Vector2.one;
        textRect.anchorMax = Vector2.one;
        textRect.pivot = Vector2.one;
        textRect.anchoredPosition = new Vector2(-40f, -30f);
        textRect.sizeDelta = new Vector2(400f, 60f);
        scoreText = textObject.AddComponent<Text>();
        scoreText.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        scoreText.fontSize = 40;
        scoreText.fontStyle = FontStyle.Bold;
        scoreText.alignment = TextAnchor.UpperRight;
        scoreText.color = Color.white;
        scoreText.raycastTarget = false;
        Outline outline = textObject.AddComponent<Outline>();
        outline.effectColor = Color.black;
        outline.effectDistance = new Vector2(2f, -2f);
    }

    private static Image CreateImage(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax)
    {
        GameObject imageObject = new GameObject(name);
        imageObject.transform.SetParent(parent, false);
        RectTransform rect = imageObject.AddComponent<RectTransform>();
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.offsetMin = offsetMin;
        rect.offsetMax = offsetMax;
        Image image = imageObject.AddComponent<Image>();
        image.raycastTarget = false;
        return image;
    }
}
