using System.Collections.Generic;
using UnityEngine;

public class ShipHub : MonoBehaviour
{
    private const float HallHalfWidth = 8f;
    private const float HallHalfLength = 10f;
    private const float WallHeight = 4f;
    private const float WallThickness = 0.5f;
    private const float DoorWidth = 3f;
    private const float DoorHeight = 3f;
    private const float ButtonReach = 2.5f;
    private const int LeftWingRuns = 1;
    private const int RightWingRuns = 2;
    private const int BackRoomRuns = 3;

    private static readonly Color ButtonReadyColor = new Color(0.9f, 0.15f, 0.1f);
    private static readonly Color ButtonUsedColor = new Color(0.35f, 0.35f, 0.35f);
    private static readonly Color ScreenColor = new Color(0.08f, 0.1f, 0.12f);
    private static readonly Color ScreenTextColor = new Color(0.3f, 1f, 0.45f);
    private static readonly Color PromptTextColor = new Color(0.1f, 0.1f, 0.12f);
    private static readonly Color BarrierColor = new Color(0.55f, 0.12f, 0.1f);
    private static readonly Color BarrierTextColor = new Color(1f, 0.85f, 0.2f);
    private static readonly Color WingFloorColor = new Color(0.45f, 0.62f, 0.75f);

    private FacilityGenerator generator;
    private Transform button;
    private Renderer buttonRenderer;
    private TextMesh promptText;
    private Material barrierMaterial;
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
        int runs = RunCounter.Completed;
        float edgeX = HallHalfWidth + WallThickness * 0.5f;
        float edgeZ = HallHalfLength + WallThickness * 0.5f;
        Material wingFloor = Tinted(floorMaterial, WingFloorColor, "ShipWingFloor");
        barrierMaterial = Tinted(wallMaterial, BarrierColor, "ShipBarrierRed");

        Block("Hall_Floor", new Vector3(0f, -0.25f, 0f), new Vector3(edgeX * 2f + WallThickness, 0.5f, edgeZ * 2f + WallThickness), floorMaterial);
        Wall("Hall_Wall_Front", new Vector3(-edgeX, 0f, edgeZ), new Vector3(edgeX, 0f, edgeZ), false, wallMaterial);
        Wall("Hall_Wall_Back", new Vector3(-edgeX, 0f, -edgeZ), new Vector3(edgeX, 0f, -edgeZ), true, wallMaterial);
        Wall("Hall_Wall_Left", new Vector3(-edgeX, 0f, -edgeZ), new Vector3(-edgeX, 0f, edgeZ), true, wallMaterial);
        Wall("Hall_Wall_Right", new Vector3(edgeX, 0f, -edgeZ), new Vector3(edgeX, 0f, edgeZ), true, wallMaterial);

        float wingFar = edgeX + 8.5f;
        Block("LeftWing_Floor", new Vector3(-(edgeX + wingFar) * 0.5f, -0.25f, 0f), new Vector3(wingFar - edgeX, 0.5f, 11f), wingFloor);
        Wall("LeftWing_Wall_Out", new Vector3(-wingFar, 0f, -5.5f), new Vector3(-wingFar, 0f, 5.5f), false, wallMaterial);
        Wall("LeftWing_Wall_N", new Vector3(-wingFar, 0f, 5.5f), new Vector3(-edgeX, 0f, 5.5f), false, wallMaterial);
        Wall("LeftWing_Wall_S", new Vector3(-wingFar, 0f, -5.5f), new Vector3(-edgeX, 0f, -5.5f), false, wallMaterial);
        Lock("LeftWing", new Vector3(-edgeX, 0f, 0f), Vector3.forward, Vector3.right, LeftWingRuns, runs);

        Block("RightWing_Floor", new Vector3((edgeX + wingFar) * 0.5f, -0.25f, 0f), new Vector3(wingFar - edgeX, 0.5f, 11f), wingFloor);
        Wall("RightWing_Wall_Out", new Vector3(wingFar, 0f, -5.5f), new Vector3(wingFar, 0f, 5.5f), false, wallMaterial);
        Wall("RightWing_Wall_N", new Vector3(edgeX, 0f, 5.5f), new Vector3(wingFar, 0f, 5.5f), false, wallMaterial);
        Wall("RightWing_Wall_S", new Vector3(edgeX, 0f, -5.5f), new Vector3(wingFar, 0f, -5.5f), false, wallMaterial);
        Lock("RightWing", new Vector3(edgeX, 0f, 0f), Vector3.forward, Vector3.left, RightWingRuns, runs);

        float backFar = edgeZ + 8.5f;
        Block("BackRoom_Floor", new Vector3(0f, -0.25f, -(edgeZ + backFar) * 0.5f), new Vector3(11f, 0.5f, backFar - edgeZ), wingFloor);
        Wall("BackRoom_Wall_Out", new Vector3(-5.5f, 0f, -backFar), new Vector3(5.5f, 0f, -backFar), false, wallMaterial);
        Wall("BackRoom_Wall_W", new Vector3(-5.5f, 0f, -backFar), new Vector3(-5.5f, 0f, -edgeZ), false, wallMaterial);
        Wall("BackRoom_Wall_E", new Vector3(5.5f, 0f, -backFar), new Vector3(5.5f, 0f, -edgeZ), false, wallMaterial);
        Lock("BackRoom", new Vector3(0f, 0f, -edgeZ), Vector3.right, Vector3.forward, BackRoomRuns, runs);

        Block("Console", new Vector3(0f, 0.5f, 7f), new Vector3(1.4f, 1f, 0.8f), wallMaterial);
        GameObject buttonObject = Block("LaunchButton", new Vector3(0f, 1.1f, 7f), new Vector3(0.6f, 0.2f, 0.6f), Tinted(wallMaterial, ButtonReadyColor, "ShipButtonRed"));
        button = buttonObject.transform;
        buttonRenderer = buttonObject.GetComponent<Renderer>();

        Block("RunScreen", new Vector3(0f, 2.7f, HallHalfLength - 0.05f), new Vector3(5f, 1.8f, 0.1f), Tinted(wallMaterial, ScreenColor, "ShipScreenDark"));
        Label("RunCounterText", new Vector3(0f, 2.7f, HallHalfLength - 0.15f), Quaternion.identity, "RUNS COMPLETED\n" + runs, 0.045f, ScreenTextColor);
        promptText = Label("PromptText", new Vector3(0f, 1.6f, 7f), Quaternion.identity, "Press E to launch", 0.018f, PromptTextColor);
    }

    private void Wall(string wallName, Vector3 from, Vector3 to, bool hasDoor, Material material)
    {
        Vector3 along = (to - from).normalized;
        float length = (to - from).magnitude + WallThickness;
        Vector3 middle = (from + to) * 0.5f;

        if (!hasDoor)
        {
            Block(wallName, middle + Vector3.up * WallHeight * 0.5f, WallScale(along, length, WallHeight), material);
            return;
        }

        float piece = (length - DoorWidth) * 0.5f;
        float offset = DoorWidth * 0.5f + piece * 0.5f;
        Block(wallName, middle - along * offset + Vector3.up * WallHeight * 0.5f, WallScale(along, piece, WallHeight), material);
        Block(wallName, middle + along * offset + Vector3.up * WallHeight * 0.5f, WallScale(along, piece, WallHeight), material);
        float lintel = WallHeight - DoorHeight;
        Block(wallName + "_Top", middle + Vector3.up * (DoorHeight + lintel * 0.5f), WallScale(along, DoorWidth, lintel), material);
    }

    private void Lock(string areaName, Vector3 doorCenter, Vector3 along, Vector3 intoHall, int runsNeeded, int runsDone)
    {
        if (runsDone >= runsNeeded)
        {
            return;
        }

        Block(areaName + "_Barrier", doorCenter + Vector3.up * DoorHeight * 0.5f, WallScale(along, DoorWidth, DoorHeight), barrierMaterial);
        int runsLeft = runsNeeded - runsDone;
        string text = "LOCKED\n" + runsLeft + (runsLeft == 1 ? " more run" : " more runs");
        Label(areaName + "_LockText", doorCenter + intoHall * (WallThickness * 0.5f + 0.05f) + Vector3.up * 1.6f, Quaternion.LookRotation(-intoHall), text, 0.025f, BarrierTextColor);
    }

    private static Vector3 WallScale(Vector3 along, float length, float height)
    {
        if (Mathf.Abs(along.x) > 0.5f)
        {
            return new Vector3(length, height, WallThickness);
        }

        return new Vector3(WallThickness, height, length);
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
            point.SetPositionAndRotation(transform.TransformPoint(new Vector3(x, 0f, -5f)), transform.rotation);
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

    private TextMesh Label(string labelName, Vector3 localPosition, Quaternion localRotation, string text, float size, Color color)
    {
        GameObject labelObject = new GameObject(labelName);
        labelObject.transform.SetParent(transform, false);
        labelObject.transform.localPosition = localPosition;
        labelObject.transform.localRotation = localRotation;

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
