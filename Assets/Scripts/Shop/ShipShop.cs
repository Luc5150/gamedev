using UnityEngine;

public class ShipShop : MonoBehaviour
{
    private const float Reach = 2.4f;

    private static ShipShop instance;
    private static string result = string.Empty;
    private static float resultTimer;

    private TextMesh sign;
    private bool open;
    private GUIStyle title;
    private GUIStyle body;

    public static void ShowResult(string message)
    {
        result = message;
        resultTimer = 3f;
    }

    public static ShipShop Create(Transform parent, Vector3 localPosition, Quaternion localRotation)
    {
        GameObject root = new GameObject("ShopTerminal");
        root.transform.SetParent(parent, false);
        root.transform.localPosition = localPosition;
        root.transform.localRotation = localRotation;
        ShipShop shop = root.AddComponent<ShipShop>();
        Material case_ = RuntimeMaterials.Lit(new Color(0.3f, 0.32f, 0.36f), "Shop_Case");
        Material screen = RuntimeMaterials.Glow(new Color(0.2f, 0.8f, 0.5f), "Shop_Screen", 1.2f);
        Prims.Box(root.transform, "ShopBase", new Vector3(0f, 0.6f, 0f), new Vector3(1.2f, 1.2f, 0.7f), case_, true);
        Prims.Box(root.transform, "ShopScreen", new Vector3(0f, 1.55f, -0.05f), new Vector3(1f, 0.7f, 0.08f), screen);
        shop.sign = Prims.Label(root.transform, "ShopSign", new Vector3(0f, 2.25f, 0f), 0.025f, new Color(0.6f, 1f, 0.75f), "SHIP SHOP\nPress E");
        return shop;
    }

    private void Awake()
    {
        instance = this;
    }

    private void OnDestroy()
    {
        if (instance == this)
        {
            instance = null;
            if (open)
            {
                PlayerInputReader.ExtraMenuOpen = false;
            }
        }
    }

    private void Update()
    {
        if (resultTimer > 0f)
        {
            resultTimer -= Time.deltaTime;
        }

        if (sign != null)
        {
            Prims.FaceCamera(sign.transform);
            ShopNet net = ShopNet.Instance;
            string text = net != null ? "SHIP SHOP\n" + (net.Infinite ? "INFINITE" : net.Credits.ToString()) + " credits\nPress E" : "SHIP SHOP";
            if (sign.text != text)
            {
                sign.text = text;
            }
        }

        PlayerNetwork local = PlayerNetwork.Local;
        bool near = local != null && local.Motor != null && !local.Motor.IsDown && Vector3.Distance(local.transform.position, transform.position) <= Reach + 0.6f;
        if (open && !near)
        {
            SetOpen(false);
            return;
        }

        if (!near)
        {
            return;
        }

        PlayerInputReader input = local.GetComponent<PlayerInputReader>();
        if (input != null && input.enabled && input.Current.Interact)
        {
            SetOpen(!open);
        }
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
        PlayerGear gear = PlayerGear.Local;
        if (title == null)
        {
            title = new GUIStyle(GUI.skin.label) { fontSize = 20, fontStyle = FontStyle.Bold };
            body = new GUIStyle(GUI.skin.label) { fontSize = 13, wordWrap = true };
        }

        float width = 460f;
        float height = 640f;
        Rect area = new Rect((Screen.width - width) * 0.5f, (Screen.height - height) * 0.5f, width, height);
        GUI.Box(area, GUIContent.none);
        GUILayout.BeginArea(new Rect(area.x + 14f, area.y + 10f, width - 28f, height - 20f));
        GUILayout.Label("SHIP SHOP", title);
        if (net == null)
        {
            GUILayout.Label("The shop is offline.", body);
            GUILayout.EndArea();
            return;
        }

        GUILayout.Label("Credits: " + (net.Infinite ? "INFINITE" : net.Credits.ToString()) + "   Free upgrades: " + net.FreeUpgrades + "   (finish runs to earn credits; a free upgrade every " + ShopNet.RunsPerFreeUpgrade + " runs)", body);
        GUILayout.Space(6f);
        for (int i = 0; i < ShopNet.Items.Length; i++)
        {
            ShopNet.Offer offer = ShopNet.Items[i];
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(offer.Name + "  (" + offer.Price + ")", GUILayout.Width(170f)))
            {
                net.BuyItemRpc(i);
            }

            GUILayout.Label(offer.Blurb, body);
            GUILayout.EndHorizontal();
        }

        GUILayout.Space(8f);
        if (gear != null)
        {
            UpgradeRow(net, true, gear.LegsLevel, "Legs: run faster");
            UpgradeRow(net, false, gear.ArmsLevel, "Arms: carry more, throw harder, lift heavy loot alone");
        }

        GUILayout.Space(8f);
        GUILayout.Label("TRAIN UPGRADES (shared by the whole crew, stay forever)", body);
        for (int i = 0; i < ShopNet.TrainOffers.Length; i++)
        {
            ShopNet.TrainOffer offer = ShopNet.TrainOffers[i];
            bool owned = (net.TrainUpgrades & offer.Bit) != 0;
            GUILayout.BeginHorizontal();
            GUI.enabled = !owned;
            if (GUILayout.Button(offer.Name + (owned ? "  OWNED" : "  (" + offer.Price + ")"), GUILayout.Width(170f)))
            {
                net.BuyTrainUpgradeRpc(i);
            }

            GUI.enabled = true;
            GUILayout.Label(offer.Blurb, body);
            GUILayout.EndHorizontal();
        }

        GUILayout.Space(8f);
        GUILayout.Label("Healing is always free: you are repaired every time you get back to the ship.", body);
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

    private void UpgradeRow(ShopNet net, bool legs, int level, string blurb)
    {
        int price = ShopNet.UpgradePrice(level);
        string label = (legs ? "Legs " : "Arms ") + level + "/" + PlayerGear.MaxUpgrade + (price < 0 ? "  MAX" : net.FreeUpgrades > 0 ? "  (FREE)" : "  (" + price + ")");
        GUILayout.BeginHorizontal();
        GUI.enabled = price >= 0;
        if (GUILayout.Button(label, GUILayout.Width(170f)))
        {
            net.BuyUpgradeRpc(legs);
        }

        GUI.enabled = true;
        GUILayout.Label(blurb, body);
        GUILayout.EndHorizontal();
    }
}
