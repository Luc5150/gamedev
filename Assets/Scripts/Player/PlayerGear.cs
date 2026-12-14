using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

public class PlayerGear : NetworkBehaviour
{
    public const int MaxUpgrade = 3;

    private static readonly Color LampColor = new Color(1f, 0.85f, 0.62f);

    private readonly NetworkVariable<bool> lampOn = new NetworkVariable<bool>(true, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
    private readonly NetworkVariable<sbyte> pitch = new NetworkVariable<sbyte>(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
    private readonly NetworkVariable<byte> legsLevel = new NetworkVariable<byte>(0);
    private readonly NetworkVariable<byte> armsLevel = new NetworkVariable<byte>(0);

    private Transform cameraRoot;
    private Camera firstPersonCamera;
    private Camera thirdPersonCamera;
    private Transform mechRoot;
    private Light lamp;
    private Vector3 lampHead;
    private Renderer lampHousing;
    private Material lampOnMaterial;
    private Material lampOffMaterial;
    private bool thirdPerson;
    private float boostTimer;
    private float lowGravityTimer;
    private float shakeTimer;
    private float shakeStrength;
    private InputAction lampAction;
    private InputAction viewAction;

    public static PlayerGear Local { get; private set; }
    private const float BaseLampIntensity = 70f;
    private const float BaseLampRange = 32f;
    private const float UpgradedLampIntensity = 140f;
    private const float UpgradedLampRange = 48f;

    public bool LampOn => lampOn.Value;
    public int LegsLevel => legsLevel.Value;
    public int ArmsLevel => armsLevel.Value;
    public float LookPitch => pitch.Value;
    public bool ThirdPerson => thirdPerson;
    public float SpeedMultiplier => (1f + 0.06f * legsLevel.Value) * (boostTimer > 0f ? 1.35f : 1f);
    public float GravityMultiplier => lowGravityTimer > 0f ? 0.4f : 1f;
    public float CarryCapacity => 40f + 20f * armsLevel.Value;
    public float ThrowPower => 1f + 0.12f * armsLevel.Value;
    public Camera ActiveCamera => thirdPerson && thirdPersonCamera != null ? thirdPersonCamera : firstPersonCamera;

    private void Awake()
    {
        cameraRoot = transform.Find("CameraRoot");
        mechRoot = transform.Find("Mech");
        firstPersonCamera = cameraRoot != null ? cameraRoot.GetComponent<Camera>() : null;
        lampAction = new InputAction("Lamp", InputActionType.Button, "<Keyboard>/t");
        viewAction = new InputAction("View", InputActionType.Button, "<Keyboard>/p");
        viewAction.AddBinding("<Keyboard>/f5");
    }

    public override void OnNetworkSpawn()
    {
        BuildLamp();
        lampOn.OnValueChanged += OnLampChanged;
        ApplyLamp();
        if (IsOwner)
        {
            Local = this;
            lampAction.Enable();
            viewAction.Enable();
            BuildThirdPersonCamera();
            landingMotor = GetComponent<PlayerMotor>();
            if (landingMotor != null)
            {
                landingMotor.Landed += OnLanded;
            }
        }
    }

    private PlayerMotor landingMotor;

    private void OnLanded(float speed)
    {
        LandNoiseRpc(Mathf.Clamp(Mathf.Abs(speed), 6f, 30f));
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
    private void LandNoiseRpc(float speed)
    {
        Stealth.MakeNoise(transform.position, 4f + speed * 0.8f);
    }

    public override void OnNetworkDespawn()
    {
        lampOn.OnValueChanged -= OnLampChanged;
        if (landingMotor != null)
        {
            landingMotor.Landed -= OnLanded;
            landingMotor = null;
        }

        lampAction.Disable();
        viewAction.Disable();
        if (Local == this)
        {
            Local = null;
        }
    }

    public override void OnDestroy()
    {
        lampAction.Dispose();
        viewAction.Dispose();
        base.OnDestroy();
    }

    public void ServerSetUpgrades(int legs, int arms)
    {
        if (!IsServer)
        {
            return;
        }

        legsLevel.Value = (byte)Mathf.Clamp(legs, 0, MaxUpgrade);
        armsLevel.Value = (byte)Mathf.Clamp(arms, 0, MaxUpgrade);
    }

    [Rpc(SendTo.Owner, InvokePermission = RpcInvokePermission.Everyone)]
    public void BuffRpc(byte kind, float seconds)
    {
        if (kind == 0)
        {
            boostTimer = seconds;
        }
        else if (kind == 1)
        {
            lowGravityTimer = seconds;
        }
    }

    public void Shake(float strength, float seconds)
    {
        shakeStrength = Mathf.Max(shakeStrength, strength);
        shakeTimer = Mathf.Max(shakeTimer, seconds);
    }

    private void Update()
    {
        if (boostTimer > 0f)
        {
            boostTimer -= Time.deltaTime;
        }

        if (lowGravityTimer > 0f)
        {
            lowGravityTimer -= Time.deltaTime;
        }

        if (!IsSpawned)
        {
            return;
        }

        if (IsOwner)
        {
            OwnerTick();
        }

        if (lamp != null)
        {
            lamp.transform.localPosition = IsOwner && !thirdPerson ? lampHead + new Vector3(0f, 0.1f, -1.3f) : lampHead;
            lamp.transform.localRotation = Quaternion.Euler((IsOwner ? OwnerPitch() : pitch.Value) + 8f, 0f, 0f);
            bool upgraded = ShopNet.Instance != null && (ShopNet.Instance.TrainUpgrades & TeamTrain.UpgradeLamp) != 0;
            lamp.intensity = upgraded ? UpgradedLampIntensity : BaseLampIntensity;
            lamp.range = upgraded ? UpgradedLampRange : BaseLampRange;
        }
    }

    private void OwnerTick()
    {
        bool focused = Cursor.lockState == CursorLockMode.Locked;
        if (focused && (lampAction.WasPressedThisFrame() || (Keyboard.current != null && Keyboard.current.tKey.wasPressedThisFrame && !lampAction.enabled) || GamepadInput.Lamp))
        {
            lampOn.Value = !lampOn.Value;
            SynthSounds.PlayAt("click", transform.position + Vector3.up * 1.9f, 0.5f);
        }

        if (focused && (viewAction.WasPressedThisFrame() || GamepadInput.ThirdPerson))
        {
            SetThirdPerson(!thirdPerson);
        }

        if (cameraRoot != null)
        {
            float current = cameraRoot.localEulerAngles.x;
            if (current > 180f)
            {
                current -= 360f;
            }

            sbyte rounded = (sbyte)Mathf.Clamp(Mathf.RoundToInt(current / 3f) * 3, -90, 90);
            if (Mathf.Abs(rounded - pitch.Value) >= 3)
            {
                pitch.Value = rounded;
            }
        }
    }

    private float OwnerPitch()
    {
        float current = cameraRoot != null ? cameraRoot.localEulerAngles.x : pitch.Value;
        return current > 180f ? current - 360f : current;
    }

    private void LateUpdate()
    {
        if (!IsSpawned || !IsOwner)
        {
            return;
        }

        if (thirdPerson && thirdPersonCamera != null && cameraRoot != null)
        {
            Vector3 pivot = cameraRoot.position + Vector3.up * 0.3f;
            Vector3 back = -cameraRoot.forward * 3.6f + cameraRoot.right * 0.6f;
            float distance = back.magnitude;
            Vector3 direction = back / distance;
            if (Physics.SphereCast(pivot, 0.25f, direction, out RaycastHit hit, distance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) && !hit.collider.transform.IsChildOf(transform))
            {
                distance = Mathf.Max(0.5f, hit.distance - 0.1f);
            }

            thirdPersonCamera.transform.position = pivot + direction * distance;
            thirdPersonCamera.transform.rotation = cameraRoot.rotation;
        }

        if (shakeTimer > 0f)
        {
            shakeTimer -= Time.deltaTime;
            Camera view = ActiveCamera;
            if (view != null)
            {
                Vector3 jitter = Random.insideUnitSphere * shakeStrength * 6f * Mathf.Clamp01(shakeTimer);
                view.transform.rotation *= Quaternion.Euler(jitter.x, jitter.y, jitter.z * 0.5f);
            }

            if (shakeTimer <= 0f)
            {
                shakeStrength = 0f;
            }
        }
    }

    private void SetThirdPerson(bool value)
    {
        thirdPerson = value && thirdPersonCamera != null;
        if (thirdPersonCamera != null)
        {
            thirdPersonCamera.enabled = thirdPerson;
        }

        if (firstPersonCamera != null)
        {
            firstPersonCamera.enabled = !thirdPerson;
        }

        if (mechRoot != null)
        {
            foreach (Renderer renderer in mechRoot.GetComponentsInChildren<Renderer>(true))
            {
                renderer.shadowCastingMode = thirdPerson ? ShadowCastingMode.On : ShadowCastingMode.ShadowsOnly;
            }
        }

        Transform weapon = cameraRoot != null ? cameraRoot.Find("WeaponPivot") : null;
        if (weapon != null)
        {
            foreach (Renderer renderer in weapon.GetComponentsInChildren<Renderer>(true))
            {
                renderer.enabled = !thirdPerson;
            }
        }
    }

    private void BuildThirdPersonCamera()
    {
        if (firstPersonCamera == null)
        {
            return;
        }

        GameObject holder = new GameObject("ThirdPersonCamera");
        holder.transform.SetParent(transform, false);
        holder.tag = "MainCamera";
        thirdPersonCamera = holder.AddComponent<Camera>();
        thirdPersonCamera.CopyFrom(firstPersonCamera);
        thirdPersonCamera.enabled = false;
    }

    private void BuildLamp()
    {
        if (lamp != null)
        {
            return;
        }

        Transform pilotPart = mechRoot != null ? mechRoot.Find("Pilot") : null;
        Vector3 top = pilotPart != null ? pilotPart.localPosition + new Vector3(0f, 0.2f, 0.08f) : new Vector3(0f, 2.1f, 0.1f);
        lampHead = top + new Vector3(0f, 0.02f, 0.2f);
        GameObject holder = new GameObject("HeadLamp");
        holder.transform.SetParent(mechRoot != null ? mechRoot : transform, false);
        holder.transform.localPosition = lampHead;
        lamp = holder.AddComponent<Light>();
        lamp.type = LightType.Spot;
        lamp.color = LampColor;
        lamp.range = BaseLampRange;
        lamp.spotAngle = 58f;
        lamp.innerSpotAngle = 30f;
        lamp.intensity = BaseLampIntensity;
        lamp.shadows = LightShadows.None;
        Prims.LightLayers(lamp, ~Prims.ViewLayer);
        Stealth.AddMovingLight(holder.transform);
        LampBeam.Attach(holder, this, lamp, LampColor);

        if (mechRoot != null)
        {
            lampOnMaterial = RuntimeMaterials.Glow(LampColor, "HeadLampOn", 2.5f);
            lampOffMaterial = RuntimeMaterials.Lit(new Color(0.3f, 0.3f, 0.3f), "HeadLampOff");
            GameObject band = Prims.Box(mechRoot, "HelmetBand", top + new Vector3(0f, -0.04f, -0.06f), new Vector3(0.3f, 0.06f, 0.26f), RuntimeMaterials.Lit(new Color(0.85f, 0.7f, 0.15f), "HelmetYellow"));
            band.GetComponent<Renderer>().shadowCastingMode = IsOwner ? ShadowCastingMode.ShadowsOnly : ShadowCastingMode.On;
            GameObject housing = Prims.Box(mechRoot, "HelmetLamp", top + new Vector3(0f, 0.02f, 0.1f), new Vector3(0.12f, 0.1f, 0.06f), lampOnMaterial);
            lampHousing = housing.GetComponent<Renderer>();
            lampHousing.shadowCastingMode = IsOwner ? ShadowCastingMode.ShadowsOnly : ShadowCastingMode.On;
            BuildShoulderLight();
        }
    }

    private void BuildShoulderLight()
    {
        Vector3 shoulder = new Vector3(0.4f, 1.62f, 0.3f);
        GameObject housing = Prims.Box(mechRoot, "ShoulderLamp", shoulder, new Vector3(0.07f, 0.05f, 0.04f), RuntimeMaterials.Glow(new Color(0.8f, 0.9f, 1f), "ShoulderLampGlow", 0.5f));
        housing.GetComponent<Renderer>().shadowCastingMode = IsOwner ? ShadowCastingMode.ShadowsOnly : ShadowCastingMode.On;
        GameObject holder = new GameObject("ShoulderLight");
        holder.transform.SetParent(mechRoot, false);
        holder.transform.localPosition = shoulder + new Vector3(0f, 0f, 0.08f);
        holder.transform.localRotation = Quaternion.Euler(25f, 0f, 0f);
        Light glow = holder.AddComponent<Light>();
        glow.type = LightType.Spot;
        glow.color = new Color(0.8f, 0.9f, 1f);
        glow.range = 5f;
        glow.spotAngle = 70f;
        glow.innerSpotAngle = 30f;
        glow.intensity = 1.1f;
        glow.shadows = LightShadows.None;
        Prims.LightLayers(glow, ~Prims.ViewLayer);
    }

    private void OnLampChanged(bool previous, bool current)
    {
        ApplyLamp();
    }

    private void ApplyLamp()
    {
        if (lamp != null)
        {
            lamp.enabled = lampOn.Value;
        }

        if (lampHousing != null)
        {
            lampHousing.sharedMaterial = lampOn.Value ? lampOnMaterial : lampOffMaterial;
        }
    }
}
