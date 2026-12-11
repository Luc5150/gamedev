using UnityEngine;

public static class DevScreen
{
    public static void DrawControls()
    {
        GUILayout.Label("DEV SETTINGS");
        GUILayout.Label("PLAYER (this PC, applies right away)");
        float walk = DevSettings.WalkSpeed;
        GUILayout.Label("Walk speed: " + walk.ToString("0.0"));
        float newWalk = Mathf.Round(GUILayout.HorizontalSlider(walk, 2f, 16f) * 10f) / 10f;
        if (!Mathf.Approximately(newWalk, walk))
        {
            DevSettings.WalkSpeed = newWalk;
        }

        float sprint = DevSettings.SprintMultiplier;
        GUILayout.Label("Sprint multiplier: x" + sprint.ToString("0.00") + "   (sprint speed " + (DevSettings.WalkSpeed * sprint).ToString("0.0") + ")");
        float newSprint = Mathf.Round(GUILayout.HorizontalSlider(sprint, 1f, 3f) * 20f) / 20f;
        if (!Mathf.Approximately(newSprint, sprint))
        {
            DevSettings.SprintMultiplier = newSprint;
        }

        float accel = DevSettings.GroundAcceleration;
        GUILayout.Label("Grip when speeding up: " + Mathf.RoundToInt(accel));
        float newAccel = Mathf.Round(GUILayout.HorizontalSlider(accel, 10f, 300f));
        if (!Mathf.Approximately(newAccel, accel))
        {
            DevSettings.GroundAcceleration = newAccel;
        }

        float decel = DevSettings.GroundDeceleration;
        GUILayout.Label("Grip when stopping or turning: " + Mathf.RoundToInt(decel));
        float newDecel = Mathf.Round(GUILayout.HorizontalSlider(decel, 10f, 400f));
        if (!Mathf.Approximately(newDecel, decel))
        {
            DevSettings.GroundDeceleration = newDecel;
        }

        float cave = DevSettings.CaveBrightness;
        GUILayout.Label("Cave brightness: x" + cave.ToString("0.0"));
        float newCave = Mathf.Round(GUILayout.HorizontalSlider(cave, 0.2f, 3f) * 10f) / 10f;
        if (!Mathf.Approximately(newCave, cave))
        {
            DevSettings.CaveBrightness = newCave;
        }

        PlayerNetwork local = PlayerNetwork.Local;
        PlayerHealth localHealth = local != null ? local.GetComponent<PlayerHealth>() : null;
        if (localHealth != null && GUILayout.Button(localHealth.IsGhost ? "Free cam: ON (click or press N to stop)" : "Free cam: OFF (click or press N to fly)"))
        {
            local.ToggleFreeCam();
        }

        GUILayout.Space(10f);
        GUILayout.Label("MONSTERS PER RUN (host's values, next run)");
        DevSettings.RedEnemies = CountSlider("Red chasers", DevSettings.RedEnemies, 40);
        DevSettings.Slimes = CountSlider("Slimes", DevSettings.Slimes, 10);
        DevSettings.Stalkers = CountSlider("Stalkers", DevSettings.Stalkers, 10);
        DevSettings.Turrets = CountSlider("Turrets", DevSettings.Turrets, 20);
        ToolSettings.DrawControls();
        TrainSettings.DrawControls();

        GUILayout.Space(10f);
        if (GUILayout.Button("Reset to defaults"))
        {
            ToolSettings.ResetToDefaults();
            TrainSettings.ResetToDefaults();
            DevSettings.ResetToDefaults();
        }

        GUILayout.Label("Saved on this PC.");
    }


    private static int CountSlider(string label, int value, int max)
    {
        GUILayout.Label(label + ": " + value);
        return Mathf.RoundToInt(GUILayout.HorizontalSlider(value, 0f, max));
    }
}
