using UnityEngine;

public class CarryFeel : MonoBehaviour
{
    public const float TwoHandKg = 12f;
    private const float PartnerRest = 2f;
    private const float MaxTug = 14f;

    private PlayerCarry carry;
    private PlayerMotor motor;
    private Transform view;
    private Vector3 lag;
    private Vector3 lagVelocity;
    private Vector3 lastAnchorPosition;
    private Vector3 lastAnchorVelocity;
    private Quaternion lastAnchorRotation = Quaternion.identity;
    private Transform lastAnchor;
    private int lastItem = -1;
    private int lastPoseFrame = -10;
    private int handsFrame = -10;
    private float bobPhase;
    private float dipTimer = 10f;
    private float dipLength = 0.3f;
    private float dipAmount;
    private float bodyHeave;
    private float activeHeft;
    private ulong lastPartner = ulong.MaxValue;
    private Vector3 partnerLastPosition;
    private Vector3 partnerVelocity;
    private Transform handLeft;
    private Transform handRight;

    public float BodyHeave => bodyHeave;
    public float ActiveHeft => activeHeft;
    public float Load { get; private set; }

    public static bool TwoHanded(ItemDef def)
    {
        return !def.UseInHand && (def.Weight >= TwoHandKg || def.Size >= 0.7f);
    }

    public static float ArmAngle(float heft)
    {
        return Mathf.Lerp(72f, 55f, heft);
    }

    public static float HandHalfWidth(float size)
    {
        return Mathf.Clamp(size * 0.5f + 0.04f, 0.18f, 0.56f);
    }

    public static float HandSpreadAngle(float size)
    {
        return Mathf.Asin(Mathf.Clamp((0.56f - HandHalfWidth(size)) / 0.85f, 0f, 0.6f)) * Mathf.Rad2Deg;
    }

    public static Vector3 BodyHoldPoint(ItemDef def, float heft)
    {
        if (def.LowGrip)
        {
            return LowGripPoint(new Vector3(0.5f, 1.15f, 0.7f), BodyHoldRotation(def), def);
        }

        if (!TwoHanded(def))
        {
            return new Vector3(0.56f, 1.25f, 0.84f + def.Size * 0.3f);
        }

        float angle = ArmAngle(heft) * Mathf.Deg2Rad;
        float y = 1.5f - 0.85f * Mathf.Cos(angle) + 0.05f;
        float z = Mathf.Max(0.85f * Mathf.Sin(angle), 0.38f + def.Size * 0.5f);
        return new Vector3(0f, y, z);
    }

    private static Vector3 LowGripPoint(Vector3 hand, Quaternion rotation, ItemDef def)
    {
        Vector3 grip = new Vector3(0.02f, -(def.Size * 0.35f + 0.04f), -0.04f);
        return hand - rotation * grip;
    }

    public static Vector3 ViewHoldPoint(ItemDef def, float heft)
    {
        if (def.LowGrip)
        {
            return LowGripPoint(new Vector3(0.5f, -0.6f, 0.6f), ViewHoldRotation(def), def);
        }

        if (!TwoHanded(def))
        {
            return new Vector3(0.36f, -0.36f, 0.5f + def.Size * 0.6f);
        }

        return new Vector3(0f, -0.42f - 0.12f * heft - def.Size * 0.15f, 0.55f + def.Size * 0.55f);
    }

    public static Quaternion BodyHoldRotation(ItemDef def)
    {
        return def.LowGrip ? Quaternion.Euler(30f, 0f, -20f) : Quaternion.identity;
    }

    public static Quaternion ViewHoldRotation(ItemDef def)
    {
        if (def.LowGrip)
        {
            return Quaternion.Euler(55f, -10f, -20f);
        }

        return TwoHanded(def) ? Quaternion.Euler(-4f, 0f, 0f) : Quaternion.Euler(-8f, -15f, 0f);
    }

    public static float PushScale(float mass)
    {
        return Mathf.Clamp01(29f / (25f + mass));
    }

    public static PhysicsMaterial Surface(float weight)
    {
        int heavy = Mathf.Clamp(Mathf.RoundToInt(weight / 15f), 0, 6);
        if (surfaces[heavy] == null)
        {
            float grip = Mathf.Lerp(0.5f, 1.1f, heavy / 6f);
            surfaces[heavy] = new PhysicsMaterial("LootGrip" + heavy) { staticFriction = grip, dynamicFriction = grip, bounciness = 0f, bounceCombine = PhysicsMaterialCombine.Minimum, frictionCombine = PhysicsMaterialCombine.Maximum };
        }

        return surfaces[heavy];
    }

    private static readonly PhysicsMaterial[] surfaces = new PhysicsMaterial[7];

    public static float ThrowSpeed(float weight, float power)
    {
        return Mathf.Clamp(52f / Mathf.Sqrt(weight + 3f), 3.5f, 17f) * power;
    }

    public static float ThrowLift(float weight)
    {
        return Mathf.Lerp(2.5f, 1.2f, Mathf.Clamp01(weight / 60f));
    }

    private void Awake()
    {
        carry = GetComponent<PlayerCarry>();
        motor = GetComponent<PlayerMotor>();
        view = transform.Find("CameraRoot");
    }

    public float Heft(float weight)
    {
        float capacity = carry != null ? carry.Capacity : 40f;
        return Mathf.Clamp01(weight / (capacity + 20f));
    }

    public void Picked(float weight)
    {
        float heft = Heft(weight);
        bodyHeave = Mathf.Max(bodyHeave, heft);
        lastItem = -1;
        StartDip(Mathf.Lerp(0.6f, 5f, heft), Mathf.Lerp(0.18f, 0.6f, heft));
    }

    public void Released(float weight, bool thrown)
    {
        float heft = Heft(weight);
        bodyHeave = Mathf.Max(bodyHeave, heft * 0.7f);
        lastItem = -1;
        if (thrown)
        {
            StartDip(-Mathf.Lerp(0.4f, 3f, heft), Mathf.Lerp(0.15f, 0.35f, heft));
        }
        else
        {
            StartDip(Mathf.Lerp(0.3f, 3.5f, heft), Mathf.Lerp(0.15f, 0.45f, heft));
        }
    }

    private void StartDip(float amount, float length)
    {
        if (carry == null || !carry.IsOwner)
        {
            return;
        }

        dipAmount = amount;
        dipLength = Mathf.Max(0.05f, length);
        dipTimer = 0f;
    }

    public void PoseWorld(LootItem item, Vector3 position, Quaternion rotation)
    {
        float wobble = Mathf.Sin(Time.time * 3.1f + item.Id) * 0.04f;
        float roll = Mathf.Sin(Time.time * 2.3f + item.Id * 0.7f) * 4f;
        item.transform.SetPositionAndRotation(position + Vector3.up * wobble, rotation * Quaternion.Euler(0f, 0f, roll));
        lastItem = item.Id;
        lastPoseFrame = Time.frameCount;
        activeHeft = 1f;
        lag = Vector3.zero;
        lagVelocity = Vector3.zero;
    }

    public void Pose(LootItem item, Transform anchor, Vector3 local, Quaternion localRotation, bool hands)
    {
        float deltaTime = Time.deltaTime;
        float heft = Heft(item.Def.Weight);
        activeHeft = heft;
        bool fresh = item.Id != lastItem;
        if (fresh || anchor != lastAnchor || Time.frameCount - lastPoseFrame > 2)
        {
            lastAnchorPosition = anchor.position;
            lastAnchorVelocity = Vector3.zero;
            lastAnchorRotation = anchor.rotation;
            lastAnchor = anchor;
            if (fresh)
            {
                lag = new Vector3(0.04f, -Mathf.Lerp(0.12f, 0.5f, heft), -Mathf.Lerp(0.02f, 0.15f, heft));
                lagVelocity = Vector3.zero;
                lastItem = item.Id;
            }
        }

        lastPoseFrame = Time.frameCount;
        if (deltaTime > 0f)
        {
            Step(anchor, heft, deltaTime);
        }

        Vector3 speedSource = motor != null && motor.IsLocallyControlled ? motor.Velocity : lastAnchorVelocity;
        speedSource.y = 0f;
        float speed = speedSource.magnitude;
        if (speed > 15f)
        {
            speed = 0f;
        }

        bobPhase += speed / 1.7f * Mathf.PI * deltaTime;
        float bobAmount = Mathf.Lerp(0.006f, 0.03f, heft) * Mathf.Clamp01(speed / 5.2f);
        Vector3 bob = new Vector3(Mathf.Sin(bobPhase) * bobAmount * 0.5f, -Mathf.Abs(Mathf.Sin(bobPhase)) * bobAmount, 0f);
        Vector3 sag = Vector3.down * 0.06f * heft;
        Vector3 offset = local + lag + bob + sag;
        Quaternion sway = Quaternion.Euler(Mathf.Clamp(-lag.y * 60f, -25f, 25f), Mathf.Clamp(lag.x * 40f, -20f, 20f), Mathf.Clamp(-lag.x * 90f, -25f, 25f));
        item.transform.SetPositionAndRotation(anchor.TransformPoint(offset), anchor.rotation * localRotation * sway);
        if (hands)
        {
            PlaceHands(item, anchor, offset, localRotation * sway);
        }
    }

    private void Step(Transform anchor, float heft, float deltaTime)
    {
        Vector3 moved = anchor.position - lastAnchorPosition;
        Vector3 velocity = moved.sqrMagnitude > 4f ? lastAnchorVelocity : moved / deltaTime;
        Vector3 acceleration = Vector3.ClampMagnitude((velocity - lastAnchorVelocity) / deltaTime, 40f);
        Quaternion turn = Quaternion.Inverse(lastAnchorRotation) * anchor.rotation;
        turn.ToAngleAxis(out float angle, out Vector3 axis);
        if (angle > 180f)
        {
            angle -= 360f;
        }

        Vector3 spin = Mathf.Abs(angle) < 0.01f || float.IsNaN(axis.x) ? Vector3.zero : Vector3.ClampMagnitude(axis * (angle * Mathf.Deg2Rad / deltaTime), 12f);
        lastAnchorPosition = anchor.position;
        lastAnchorVelocity = velocity;
        lastAnchorRotation = anchor.rotation;

        float stiffness = Mathf.Lerp(260f, 36f, heft);
        float damping = 2f * Mathf.Sqrt(stiffness) * Mathf.Lerp(0.8f, 0.5f, heft);
        Vector3 push = -anchor.InverseTransformDirection(acceleration) * 0.22f;
        push.x -= spin.y * 1.4f;
        push.y += spin.x * 1.4f;
        int steps = deltaTime > 0.02f ? 2 : 1;
        float h = Mathf.Min(deltaTime, 0.05f) / steps;
        for (int i = 0; i < steps; i++)
        {
            lagVelocity += (push - stiffness * lag - damping * lagVelocity) * h;
            lag += lagVelocity * h;
        }

        lag = Vector3.ClampMagnitude(lag, 0.35f);
    }

    private void PlaceHands(LootItem item, Transform anchor, Vector3 offset, Quaternion localRotation)
    {
        EnsureHands();
        if (handLeft == null)
        {
            return;
        }

        float size = item.Def.Size;
        handsFrame = Time.frameCount;
        if (TwoHanded(item.Def))
        {
            float half = Mathf.Clamp(size * 0.5f, 0.12f, 0.7f);
            handLeft.gameObject.SetActive(true);
            handLeft.SetPositionAndRotation(anchor.TransformPoint(offset + localRotation * new Vector3(-half - 0.04f, -0.02f, -size * 0.1f)), anchor.rotation * localRotation);
            handRight.SetPositionAndRotation(anchor.TransformPoint(offset + localRotation * new Vector3(half + 0.04f, -0.02f, -size * 0.1f)), anchor.rotation * localRotation);
        }
        else
        {
            handLeft.gameObject.SetActive(false);
            handRight.SetPositionAndRotation(anchor.TransformPoint(offset + localRotation * new Vector3(0.02f, -size * 0.35f - 0.04f, -0.04f)), anchor.rotation * localRotation);
        }

        handRight.gameObject.SetActive(true);
    }

    private void EnsureHands()
    {
        if (handLeft != null || view == null)
        {
            return;
        }

        handLeft = MakeHand("CarryHandL", new Color(0.2f, 0.75f, 0.8f), "MechToolHand_Carry");
        handRight = MakeHand("CarryHandR", new Color(0.75f, 0.45f, 0.2f), "MechFist_Carry");
    }

    private Transform MakeHand(string name, Color color, string materialName)
    {
        GameObject hand = Prims.Box(view, name, Vector3.zero, new Vector3(0.13f, 0.1f, 0.17f), RuntimeMaterials.Lit(color, materialName));
        foreach (Renderer renderer in hand.GetComponentsInChildren<Renderer>(true))
        {
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.renderingLayerMask = Prims.ViewLayer;
        }

        hand.SetActive(false);
        return hand.transform;
    }

    private void Update()
    {
        if (carry == null || !carry.IsSpawned)
        {
            return;
        }

        float deltaTime = Time.deltaTime;
        bodyHeave = Mathf.MoveTowards(bodyHeave, 0f, 2.5f * deltaTime);
        Load = Heft(carry.HeldWeight());
        if (Time.frameCount - lastPoseFrame > 2)
        {
            activeHeft = 0f;
            lag = Vector3.zero;
            lagVelocity = Vector3.zero;
        }

        if (handLeft != null && Time.frameCount - handsFrame > 1)
        {
            handLeft.gameObject.SetActive(false);
            handRight.gameObject.SetActive(false);
        }

        if (!carry.IsOwner || motor == null)
        {
            return;
        }

        dipTimer += deltaTime;
        float dip = dipTimer < dipLength ? dipAmount * Mathf.Sin(Mathf.PI * dipTimer / dipLength) : 0f;
        motor.CarryPitch = dip;
        motor.CarryRoll = Mathf.Clamp(-lag.x * 10f * activeHeft, -2.5f, 2.5f);
        motor.LoadAcceleration = Mathf.Lerp(1f, 0.6f, Load);
        motor.LookScale = Mathf.Lerp(1f, 0.9f, activeHeft);
        TugTowardPartner(deltaTime);
    }

    private void TugTowardPartner(float deltaTime)
    {
        ulong partnerId = carry.LiftPartnerId;
        PlayerCarry partner = partnerId != ulong.MaxValue ? Net.FindSpawned<PlayerCarry>(partnerId) : null;
        if (partner == null || deltaTime <= 0f)
        {
            lastPartner = ulong.MaxValue;
            return;
        }

        Vector3 partnerPosition = partner.transform.position;
        if (partnerId != lastPartner)
        {
            lastPartner = partnerId;
            partnerLastPosition = partnerPosition;
            partnerVelocity = Vector3.zero;
        }

        Vector3 step = (partnerPosition - partnerLastPosition) / deltaTime;
        partnerLastPosition = partnerPosition;
        if (step.sqrMagnitude < 400f)
        {
            partnerVelocity = Vector3.Lerp(partnerVelocity, step, Mathf.Min(1f, deltaTime * 8f));
        }

        Vector3 to = partnerPosition - transform.position;
        to.y = 0f;
        float distance = to.magnitude;
        if (distance < 0.01f)
        {
            return;
        }

        Vector3 direction = to / distance;
        float stretch = distance - PartnerRest;
        Vector3 pull = Vector3.zero;
        if (stretch > 0f)
        {
            pull += direction * Mathf.Min(stretch * 12f, MaxTug);
        }

        Vector3 mine = motor.Velocity;
        Vector3 relative = partnerVelocity - mine;
        relative.y = 0f;
        pull += relative * 1.8f * Mathf.Clamp01(stretch + 0.6f);
        motor.Tug(Vector3.ClampMagnitude(pull, MaxTug) * deltaTime);
    }
}
