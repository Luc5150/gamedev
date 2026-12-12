using UnityEngine;

public class StationShop : MonoBehaviour
{
    private const float Reach = 2.6f;

    private static string result = string.Empty;
    private static float resultTimer;

    private TextMesh sign;
    private Transform departButton;
    private TextMesh departSign;
    private Renderer screen;
    private Material screenOn;
    private Material screenOff;
    private bool open;
    private bool departHeld;
    private GUIStyle title;
    private GUIStyle body;

    public static void ShowResult(string message)
    {
        result = message;
        resultTimer = 3f;
    }

    public static StationShop Create(Transform parent, Vector3 kioskSpot, Quaternion kioskFacing, Vector3 departSpot, Quaternion departFacing)
    {
        GameObject root = new GameObject("StationShop");
        root.transform.SetParent(parent, false);
        root.transform.SetPositionAndRotation(kioskSpot, kioskFacing);
        StationShop shop = root.AddComponent<StationShop>();
        Material case_ = RuntimeMaterials.Lit(new Color(0.42f, 0.3f, 0.2f), "StationShop_Case");
        Material awning = RuntimeMaterials.Lit(new Color(0.9f, 0.35f, 0.25f), "StationShop_Awning");
        shop.screenOn = RuntimeMaterials.Glow(new Color(1f, 0.75f, 0.3f), "StationShop_ScreenOn", 1.4f);
        shop.screenOff = RuntimeMaterials.Lit(new Color(0.15f, 0.15f, 0.16f), "StationShop_ScreenOff");
        Prims.Box(root.transform, "KioskBase", new Vector3(0f, 0.6f, 0f), new Vector3(1.4f, 1.2f, 0.8f), case_, true);
        shop.screen = Prims.Box(root.transform, "KioskScreen", new Vector3(0f, 1.55f, -0.05f), new Vector3(1.1f, 0.7f, 0.08f), shop.screenOff).GetComponent<Renderer>();
        Prims.Box(root.transform, "KioskAwning", new Vector3(0f, 2.15f, -0.25f), new Vector3(1.7f, 0.08f, 1.1f), awning);
        foreach (float x in new[] { -0.8f, 0.8f })
        {
            Prims.Box(root.transform, "KioskPole", new Vector3(x, 1.08f, -0.7f), new Vector3(0.07f, 2.15f, 0.07f), case_);
        }

        shop.sign = Prims.Label(root.transform, "KioskSign", new Vector3(0f, 2.55f, 0f), 0.022f, new Color(1f, 0.85f, 0.5f), "STATION SHOP");

        GameObject button = new GameObject("DepartButton");
        button.transform.SetParent(parent, false);
        button.transform.SetPositionAndRotation(departSpot, departFacing);
        Material post = RuntimeMaterials.Lit(new Color(0.2f, 0.2f, 0.22f), "StationShop_Post");
        Prims.Box(button.transform, "DepartPost", new Vector3(0f, 0.55f, 0f), new Vector3(0.3f, 1.1f, 0.3f), post, true);
        Prims.Tube(button.transform, "DepartCap", new Vector3(0f, 1.15f, 0f), new Vector3(0.4f, 0.06f, 0.4f), RuntimeMaterials.Glow(new Color(0.3f, 1f, 0.4f), "StationShop_Depart", 2f));
        shop.departButton = button.transform;
        shop.departSign = Prims.Label(button.transform, "DepartSign", new Vector3(0f, 1.7f, 0f), 0.02f, new Color(0.6f, 1f, 0.6f), string.Empty);
        foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>(true))
        {
            renderer.renderingLayerMask = uint.MaxValue;
        }

        foreach (Renderer renderer in button.GetComponentsInChildren<Renderer>(true))
        {
            renderer.renderingLayerMask = uint.MaxValue;
        }

        return shop;
    }

    private void OnDestroy()
    {
        if (open)
        {
            PlayerInputReader.ExtraMenuOpen = false;
            PlayerInputReader.LockCursor(true);
        }

        if (departButton != null)
        {
            Destroy(departButton.gameObject);
        }
    }

    private void Update()
    {
        if (resultTimer > 0f)
        {
            resultTimer -= Time.deltaTime;
        }

        TeamTrain train = TeamTrain.Current;
        bool shopOpen = train != null && train.StationOpen;
        int money = MissionState.Instance != null ? MissionState.Instance.Score : 0;
        if (sign != null)
        {
            Prims.FaceCamera(sign.transform);
            string text = shopOpen ? "STATION SHOP\n" + money + " cargo money\nPress E" : "STATION SHOP\nopens after the sale";
            if (sign.text != text)
            {
                sign.text = text;
            }
        }

        if (screen != null)
        {
            Material wanted = shopOpen ? screenOn : screenOff;
            if (screen.sharedMaterial != wanted)
            {
                screen.sharedMaterial = wanted;
            }
        }

        if (departSign != null)
        {
            Prims.FaceCamera(departSign.transform);
            string text = shopOpen ? "DEPART NOW\nPress E\n(" + Mathf.CeilToInt(train.DepartSecondsLeft) + " s)" : string.Empty;
            if (departSign.text != text)
            {
                departSign.text = text;
            }
        }

        PlayerNetwork local = PlayerNetwork.Local;
        if (local == null || local.Motor == null || local.Motor.IsDown)
        {
            if (open)
            {
                SetOpen(false);
            }

            return;
        }

        PlayerInputReader input = local.GetComponent<PlayerInputReader>();
        bool interact = input != null && input.enabled && input.Current.Interact;
        bool nearShop = shopOpen && Vector3.Distance(local.transform.position, transform.position) <= Reach + 0.6f;
        if (open && !nearShop)
        {
            SetOpen(false);
        }
        else if (nearShop && interact)
        {
            SetOpen(!open);
        }

        bool nearDepart = shopOpen && departButton != null && Vector3.Distance(local.transform.position, departButton.position) <= Reach;
        if (nearDepart && !open)
        {
            ScreenPrompt.Show("Press E to leave for the next level now", new Color(0.6f, 1f, 0.6f));
            if (interact && !departHeld && TrainNet.Instance != null && TrainNet.Instance.IsSpawned)
            {
                TrainNet.Instance.DepartNowRpc();
            }
        }

        departHeld = input != null && input.Current.Interact;
    }

    private void SetOpen(bool value)
    {
        open = value;
        PlayerInputReader.ExtraMenuOpen = value;
        PlayerInputReader.LockCursor(!value);
    }

    private void OnGUI()
    {
        if (!open)
        {
            return;
        }

        ShopNet net = ShopNet.Instance;
        title ??= new GUIStyle(GUI.skin.label) { fontSize = 20, fontStyle = FontStyle.Bold };
        body ??= new GUIStyle(GUI.skin.label) { fontSize = 13, wordWrap = true };
        float width = 470f;
        float height = 470f;
        Rect area = new Rect((Screen.width - width) * 0.5f, (Screen.height - height) * 0.5f, width, height);
        GUI.Box(area, GUIContent.none);
        GUILayout.BeginArea(new Rect(area.x + 14f, area.y + 10f, width - 28f, height - 20f));
        GUILayout.Label("STATION SHOP", title);
        if (net == null || MissionState.Instance == null)
        {
            GUILayout.Label("The shop is closed.", body);
            GUILayout.EndArea();
            return;
        }

        GUILayout.Label("Cargo money: " + (net.Infinite ? "INFINITE" : MissionState.Instance.Score.ToString()) + "   (what you spend here is taken off this run's score)", body);
        GUILayout.Space(6f);
        for (int i = 0; i < ShopNet.StationOffers.Length; i++)
        {
            ShopNet.StationOffer offer = ShopNet.StationOffers[i];
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(offer.Name + "  (" + offer.Price + ")", GUILayout.Width(170f)))
            {
                net.BuyStationRpc(i);
            }

            GUILayout.Label(offer.Blurb, body);
            GUILayout.EndHorizontal();
        }

        GUILayout.Space(8f);
        GUILayout.Label("Tip: hop out of your mech (O) to stretch your legs while you shop.", body);
        if (resultTimer > 0f)
        {
            GUILayout.Label(result, title);
        }

        if (GUILayout.Button("Close (E)"))
        {
            SetOpen(false);
        }

        GUILayout.EndArea();
    }
}
