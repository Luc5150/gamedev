using UnityEngine;

public static class JoinCodePad
{
    private const string Keys = "ABCDEFGHJKLMNPQRSTUVWXYZ0123456789.:";
    private const int PerRow = 12;

    public static string Draw(string current, int maxLength)
    {
        if (!GamepadInput.Present)
        {
            return current;
        }

        current ??= string.Empty;
        GUILayout.Label("Controller: move the pointer with the left stick, press A on letters to type.");
        for (int start = 0; start < Keys.Length; start += PerRow)
        {
            GUILayout.BeginHorizontal();
            for (int i = start; i < Mathf.Min(Keys.Length, start + PerRow); i++)
            {
                if (GUILayout.Button(Keys[i].ToString(), GUILayout.Height(30f)) && current.Length < maxLength)
                {
                    current += Keys[i];
                }
            }

            GUILayout.EndHorizontal();
        }

        GUILayout.BeginHorizontal();
        if (GUILayout.Button("Backspace", GUILayout.Height(30f)) && current.Length > 0)
        {
            current = current.Substring(0, current.Length - 1);
        }

        if (GUILayout.Button("Clear", GUILayout.Height(30f)))
        {
            current = string.Empty;
        }

        GUILayout.EndHorizontal();
        return current;
    }
}
