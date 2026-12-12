using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

public static class GamepadInput
{
    public static float LookSpeed
    {
        get => PlayerPrefs.GetFloat("Pad_LookSpeed", 200f);
        set => PlayerPrefs.SetFloat("Pad_LookSpeed", Mathf.Clamp(value, 60f, 420f));
    }

    public static bool Present => Gamepad.current != null;

    public static bool Layer => Gamepad.current != null && Gamepad.current.leftShoulder.isPressed;

    private static bool Pressed(ButtonControl button, bool layer)
    {
        return button != null && button.wasPressedThisFrame && Layer == layer;
    }

    private static bool Held(ButtonControl button, bool layer)
    {
        return button != null && button.isPressed && Layer == layer;
    }

    public static bool Jump => Gamepad.current != null && Pressed(Gamepad.current.buttonSouth, false);
    public static bool JumpHeld => Gamepad.current != null && Held(Gamepad.current.buttonSouth, false);
    public static bool Sprint => Gamepad.current != null && Gamepad.current.leftStickButton.isPressed;
    public static bool Attack => Gamepad.current != null && Pressed(Gamepad.current.rightTrigger, false);
    public static bool Interact => Gamepad.current != null && Pressed(Gamepad.current.buttonWest, false);
    public static bool InteractHeld => Gamepad.current != null && Held(Gamepad.current.buttonWest, false);
    public static bool Climb => Gamepad.current != null && Gamepad.current.leftTrigger.isPressed;
    public static bool Grapple => Gamepad.current != null && Pressed(Gamepad.current.rightShoulder, false);
    public static bool Slide => Gamepad.current != null && Pressed(Gamepad.current.buttonEast, false);
    public static bool SlideHeld => Gamepad.current != null && Held(Gamepad.current.buttonEast, false);
    public static bool Leave => Gamepad.current != null && Pressed(Gamepad.current.buttonNorth, false);

    public static bool SlotPrevious => Gamepad.current != null && Pressed(Gamepad.current.dpad.left, false);
    public static bool SlotNext => Gamepad.current != null && Pressed(Gamepad.current.dpad.right, false);
    public static bool EmptyHands => Gamepad.current != null && Pressed(Gamepad.current.dpad.up, false);
    public static bool Lamp => Gamepad.current != null && Pressed(Gamepad.current.dpad.down, false);
    public static bool ThirdPerson => Gamepad.current != null && Gamepad.current.selectButton.wasPressedThisFrame;
    public static bool Menu => Gamepad.current != null && Gamepad.current.startButton.wasPressedThisFrame;
    public static bool Back => Gamepad.current != null && Gamepad.current.buttonEast.wasPressedThisFrame && !Layer;

    public static bool Drop => Gamepad.current != null && Pressed(Gamepad.current.buttonSouth, true);
    public static bool Lift => Gamepad.current != null && Pressed(Gamepad.current.buttonWest, true);
    public static bool Flop => Gamepad.current != null && Gamepad.current.rightStickButton.wasPressedThisFrame && !Layer;
    public static bool Scavenge => Gamepad.current != null && Pressed(Gamepad.current.rightStickButton, true);
    public static bool LiftBeamHeld => Gamepad.current != null && Held(Gamepad.current.buttonEast, true);
    public static bool WalkieHeld => Gamepad.current != null && Held(Gamepad.current.buttonNorth, true);
    public static bool WhisperHeld => Gamepad.current != null && Held(Gamepad.current.dpad.down, true);
    public static bool Mute => Gamepad.current != null && Pressed(Gamepad.current.dpad.up, true);
    public static bool Horn => Gamepad.current != null && Pressed(Gamepad.current.rightShoulder, true);
    public static bool EyeWalk => Gamepad.current != null && Pressed(Gamepad.current.leftStickButton, true);
    public static bool ToolUseHeld => Gamepad.current != null && Held(Gamepad.current.rightTrigger, true);
    public static bool ToolSwap => Gamepad.current != null && (Pressed(Gamepad.current.dpad.left, true) || Pressed(Gamepad.current.dpad.right, true));

    public static Vector2 ShapeLook(Vector2 stick)
    {
        float magnitude = stick.magnitude;
        if (magnitude < 0.01f)
        {
            return Vector2.zero;
        }

        float shaped = Mathf.Pow(Mathf.Clamp01(magnitude), 1.7f);
        return stick / magnitude * shaped;
    }

    public static void DrawControls()
    {
        GUILayout.Label("CONTROLLER");
        GUILayout.Label("Stick look speed: " + Mathf.RoundToInt(LookSpeed) + " deg/s");
        float changed = Mathf.Round(GUILayout.HorizontalSlider(LookSpeed, 60f, 420f) / 10f) * 10f;
        if (!Mathf.Approximately(changed, LookSpeed))
        {
            LookSpeed = changed;
        }

        if (Event.current != null && Event.current.rawType == EventType.MouseUp)
        {
            PlayerPrefs.Save();
        }
    }
}
