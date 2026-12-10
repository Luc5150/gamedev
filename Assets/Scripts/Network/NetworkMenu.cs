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
    private bool pauseBoxVisible;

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
        if (sceneCamera == null)
        {
            return;
        }

        bool showSceneCamera = PlayerNetwork.Local == null;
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

    private void Host()
    {
        transport.SetConnectionData("127.0.0.1", port, "0.0.0.0");
        status = manager.StartHost() ? string.Empty : "Could not start hosting. Is another copy of the game already hosting on this PC?";
    }

    private void Join()
    {
        string address = joinAddress.Trim();
        if (!IPAddress.TryParse(address, out IPAddress parsed) || parsed.AddressFamily != AddressFamily.InterNetwork)
        {
            status = "That address does not look right. It should look like 192.168.1.20";
            return;
        }

        PlayerPrefs.SetString(AddressKey, address);
        PlayerPrefs.Save();
        transport.SetConnectionData(address, port);
        status = manager.StartClient() ? "Connecting to " + address + "..." : "Could not start joining.";
    }

    private void Leave()
    {
        manager.Shutdown();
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
        status = string.IsNullOrEmpty(reason) ? "Disconnected. Check the address, and that the host is running and allowed through the Windows firewall." : reason;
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
            DrawMainMenu(width, height);
            return;
        }

        if (manager.IsClient && !manager.IsConnectedClient)
        {
            DrawConnecting(width, height);
            return;
        }

        if (Cursor.lockState != CursorLockMode.Locked)
        {
            DrawPauseBox(scale);
        }
    }

    private void DrawMainMenu(float width, float height)
    {
        Rect box = new Rect(width * 0.5f - 200f, height * 0.5f - 150f, 400f, 300f);
        GUILayout.BeginArea(box, GUI.skin.box);
        GUILayout.Label("CO-OP");
        GUILayout.Space(6f);
        if (GUILayout.Button("Host a game", GUILayout.Height(40f)))
        {
            Host();
        }

        GUILayout.Space(14f);
        GUILayout.Label("Join a friend: type the host's address");
        joinAddress = GUILayout.TextField(joinAddress, 40);
        if (GUILayout.Button("Join", GUILayout.Height(34f)))
        {
            Join();
        }

        GUILayout.Space(10f);
        GUILayout.Label("Testing on one PC? Join 127.0.0.1");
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
        Rect box = new Rect(20f, 120f, 420f, 170f);
        pauseBoxScreen = new Rect(box.x * scale, box.y * scale, box.width * scale, box.height * scale);
        pauseBoxVisible = true;
        GUILayout.BeginArea(box, GUI.skin.box);
        if (manager.IsHost)
        {
            GUILayout.Label("You are hosting. Friends join with:");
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

        GUILayout.Label("Click the game to keep playing.");
        GUILayout.EndArea();
    }
}
