using System.Collections.Generic;
using UnityEngine;

public class GuideConsole : MonoBehaviour
{
    private const float Reach = 1.8f;
    private const int Downsample = 2;
    private const float EnemyRefresh = 0.6f;

    private static Texture2D mapTexture;
    private static CavernLayout mapLayout;
    private static Texture2D dot;

    private readonly List<Vector2> enemyBlips = new List<Vector2>();
    private bool open;
    private bool consoleHeld;
    private float enemyTimer;
    private TextMesh sign;
    private GUIStyle title;
    private GUIStyle small;

    public static bool IsOpen { get; private set; }
    public static float PlayerDistance { get; private set; } = float.MaxValue;

    public static GuideConsole Create(Transform car, Vector3 localPosition, Material trim)
    {
        GameObject root = new GameObject("GuideConsole");
        root.transform.SetParent(car, false);
        root.transform.localPosition = localPosition;
        root.transform.localRotation = Quaternion.Euler(0f, -90f, 0f);
        Material screen = RuntimeMaterials.Glow(new Color(0.2f, 0.9f, 0.6f), "GuideScreen", 1.4f);
        Prims.Box(root.transform, "ConsoleDesk", new Vector3(0f, 0.5f, 0f), new Vector3(0.9f, 1f, 0.5f), trim, true);
        GameObject face = Prims.Box(root.transform, "ConsoleScreen", new Vector3(0f, 1.15f, 0.05f), new Vector3(0.75f, 0.45f, 0.06f), screen);
        face.transform.localRotation = Quaternion.Euler(-20f, 0f, 0f);
        GuideConsole console = root.AddComponent<GuideConsole>();
        return console;
    }

    private void OnDisable()
    {
        if (open)
        {
            SetOpen(false);
        }
    }

    private void Update()
    {
        if (sign != null && sign.gameObject.activeSelf)
        {
            Prims.FaceCamera(sign.transform);
        }

        PlayerNetwork local = PlayerNetwork.Local;
        float consoleDistance = local != null ? Vector3.Distance(local.transform.position, transform.position) : float.MaxValue;
        bool near = local != null && local.Motor != null && !local.Motor.IsDown && consoleDistance <= Reach;
        PlayerDistance = near ? consoleDistance : float.MaxValue;
        if (open && !near)
        {
            SetOpen(false);
            return;
        }

        if (open)
        {
            enemyTimer -= Time.deltaTime;
            if (enemyTimer <= 0f)
            {
                enemyTimer = EnemyRefresh;
                RefreshEnemies();
            }
        }

        if (!near)
        {
            return;
        }

        PlayerInputReader input = local.GetComponent<PlayerInputReader>();
        bool leverCloser = TeamTrain.LeverDistance < consoleDistance;
        if (!open && !leverCloser)
        {
            ScreenPrompt.Show("Guide console  [E]", new Color(0.6f, 1f, 0.8f));
        }

        if (input != null && input.enabled && input.Current.Interact && !consoleHeld && (open || !leverCloser))
        {
            consoleHeld = true;
            SetOpen(!open);
        }

        if (input == null || !input.Current.Interact)
        {
            consoleHeld = false;
        }
    }

    private void SetOpen(bool value)
    {
        open = value;
        IsOpen = value;
        if (sign != null)
        {
            sign.gameObject.SetActive(!value);
        }

        PlayerInputReader.ExtraMenuOpen = value;
        PlayerInputReader.LockCursor(!value);
        PlayerNetwork local = PlayerNetwork.Local;
        if (local != null && local.Motor != null)
        {
            local.Motor.Frozen = value;
        }

        if (value)
        {
            enemyTimer = 0f;
        }
    }

    private void RefreshEnemies()
    {
        enemyBlips.Clear();
        foreach (EnemyHealth enemy in FindObjectsByType<EnemyHealth>(FindObjectsSortMode.None))
        {
            if (enemy == null || enemy.IsDead || Random.value < 0.25f)
            {
                continue;
            }

            Vector3 p = enemy.transform.position;
            enemyBlips.Add(new Vector2(p.x + Random.Range(-3f, 3f), p.z + Random.Range(-3f, 3f)));
        }
    }

    private static void EnsureMap(CavernLayout layout)
    {
        if (dot == null)
        {
            dot = new Texture2D(1, 1);
            dot.SetPixel(0, 0, Color.white);
            dot.Apply();
        }

        if (mapLayout == layout && mapTexture != null)
        {
            return;
        }

        mapLayout = layout;
        int width = Mathf.Max(1, layout.Columns / Downsample);
        int height = Mathf.Max(1, layout.Rows / Downsample);
        mapTexture = new Texture2D(width, height, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
        System.Random noise = new System.Random(width * 31 + height);
        for (int x = 0; x < width; x++)
        {
            for (int y = 0; y < height; y++)
            {
                bool open = layout.Open[Mathf.Min(layout.Columns - 1, x * Downsample), Mathf.Min(layout.Rows - 1, y * Downsample)];
                float grain = (float)noise.NextDouble() * 0.08f;
                mapTexture.SetPixel(x, y, open ? new Color(0.1f + grain, 0.45f + grain, 0.3f + grain) : new Color(0.02f, 0.06f + grain * 0.5f, 0.04f));
            }
        }

        mapTexture.Apply();
    }

    private void OnGUI()
    {
        GUI.depth = -100;
        if (!open)
        {
            return;
        }

        FacilityGenerator generator = FacilityGenerator.Instance;
        if (generator == null || generator.Layout == null)
        {
            return;
        }

        CavernLayout layout = generator.Layout;
        EnsureMap(layout);
        title ??= new GUIStyle(GUI.skin.label) { fontSize = 20, fontStyle = FontStyle.Bold };
        small ??= new GUIStyle(GUI.skin.label) { fontSize = 13 };
        title.normal.textColor = new Color(0.6f, 1f, 0.8f);
        small.normal.textColor = new Color(0.7f, 1f, 0.85f);

        float mapWidth = Mathf.Min(Screen.width - 80f, 1100f);
        float scale = mapWidth / CavernLayout.Width;
        float mapHeight = CavernLayout.Depth * scale;
        Rect area = new Rect((Screen.width - mapWidth) * 0.5f, (Screen.height - mapHeight) * 0.5f, mapWidth, mapHeight);
        GUI.color = new Color(0.01f, 0.03f, 0.02f, 1f);
        GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), dot);
        GUI.color = Color.white;
        GUI.Label(new Rect(area.x, area.y - 60f, 600f, 30f), "GUIDE CONSOLE  (hold V to talk on the walkie)", title);
        GUI.Label(new Rect(area.x, area.y - 32f, 900f, 24f), "Green = teammates   Red = something moving (fuzzy)   White = train   " + (GameFeatures.BlastDoors ? "Click a door to shut it for 25 s.  " : "") + "E to leave.", small);
        GUI.DrawTexture(area, mapTexture);

        for (int line = 0; line < 6; line++)
        {
            float y = area.y + Mathf.Repeat(Time.time * 40f + line * area.height / 6f, area.height);
            GUI.color = new Color(0.4f, 1f, 0.7f, 0.06f);
            GUI.DrawTexture(new Rect(area.x, y, area.width, 2f), dot);
        }

        GUI.color = new Color(1f, 0.25f, 0.2f, 0.55f + Mathf.Sin(Time.time * 7f) * 0.25f);
        foreach (Vector2 blip in enemyBlips)
        {
            DrawBlip(area, scale, blip, 7f);
        }

        if (TeamTrain.Current != null)
        {
            GUI.color = Color.white;
            DrawBlip(area, scale, new Vector2(transform.position.x, transform.position.z), 9f);
        }

        GUI.color = new Color(0.35f, 1f, 0.45f);
        foreach (PlayerNetwork player in PlayerNetwork.All)
        {
            if (player == null)
            {
                continue;
            }

            Vector2 p = new Vector2(player.transform.position.x, player.transform.position.z);
            DrawBlip(area, scale, p, 8f);
            Vector2 screen = ToScreen(area, scale, p);
            GUI.Label(new Rect(screen.x + 6f, screen.y - 10f, 40f, 20f), "P" + (player.PlayerIndex + 1), small);
        }

        GUI.color = Color.white;
        TrainNet net = TrainNet.Instance;
        foreach (BlastDoor door in BlastDoor.All)
        {
            if (door == null || !GameFeatures.BlastDoors)
            {
                continue;
            }

            Vector2 screen = ToScreen(area, scale, door.MapPoint);
            GUI.backgroundColor = door.Closed ? new Color(1f, 0.3f, 0.2f) : new Color(1f, 0.85f, 0.3f);
            string label = (door.Index + 1) + (door.Closed ? " SHUT" : "");
            if (GUI.Button(new Rect(screen.x - 22f, screen.y - 11f, 44f + (door.Closed ? 26f : 0f), 22f), label) && net != null)
            {
                net.ToggleDoorRpc(door.Index);
            }
        }

        GUI.backgroundColor = Color.white;
    }

    private static Vector2 ToScreen(Rect area, float scale, Vector2 map)
    {
        return new Vector2(area.x + map.x * scale, area.y + area.height - map.y * scale);
    }

    private static void DrawBlip(Rect area, float scale, Vector2 map, float size)
    {
        Vector2 screen = ToScreen(area, scale, map);
        GUI.DrawTexture(new Rect(screen.x - size * 0.5f, screen.y - size * 0.5f, size, size), dot);
    }
}
