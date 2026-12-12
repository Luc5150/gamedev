using UnityEngine;

public class LevelAwards : MonoBehaviour
{
    private const float ShowSeconds = 9f;

    private static LevelAwards instance;
    private string[] lines = new string[0];
    private float timer;
    private GUIStyle titleStyle;
    private GUIStyle nameStyle;
    private GUIStyle whyStyle;
    private GUIStyle headStyle;

    public static void Show(string text)
    {
        if (instance == null)
        {
            instance = new GameObject("LevelAwards").AddComponent<LevelAwards>();
            DontDestroyOnLoad(instance.gameObject);
        }

        instance.lines = text.Trim().Split('\n');
        instance.timer = ShowSeconds;
        SynthSounds.Play2D("sparkle", 0.6f, 1f);
    }

    public static void Hide()
    {
        if (instance != null)
        {
            instance.timer = 0f;
        }
    }

    private void Update()
    {
        if (timer > 0f)
        {
            timer -= Time.deltaTime;
        }
    }

    private void OnGUI()
    {
        if (timer <= 0f || lines.Length == 0)
        {
            return;
        }

        headStyle ??= new GUIStyle(GUI.skin.label) { fontSize = 22, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
        titleStyle ??= new GUIStyle(GUI.skin.label) { fontSize = 20, fontStyle = FontStyle.Bold };
        nameStyle ??= new GUIStyle(GUI.skin.label) { fontSize = 16, fontStyle = FontStyle.Bold };
        whyStyle ??= new GUIStyle(GUI.skin.label) { fontSize = 14, fontStyle = FontStyle.Italic };
        headStyle.normal.textColor = new Color(0.32f, 0.18f, 0.1f);
        titleStyle.normal.textColor = new Color(0.6f, 0.2f, 0.1f);
        nameStyle.normal.textColor = new Color(0.25f, 0.15f, 0.1f);
        whyStyle.normal.textColor = new Color(0.35f, 0.25f, 0.18f);

        float alpha = Mathf.Clamp01(timer);
        Color old = GUI.color;
        GUI.color = new Color(1f, 1f, 1f, alpha);
        float width = 460f;
        float rowHeight = 54f;
        float height = 70f + lines.Length * rowHeight;
        Rect area = new Rect((Screen.width - width) * 0.5f, Screen.height * 0.3f, width, height);
        Texture2D paper = Texture2D.whiteTexture;
        GUI.color = new Color(0.96f, 0.9f, 0.74f, alpha);
        GUI.DrawTexture(area, paper);
        GUI.color = new Color(0.86f, 0.74f, 0.52f, alpha);
        GUI.DrawTexture(new Rect(area.x, area.y, width, 46f), paper);
        GUI.color = new Color(1f, 1f, 1f, alpha);
        GUI.Label(new Rect(area.x, area.y + 6f, width, 34f), "END OF THE LINE AWARDS", headStyle);
        for (int i = 0; i < lines.Length; i++)
        {
            string[] parts = lines[i].Split('|');
            if (parts.Length < 3)
            {
                continue;
            }

            float y = area.y + 58f + i * rowHeight;
            GUI.Label(new Rect(area.x + 18f, y, width - 36f, 26f), parts[1], titleStyle);
            GUI.Label(new Rect(area.x + 230f, y + 3f, width - 248f, 24f), parts[0], nameStyle);
            GUI.Label(new Rect(area.x + 18f, y + 24f, width - 36f, 22f), parts[2], whyStyle);
        }

        GUI.color = old;
    }
}
