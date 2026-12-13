using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.InputSystem;

public class PadPrompts : MonoBehaviour
{
    private static readonly Dictionary<string, string> Buttons = new Dictionary<string, string>
    {
        { "E", "X" },
        { "X", "LB+X" },
        { "Space", "A" },
        { "Q", "RB" },
        { "T", "D-pad down" },
        { "Y", "LB+R3" },
        { "O", "LB+L3" },
        { "G", "LB+A" },
        { "H", "A" },
        { "F", "Y" },
        { "P", "Select" },
        { "J", "LB+RB" },
        { "M", "LB+D-pad up" },
        { "Z", "LB+D-pad down" },
        { "V", "LB+Y" },
        { "Click", "RT" },
        { "click", "RT" },
        { "right mouse", "R3" }
    };

    private static readonly Regex Pattern = new Regex(@"(?<![A-Za-z])(E|X|Space|Q|T|Y|O|G|H|F|P|J|M|Z|V|Click|click|right mouse)(?![A-Za-z])", RegexOptions.Compiled);

    private static bool padActive;

    public static bool PadActive => padActive && Gamepad.current != null;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Create()
    {
        GameObject holder = new GameObject("PadPrompts");
        DontDestroyOnLoad(holder);
        holder.AddComponent<PadPrompts>();
    }

    public static string Translate(string text)
    {
        if (!PadActive || string.IsNullOrEmpty(text))
        {
            return text;
        }

        return Pattern.Replace(text, match => Buttons[match.Value]);
    }

    private void Update()
    {
        Gamepad pad = Gamepad.current;
        if (pad != null)
        {
            bool padUsed = pad.leftStick.ReadValue().sqrMagnitude > 0.1f || pad.rightStick.ReadValue().sqrMagnitude > 0.1f;
            foreach (var control in pad.allControls)
            {
                if (control is UnityEngine.InputSystem.Controls.ButtonControl button && button.isPressed)
                {
                    padUsed = true;
                    break;
                }
            }

            if (padUsed)
            {
                padActive = true;
                return;
            }
        }

        Keyboard keyboard = Keyboard.current;
        Mouse mouse = Mouse.current;
        if ((keyboard != null && keyboard.anyKey.isPressed) || (mouse != null && (mouse.delta.ReadValue().sqrMagnitude > 4f || mouse.leftButton.isPressed || mouse.rightButton.isPressed)))
        {
            padActive = false;
        }
    }
}
