using UnityEngine;
using UnityEngine.InputSystem;

public class DevScreen : MonoBehaviour
{
    private bool open;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void CreateOnStart()
    {
        GameObject holder = new GameObject("DevScreen");
        DontDestroyOnLoad(holder);
        holder.AddComponent<DevScreen>();
    }

    private void Update()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard != null && keyboard.f1Key.wasPressedThisFrame)
        {
            SetOpen(!open);
        }
    }

    private void OnDisable()
    {
        PlayerInputReader.DevScreenOpen = false;
    }

    private void SetOpen(bool value)
    {
        open = value;
        PlayerInputReader.DevScreenOpen = open;
        if (open)
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
        else
        {
            DevSettings.Save();
        }
    }

    private void OnGUI()
    {
        if (!open)
        {
            return;
        }

        float scale = Mathf.Max(1f, Screen.height / 720f);
        GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));

        GUILayout.BeginArea(new Rect(10f, 60f, 340f, 230f), GUI.skin.box);
        GUILayout.Label("DEV SCREEN   (F1 to close)");
        GUILayout.Space(8f);

        float walk = DevSettings.WalkSpeed;
        GUILayout.Label("Walk speed: " + walk.ToString("0.0"));
        float newWalk = Mathf.Round(GUILayout.HorizontalSlider(walk, 2f, 16f) * 10f) / 10f;
        if (!Mathf.Approximately(newWalk, walk))
        {
            DevSettings.WalkSpeed = newWalk;
        }

        GUILayout.Space(10f);
        float sprint = DevSettings.SprintMultiplier;
        GUILayout.Label("Sprint multiplier: x" + sprint.ToString("0.00") + "   (sprint speed " + (DevSettings.WalkSpeed * sprint).ToString("0.0") + ")");
        float newSprint = Mathf.Round(GUILayout.HorizontalSlider(sprint, 1f, 3f) * 20f) / 20f;
        if (!Mathf.Approximately(newSprint, sprint))
        {
            DevSettings.SprintMultiplier = newSprint;
        }

        GUILayout.Space(14f);
        if (GUILayout.Button("Reset to defaults"))
        {
            DevSettings.ResetToDefaults();
        }

        GUILayout.Label("Saved on this PC. Changes apply right away.");
        GUILayout.EndArea();
    }
}
