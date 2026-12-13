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
    private Image staminaBack;
    private RectTransform staminaFill;
    private Text toolText;
    private string shownTool;
    private PlayerMotor motor;
    private PlayerGrapple grapple;
    private Text scoreText;
    private int shownScore = -1;
    private bool downShown;
    private float flashTimer;

    private void Awake()
    {
        if (health == null)
        {
            health = GetComponent<PlayerHealth>();
        }

        motor = GetComponent<PlayerMotor>();
        grapple = GetComponent<PlayerGrapple>();
    }

    private void Start()
    {
        BuildHud();

        if (health != null)
        {
            health.Damaged += OnDamaged;
            health.Changed += RefreshHealth;
        }

        RefreshHealth();
        RefreshScore();
    }

    private void OnDestroy()
    {
        if (health != null)
        {
            health.Damaged -= OnDamaged;
            health.Changed -= RefreshHealth;
        }
    }

    private void Update()
    {
        RefreshScore();
        RefreshStamina();
        RefreshTool();

        if (flash == null || health == null)
        {
            return;
        }

        if (health.IsDown)
        {
            flash.color = Color.clear;
            return;
        }

        if (flashTimer <= 0f)
        {
            flash.color = Color.clear;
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

        MissionState mission = MissionState.Instance;
        int score = mission != null ? mission.Score : 0;
        if (score == shownScore && downShown == IsDown)
        {
            return;
        }

        shownScore = score;
        downShown = IsDown;
        scoreText.text = downShown ? PadPrompts.Translate("You are down. A teammate can hold E next to you, or carry you onto a toll booth pad.") : string.Empty;
    }

    private void RefreshStamina()
    {
        if (staminaBack == null || motor == null)
        {
            return;
        }

        float amount = motor.Stamina01;
        bool show = motor.IsClimbing || amount < 0.999f;
        staminaBack.enabled = show;
        staminaFill.gameObject.SetActive(show);
        staminaFill.anchorMax = new Vector2(Mathf.Clamp01(amount), 1f);
    }

    private void RefreshTool()
    {
        if (toolText == null)
        {
            return;
        }

        string text = string.Empty;
        if (grapple != null && grapple.HasGrapple)
        {
            text = grapple.Cooldown01 > 0f ? "Grapple recharging..." : "Grapple ready (Q)";
        }

        if (text != shownTool)
        {
            shownTool = text;
            toolText.text = text;
        }
    }

    private bool IsDown => health != null && health.IsDown;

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

        staminaBack = CreateImage("StaminaBar", canvasObject.transform, Vector2.zero, Vector2.zero, new Vector2(40f, 84f), new Vector2(40f + barWidth, 100f));
        staminaBack.color = new Color(0f, 0f, 0f, 0.5f);
        Image fill = CreateImage("StaminaFill", staminaBack.transform, Vector2.zero, Vector2.one, new Vector2(3f, 3f), new Vector2(-3f, -3f));
        fill.color = new Color(1f, 0.8f, 0.15f);
        staminaFill = fill.rectTransform;
        staminaBack.enabled = false;
        staminaFill.gameObject.SetActive(false);

        GameObject toolObject = new GameObject("Tool");
        toolObject.transform.SetParent(canvasObject.transform, false);
        RectTransform toolRect = toolObject.AddComponent<RectTransform>();
        toolRect.anchorMin = Vector2.zero;
        toolRect.anchorMax = Vector2.zero;
        toolRect.pivot = Vector2.zero;
        toolRect.anchoredPosition = new Vector2(40f, 108f);
        toolRect.sizeDelta = new Vector2(600f, 50f);
        toolText = toolObject.AddComponent<Text>();
        toolText.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        toolText.fontSize = 30;
        toolText.color = new Color(0.6f, 0.9f, 1f);
        toolText.raycastTarget = false;
        toolObject.AddComponent<Outline>().effectColor = Color.black;

        GameObject textObject = new GameObject("Score");
        textObject.transform.SetParent(canvasObject.transform, false);
        RectTransform textRect = textObject.AddComponent<RectTransform>();
        textRect.anchorMin = Vector2.one;
        textRect.anchorMax = Vector2.one;
        textRect.pivot = Vector2.one;
        textRect.anchoredPosition = new Vector2(-40f, -30f);
        textRect.sizeDelta = new Vector2(700f, 120f);
        scoreText = textObject.AddComponent<Text>();
        scoreText.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        scoreText.fontSize = 40;
        scoreText.fontStyle = FontStyle.Bold;
        scoreText.alignment = TextAnchor.UpperRight;
        scoreText.horizontalOverflow = HorizontalWrapMode.Wrap;
        scoreText.verticalOverflow = VerticalWrapMode.Overflow;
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
