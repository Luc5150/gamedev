using System.Collections.Generic;
using UnityEngine;

public class ShipHub : MonoBehaviour
{
    private const float InsideWidth = 10f;
    private const float InsideLength = 14f;
    private const float WallHeight = 4f;
    private const float WallThickness = 0.5f;
    private const float ButtonReach = 2.5f;

    private static readonly Color ButtonReadyColor = new Color(0.9f, 0.15f, 0.1f);
    private static readonly Color ButtonUsedColor = new Color(0.35f, 0.35f, 0.35f);
    private static readonly Color ScreenColor = new Color(0.08f, 0.1f, 0.12f);
    private static readonly Color ScreenTextColor = new Color(0.3f, 1f, 0.45f);
    private static readonly Color PromptTextColor = new Color(0.1f, 0.1f, 0.12f);

    private FacilityGenerator generator;
    private Transform button;
    private Renderer buttonRenderer;
    private TextMesh promptText;
    private readonly List<Vector3> dropPositions = new List<Vector3>();
    private readonly List<float> dropYaws = new List<float>();
    private bool launched;

    public static ShipHub Create(FacilityGenerator generator, Vector3 position, Material floorMaterial, Material wallMaterial)
    {
        ShipHub hub = new GameObject("Ship").AddComponent<ShipHub>();
        hub.transform.position = position;
        hub.generator = generator;
        hub.Build(floorMaterial, wallMaterial);
        hub.MoveSpawnPointsAboard();
        return hub;
    }

    private void Build(Material floorMaterial, Material wallMaterial)
    {
        float halfWidth = InsideWidth * 0.5f;
        float halfLength = InsideLength * 0.5f;
        float outerWidth = InsideWidth + WallThickness * 2f;
        float outerLength = InsideLength + WallThickness * 2f;
        float wallY = WallHeight * 0.5f;

        Block("ShipFloor", new Vector3(0f, -0.25f, 0f), new Vector3(outerWidth, 0.5f, outerLength), floorMaterial);
        Block("ShipWall_Left", new Vector3(-halfWidth - WallThickness * 0.5f, wallY, 0f), new Vector3(WallThickness, WallHeight, outerLength), wallMaterial);
        Block("ShipWall_Right", new Vector3(halfWidth + WallThickness * 0.5f, wallY, 0f), new Vector3(WallThickness, WallHeight, outerLength), wallMaterial);
        Block("ShipWall_Back", new Vector3(0f, wallY, -halfLength - WallThickness * 0.5f), new Vector3(InsideWidth, WallHeight, WallThickness), wallMaterial);
        Block("ShipWall_Front", new Vector3(0f, wallY, halfLength + WallThickness * 0.5f), new Vector3(InsideWidth, WallHeight, WallThickness), wallMaterial);

        Block("Console", new Vector3(0f, 0.5f, 4f), new Vector3(1.4f, 1f, 0.8f), wallMaterial);
        GameObject buttonObject = Block("LaunchButton", new Vector3(0f, 1.1f, 4f), new Vector3(0.6f, 0.2f, 0.6f), Tinted(wallMaterial, ButtonReadyColor, "ShipButtonRed"));
        button = buttonObject.transform;
        buttonRenderer = buttonObject.GetComponent<Renderer>();

        Block("RunScreen", new Vector3(0f, 2.7f, halfLength - 0.05f), new Vector3(5f, 1.8f, 0.1f), Tinted(wallMaterial, ScreenColor, "ShipScreenDark"));
        Label("RunCounterText", new Vector3(0f, 2.7f, halfLength - 0.15f), "RUNS COMPLETED\n" + RunCounter.Completed, 0.045f, ScreenTextColor);
        promptText = Label("PromptText", new Vector3(0f, 1.6f, 4f), "Press E to launch", 0.018f, PromptTextColor);
    }

    private void MoveSpawnPointsAboard()
    {
        List<SpawnPoint> points = new List<SpawnPoint>(SpawnPoint.All);
        points.Sort((a, b) => a.PlayerIndex.CompareTo(b.PlayerIndex));

        for (int i = 0; i < points.Count; i++)
        {
            Transform point = points[i].transform;
            dropPositions.Add(point.position);
            dropYaws.Add(point.eulerAngles.y);

            float x = (i - (points.Count - 1) * 0.5f) * 2f;
            point.SetPositionAndRotation(transform.TransformPoint(new Vector3(x, 0f, -4f)), transform.rotation);
        }
    }

    private void Update()
    {
        if (launched || button == null)
        {
            return;
        }

        foreach (PlayerMotor player in PlayerMotor.All)
        {
            Vector3 offset = player.transform.position - button.position;
            offset.y = 0f;
            if (offset.magnitude > ButtonReach)
            {
                continue;
            }

            PlayerInputReader input = player.GetComponent<PlayerInputReader>();
            if (input != null && input.Current.Interact)
            {
                Launch();
                return;
            }
        }
    }

    private void Launch()
    {
        launched = true;
        buttonRenderer.material.color = ButtonUsedColor;
        promptText.text = "Launched";

        generator.GenerateNewRun();

        List<PlayerMotor> players = new List<PlayerMotor>(PlayerMotor.All);
        for (int i = 0; i < players.Count; i++)
        {
            Vector3 position = Vector3.zero;
            float yaw = 0f;
            if (dropPositions.Count > 0)
            {
                position = dropPositions[i % dropPositions.Count];
                yaw = dropYaws[i % dropYaws.Count];
            }

            players[i].Teleport(position, yaw);
        }

        Debug.Log("Run " + (RunCounter.Completed + 1) + " started. Reach " + (MissionState.Instance != null ? MissionState.Instance.ScoreToFinishRun : 20) + " points and return to the green flag.");
    }

    private GameObject Block(string blockName, Vector3 localPosition, Vector3 scale, Material material)
    {
        GameObject block = GameObject.CreatePrimitive(PrimitiveType.Cube);
        block.name = blockName;
        block.transform.SetParent(transform, false);
        block.transform.localPosition = localPosition;
        block.transform.localScale = scale;
        if (material != null)
        {
            block.GetComponent<Renderer>().sharedMaterial = material;
        }

        return block;
    }

    private TextMesh Label(string labelName, Vector3 localPosition, string text, float size, Color color)
    {
        GameObject labelObject = new GameObject(labelName);
        labelObject.transform.SetParent(transform, false);
        labelObject.transform.localPosition = localPosition;

        Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        TextMesh label = labelObject.AddComponent<TextMesh>();
        label.font = font;
        label.text = text;
        label.fontSize = 100;
        label.characterSize = size;
        label.anchor = TextAnchor.MiddleCenter;
        label.alignment = TextAlignment.Center;
        label.color = color;
        labelObject.GetComponent<MeshRenderer>().sharedMaterial = font.material;
        return label;
    }

    private static Material Tinted(Material source, Color color, string materialName)
    {
        Material material;
        if (source != null)
        {
            material = new Material(source);
        }
        else
        {
            GameObject temporary = GameObject.CreatePrimitive(PrimitiveType.Cube);
            material = new Material(temporary.GetComponent<Renderer>().sharedMaterial);
            Destroy(temporary);
        }

        material.name = materialName;
        material.color = color;
        return material;
    }
}
