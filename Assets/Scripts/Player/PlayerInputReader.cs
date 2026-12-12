using UnityEngine;
using UnityEngine.InputSystem;

[DefaultExecutionOrder(-100)]
public class PlayerInputReader : MonoBehaviour
{
    [SerializeField] private float mouseSensitivity = 0.1f;
    [SerializeField] private float stickLookSpeed = 180f;
    [SerializeField] private bool lockCursorOnStart = true;

    private InputAction moveAction;
    private InputAction mouseLookAction;
    private InputAction stickLookAction;
    private InputAction jumpAction;
    private InputAction sprintAction;
    private InputAction attackAction;
    private InputAction interactAction;
    private InputAction climbAction;
    private InputAction grappleAction;
    private InputAction slideAction;
    private InputAction leaveAction;
    private InputAction unlockCursorAction;
    private InputAction lockCursorAction;

    public static System.Func<bool> PointerOverMenu;
    public static bool ExtraMenuOpen;

    public PlayerInputState Current { get; private set; }

    private void Awake()
    {
        moveAction = new InputAction("Move", InputActionType.Value);
        moveAction.AddCompositeBinding("2DVector")
            .With("Up", "<Keyboard>/w")
            .With("Down", "<Keyboard>/s")
            .With("Left", "<Keyboard>/a")
            .With("Right", "<Keyboard>/d");
        moveAction.AddBinding("<Gamepad>/leftStick");

        mouseLookAction = new InputAction("MouseLook", InputActionType.PassThrough, "<Mouse>/delta");
        stickLookAction = new InputAction("StickLook", InputActionType.Value, "<Gamepad>/rightStick");

        jumpAction = new InputAction("Jump", InputActionType.Button, "<Keyboard>/space");

        sprintAction = new InputAction("Sprint", InputActionType.Button, "<Keyboard>/leftShift");

        attackAction = new InputAction("Attack", InputActionType.Button, "<Mouse>/leftButton");

        interactAction = new InputAction("Interact", InputActionType.Button, "<Keyboard>/e");

        climbAction = new InputAction("Climb", InputActionType.Button, "<Mouse>/rightButton");

        grappleAction = new InputAction("Grapple", InputActionType.Button, "<Keyboard>/q");

        slideAction = new InputAction("Slide", InputActionType.Button, "<Keyboard>/leftCtrl");
        slideAction.AddBinding("<Keyboard>/c");

        leaveAction = new InputAction("Leave", InputActionType.Button, "<Keyboard>/f");

        unlockCursorAction = new InputAction("UnlockCursor", InputActionType.Button, "<Keyboard>/escape");
        lockCursorAction = new InputAction("LockCursor", InputActionType.Button, "<Mouse>/leftButton");
    }

    private void OnEnable()
    {
        SetActionsEnabled(true);
        if (lockCursorOnStart)
        {
            LockCursor(true);
        }
    }

    private void OnDisable()
    {
        SetActionsEnabled(false);
        LockCursor(false);
        Current = default;
    }

    private void OnDestroy()
    {
        moveAction.Dispose();
        mouseLookAction.Dispose();
        stickLookAction.Dispose();
        jumpAction.Dispose();
        sprintAction.Dispose();
        attackAction.Dispose();
        interactAction.Dispose();
        climbAction.Dispose();
        grappleAction.Dispose();
        slideAction.Dispose();
        leaveAction.Dispose();
        unlockCursorAction.Dispose();
        lockCursorAction.Dispose();
    }

    private void Update()
    {
        bool wasLocked = Cursor.lockState == CursorLockMode.Locked;
        bool padMenu = GamepadInput.Menu;
        bool padBack = GamepadInput.Back && !wasLocked && !ExtraMenuOpen && !MainMenuRoom.AnyPanelOpen;

        if (unlockCursorAction.WasPressedThisFrame() || (padMenu && wasLocked))
        {
            LockCursor(false);
        }
        else if (padMenu && !wasLocked && !ExtraMenuOpen && !MainMenuRoom.AnyPanelOpen)
        {
            LockCursor(true);
        }
        else if (padBack)
        {
            LockCursor(true);
        }
        else if (lockCursorAction.WasPressedThisFrame() && Cursor.lockState != CursorLockMode.Locked && !ExtraMenuOpen && (PointerOverMenu == null || !PointerOverMenu()))
        {
            LockCursor(true);
        }

        bool locked = Cursor.lockState == CursorLockMode.Locked;
        PlayerInputState state = new PlayerInputState();
        state.Move = Vector2.ClampMagnitude(moveAction.ReadValue<Vector2>(), 1f);
        state.Sprint = sprintAction.IsPressed() || (locked && GamepadInput.Sprint);
        state.Jump = jumpAction.WasPressedThisFrame() || (locked && GamepadInput.Jump);
        state.JumpHeld = jumpAction.IsPressed() || (locked && GamepadInput.JumpHeld);
        state.Interact = interactAction.WasPressedThisFrame() || GamepadInput.Interact;
        state.InteractHeld = interactAction.IsPressed() || GamepadInput.InteractHeld;
        state.Slide = slideAction.WasPressedThisFrame() || (locked && GamepadInput.Slide);
        state.SlideHeld = slideAction.IsPressed() || (locked && GamepadInput.SlideHeld);
        state.Leave = leaveAction.WasPressedThisFrame() || GamepadInput.Leave;

        if (locked)
        {
            Vector2 mouse = mouseLookAction.ReadValue<Vector2>() * mouseSensitivity;
            Vector2 stick = GamepadInput.ShapeLook(stickLookAction.ReadValue<Vector2>()) * GamepadInput.LookSpeed * Time.deltaTime;
            state.Look = mouse + stick;
            state.Attack = wasLocked && (attackAction.WasPressedThisFrame() || GamepadInput.Attack);
            state.Climb = climbAction.IsPressed() || GamepadInput.Climb;
            state.Grapple = wasLocked && (grappleAction.WasPressedThisFrame() || GamepadInput.Grapple);
        }

        Current = state;
    }

    private void SetActionsEnabled(bool enabled)
    {
        InputAction[] actions = { moveAction, mouseLookAction, stickLookAction, jumpAction, sprintAction, attackAction, interactAction, climbAction, grappleAction, slideAction, leaveAction, unlockCursorAction, lockCursorAction };
        foreach (InputAction action in actions)
        {
            if (enabled)
            {
                action.Enable();
            }
            else
            {
                action.Disable();
            }
        }
    }

    public static void LockCursor(bool locked)
    {
        Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !locked;
    }
}
