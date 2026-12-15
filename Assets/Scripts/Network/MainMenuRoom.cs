using UnityEngine;
using UnityEngine.InputSystem;

public class MainMenuRoom : MonoBehaviour
{
    public const int DoorSingle = 0;
    public const int DoorHost = 1;
    public const int DoorJoin = 2;

    private static readonly Vector3 Origin = new Vector3(0f, 1200f, 0f);
    private static readonly float[] DoorX = { -5f, 0f, 5f };
    private static readonly string[] DoorNames = { "SINGLE PLAYER", "HOST ROOM", "JOIN ROOM" };
    private static readonly Color[] DoorColors = { new Color(0.4f, 0.9f, 0.5f), new Color(1f, 0.75f, 0.3f), new Color(0.4f, 0.7f, 1f) };
    private const float RoomHalf = 8f;
    private const float WallHeight = 4.5f;
    private const float DoorZ = 8f;
    private const float DoorHalfWidth = 1.2f;

    private NetworkMenu menu;
    private CharacterController walker;
    private Transform view;
    private float yaw;
    private float pitch;
    private float fallSpeed;
    private int panel = -1;
    private const float EyeCameraHeight = 0.42f;
    private Transform eyeBody;
    private Transform eyeGaze;
    private bool selfView;
    private float stride;
    private GUIStyle title;
    private GUIStyle body;

    public bool PanelOpen => panel >= 0;

    private static MainMenuRoom liveRoom;

    public static bool AnyPanelOpen => liveRoom != null && liveRoom.PanelOpen;

    public static MainMenuRoom Create(NetworkMenu owner)
    {
        GameObject root = new GameObject("MainMenuRoom");
        root.transform.position = Origin;
        MainMenuRoom room = root.AddComponent<MainMenuRoom>();
        room.menu = owner;
        room.Build();
        SoftShapes.Soften(room.transform);
        return room;
    }

    private void Build()
    {
        Transform t = transform;
        Material floor = RuntimeMaterials.Lit(new Color(0.22f, 0.22f, 0.26f), "Menu_Floor");
        Material wall = RuntimeMaterials.Lit(new Color(0.32f, 0.3f, 0.36f), "Menu_Wall");
        Prims.Box(t, "Floor", new Vector3(0f, -0.25f, 2f), new Vector3(RoomHalf * 2f, 0.5f, RoomHalf * 2f + 8f), floor, true);
        Prims.Box(t, "Ceiling", new Vector3(0f, WallHeight + 0.25f, 2f), new Vector3(RoomHalf * 2f, 0.5f, RoomHalf * 2f + 8f), wall, true);
        Prims.Box(t, "WallSouth", new Vector3(0f, WallHeight * 0.5f, -RoomHalf), new Vector3(RoomHalf * 2f, WallHeight, 0.4f), wall, true);
        Prims.Box(t, "WallWest", new Vector3(-RoomHalf, WallHeight * 0.5f, 2f), new Vector3(0.4f, WallHeight, RoomHalf * 2f + 8f), wall, true);
        Prims.Box(t, "WallEast", new Vector3(RoomHalf, WallHeight * 0.5f, 2f), new Vector3(0.4f, WallHeight, RoomHalf * 2f + 8f), wall, true);
        Prims.Box(t, "WallBack", new Vector3(0f, WallHeight * 0.5f, DoorZ + 4.2f), new Vector3(RoomHalf * 2f, WallHeight, 0.4f), wall, true);

        float left = -RoomHalf;
        for (int i = 0; i <= DoorX.Length; i++)
        {
            float right = i < DoorX.Length ? DoorX[i] - DoorHalfWidth : RoomHalf;
            if (right - left > 0.05f)
            {
                Prims.Box(t, "DoorWall", new Vector3((left + right) * 0.5f, WallHeight * 0.5f, DoorZ), new Vector3(right - left, WallHeight, 0.4f), wall, true);
            }

            if (i < DoorX.Length)
            {
                left = DoorX[i] + DoorHalfWidth;
                Prims.Box(t, "DoorTop", new Vector3(DoorX[i], 3.4f + (WallHeight - 3.4f) * 0.5f, DoorZ), new Vector3(DoorHalfWidth * 2f, WallHeight - 3.4f, 0.4f), wall, true);
            }
        }

        for (int i = 0; i < DoorX.Length; i++)
        {
            Material frame = RuntimeMaterials.Glow(DoorColors[i], "Menu_Door" + i, 1.5f);
            float x = DoorX[i];
            Prims.Box(t, "FrameL", new Vector3(x - DoorHalfWidth, 1.7f, DoorZ - 0.25f), new Vector3(0.15f, 3.4f, 0.15f), frame);
            Prims.Box(t, "FrameR", new Vector3(x + DoorHalfWidth, 1.7f, DoorZ - 0.25f), new Vector3(0.15f, 3.4f, 0.15f), frame);
            Prims.Box(t, "FrameTop", new Vector3(x, 3.4f, DoorZ - 0.25f), new Vector3(DoorHalfWidth * 2f + 0.15f, 0.15f, 0.15f), frame);
            Prims.Box(t, "Divider", new Vector3(x + 2.5f, WallHeight * 0.5f, DoorZ + 2.1f), new Vector3(0.3f, WallHeight, 4f), wall, true);
            TextMesh label = Prims.Label(t, "DoorSign" + i, new Vector3(x, 3.9f, DoorZ - 0.3f), 0.03f, DoorColors[i], DoorNames[i]);
            Prims.PointLight(t, new Vector3(x, 3f, DoorZ - 1.2f), DoorColors[i], 6f, 2f);
        }

        Prims.Box(t, "DividerEnd", new Vector3(DoorX[0] - 2.5f, WallHeight * 0.5f, DoorZ + 2.1f), new Vector3(0.3f, WallHeight, 4f), wall, true);
        Prims.PointLight(t, new Vector3(0f, 3.8f, 0f), new Color(1f, 0.95f, 0.9f), 18f, 1.6f);
        TextMesh hint = Prims.Label(t, "Hint", new Vector3(0f, 2.4f, -RoomHalf + 0.3f), 0.02f, new Color(0.8f, 0.8f, 0.85f), "You are a tiny eyeball. WASD to walk, mouse to look,\nP to see yourself. Walk through a door to pick.");
        hint.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);

        GameObject body = new GameObject("MenuWalker");
        body.transform.SetParent(t, false);
        walker = body.AddComponent<CharacterController>();
        walker.height = PlayerMotor.EyeHeight;
        walker.radius = 0.3f;
        walker.center = new Vector3(0f, PlayerMotor.EyeHeight * 0.5f, 0f);
        walker.stepOffset = 0.25f;
        Material white = RuntimeMaterials.Lit(new Color(0.96f, 0.95f, 0.92f), "Pilot_EyeWhite");
        Material iris = RuntimeMaterials.Glow(new Color(0.35f, 0.85f, 0.45f), "Pilot_EyeIris", 0.4f);
        Material pupil = RuntimeMaterials.Lit(new Color(0.03f, 0.03f, 0.04f), "Pilot_EyePupil");
        Material limb = RuntimeMaterials.Lit(new Color(0.45f, 0.9f, 0.35f), "AlienGreenLimb");
        GameObject eyeHolder = new GameObject("MenuEyeball");
        eyeHolder.transform.SetParent(body.transform, false);
        eyeHolder.transform.localPosition = new Vector3(0f, EyePilot.EyeSize * 0.9f, 0f);
        EyePilot.BuildEyeball(eyeHolder.transform, "Eyeball", white, iris, pupil, true, limb, out eyeGaze, out _);
        eyeBody = eyeHolder.transform;
        GameObject cameraObject = new GameObject("MenuCamera");
        cameraObject.transform.SetParent(body.transform, false);
        cameraObject.transform.localPosition = new Vector3(0f, EyeCameraHeight, 0f);
        Camera camera = cameraObject.AddComponent<Camera>();
        camera.nearClipPlane = 0.05f;
        camera.backgroundColor = Color.black;
        camera.clearFlags = CameraClearFlags.SolidColor;
        cameraObject.AddComponent<AudioListener>();
        view = cameraObject.transform;
        ResetWalker();
    }

    private void ResetWalker()
    {
        walker.enabled = false;
        walker.transform.position = Origin + new Vector3(0f, 0.05f, -2f);
        walker.enabled = true;
        yaw = 0f;
        pitch = 0f;
        fallSpeed = 0f;
        PlayerInputReader.LockCursor(true);
    }

    public void ClosePanel()
    {
        panel = -1;
        ResetWalker();
    }

    private void Awake()
    {
        liveRoom = this;
    }

    private void OnDestroy()
    {
        if (liveRoom == this)
        {
            liveRoom = null;
        }
    }

    private void Update()
    {
        if (PanelOpen)
        {
            if ((Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) || GamepadInput.Menu || GamepadInput.Back)
            {
                ClosePanel();
            }

            return;
        }

        Keyboard keys = Keyboard.current;
        Mouse mouse = Mouse.current;
        if ((keys != null && keys.escapeKey.wasPressedThisFrame) || GamepadInput.Menu)
        {
            PlayerInputReader.LockCursor(Cursor.lockState != CursorLockMode.Locked);
        }
        else if (GamepadInput.Back && Cursor.lockState != CursorLockMode.Locked)
        {
            PlayerInputReader.LockCursor(true);
        }

        if (mouse != null && mouse.leftButton.wasPressedThisFrame && Cursor.lockState != CursorLockMode.Locked)
        {
            PlayerInputReader.LockCursor(true);
        }

        if (Cursor.lockState == CursorLockMode.Locked)
        {
            Vector2 delta = mouse != null ? mouse.delta.ReadValue() * 0.12f : Vector2.zero;
            if (Gamepad.current != null)
            {
                delta += GamepadInput.ShapeLook(Gamepad.current.rightStick.ReadValue()) * GamepadInput.LookSpeed * Time.deltaTime;
            }

            yaw += delta.x;
            pitch = Mathf.Clamp(pitch - delta.y, -80f, 80f);
        }

        if ((keys != null && keys.pKey.wasPressedThisFrame) || GamepadInput.ThirdPerson)
        {
            selfView = !selfView;
        }

        walker.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        Quaternion lookPitch = Quaternion.Euler(pitch, 0f, 0f);
        view.localRotation = selfView ? Quaternion.Euler(Mathf.Clamp(pitch + 15f, -30f, 70f), 0f, 0f) : lookPitch;
        view.localPosition = selfView ? view.localRotation * new Vector3(0f, 0f, -2.4f) + Vector3.up * 0.8f : new Vector3(0f, EyeCameraHeight + Mathf.Abs(Mathf.Cos(stride)) * 0.04f, 0f);
        if (eyeGaze != null)
        {
            eyeGaze.localRotation = lookPitch;
        }

        if (eyeBody != null)
        {
            foreach (Renderer part in eyeBody.GetComponentsInChildren<Renderer>())
            {
                part.shadowCastingMode = selfView ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly;
            }
        }
        Vector3 move = Vector3.zero;
        if (keys != null)
        {
            if (keys.wKey.isPressed) move += Vector3.forward;
            if (keys.sKey.isPressed) move += Vector3.back;
            if (keys.aKey.isPressed) move += Vector3.left;
            if (keys.dKey.isPressed) move += Vector3.right;
        }

        bool sprinting = keys != null && keys.leftShiftKey.isPressed;
        if (Gamepad.current != null && Cursor.lockState == CursorLockMode.Locked)
        {
            Vector2 stickMove = Gamepad.current.leftStick.ReadValue();
            move += new Vector3(stickMove.x, 0f, stickMove.y);
            sprinting |= GamepadInput.Sprint;
        }

        move = walker.transform.TransformDirection(Vector3.ClampMagnitude(move, 1f)) * (sprinting ? 7f : 4.5f);
        fallSpeed = walker.isGrounded ? -1f : fallSpeed - 20f * Time.deltaTime;
        walker.Move((move + Vector3.up * fallSpeed) * Time.deltaTime);
        float flat = new Vector2(move.x, move.z).magnitude;
        stride += Time.deltaTime * flat * 2.2f;
        if (eyeBody != null)
        {
            eyeBody.localPosition = new Vector3(0f, EyePilot.EyeSize * 0.9f + (flat > 0.1f ? Mathf.Abs(Mathf.Cos(stride)) * 0.06f : 0f), 0f);
            eyeBody.localRotation = Quaternion.Euler(flat > 0.1f ? 6f : 0f, 0f, flat > 0.1f ? Mathf.Sin(stride) * 5f : 0f);
        }

        Vector3 local = walker.transform.position - Origin;
        if (local.z < DoorZ + 1f)
        {
            return;
        }

        for (int i = 0; i < DoorX.Length; i++)
        {
            if (Mathf.Abs(local.x - DoorX[i]) < 2.4f)
            {
                Choose(i);
                return;
            }
        }
    }

    private void Choose(int door)
    {
        SynthSounds.Play2D("chirp", 0.6f);
        if (door == DoorSingle)
        {
            ResetWalker();
            menu.StartSinglePlayer();
            return;
        }

        panel = door;
        PlayerInputReader.LockCursor(false);
    }

    private void OnGUI()
    {
        float scale = Mathf.Max(1f, Screen.height / 720f);
        GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
        float width = Screen.width / scale;
        float height = Screen.height / scale;
        if (title == null)
        {
            title = new GUIStyle(GUI.skin.label) { fontSize = 22, fontStyle = FontStyle.Bold };
            body = new GUIStyle(GUI.skin.label) { fontSize = 14, wordWrap = true };
        }

        if (!PanelOpen)
        {
            if (!string.IsNullOrEmpty(menu.Status))
            {
                GUI.Label(new Rect(20f, height - 60f, width - 40f, 50f), menu.Status, body);
            }

            return;
        }

        Rect box = new Rect(width * 0.5f - 220f, height * 0.5f - 170f, 440f, 340f);
        GUILayout.BeginArea(box, GUI.skin.box);
        GUI.enabled = !menu.Busy;
        if (panel == DoorHost)
        {
            GUILayout.Label("HOST ROOM", title);
            if (GUILayout.Button("Host online (gives a join code)", GUILayout.Height(40f)))
            {
                menu.StartHostOnline();
            }

            GUILayout.Space(6f);
            if (GUILayout.Button("Host on this Wi-Fi / same PC", GUILayout.Height(32f)))
            {
                menu.StartHostLocal();
            }

            GUILayout.Label("Same Wi-Fi or a second copy of the game on this PC can join you by address.", body);
        }
        else
        {
            GUILayout.Label("JOIN ROOM", title);
            GUILayout.Label("Type a friend's join code, or a local address:", body);
            menu.JoinAddress = GUILayout.TextField(menu.JoinAddress, 40, GUILayout.Height(28f));
            menu.JoinAddress = JoinCodePad.Draw(menu.JoinAddress, 40);
            if (GUILayout.Button("Join", GUILayout.Height(36f)))
            {
                menu.StartJoin();
            }

            GUILayout.Space(6f);
            if (GUILayout.Button("Join a game on this PC (127.0.0.1)", GUILayout.Height(30f)))
            {
                menu.JoinAddress = "127.0.0.1";
                menu.StartJoin();
            }
        }

        GUI.enabled = true;
        if (!string.IsNullOrEmpty(menu.Status))
        {
            GUILayout.Label(menu.Status, body);
        }

        GUILayout.FlexibleSpace();
        if (GUILayout.Button("Back (Esc)", GUILayout.Height(28f)))
        {
            ClosePanel();
        }

        GUILayout.EndArea();
    }
}
