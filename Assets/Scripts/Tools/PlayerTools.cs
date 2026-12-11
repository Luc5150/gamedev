using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public class PlayerTools : NetworkBehaviour
{
    [SerializeField] private PlayerInputReader input;
    [SerializeField] private Transform aimOrigin;

    private const int BeamPoints = 10;

    private static readonly Element[][] StartingLoadouts =
    {
        new[] { Element.Cold, Element.Heat },
        new[] { Element.Heat, Element.Shock },
        new[] { Element.Shock, Element.Cold }
    };

    private static readonly Dictionary<Element, Material> beamMaterials = new Dictionary<Element, Material>();

    private readonly NetworkVariable<byte> firstSlot = new NetworkVariable<byte>(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
    private readonly NetworkVariable<byte> secondSlot = new NetworkVariable<byte>(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
    private readonly NetworkVariable<byte> selectedSlot = new NetworkVariable<byte>(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
    private readonly NetworkVariable<bool> firing = new NetworkVariable<bool>(false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
    private readonly NetworkVariable<Vector3> aim = new NetworkVariable<Vector3>(Vector3.forward, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

    private InputAction useAction;
    private InputAction swapAction;
    private InputAction slotOneAction;
    private InputAction slotTwoAction;
    private InputAction scrollAction;

    private PlayerHealth health;
    private PlayerMotor motor;
    private MechBody mech;

    private LineRenderer beam;
    private Transform impact;
    private Renderer impactRenderer;
    private Transform handTool;
    private Renderer handToolRenderer;
    private Element shownHandElement = Element.None;
    private readonly Vector3[] beamPositions = new Vector3[BeamPoints];

    private readonly Image[] slotBacks = new Image[2];
    private readonly Text[] slotTexts = new Text[2];
    private string shownHud;

    public static PlayerTools Local { get; private set; }

    public Element Selected => SlotElement(selectedSlot.Value);
    public int SelectedSlot => selectedSlot.Value;

    public Element SlotElement(int slot)
    {
        return (Element)(slot == 0 ? firstSlot.Value : secondSlot.Value);
    }

    public bool Has(Element element)
    {
        return element != Element.None && (SlotElement(0) == element || SlotElement(1) == element);
    }

    private bool Blocked => (health != null && health.IsDown) || (motor != null && (motor.IsGhost || motor.Frozen || motor.IsKnockedDown)) || (mech != null && mech.LeftArmMissing);

    private void Awake()
    {
        health = GetComponent<PlayerHealth>();
        motor = GetComponent<PlayerMotor>();
        mech = GetComponent<MechBody>();
        if (input == null)
        {
            input = GetComponent<PlayerInputReader>();
        }

        if (aimOrigin == null)
        {
            Transform cameraRoot = transform.Find("CameraRoot");
            aimOrigin = cameraRoot != null ? cameraRoot : transform;
        }

        useAction = new InputAction("UseTool", InputActionType.Button, "<Keyboard>/r");
        useAction.AddBinding("<Gamepad>/leftShoulder");
        swapAction = new InputAction("SwapTool", InputActionType.Button, "<Keyboard>/t");
        swapAction.AddBinding("<Gamepad>/dpad/up");
        slotOneAction = new InputAction("ToolSlot1", InputActionType.Button, "<Keyboard>/1");
        slotTwoAction = new InputAction("ToolSlot2", InputActionType.Button, "<Keyboard>/2");
        scrollAction = new InputAction("ToolScroll", InputActionType.PassThrough, "<Mouse>/scroll/y");

        CreateHandTool();
        CreateBeam();
    }

    public override void OnNetworkSpawn()
    {
        if (!IsOwner)
        {
            return;
        }

        Local = this;
        Element[] loadout = StartingLoadouts[(int)(OwnerClientId % (ulong)StartingLoadouts.Length)];
        firstSlot.Value = (byte)loadout[0];
        secondSlot.Value = (byte)loadout[1];
        selectedSlot.Value = 0;
        SetInputEnabled(true);
        BuildHud();
    }

    public override void OnNetworkDespawn()
    {
        if (Local == this)
        {
            Local = null;
        }

        SetInputEnabled(false);
    }

    public override void OnDestroy()
    {
        useAction.Dispose();
        swapAction.Dispose();
        slotOneAction.Dispose();
        slotTwoAction.Dispose();
        scrollAction.Dispose();
        base.OnDestroy();
    }

    public void Take(Element element)
    {
        if (!IsOwner || element == Element.None)
        {
            return;
        }

        if (SlotElement(0) == element)
        {
            selectedSlot.Value = 0;
            return;
        }

        if (SlotElement(1) == element)
        {
            selectedSlot.Value = 1;
            return;
        }

        int slot = SlotElement(0) == Element.None ? 0 : (SlotElement(1) == Element.None ? 1 : selectedSlot.Value);
        if (slot == 0)
        {
            firstSlot.Value = (byte)element;
        }
        else
        {
            secondSlot.Value = (byte)element;
        }

        selectedSlot.Value = (byte)slot;
    }

    private void Update()
    {
        if (IsSpawned && IsOwner)
        {
            OwnerTick();
        }

        if (IsSpawned && IsServer)
        {
            ServerTick(Time.deltaTime);
        }

        UpdateHandTool();
        DrawBeam();
    }

    private void OwnerTick()
    {
        bool canUse = input != null && input.enabled && Cursor.lockState == CursorLockMode.Locked && !Blocked;
        if (canUse)
        {
            float scroll = scrollAction.ReadValue<float>();
            if (slotOneAction.WasPressedThisFrame())
            {
                selectedSlot.Value = 0;
            }
            else if (slotTwoAction.WasPressedThisFrame())
            {
                selectedSlot.Value = 1;
            }
            else if (swapAction.WasPressedThisFrame() || Mathf.Abs(scroll) > 0.1f)
            {
                selectedSlot.Value = (byte)(1 - selectedSlot.Value);
            }
        }

        bool wantFire = canUse && useAction.IsPressed() && Selected != Element.None;
        if (wantFire)
        {
            Vector3 direction = aimOrigin.forward;
            if (Vector3.Angle(aim.Value, direction) > 0.5f)
            {
                aim.Value = direction;
            }
        }

        if (firing.Value != wantFire)
        {
            firing.Value = wantFire;
        }

        RefreshHud();
    }

    private void ServerTick(float deltaTime)
    {
        Element element = Selected;
        if (!firing.Value || element == Element.None || Blocked)
        {
            return;
        }

        Vector3 direction = aim.Value.sqrMagnitude > 0.01f ? aim.Value.normalized : transform.forward;
        if (!CastBeam(aimOrigin.position, direction, out RaycastHit hit))
        {
            return;
        }

        ElementTarget target = hit.collider.GetComponentInParent<ElementTarget>();
        if (target == null)
        {
            target = ElementalPuzzles.TargetContaining(hit.point);
        }

        if (target != null)
        {
            target.ServerApply(element, deltaTime);
        }
    }

    private bool CastBeam(Vector3 origin, Vector3 direction, out RaycastHit best)
    {
        best = default;
        float range = ToolSettings.Range;
        float bestDistance = float.MaxValue;
        foreach (RaycastHit hit in Physics.RaycastAll(origin, direction, range, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            if (hit.collider.transform.IsChildOf(transform) || hit.distance >= bestDistance)
            {
                continue;
            }

            bestDistance = hit.distance;
            best = hit;
        }

        return bestDistance < float.MaxValue;
    }

    private void DrawBeam()
    {
        Element element = Selected;
        bool show = IsSpawned && firing.Value && element != Element.None && !Blocked;
        beam.enabled = show;
        impact.gameObject.SetActive(show);
        if (!show)
        {
            return;
        }

        Vector3 origin = aimOrigin.position;
        Vector3 direction = IsOwner ? aimOrigin.forward : aim.Value.normalized;
        Vector3 end = CastBeam(origin, direction, out RaycastHit hit) ? hit.point : origin + direction * ToolSettings.Range;
        Vector3 start = handTool.position + handTool.forward * handTool.localScale.z * 0.5f;

        Material material = BeamMaterial(element);
        beam.sharedMaterial = material;
        impactRenderer.sharedMaterial = material;

        Vector3 along = end - start;
        Vector3 side = Vector3.Cross(along.normalized, Vector3.up);
        if (side.sqrMagnitude < 0.01f)
        {
            side = Vector3.right;
        }

        side.Normalize();
        Vector3 lift = Vector3.Cross(side, along.normalized);
        for (int i = 0; i < BeamPoints; i++)
        {
            float t = i / (float)(BeamPoints - 1);
            Vector3 point = start + along * t;
            bool middle = i > 0 && i < BeamPoints - 1;
            if (middle && element == Element.Shock)
            {
                point += side * Random.Range(-0.18f, 0.18f) + lift * Random.Range(-0.18f, 0.18f);
            }
            else if (middle && element == Element.Heat)
            {
                point += lift * Mathf.Sin(t * 12f - Time.time * 20f) * 0.05f;
            }

            beamPositions[i] = point;
        }

        beam.SetPositions(beamPositions);
        float width = element == Element.Shock ? 0.05f : 0.09f;
        beam.startWidth = width;
        beam.endWidth = element == Element.Cold ? width * 2.5f : width * 1.5f;

        impact.position = end;
        impact.localScale = Vector3.one * (0.3f + Mathf.PingPong(Time.time * 2f, 0.15f));
    }

    private void CreateHandTool()
    {
        GameObject tool = GameObject.CreatePrimitive(PrimitiveType.Cube);
        tool.name = "ElementTool";
        Collider collider = tool.GetComponent<Collider>();
        collider.enabled = false;
        Destroy(collider);
        tool.transform.SetParent(aimOrigin, false);
        tool.transform.localPosition = new Vector3(-0.35f, -0.3f, 0.5f);
        tool.transform.localScale = new Vector3(0.12f, 0.12f, 0.4f);
        handTool = tool.transform;
        handToolRenderer = tool.GetComponent<Renderer>();
        handToolRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        tool.SetActive(false);
    }

    private void UpdateHandTool()
    {
        Element element = IsSpawned && (mech == null || !mech.LeftArmMissing) ? Selected : Element.None;
        if (element == shownHandElement)
        {
            return;
        }

        shownHandElement = element;
        handTool.gameObject.SetActive(element != Element.None);
        if (element != Element.None)
        {
            handToolRenderer.sharedMaterial = BeamMaterial(element);
        }
    }

    private void CreateBeam()
    {
        GameObject beamObject = new GameObject("ElementBeam");
        beamObject.transform.SetParent(transform, false);
        beam = beamObject.AddComponent<LineRenderer>();
        beam.positionCount = BeamPoints;
        beam.useWorldSpace = true;
        beam.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        beam.enabled = false;

        GameObject impactObject = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        impactObject.name = "ElementBeamImpact";
        Collider collider = impactObject.GetComponent<Collider>();
        collider.enabled = false;
        Destroy(collider);
        impactObject.transform.SetParent(beamObject.transform, false);
        impact = impactObject.transform;
        impactRenderer = impactObject.GetComponent<Renderer>();
        impactRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        impactObject.SetActive(false);
    }

    private static Material BeamMaterial(Element element)
    {
        if (beamMaterials.TryGetValue(element, out Material material) && material != null)
        {
            return material;
        }

        GameObject temporary = GameObject.CreatePrimitive(PrimitiveType.Cube);
        material = new Material(temporary.GetComponent<Renderer>().sharedMaterial);
        Destroy(temporary);
        material.name = "ElementBeam" + element;
        material.color = Elements.ColorOf(element);
        beamMaterials[element] = material;
        return material;
    }

    private void SetInputEnabled(bool enabled)
    {
        InputAction[] actions = { useAction, swapAction, slotOneAction, slotTwoAction, scrollAction };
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

    private void RefreshHud()
    {
        if (slotTexts[0] == null)
        {
            return;
        }

        string key = firstSlot.Value + "," + secondSlot.Value + "," + selectedSlot.Value;
        if (key == shownHud)
        {
            return;
        }

        shownHud = key;
        for (int slot = 0; slot < 2; slot++)
        {
            Element element = SlotElement(slot);
            bool selected = slot == selectedSlot.Value;
            Color color = Elements.ColorOf(element);
            slotTexts[slot].text = (slot + 1) + "   " + (element == Element.None ? "(empty)" : Elements.NameOf(element).ToUpperInvariant());
            slotTexts[slot].color = selected ? Color.white : color;
            slotTexts[slot].fontStyle = selected ? FontStyle.Bold : FontStyle.Normal;
            slotBacks[slot].color = selected && element != Element.None ? new Color(color.r * 0.55f, color.g * 0.55f, color.b * 0.55f, 0.9f) : new Color(0f, 0f, 0f, 0.5f);
        }
    }

    private void BuildHud()
    {
        GameObject canvasObject = new GameObject("ToolHUD");
        canvasObject.transform.SetParent(transform, false);
        Canvas canvas = canvasObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        CanvasScaler scaler = canvasObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        float boxWidth = 260f;
        float boxHeight = 50f;
        for (int slot = 0; slot < 2; slot++)
        {
            float bottom = 40f + (1 - slot) * (boxHeight + 8f);
            slotBacks[slot] = CreateImage("ToolSlot_" + (slot + 1), canvasObject.transform, new Vector2(-40f - boxWidth, bottom), new Vector2(-40f, bottom + boxHeight));
            slotTexts[slot] = CreateText("Label", slotBacks[slot].transform, font, 28, TextAnchor.MiddleLeft);
            RectTransform labelRect = slotTexts[slot].rectTransform;
            labelRect.offsetMin = new Vector2(16f, 0f);
            labelRect.offsetMax = new Vector2(-8f, 0f);
        }

        float hintBottom = 40f + 2f * (boxHeight + 8f);
        Image hintArea = CreateImage("ToolHint", canvasObject.transform, new Vector2(-40f - 520f, hintBottom), new Vector2(-40f, hintBottom + 56f));
        hintArea.color = Color.clear;
        Text hint = CreateText("Text", hintArea.transform, font, 20, TextAnchor.LowerRight);
        hint.text = "Hold R to use tool\n1 / 2, T or scroll to switch";
        hint.color = new Color(0.85f, 0.85f, 0.85f);

        shownHud = null;
        RefreshHud();
    }

    private static Image CreateImage(string name, Transform parent, Vector2 offsetMin, Vector2 offsetMax)
    {
        GameObject imageObject = new GameObject(name);
        imageObject.transform.SetParent(parent, false);
        RectTransform rect = imageObject.AddComponent<RectTransform>();
        rect.anchorMin = new Vector2(1f, 0f);
        rect.anchorMax = new Vector2(1f, 0f);
        rect.offsetMin = offsetMin;
        rect.offsetMax = offsetMax;
        Image image = imageObject.AddComponent<Image>();
        image.raycastTarget = false;
        return image;
    }

    private static Text CreateText(string name, Transform parent, Font font, int size, TextAnchor anchor)
    {
        GameObject textObject = new GameObject(name);
        textObject.transform.SetParent(parent, false);
        RectTransform rect = textObject.AddComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        Text text = textObject.AddComponent<Text>();
        text.font = font;
        text.fontSize = size;
        text.alignment = anchor;
        text.raycastTarget = false;
        textObject.AddComponent<Outline>().effectColor = Color.black;
        return text;
    }
}
