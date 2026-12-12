using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.InputSystem;

public class GamepadCursor : MonoBehaviour
{
    private const float CursorSpeed = 1100f;
    private const int ScrollStep = 120;
    private float carryX;
    private float carryY;
    private float scrollCarry;
    private bool leftIsDown;

#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
    private struct NativePoint
    {
        public int x;
        public int y;
    }

    [DllImport("user32.dll")]
    private static extern bool GetCursorPos(out NativePoint point);

    [DllImport("user32.dll")]
    private static extern bool SetCursorPos(int x, int y);

    [DllImport("user32.dll")]
    private static extern void mouse_event(uint flags, uint dx, uint dy, int data, System.UIntPtr extra);

    private const uint LeftDown = 0x0002;
    private const uint LeftUp = 0x0004;
    private const uint Wheel = 0x0800;
#endif

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Create()
    {
        GameObject host = new GameObject("GamepadCursor");
        DontDestroyOnLoad(host);
        host.AddComponent<GamepadCursor>();
    }

#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
    private void Update()
    {
        Gamepad pad = Gamepad.current;
        if (leftIsDown && (pad == null || !pad.buttonSouth.isPressed))
        {
            leftIsDown = false;
            mouse_event(LeftUp, 0, 0, 0, System.UIntPtr.Zero);
        }

        if (pad == null || Cursor.lockState == CursorLockMode.Locked || !Application.isFocused)
        {
            return;
        }

        Vector2 stick = pad.leftStick.ReadValue();
        if (stick.sqrMagnitude > 0.04f)
        {
            carryX += stick.x * CursorSpeed * Time.unscaledDeltaTime;
            carryY -= stick.y * CursorSpeed * Time.unscaledDeltaTime;
            int stepX = (int)carryX;
            int stepY = (int)carryY;
            carryX -= stepX;
            carryY -= stepY;
            if ((stepX != 0 || stepY != 0) && GetCursorPos(out NativePoint point))
            {
                SetCursorPos(point.x + stepX, point.y + stepY);
            }
        }

        float scroll = pad.rightStick.ReadValue().y;
        if (Mathf.Abs(scroll) > 0.3f)
        {
            scrollCarry += scroll * 8f * Time.unscaledDeltaTime;
            int ticks = (int)scrollCarry;
            if (ticks != 0)
            {
                scrollCarry -= ticks;
                mouse_event(Wheel, 0, 0, ticks * ScrollStep, System.UIntPtr.Zero);
            }
        }

        if (pad.buttonSouth.wasPressedThisFrame && !leftIsDown)
        {
            leftIsDown = true;
            mouse_event(LeftDown, 0, 0, 0, System.UIntPtr.Zero);
        }
    }
#endif
}
