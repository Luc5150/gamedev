using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

public class MechBody : NetworkBehaviour
{
    public const int LeftArm = 0;
    public const int RightArm = 1;

    [SerializeField] private Transform mechRoot;
    [SerializeField] private Transform leftArm;
    [SerializeField] private Transform rightArm;

    private const float RamMinSpeed = 3f;
    private const float RamPower = 0.85f;
    private const float RamFullSpeed = 7f;
    private const float NudgeSpeed = 2f;
    private const float RamCooldown = 0.5f;
    private const float ReattachReach = 2.5f;
    private const float DebrisLostHeight = -30f;
    private const float PoseSpeed = 9f;

    private readonly NetworkVariable<byte> missingArms = new NetworkVariable<byte>(0);
    private readonly NetworkVariable<Vector3> knockDirection = new NetworkVariable<Vector3>(Vector3.zero, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

    private readonly int[] armHits = new int[2];
    private readonly GameObject[] debris = new GameObject[2];
    private readonly Dictionary<MechBody, float> lastRamTime = new Dictionary<MechBody, float>();
    private int nextFrontSide;
    private readonly List<GameObject> slicedParts = new List<GameObject>();

    private PlayerMotor motor;
    private PlayerHealth health;
    private PlayerNetwork network;
    private PlayerInputReader input;
    private Text statusText;
    private string shownStatus;

    public static MechBody Local { get; private set; }
    public bool KnockedSynced => knockDirection.Value.sqrMagnitude > 0.01f;
    public bool LeftArmMissing => (missingArms.Value & 1) != 0;
    public bool RightArmMissing => (missingArms.Value & 2) != 0;

    public bool IsArmMissing(int side)
    {
        return (missingArms.Value & (1 << side)) != 0;
    }

    private void Awake()
    {
        motor = GetComponent<PlayerMotor>();
        health = GetComponent<PlayerHealth>();
        network = GetComponent<PlayerNetwork>();
        input = GetComponent<PlayerInputReader>();
        if (mechRoot == null)
        {
            mechRoot = transform.Find("Mech");
        }
    }

    public override void OnNetworkSpawn()
    {
        missingArms.OnValueChanged += OnArmsChanged;
        ApplyArms(0, missingArms.Value, false);
        if (health != null)
        {
            health.Revived += RestoreSliced;
        }
        if (IsOwner)
        {
            Local = this;
            SetOwnBodyShadowsOnly();
            BuildHud();
        }
    }

    public override void OnNetworkDespawn()
    {
        missingArms.OnValueChanged -= OnArmsChanged;
        if (health != null)
        {
            health.Revived -= RestoreSliced;
        }

        if (Local == this)
        {
            Local = null;
        }

        for (int side = 0; side < 2; side++)
        {
            DestroyDebris(side);
        }
    }

    private void Update()
    {
        if (!IsSpawned)
        {
            return;
        }

        if (IsOwner)
        {
            OwnerTick();
        }

        for (int side = 0; side < 2; side++)
        {
            if (debris[side] != null && debris[side].transform.position.y < DebrisLostHeight)
            {
                DestroyDebris(side);
            }
        }
    }

    private void LateUpdate()
    {
        if (mechRoot == null)
        {
            return;
        }

        Vector3 localPosition = Vector3.zero;
        Quaternion localRotation = Quaternion.identity;
        bool down = health != null && health.IsDown;
        Vector3 knock = knockDirection.Value;
        if (down)
        {
            localRotation = Quaternion.Euler(90f, 0f, 0f);
            localPosition = new Vector3(0f, 0.45f, -1f);
        }
        else if (knock.sqrMagnitude > 0.01f)
        {
            Vector3 fall = transform.InverseTransformDirection(knock);
            fall.y = 0f;
            fall = fall.sqrMagnitude > 0.0001f ? fall.normalized : Vector3.forward;
            localRotation = Quaternion.LookRotation(fall) * Quaternion.Euler(90f, 0f, 0f);
            localPosition = fall * -1f + Vector3.up * 0.45f;
        }
        else if (!IsOwner && network != null && network.SlidingSynced)
        {
            localRotation = Quaternion.Euler(-60f, 0f, 0f);
            localPosition = new Vector3(0f, 0f, 0.35f);
        }

        float blend = 1f - Mathf.Exp(-PoseSpeed * Time.deltaTime);
        mechRoot.localPosition = Vector3.Lerp(mechRoot.localPosition, localPosition, blend);
        mechRoot.localRotation = Quaternion.Slerp(mechRoot.localRotation, localRotation, blend);
    }

    private void OwnerTick()
    {
        if (motor != null)
        {
            Vector3 wanted = motor.KnockDirection;
            if ((wanted - knockDirection.Value).sqrMagnitude > 0.0001f)
            {
                knockDirection.Value = wanted;
            }
        }

        bool interact = input != null && input.enabled && input.Current.Interact;
        int nearSide = NearbyOwnArm();
        if (interact && nearSide >= 0 && (health == null || !health.IsDown))
        {
            ReattachRpc(nearSide);
        }

        RefreshHud(nearSide);
    }

    private int NearbyOwnArm()
    {
        for (int side = 0; side < 2; side++)
        {
            if (debris[side] != null && IsArmMissing(side) && Vector3.Distance(debris[side].transform.position, transform.position + Vector3.up) <= ReattachReach)
            {
                return side;
            }
        }

        return -1;
    }

    private void OnControllerColliderHit(ControllerColliderHit hit)
    {
        if (!IsSpawned || !IsOwner || motor == null || motor.IsGhost)
        {
            return;
        }

        Vector3 velocity = motor.Velocity;
        velocity.y = 0f;

        Rigidbody body = hit.rigidbody;
        if (body != null && !body.isKinematic)
        {
            Vector3 push = new Vector3(hit.moveDirection.x, 0f, hit.moveDirection.z) * Mathf.Max(1.5f, velocity.magnitude);
            body.AddForceAtPosition(push * 0.6f, hit.point, ForceMode.VelocityChange);
            return;
        }

        MechBody other = hit.collider.GetComponentInParent<MechBody>();
        if (other == null || other == this || !other.IsSpawned)
        {
            return;
        }

        Vector3 direction = other.transform.position - transform.position;
        direction.y = 0f;
        if (direction.sqrMagnitude < 0.0001f)
        {
            return;
        }

        direction.Normalize();
        float speed = Vector3.Dot(velocity, direction);
        if (speed < RamMinSpeed)
        {
            return;
        }

        if (lastRamTime.TryGetValue(other, out float last) && Time.time - last < RamCooldown)
        {
            return;
        }

        lastRamTime[other] = Time.time;
        if (speed < RamFullSpeed)
        {
            other.ShoveRpc(direction * NudgeSpeed, false);
            return;
        }

        float knockSpeed = DevSettings.RamKnockdownSpeed;
        bool knockOver = knockSpeed > 0f && speed >= knockSpeed;
        other.ShoveRpc(direction * speed * RamPower + Vector3.up * (knockOver ? 4f : 1.5f), knockOver);
        motor.AddImpulse(-direction * speed * 0.25f, false);
    }

    [Rpc(SendTo.Owner, InvokePermission = RpcInvokePermission.Everyone)]
    public void ShoveRpc(Vector3 impulse, bool knockDown)
    {
        if (motor != null)
        {
            motor.AddImpulse(impulse, knockDown);
        }
    }

    [Rpc(SendTo.Owner, InvokePermission = RpcInvokePermission.Everyone)]
    public void GetUpRpc()
    {
        if (motor != null)
        {
            motor.ForceGetUp();
        }
    }

    public void ServerBreakArm(int side)
    {
        if (!IsServer || !IsSpawned || DevSettings.ArmHitsToBreak <= 0)
        {
            return;
        }

        if (IsArmMissing(side))
        {
            side = 1 - side;
        }

        if (IsArmMissing(side))
        {
            return;
        }

        armHits[side] = 0;
        missingArms.Value = (byte)(missingArms.Value | (1 << side));
    }

    private void RestoreSliced()
    {
        foreach (GameObject part in slicedParts)
        {
            if (part != null)
            {
                part.SetActive(true);
            }
        }

        slicedParts.Clear();
        ApplyArms(0, missingArms.Value, false);
    }

    public void SliceVisual()
    {
        if (mechRoot == null)
        {
            return;
        }

        GameObject top = new GameObject("SlicedTop_" + name);
        top.transform.SetPositionAndRotation(mechRoot.position, mechRoot.rotation);
        foreach (string part in new[] { "Body", "Pilot", "EyeL", "EyeR", "ArmL", "ArmR", "HelmetBand", "HelmetLamp" })
        {
            Transform source = mechRoot.Find(part);
            if (source == null || !source.gameObject.activeInHierarchy)
            {
                continue;
            }

            GameObject copy = Instantiate(source.gameObject, source.position, source.rotation, top.transform);
            copy.name = part;
            source.gameObject.SetActive(false);
            slicedParts.Add(source.gameObject);
            foreach (Renderer renderer in copy.GetComponentsInChildren<Renderer>(true))
            {
                renderer.shadowCastingMode = ShadowCastingMode.On;
            }
        }

        BoxCollider box = top.AddComponent<BoxCollider>();
        box.center = new Vector3(0f, 1.55f, 0f);
        box.size = new Vector3(1.1f, 0.9f, 0.8f);
        top.layer = 2;
        Rigidbody body = top.AddComponent<Rigidbody>();
        body.mass = 40f;
        body.linearVelocity = transform.right * Random.Range(-2f, 2f) + transform.forward * 2.5f + Vector3.up * 1.5f;
        body.angularVelocity = transform.right * 3f;
        Collider own = GetComponent<CharacterController>();
        if (own != null)
        {
            Physics.IgnoreCollision(box, own, true);
        }

        Destroy(top, 25f);
        GameSounds.PlayAt(GameSounds.TrainLever, transform.position + Vector3.up, 1f, 0.6f);
    }

    public void ServerShove(Vector3 impulse, bool knockDown)
    {
        if (!IsServer || !IsSpawned)
        {
            return;
        }

        ShoveRpc(impulse, knockDown);
    }

    public void ServerHitFrom(Vector3 source, float shove)
    {
        if (!IsServer || !IsSpawned)
        {
            return;
        }

        Vector3 away = transform.position - source;
        away.y = 0f;
        if (away.sqrMagnitude < 0.0001f)
        {
            away = -transform.forward;
        }

        away.Normalize();
        if (shove > 0f)
        {
            ShoveRpc(away * shove + Vector3.up * shove * 0.35f, false);
        }

        DamageArm(source);
    }

    private void DamageArm(Vector3 source)
    {
        int needed = DevSettings.ArmHitsToBreak;
        if (needed <= 0)
        {
            return;
        }

        Vector3 local = transform.InverseTransformPoint(source);
        int side;
        if (local.x < -0.3f)
        {
            side = LeftArm;
        }
        else if (local.x > 0.3f)
        {
            side = RightArm;
        }
        else
        {
            side = nextFrontSide;
            nextFrontSide = 1 - nextFrontSide;
        }

        if (IsArmMissing(side))
        {
            side = 1 - side;
            if (IsArmMissing(side))
            {
                return;
            }
        }

        armHits[side]++;
        if (armHits[side] >= needed)
        {
            armHits[side] = 0;
            missingArms.Value = (byte)(missingArms.Value | (1 << side));
        }
    }

    public void ServerRepair()
    {
        if (!IsServer || !IsSpawned)
        {
            return;
        }

        armHits[0] = 0;
        armHits[1] = 0;
        missingArms.Value = 0;
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
    private void ReattachRpc(int side)
    {
        if (side < 0 || side > 1 || !IsArmMissing(side))
        {
            return;
        }

        armHits[side] = 0;
        missingArms.Value = (byte)(missingArms.Value & ~(1 << side));
    }

    private void OnArmsChanged(byte previous, byte current)
    {
        ApplyArms(previous, current, true);
    }

    private void ApplyArms(byte previous, byte current, bool launchDebris)
    {
        for (int side = 0; side < 2; side++)
        {
            bool wasMissing = (previous & (1 << side)) != 0;
            bool missing = (current & (1 << side)) != 0;
            Transform arm = side == LeftArm ? leftArm : rightArm;
            if (arm != null)
            {
                arm.gameObject.SetActive(!missing);
            }

            if (missing && !wasMissing && launchDebris)
            {
                SpawnDebris(side, arm);
            }
            else if (!missing)
            {
                DestroyDebris(side);
            }
        }
    }

    private void SpawnDebris(int side, Transform arm)
    {
        DestroyDebris(side);
        if (arm == null)
        {
            return;
        }

        GameObject copy = Instantiate(arm.gameObject, arm.position, arm.rotation);
        copy.name = (side == LeftArm ? "LeftArm" : "RightArm") + "_Debris_" + name;
        copy.SetActive(true);
        copy.layer = 2;
        foreach (Renderer renderer in copy.GetComponentsInChildren<Renderer>(true))
        {
            renderer.shadowCastingMode = ShadowCastingMode.On;
            renderer.gameObject.layer = 2;
        }

        BoxCollider box = copy.AddComponent<BoxCollider>();
        box.center = new Vector3(0f, -0.45f, 0.05f);
        box.size = new Vector3(0.26f, 1f, 0.3f);
        Rigidbody body = copy.AddComponent<Rigidbody>();
        body.mass = 30f;
        body.interpolation = RigidbodyInterpolation.Interpolate;
        body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;

        Collider own = GetComponent<CharacterController>();
        if (own != null)
        {
            Physics.IgnoreCollision(box, own, true);
        }

        Vector3 outward = side == LeftArm ? -transform.right : transform.right;
        copy.transform.position += outward * 0.25f;
        body.linearVelocity = outward * 3.5f + Vector3.up * 4f;
        body.angularVelocity = transform.forward * (side == LeftArm ? 6f : -6f) + Random.insideUnitSphere * 3f;
        debris[side] = copy;
    }

    private void DestroyDebris(int side)
    {
        if (debris[side] != null)
        {
            Destroy(debris[side]);
        }

        debris[side] = null;
    }

    private void SetOwnBodyShadowsOnly()
    {
        if (mechRoot == null)
        {
            return;
        }

        foreach (Renderer renderer in mechRoot.GetComponentsInChildren<Renderer>(true))
        {
            renderer.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
        }
    }

    private void BuildHud()
    {
        GameObject canvasObject = new GameObject("MechHUD");
        canvasObject.transform.SetParent(transform, false);
        Canvas canvas = canvasObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        CanvasScaler scaler = canvasObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        GameObject textObject = new GameObject("MechStatus");
        textObject.transform.SetParent(canvasObject.transform, false);
        RectTransform rect = textObject.AddComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.zero;
        rect.pivot = Vector2.zero;
        rect.anchoredPosition = new Vector2(40f, 166f);
        rect.sizeDelta = new Vector2(600f, 64f);
        statusText = textObject.AddComponent<Text>();
        statusText.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        statusText.fontSize = 24;
        statusText.alignment = TextAnchor.LowerLeft;
        statusText.color = new Color(1f, 0.6f, 0.2f);
        statusText.raycastTarget = false;
        textObject.AddComponent<Outline>().effectColor = Color.black;
    }

    private void RefreshHud(int nearSide)
    {
        if (statusText == null)
        {
            return;
        }

        string status = string.Empty;
        if (LeftArmMissing)
        {
            status += "LEFT ARM OFF: no tools\n";
        }

        if (RightArmMissing)
        {
            status += "RIGHT ARM OFF: no weapon\n";
        }

        if (status == shownStatus)
        {
            return;
        }

        shownStatus = status;
        statusText.text = status.TrimEnd('\n');
    }

    private void OnGUI()
    {
        if (!IsSpawned || !IsOwner || motor == null || motor.IsGhost)
        {
            return;
        }

        int nearSide = NearbyOwnArm();
        bool knocked = motor.IsKnockedDown;
        if (nearSide < 0 && !knocked)
        {
            return;
        }

        float scale = Mathf.Max(1f, Screen.height / 720f);
        GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
        float width = Screen.width / scale;
        float height = Screen.height / scale;
        GUIStyle style = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 18 };
        if (nearSide >= 0)
        {
            GUI.Label(new Rect(width * 0.5f - 200f, height * 0.70f, 400f, 30f), "Press E to snap your " + (nearSide == LeftArm ? "left" : "right") + " arm back on", style);
        }

        if (knocked)
        {
            GUI.Label(new Rect(width * 0.5f - 200f, height * 0.77f, 400f, 30f), "Knocked over! Press Space to get up", style);
        }
    }
}
