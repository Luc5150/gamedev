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
    public static bool DevScreenOpen;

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
        jumpAction.AddBinding("<Gamepad>/buttonSouth");

        sprintAction = new InputAction("Sprint", InputActionType.Button, "<Keyboard>/leftShift");
        sprintAction.AddBinding("<Gamepad>/leftStickPress");

        attackAction = new InputAction("Attack", InputActionType.Button, "<Mouse>/leftButton");
        attackAction.AddBinding("<Gamepad>/rightTrigger");

        interactAction = new InputAction("Interact", InputActionType.Button, "<Keyboard>/e");
        interactAction.AddBinding("<Gamepad>/buttonWest");

        climbAction = new InputAction("Climb", InputActionType.Button, "<Mouse>/rightButton");
        climbAction.AddBinding("<Gamepad>/leftTrigger");

        grappleAction = new InputAction("Grapple", InputActionType.Button, "<Keyboard>/q");
        grappleAction.AddBinding("<Gamepad>/rightShoulder");

        slideAction = new InputAction("Slide", InputActionType.Button, "<Keyboard>/leftCtrl");
        slideAction.AddBinding("<Keyboard>/c");
        slideAction.AddBinding("<Gamepad>/buttonEast");

        leaveAction = new InputAction("Leave", InputActionType.Button, "<Keyboard>/f");
        leaveAction.AddBinding("<Gamepad>/buttonNorth");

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

        if (DevScreenOpen)
        {
            if (Cursor.lockState == CursorLockMode.Locked)
            {
                LockCursor(false);
            }
        }
        else if (unlockCursorAction.WasPressedThisFrame())
        {
            LockCursor(false);
        }
        else if (lockCursorAction.WasPressedThisFrame() && Cursor.lockState != CursorLockMode.Locked && (PointerOverMenu == null || !PointerOverMenu()))
        {
            LockCursor(true);
        }

        PlayerInputState state = new PlayerInputState();
        state.Move = Vector2.ClampMagnitude(moveAction.ReadValue<Vector2>(), 1f);
        state.Sprint = sprintAction.IsPressed();
        state.Jump = jumpAction.WasPressedThisFrame();
        state.Interact = interactAction.WasPressedThisFrame();
        state.InteractHeld = interactAction.IsPressed();
        state.Slide = slideAction.WasPressedThisFrame();
        state.SlideHeld = slideAction.IsPressed();
        state.Leave = leaveAction.WasPressedThisFrame();

        if (Cursor.lockState == CursorLockMode.Locked)
        {
            Vector2 mouse = mouseLookAction.ReadValue<Vector2>() * mouseSensitivity;
            Vector2 stick = stickLookAction.ReadValue<Vector2>() * stickLookSpeed * Time.deltaTime;
            state.Look = mouse + stick;
            state.Attack = wasLocked && attackAction.WasPressedThisFrame();
            state.Climb = climbAction.IsPressed();
            state.Grapple = wasLocked && grappleAction.WasPressedThisFrame();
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

    private static void LockCursor(bool locked)
    {
        Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !locked;
    }
}
