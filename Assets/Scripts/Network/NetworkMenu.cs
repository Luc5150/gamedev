using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(NetworkManager))]
[RequireComponent(typeof(UnityTransport))]
public class NetworkMenu : MonoBehaviour
{
    private const string AddressKey = "LastJoinAddress";

    [SerializeField] private GameObject playerPrefab;
    [SerializeField] private GameObject sessionPrefab;
    [SerializeField] private GameObject[] spawnablePrefabs;
    [SerializeField] private GameObject sceneCamera;
    [SerializeField] private ushort port = 7777;

    private NetworkManager manager;
    private UnityTransport transport;
    private string joinAddress;
    private string status = string.Empty;
    private string localAddresses;
    private Rect pauseBoxScreen;
    private Vector2 pauseScroll;
    private bool pauseBoxVisible;
    private bool busy;
    private string joinCode;
    private GUIStyle bigLabel;
    private MainMenuRoom menuRoom;

    public string Status => status;
    public bool Busy => busy;
    public string JoinAddress { get => joinAddress; set => joinAddress = value; }

    public void StartSinglePlayer()
    {
        joinCode = null;
        transport.SetConnectionData("127.0.0.1", port, "127.0.0.1");
        status = manager.StartHost() ? string.Empty : "Could not start the game. Is another copy already running on this PC?";
    }

    public void StartHostOnline()
    {
        HostOnline();
    }

    public void StartHostLocal()
    {
        HostLocal();
    }

    public void StartJoin()
    {
        Join();
    }

    private void Awake()
    {
        Application.runInBackground = true;
        manager = GetComponent<NetworkManager>();
        transport = GetComponent<UnityTransport>();
        PlayerInputReader.PointerOverMenu = IsPointerOverMenu;
        joinAddress = PlayerPrefs.GetString(AddressKey, "127.0.0.1");
        localAddresses = FindLocalAddresses();
    }

    private void Start()
    {
        Configure();
        manager.ConnectionApprovalCallback = ApproveConnection;
        manager.OnServerStarted += HandleServerStarted;
        manager.OnClientDisconnectCallback += HandleClientDisconnect;
    }

    private void OnDestroy()
    {
        if (PlayerInputReader.PointerOverMenu == IsPointerOverMenu)
        {
            PlayerInputReader.PointerOverMenu = null;
        }

        if (manager == null)
        {
            return;
        }

        manager.OnServerStarted -= HandleServerStarted;
        manager.OnClientDisconnectCallback -= HandleClientDisconnect;
        if (manager.ConnectionApprovalCallback == ApproveConnection)
        {
            manager.ConnectionApprovalCallback = null;
        }
    }

    private void Update()
    {
        bool wantRoom = manager != null && !manager.IsListening && !manager.ShutdownInProgress;
        if (wantRoom && menuRoom == null)
        {
            menuRoom = MainMenuRoom.Create(this);
        }
        else if (!wantRoom && menuRoom != null && manager.IsListening)
        {
            Destroy(menuRoom.gameObject);
            menuRoom = null;
        }

        if (sceneCamera == null)
        {
            return;
        }

        bool showSceneCamera = PlayerNetwork.Local == null && menuRoom == null;
        if (sceneCamera.activeSelf != showSceneCamera)
        {
            sceneCamera.SetActive(showSceneCamera);
        }
    }

    private void LateUpdate()
    {
        pauseBoxVisible = false;
    }

    private bool IsPointerOverMenu()
    {
        if (!pauseBoxVisible || Mouse.current == null)
        {
            return false;
        }

        Vector2 mouse = Mouse.current.position.ReadValue();
        return pauseBoxScreen.Contains(new Vector2(mouse.x, Screen.height - mouse.y));
    }

    private void Configure()
    {
        if (manager.NetworkConfig == null)
        {
            manager.NetworkConfig = new NetworkConfig();
        }

        NetworkConfig config = manager.NetworkConfig;
        config.NetworkTransport = transport;
        config.PlayerPrefab = playerPrefab;
        config.ConnectionApproval = true;
        config.EnableSceneManagement = false;

        Register(config, sessionPrefab);
        if (spawnablePrefabs != null)
        {
            foreach (GameObject prefab in spawnablePrefabs)
            {
                Register(config, prefab);
            }
        }
    }

    private static void Register(NetworkConfig config, GameObject prefab)
    {
        if (prefab != null && !config.Prefabs.Contains(prefab))
        {
            config.Prefabs.Add(new NetworkPrefab { Prefab = prefab });
        }
    }

    private async void HostOnline()
    {
        busy = true;
        status = "Getting a join code...";
        string code = null;
        try
        {
            code = await RelayConnector.PrepareHost(transport, SpawnSpots.MaxPlayers - 1);
        }
        catch (Exception error)
        {
            Debug.LogWarning("Relay hosting failed, hosting on the local network instead. " + error.Message);
        }

        busy = false;
        if (this == null)
        {
            return;
        }

        if (code == null)
        {
            HostLocal();
            if (manager.IsListening)
            {
                status = "Could not get a join code (is the project linked to Unity Cloud with Relay on?). Hosting for the same Wi-Fi only.";
            }

            return;
        }

        joinCode = code;
        if (manager.StartHost())
        {
            status = string.Empty;
        }
        else
        {
            joinCode = null;
            status = "Could not start hosting.";
        }
    }

    private void HostLocal()
    {
        joinCode = null;
        transport.SetConnectionData("127.0.0.1", port, "0.0.0.0");
        status = manager.StartHost() ? string.Empty : "Could not start hosting. Is another copy of the game already hosting on this PC?";
    }

    private void Join()
    {
        string typed = joinAddress.Trim();
        if (IPAddress.TryParse(typed, out IPAddress parsed) && parsed.AddressFamily == AddressFamily.InterNetwork)
        {
            Remember(typed);
            joinCode = null;
            transport.SetConnectionData(typed, port);
            status = manager.StartClient() ? "Connecting to " + typed + "..." : "Could not start joining.";
            return;
        }

        string code = typed.Replace(" ", string.Empty).Replace("-", string.Empty).ToUpperInvariant();
        if (code.Length < 4)
        {
            status = "Type the join code your friend sees on their screen.";
            return;
        }

        Remember(code);
        JoinOnline(code);
    }

    private async void JoinOnline(string code)
    {
        busy = true;
        status = "Finding the game " + code + "...";
        bool ready = false;
        try
        {
            await RelayConnector.PrepareJoin(transport, code);
            ready = true;
        }
        catch (Exception error)
        {
            Debug.LogWarning("Relay join failed. " + error.Message);
        }

        busy = false;
        if (this == null)
        {
            return;
        }

        if (!ready)
        {
            status = "That join code did not work. Check it, and that your friend is still hosting.";
            return;
        }

        joinCode = code;
        status = manager.StartClient() ? "Connecting to " + code + "..." : "Could not start joining.";
    }

    private void Remember(string value)
    {
        PlayerPrefs.SetString(AddressKey, value);
        PlayerPrefs.Save();
    }

    private void Leave()
    {
        manager.Shutdown();
        joinCode = null;
        status = "You left the game.";
    }

    private void HandleServerStarted()
    {
        if (sessionPrefab == null)
        {
            Debug.LogError("NetworkMenu has no session prefab. Run Tools > Build Two Floor Facility again.");
            return;
        }

        GameObject session = Instantiate(sessionPrefab);
        session.GetComponent<NetworkObject>().Spawn();
    }

    private void HandleClientDisconnect(ulong clientId)
    {
        if (manager.IsServer && clientId != NetworkManager.ServerClientId)
        {
            Debug.Log("A player left the game.");
            return;
        }

        string reason = manager.DisconnectReason;
        status = string.IsNullOrEmpty(reason) ? "Disconnected. Check the code or address, and that the host is still running." : reason;
    }

    private void ApproveConnection(NetworkManager.ConnectionApprovalRequest request, NetworkManager.ConnectionApprovalResponse response)
    {
        bool isHostPlayer = request.ClientNetworkId == NetworkManager.ServerClientId;
        response.Pending = false;
        response.CreatePlayerObject = true;

        if (!isHostPlayer && manager.ConnectedClientsIds.Count >= SpawnSpots.MaxPlayers)
        {
            response.Approved = false;
            response.Reason = "The game is full (" + SpawnSpots.MaxPlayers + " players).";
            return;
        }

        if (!isHostPlayer && RunDirector.Instance != null && RunDirector.Instance.RunInProgress)
        {
            response.Approved = false;
            response.Reason = "The team is in the middle of a run. Try again when they are back on the ship.";
            return;
        }

        Pose spot = ShipHub.SpotFor(PlayerNetwork.NextFreeIndex());
        response.Approved = true;
        response.Position = spot.position;
        response.Rotation = spot.rotation;
    }

    private static string FindLocalAddresses()
    {
        List<string> found = new List<string>();
        try
        {
            foreach (IPAddress address in Dns.GetHostEntry(Dns.GetHostName()).AddressList)
            {
                if (address.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(address))
                {
                    found.Add(address.ToString());
                }
            }
        }
        catch (SocketException)
        {
        }

        return found.Count > 0 ? string.Join("  or  ", found) : "127.0.0.1";
    }

    private void OnGUI()
    {
        float scale = Mathf.Max(1f, Screen.height / 720f);
        GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
        float width = Screen.width / scale;
        float height = Screen.height / scale;

        if (manager == null || manager.ShutdownInProgress)
        {
            return;
        }

        if (!manager.IsListening)
        {
            if (menuRoom == null)
            {
                DrawMainMenu(width, height);
            }

            return;
        }

        if (manager.IsClient && !manager.IsConnectedClient)
        {
            DrawConnecting(width, height);
            return;
        }

        if (manager.IsHost && !string.IsNullOrEmpty(joinCode))
        {
            GUI.Label(new Rect(width * 0.5f - 125f, 10f, 250f, 30f), "Join code: " + joinCode);
        }

        if (Cursor.lockState != CursorLockMode.Locked && !GuideConsole.IsOpen)
        {
            DrawPauseBox(scale);
        }
    }

    private void DrawMainMenu(float width, float height)
    {
        Rect box = new Rect(width * 0.5f - 210f, height * 0.5f - 190f, 420f, 380f);
        GUILayout.BeginArea(box, GUI.skin.box);
        GUILayout.Label("CO-OP");
        GUILayout.Space(6f);
        GUI.enabled = !busy;
        if (GUILayout.Button("Host a game (online, gives a join code)", GUILayout.Height(40f)))
        {
            HostOnline();
        }

        if (GUILayout.Button("Host on this Wi-Fi only", GUILayout.Height(26f)))
        {
            HostLocal();
        }

        GUILayout.Space(14f);
        GUILayout.Label("Join a friend: type their join code (or an address)");
        joinAddress = GUILayout.TextField(joinAddress, 40);
        joinAddress = JoinCodePad.Draw(joinAddress, 40);
        if (GUILayout.Button("Join", GUILayout.Height(34f)))
        {
            Join();
        }

        GUI.enabled = true;
        GUILayout.Space(10f);
        GUILayout.Label("Testing on one PC? Host on this Wi-Fi only, then join 127.0.0.1");
        if (!string.IsNullOrEmpty(status))
        {
            GUILayout.Label(status);
        }

        GUILayout.EndArea();
    }

    private void DrawConnecting(float width, float height)
    {
        Rect box = new Rect(width * 0.5f - 200f, height * 0.5f - 60f, 400f, 120f);
        GUILayout.BeginArea(box, GUI.skin.box);
        GUILayout.Label(status);
        if (GUILayout.Button("Cancel", GUILayout.Height(34f)))
        {
            Leave();
        }

        GUILayout.EndArea();
    }

    private void DrawPauseBox(float scale)
    {
        float screenHeight = Screen.height / scale;
        Rect box = new Rect(20f, 60f, 420f, Mathf.Min(560f, screenHeight - 200f));
        pauseBoxScreen = new Rect(box.x * scale, box.y * scale, box.width * scale, box.height * scale);
        pauseBoxVisible = true;
        GUILayout.BeginArea(box, GUI.skin.box);
        pauseScroll = GUILayout.BeginScrollView(pauseScroll);
        if (manager.IsHost && !string.IsNullOrEmpty(joinCode))
        {
            if (bigLabel == null)
            {
                bigLabel = new GUIStyle(GUI.skin.label) { fontSize = 28, fontStyle = FontStyle.Bold };
            }

            GUILayout.Label("You are hosting. Friends join with this code:");
            GUILayout.Label(joinCode, bigLabel);
            if (GUILayout.Button("Copy code", GUILayout.Height(26f)))
            {
                GUIUtility.systemCopyBuffer = joinCode;
            }
        }
        else if (manager.IsHost)
        {
            GUILayout.Label("You are hosting. Friends on the same Wi-Fi join with:");
            GUILayout.Label(localAddresses);
        }
        else
        {
            GUILayout.Label("Connected to the host.");
        }

        GUILayout.Label("Players: " + PlayerNetwork.All.Count + " / " + SpawnSpots.MaxPlayers);
        if (GUILayout.Button(manager.IsHost ? "Stop hosting" : "Leave game", GUILayout.Height(30f)))
        {
            Leave();
        }

        RunDirector director = RunDirector.Instance;
        if (director != null && director.IsSpawned && director.RunInProgress && GUILayout.Button("Return To Hub (everyone goes back to the ship)", GUILayout.Height(30f)))
        {
            director.RequestReturnToHubRpc();
        }

        GUILayout.Label("Click the game (or press Start or B on a controller) to keep playing.");
        GUILayout.Space(12f);
        SoundSettings.DrawControls();
        GamepadInput.DrawControls();
        GUILayout.Space(12f);
        DevScreen.DrawControls();
        GUILayout.EndScrollView();
        GUILayout.EndArea();
    }
}
