using UnityEngine;

public class ToolRack : MonoBehaviour
{
    private const float Reach = 1.6f;
    private const float StandX = -7.2f;
    private static readonly float[] StandZ = { 3f, 5.5f, 8f };
    private static readonly Color SignColor = new Color(1f, 0.85f, 0.2f);

    private readonly Transform[] stands = new Transform[3];
    private readonly Transform[] models = new Transform[3];
    private readonly TextMesh[] texts = new TextMesh[3];
    private readonly string[] shownTexts = new string[3];

    public static ToolRack Create(Vector3 shipPosition, Material wallMaterial)
    {
        ToolRack rack = new GameObject("ToolRack").AddComponent<ToolRack>();
        rack.transform.position = shipPosition;
        rack.Build(wallMaterial);
        return rack;
    }

    private void Build(Material wallMaterial)
    {
        Label("ToolRack_Sign", new Vector3(-7.9f, 3.3f, 5.5f), "ELEMENT TOOLS", 0.03f, SignColor);

        for (int i = 0; i < Elements.All.Length; i++)
        {
            Element element = Elements.All[i];
            Vector3 basePosition = new Vector3(StandX, 0f, StandZ[i]);

            GameObject stand = GameObject.CreatePrimitive(PrimitiveType.Cube);
            stand.name = "ToolStand_" + Elements.NameOf(element);
            stand.transform.SetParent(transform, false);
            stand.transform.localPosition = basePosition + Vector3.up * 0.45f;
            stand.transform.localScale = new Vector3(0.9f, 0.9f, 0.9f);
            if (wallMaterial != null)
            {
                stand.GetComponent<Renderer>().sharedMaterial = wallMaterial;
            }

            stands[i] = stand.transform;

            GameObject model = GameObject.CreatePrimitive(PrimitiveType.Cube);
            model.name = "ToolModel_" + Elements.NameOf(element);
            Collider collider = model.GetComponent<Collider>();
            collider.enabled = false;
            Destroy(collider);
            model.transform.SetParent(transform, false);
            model.transform.localPosition = basePosition + Vector3.up * 1.35f;
            model.transform.localScale = new Vector3(0.18f, 0.18f, 0.6f);
            model.GetComponent<Renderer>().sharedMaterial = ElementalPuzzles.Tinted(Elements.ColorOf(element), "ToolModel" + element);
            models[i] = model.transform;

            texts[i] = Label("ToolText_" + Elements.NameOf(element), basePosition + Vector3.up * 2.35f, string.Empty, 0.014f, Elements.ColorOf(element));
        }
    }

    private void Update()
    {
        PlayerNetwork local = PlayerNetwork.Local;
        PlayerTools tools = local != null ? local.GetComponent<PlayerTools>() : null;

        int closest = -1;
        float closestDistance = Reach;
        for (int i = 0; i < stands.Length; i++)
        {
            models[i].Rotate(0f, 50f * Time.deltaTime, 0f, Space.World);

            Element element = Elements.All[i];
            string state = tools != null && tools.Has(element) ? "IN YOUR KIT" : "Press E to take";
            string text = Elements.NameOf(element).ToUpperInvariant() + "\n" + Elements.JobOf(element) + "\n" + state;
            if (shownTexts[i] != text)
            {
                shownTexts[i] = text;
                texts[i].text = text;
            }

            if (local == null)
            {
                continue;
            }

            Vector3 offset = local.transform.position - stands[i].position;
            offset.y = 0f;
            if (offset.magnitude <= closestDistance)
            {
                closestDistance = offset.magnitude;
                closest = i;
            }
        }

        if (closest < 0 || tools == null || local.Motor == null || local.Motor.IsDown)
        {
            return;
        }

        PlayerInputReader input = local.GetComponent<PlayerInputReader>();
        if (input != null && input.enabled && input.Current.Interact)
        {
            tools.Take(Elements.All[closest]);
        }
    }

    private TextMesh Label(string labelName, Vector3 localPosition, string text, float size, Color color)
    {
        GameObject labelObject = new GameObject(labelName);
        labelObject.transform.SetParent(transform, false);
        labelObject.transform.localPosition = localPosition;
        labelObject.transform.localRotation = Quaternion.LookRotation(Vector3.left);

        Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        TextMesh label = labelObject.AddComponent<TextMesh>();
        label.font = font;
        label.text = text;
        label.fontSize = 100;
        label.characterSize = size;
        label.anchor = TextAnchor.MiddleCenter;
        label.alignment = TextAlignment.Center;
        label.color = color;
        labelObject.GetComponent<MeshRenderer>().sharedMaterial = WorldTextMaterial.For(font);
        return label;
    }
}
