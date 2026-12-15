using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.UI;

public class MechBody : NetworkBehaviour
{
    public const int LeftArm = 0;
    public const int RightArm = 1;
    public const int LeftLeg = 2;
    public const int RightLeg = 3;
    private const int Limbs = 4;
    private const float ScavengeReach = 2.8f;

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
    private readonly NetworkVariable<int> limbDonors = new NetworkVariable<int>(0);
    private readonly NetworkVariable<Vector3> knockDirection = new NetworkVariable<Vector3>(Vector3.zero, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

    private readonly int[] armHits = new int[Limbs];
    private readonly GameObject[] debris = new GameObject[Limbs];
    private readonly Dictionary<Renderer, Material> donorOriginals = new Dictionary<Renderer, Material>();
    private Transform leftLeg;
    private Transform rightLeg;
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

    public bool LeftLegMissing => (missingArms.Value & 4) != 0;
    public bool RightLegMissing => (missingArms.Value & 8) != 0;
    public int LegsMissing => (LeftLegMissing ? 1 : 0) + (RightLegMissing ? 1 : 0);
    public float LegSpeedMultiplier => LegsMissing == 0 ? 1f : LegsMissing == 1 ? 0.8f : 0.35f;
    public bool CanJump => LegsMissing < 2;

    public bool IsArmMissing(int side)
    {
        return (missingArms.Value & (1 << side)) != 0;
    }

    public static string LimbName(int side)
    {
        switch (side)
        {
            case LeftArm: return "left arm";
            case RightArm: return "right arm";
            case LeftLeg: return "left leg";
            default: return "right leg";
        }
    }

    private Transform Limb(int side)
    {
        switch (side)
        {
            case LeftArm: return leftArm;
            case RightArm: return rightArm;
            case LeftLeg: return leftLeg;
            default: return rightLeg;
        }
    }

    private void Awake()
    {
        SoftShapes.Soften(transform);
        motor = GetComponent<PlayerMotor>();
        health = GetComponent<PlayerHealth>();
        network = GetComponent<PlayerNetwork>();
        input = GetComponent<PlayerInputReader>();
        if (mechRoot == null)
        {
            mechRoot = transform.Find("Mech");
        }

        if (mechRoot != null)
        {
            leftLeg = mechRoot.Find("LegL");
            rightLeg = mechRoot.Find("LegR");
        }
    }

    public override void OnNetworkSpawn()
    {
        missingArms.OnValueChanged += OnArmsChanged;
        limbDonors.OnValueChanged += OnDonorsChanged;
        ApplyArms(0, missingArms.Value, false);
        ApplyDonors();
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
        limbDonors.OnValueChanged -= OnDonorsChanged;
        if (health != null)
        {
            health.Revived -= RestoreSliced;
        }

        if (Local == this)
        {
            Local = null;
        }

        for (int side = 0; side < Limbs; side++)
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

        for (int side = 0; side < Limbs; side++)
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
        if (pancakeTimer > 0f && !down)
        {
            localPosition = Vector3.zero;
        }
        else if (down)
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
        else if (IsOwner ? motor != null && motor.IsSliding : network != null && network.SlidingSynced)
        {
            localRotation = Quaternion.Euler(-35f, 0f, 0f);
            localPosition = new Vector3(0f, -0.3f, 0.2f);
        }
        else if (IsOwner ? motor != null && motor.IsCrouching : network != null && network.CrouchingSynced)
        {
            localRotation = Quaternion.Euler(15f, 0f, 0f);
            localPosition = new Vector3(0f, -0.4f, 0f);
        }

        float blend = 1f - Mathf.Exp(-PoseSpeed * Time.deltaTime);
        mechRoot.localPosition = Vector3.Lerp(mechRoot.localPosition, localPosition, blend);
        mechRoot.localRotation = Quaternion.Slerp(mechRoot.localRotation, localRotation, blend);
        Vector3 squash = Vector3.one;
        if (pancakeTimer > 0f)
        {
            pancakeTimer -= Time.deltaTime;
            float flat = Mathf.Clamp01(pancakeTimer / 0.6f);
            squash = Vector3.Lerp(Vector3.one, new Vector3(1.6f, 0.12f, 1.6f), flat);
        }

        mechRoot.localScale = Vector3.Lerp(mechRoot.localScale, squash, pancakeTimer > 0f ? 0.6f : blend);
        UpdatePlank(down || pancakeTimer > 0f ? Vector3.zero : knock);
    }

    private float pancakeTimer;
    private BoxCollider plank;

    public bool IsPancaked => pancakeTimer > 0f;

    [Rpc(SendTo.Everyone)]
    public void PancakeRpc(float seconds)
    {
        pancakeTimer = Mathf.Max(pancakeTimer, seconds);
        SynthSounds.PlayAt("thud", transform.position + Vector3.up, 1f, 0.5f, 40f);
        SynthSounds.PlayAt("pop", transform.position + Vector3.up, 0.8f, 0.6f, 40f);
        if (IsOwner && motor != null)
        {
            motor.AddImpulse(Vector3.zero, true);
        }
    }

    [Rpc(SendTo.Owner, InvokePermission = RpcInvokePermission.Everyone)]
    public void HaulRpc(Vector3 impulse)
    {
        if (motor != null)
        {
            motor.Haul(impulse);
        }
    }

    private void UpdatePlank(Vector3 knock)
    {
        bool lying = knock.sqrMagnitude > 0.01f && pancakeTimer <= 0f;
        if (plank == null)
        {
            if (!lying)
            {
                return;
            }

            GameObject holder = new GameObject("BridgePlank");
            holder.transform.SetParent(transform, false);
            plank = holder.AddComponent<BoxCollider>();
            plank.size = new Vector3(0.9f, 0.45f, 2.6f);
            CharacterController own = GetComponent<CharacterController>();
            if (own != null)
            {
                Physics.IgnoreCollision(own, plank);
            }
        }

        if (plank.enabled != lying)
        {
            plank.enabled = lying;
        }

        if (!lying)
        {
            return;
        }

        Vector3 fall = transform.InverseTransformDirection(knock);
        fall.y = 0f;
        fall = fall.sqrMagnitude > 0.0001f ? fall.normalized : Vector3.forward;
        plank.transform.localPosition = fall * 0.1f + Vector3.up * 0.3f;
        plank.transform.localRotation = Quaternion.LookRotation(fall);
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

        if (((Keyboard.current != null && Keyboard.current.yKey.wasPressedThisFrame) || GamepadInput.Scavenge) && (health == null || !health.IsDown))
        {
            MechBody donor = FindDonor(out int donorSide);
            if (donor != null)
            {
                ScavengeRpc(donor.NetworkObjectId, donorSide);
            }
        }

        RefreshHud(nearSide);
    }

    private int NearbyOwnArm()
    {
        for (int side = 0; side < Limbs; side++)
        {
            if (debris[side] != null && IsArmMissing(side) && Vector3.Distance(debris[side].transform.position, transform.position + Vector3.up) <= ReattachReach)
            {
                return side;
            }
        }

        return -1;
    }

    private MechBody FindDonor(out int donorSide)
    {
        donorSide = -1;
        if (missingArms.Value == 0 || (missingArms.Value & 15) == 0)
        {
            return null;
        }

        foreach (PlayerMotor other in PlayerMotor.All)
        {
            if (other == null || other == motor || Vector3.Distance(other.transform.position, transform.position) > ScavengeReach)
            {
                continue;
            }

            PlayerHealth otherHealth = other.GetComponent<PlayerHealth>();
            MechBody otherMech = other.GetComponent<MechBody>();
            if (otherHealth == null || otherMech == null || !otherHealth.IsDown)
            {
                continue;
            }

            for (int side = 0; side < Limbs; side++)
            {
                if (IsArmMissing(side) && !otherMech.IsArmMissing(side))
                {
                    donorSide = side;
                    return otherMech;
                }
            }
        }

        return null;
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
    private void ScavengeRpc(ulong donorId, int side)
    {
        MechBody donor = Net.FindSpawned<MechBody>(donorId);
        if (donor == null || donor == this || side < 0 || side >= Limbs || !IsArmMissing(side) || donor.IsArmMissing(side))
        {
            return;
        }

        PlayerHealth donorHealth = donor.GetComponent<PlayerHealth>();
        if (donorHealth == null || !donorHealth.IsDown || Vector3.Distance(donor.transform.position, transform.position) > ScavengeReach + 1f)
        {
            return;
        }

        int donorColor = donor.DonorColorCode(side);
        donor.missingArms.Value = (byte)(donor.missingArms.Value | (1 << side) | (16 << side));
        armHits[side] = 0;
        missingArms.Value = (byte)(missingArms.Value & ~(1 << side) & ~(16 << side));
        int shift = side * 4;
        limbDonors.Value = (limbDonors.Value & ~(15 << shift)) | (donorColor << shift);
        SynthSounds.PlayAt("thud", transform.position + Vector3.up, 0.7f, 1.3f, 20f);
    }

    private int DonorColorCode(int side)
    {
        int existing = (limbDonors.Value >> (side * 4)) & 15;
        if (existing > 0)
        {
            return existing;
        }

        return network != null ? (network.PlayerIndex % 15) + 1 : 0;
    }

    private void OnDonorsChanged(int previous, int current)
    {
        ApplyDonors();
    }

    private void ApplyDonors()
    {
        for (int side = 0; side < Limbs; side++)
        {
            Transform limb = Limb(side);
            if (limb == null)
            {
                continue;
            }

            int code = (limbDonors.Value >> (side * 4)) & 15;
            foreach (Renderer renderer in limb.GetComponentsInChildren<Renderer>(true))
            {
                if (code > 0)
                {
                    if (!donorOriginals.ContainsKey(renderer))
                    {
                        donorOriginals[renderer] = renderer.sharedMaterial;
                    }

                    renderer.material.color = PlayerNetwork.ColorFor(code - 1);
                }
                else if (donorOriginals.TryGetValue(renderer, out Material original))
                {
                    renderer.sharedMaterial = original;
                    donorOriginals.Remove(renderer);
                }
            }
        }
    }

    private int FindDonorSide()
    {
        FindDonor(out int side);
        return side;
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
            Vector3 pushWay = new Vector3(hit.moveDirection.x, 0f, hit.moveDirection.z);
            if (pushWay.sqrMagnitude < 0.0001f)
            {
                return;
            }

            pushWay.Normalize();
            float scale = CarryFeel.PushScale(body.mass);
            float target = Mathf.Max(1.5f, velocity.magnitude) * scale * 0.8f;
            float along = Vector3.Dot(body.linearVelocity, pushWay);
            if (along >= target)
            {
                return;
            }

            float step = Mathf.Min(target - along, 30f * scale * scale * Time.deltaTime);
            Vector3 point = Vector3.Lerp(body.worldCenterOfMass, hit.point, scale * scale);
            body.AddForceAtPosition(pushWay * step, point, ForceMode.VelocityChange);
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
        missingArms.Value = (byte)((missingArms.Value | (1 << side)) & ~(16 << side));
    }

    public void ServerBreakLeg(int side)
    {
        if (!IsServer || !IsSpawned || DevSettings.ArmHitsToBreak <= 0)
        {
            return;
        }

        side = side == RightLeg ? RightLeg : LeftLeg;
        if (IsArmMissing(side))
        {
            side = side == LeftLeg ? RightLeg : LeftLeg;
        }

        if (IsArmMissing(side))
        {
            return;
        }

        armHits[side] = 0;
        missingArms.Value = (byte)((missingArms.Value | (1 << side)) & ~(16 << side));
        SynthSounds.PlayAt("thud", transform.position + Vector3.up * 0.5f, 1f, 0.5f, 30f);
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
            missingArms.Value = (byte)((missingArms.Value | (1 << side)) & ~(16 << side));
        }
    }

    public void ServerRepair()
    {
        if (!IsServer || !IsSpawned)
        {
            return;
        }

        for (int side = 0; side < Limbs; side++)
        {
            armHits[side] = 0;
        }

        missingArms.Value = 0;
        limbDonors.Value = 0;
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
    private void ReattachRpc(int side)
    {
        if (side < 0 || side >= Limbs || !IsArmMissing(side))
        {
            return;
        }

        armHits[side] = 0;
        missingArms.Value = (byte)(missingArms.Value & ~(1 << side) & ~(16 << side));
    }

    private void OnArmsChanged(byte previous, byte current)
    {
        ApplyArms(previous, current, true);
    }

    private void ApplyArms(byte previous, byte current, bool launchDebris)
    {
        for (int side = 0; side < Limbs; side++)
        {
            bool wasMissing = (previous & (1 << side)) != 0;
            bool missing = (current & (1 << side)) != 0;
            Transform arm = Limb(side);
            if (arm != null)
            {
                arm.gameObject.SetActive(!missing);
            }

            bool noDebris = (current & (16 << side)) != 0;
            if (missing && noDebris)
            {
                DestroyDebris(side);
            }
            else if (missing && !wasMissing && launchDebris)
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
        copy.name = LimbName(side).Replace(" ", "_") + "_Debris_" + name;
        copy.SetActive(true);
        copy.layer = 2;
        foreach (Renderer renderer in copy.GetComponentsInChildren<Renderer>(true))
        {
            renderer.shadowCastingMode = ShadowCastingMode.On;
            renderer.gameObject.layer = 2;
        }

        bool leg = side == LeftLeg || side == RightLeg;
        BoxCollider box = copy.GetComponent<BoxCollider>();
        if (box == null)
        {
            box = copy.AddComponent<BoxCollider>();
        }

        box.center = leg ? Vector3.zero : new Vector3(0f, -0.45f, 0.05f);
        box.size = leg ? Vector3.one : new Vector3(0.26f, 1f, 0.3f);
        Rigidbody body = copy.AddComponent<Rigidbody>();
        body.mass = 30f;
        body.interpolation = RigidbodyInterpolation.Interpolate;
        body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;

        Collider own = GetComponent<CharacterController>();
        if (own != null)
        {
            Physics.IgnoreCollision(box, own, true);
        }

        bool left = side == LeftArm || side == LeftLeg;
        Vector3 outward = left ? -transform.right : transform.right;
        copy.transform.position += outward * 0.25f;
        body.linearVelocity = outward * 3.5f + Vector3.up * (leg ? 5f : 4f) - transform.forward * (leg ? 2f : 0f);
        body.angularVelocity = transform.forward * (left ? 6f : -6f) + Random.insideUnitSphere * 3f;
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

        if (LegsMissing == 1)
        {
            status += "LEG OFF: limping\n";
        }
        else if (LegsMissing == 2)
        {
            status += "BOTH LEGS OFF: crawling, no jumping\n";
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
        MechBody donor = nearSide < 0 && (health == null || !health.IsDown) ? FindDonor(out int donorSide) : null;
        if (nearSide < 0 && !knocked && donor == null)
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
            GUI.Label(new Rect(width * 0.5f - 200f, height * 0.70f, 400f, 30f), PadPrompts.Translate("Press E to snap your " + LimbName(nearSide) + " back on"), style);
        }
        else if (donor != null)
        {
            GUI.Label(new Rect(width * 0.5f - 250f, height * 0.70f, 500f, 30f), PadPrompts.Translate("Press Y to take your downed teammate's " + LimbName(FindDonorSide())), style);
        }

        if (knocked)
        {
            GUI.Label(new Rect(width * 0.5f - 200f, height * 0.77f, 400f, 30f), PadPrompts.Translate("Knocked over! Press Space to get up"), style);
        }
    }
}
