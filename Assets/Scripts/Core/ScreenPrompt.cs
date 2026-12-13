using UnityEngine;

public class ScreenPrompt : MonoBehaviour
{
    private static ScreenPrompt instance;
    private static string text = string.Empty;
    private static Color color = Color.white;
    private static int shownFrame = -10;
    private GUIStyle style;

    public static void Show(string message, Color tint)
    {
        if (string.IsNullOrEmpty(message))
        {
            return;
        }

        if (instance == null)
        {
            GameObject holder = new GameObject("ScreenPrompt");
            DontDestroyOnLoad(holder);
            instance = holder.AddComponent<ScreenPrompt>();
        }

        text = PadPrompts.Translate(message);
        color = tint;
        shownFrame = Time.frameCount;
    }

    private void OnGUI()
    {
        if (Time.frameCount - shownFrame > 1 || string.IsNullOrEmpty(text))
        {
            return;
        }

        style ??= new GUIStyle(GUI.skin.label) { fontSize = 17, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
        Rect area = new Rect(0f, Screen.height * 0.62f, Screen.width, 50f);
        style.normal.textColor = new Color(0f, 0f, 0f, 0.75f);
        GUI.Label(new Rect(area.x + 1.5f, area.y + 1.5f, area.width, area.height), text, style);
        style.normal.textColor = color;
        GUI.Label(area, text, style);
    }
}
