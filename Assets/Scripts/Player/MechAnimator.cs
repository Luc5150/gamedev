using UnityEngine;

public class MechAnimator : MonoBehaviour
{
    private const float StrideLength = 1.7f;
    private const float WalkSpeedForFullSwing = 6.5f;
    private const float LegSwing = 32f;
    private const float ArmSwing = 26f;
    private const float PoseBlend = 12f;
    private const float RideSpeedLimit = 15f;

    private class Limb
    {
        public Transform Bone;
        public Vector3 RestPosition;
        public Quaternion RestRotation;
        public Vector3 Pivot;
        public Vector3 Angles;
    }

    private Limb leftLeg;
    private Limb rightLeg;
    private Limb leftArm;
    private Limb rightArm;
    private Transform body;
    private Vector3 bodyRest;
    private PlayerMotor motor;
    private PlayerNetwork network;
    private PlayerHealth health;
    private MechBody mechBody;
    private PlayerCarry carry;
    private Vector3 lastPosition;
    private float smoothSpeed;
    private float phase;
    private bool ready;

    public bool Crouched { get; private set; }
    public bool Sliding { get; private set; }

    private void Awake()
    {
        motor = GetComponent<PlayerMotor>();
        network = GetComponent<PlayerNetwork>();
        health = GetComponent<PlayerHealth>();
        mechBody = GetComponent<MechBody>();
        carry = GetComponent<PlayerCarry>();
    }

    private void Start()
    {
        Transform mech = transform.Find("Mech");
        if (mech == null)
        {
            return;
        }

        leftLeg = MakeLimb(mech.Find("LegL"), true);
        rightLeg = MakeLimb(mech.Find("LegR"), true);
        leftArm = MakeLimb(mech.Find("ArmL"), false);
        rightArm = MakeLimb(mech.Find("ArmR"), false);
        body = mech.Find("Body");
        if (body != null)
        {
            bodyRest = body.localPosition;
        }

        lastPosition = transform.position;
        ready = true;
    }

    private static Limb MakeLimb(Transform bone, bool leg)
    {
        if (bone == null)
        {
            return null;
        }

        Limb limb = new Limb { Bone = bone, RestPosition = bone.localPosition, RestRotation = bone.localRotation };
        limb.Pivot = leg ? bone.localPosition + Vector3.up * bone.localScale.y * 0.5f : bone.localPosition;
        return limb;
    }

    private void LateUpdate()
    {
        if (!ready)
        {
            return;
        }

        float deltaTime = Time.deltaTime;
        if (deltaTime <= 0f)
        {
            return;
        }

        bool owner = motor != null && motor.IsLocallyControlled;
        Vector3 flat = transform.position - lastPosition;
        lastPosition = transform.position;
        flat.y = 0f;
        float speed = flat.magnitude / deltaTime;
        if (owner)
        {
            Vector3 velocity = motor.Velocity;
            velocity.y = 0f;
            speed = velocity.magnitude;
        }

        if (speed > RideSpeedLimit)
        {
            speed = 0f;
        }

        Sliding = owner ? motor.IsSliding : network != null && network.SlidingSynced;
        Crouched = !Sliding && (owner ? motor.IsCrouching : network != null && network.CrouchingSynced);
        bool lying = (health != null && health.IsDown) || (owner ? motor.IsKnockedDown : mechBody != null && mechBody.KnockedSynced) || (mechBody != null && mechBody.IsPancaked) || (motor != null && motor.IsGhost);
        bool climbing = owner && motor.IsClimbing;
        bool airborne = owner && !motor.IsGrounded && !climbing;

        smoothSpeed = Mathf.MoveTowards(smoothSpeed, lying || Sliding ? 0f : speed, 30f * deltaTime);
        float swing = Mathf.Clamp01(smoothSpeed / WalkSpeedForFullSwing);
        phase += smoothSpeed / StrideLength * Mathf.PI * deltaTime;
        if (swing < 0.05f)
        {
            phase = Mathf.MoveTowards(phase, Mathf.Round(phase / Mathf.PI) * Mathf.PI, 4f * deltaTime);
        }

        float wave = Mathf.Sin(phase);
        Vector3 legLeft = new Vector3(wave * LegSwing * swing, 0f, 0f);
        Vector3 legRight = new Vector3(-wave * LegSwing * swing, 0f, 0f);
        Vector3 armLeft = new Vector3(-wave * ArmSwing * swing, 0f, 0f);
        Vector3 armRight = new Vector3(wave * ArmSwing * swing, 0f, 0f);
        float bob = Mathf.Abs(wave) * 0.06f * swing;

        if (Sliding)
        {
            legLeft = new Vector3(-45f, 0f, -6f);
            legRight = new Vector3(-45f, 0f, 6f);
            armLeft = new Vector3(40f, 0f, -20f);
            armRight = new Vector3(40f, 0f, 20f);
            bob = 0f;
        }
        else if (Crouched)
        {
            legLeft += new Vector3(0f, 0f, -60f);
            legRight += new Vector3(0f, 0f, 60f);
            armLeft = armLeft * 0.5f + new Vector3(-25f, 0f, -10f);
            armRight = armRight * 0.5f + new Vector3(-25f, 0f, 10f);
            bob *= 0.4f;
        }
        else if (climbing)
        {
            float reach = Mathf.Sin(Time.time * 6f) * 25f;
            armLeft = new Vector3(-150f + reach, 0f, 0f);
            armRight = new Vector3(-150f - reach, 0f, 0f);
            legLeft = new Vector3(-reach * 0.6f, 0f, 0f);
            legRight = new Vector3(reach * 0.6f, 0f, 0f);
            bob = 0f;
        }
        else if (airborne)
        {
            legLeft = new Vector3(-20f, 0f, -8f);
            legRight = new Vector3(15f, 0f, 8f);
            armLeft = new Vector3(-30f, 0f, -35f);
            armRight = new Vector3(-30f, 0f, 35f);
            bob = 0f;
        }

        int holdStyle = carry != null && !lying && !climbing && !Sliding ? carry.HoldStyle : 0;
        CarryFeel feel = carry != null ? carry.Feel : null;
        float heft = feel != null ? feel.ActiveHeft : 0f;
        if (holdStyle == 2)
        {
            LootItem held = carry.ActiveItem();
            float size = held != null ? held.Def.Size : 1f;
            float reach = CarryFeel.ArmAngle(carry.LiftPartnerId != ulong.MaxValue ? 1f : heft);
            float spread = CarryFeel.HandSpreadAngle(carry.LiftPartnerId != ulong.MaxValue ? 1.2f : size);
            float jiggle = wave * 4f * swing;
            armLeft = new Vector3(-reach + jiggle, 0f, spread);
            armRight = new Vector3(-reach - jiggle, 0f, -spread);
        }
        else if (holdStyle == 1)
        {
            armRight = new Vector3(-75f + wave * 6f * swing, 0f, 0f);
        }

        if (feel != null && !lying)
        {
            bob -= 0.04f * feel.Load + 0.12f * feel.BodyHeave;
        }

        if (lying)
        {
            legLeft = Vector3.zero;
            legRight = Vector3.zero;
            armLeft = new Vector3(-70f, 0f, -20f);
            armRight = new Vector3(-70f, 0f, 20f);
            bob = 0f;
        }

        float blend = 1f - Mathf.Exp(-PoseBlend * deltaTime);
        Apply(leftLeg, legLeft, blend);
        Apply(rightLeg, legRight, blend);
        Apply(leftArm, armLeft, blend);
        Apply(rightArm, armRight, blend);
        if (body != null)
        {
            body.localPosition = Vector3.Lerp(body.localPosition, bodyRest + Vector3.up * bob, blend);
        }
    }

    private static void Apply(Limb limb, Vector3 target, float blend)
    {
        if (limb == null || limb.Bone == null)
        {
            return;
        }

        limb.Angles = Vector3.Lerp(limb.Angles, target, blend);
        Quaternion turn = Quaternion.Euler(limb.Angles);
        limb.Bone.localRotation = turn * limb.RestRotation;
        limb.Bone.localPosition = limb.Pivot + turn * (limb.RestPosition - limb.Pivot);
    }
}
