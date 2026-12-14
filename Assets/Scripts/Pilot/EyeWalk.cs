using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

public class EyeWalk : MonoBehaviour
{
    private const float EnterReach = 2.4f;
    private const float WalkSpeedForBob = 0.4f;

    private PlayerNetwork network;
    private PlayerMotor motor;
    private PlayerHealth health;
    private MechFootsteps footsteps;
    private Transform mech;
    private bool shownOnFoot;
    private Transform walker;
    private Transform walkerGaze;
    private readonly List<Transform> legs = new List<Transform>();
    private readonly List<Transform> arms = new List<Transform>();
    private readonly List<Renderer> hidden = new List<Renderer>();
    private GameObject parked;
    private Vector3 lastPosition;
    private float stride;
    private float hideRefresh;

    public bool OnFoot => network != null && network.IsSpawned && network.OnFootSynced;

    private void Awake()
    {
        network = GetComponent<PlayerNetwork>();
        motor = GetComponent<PlayerMotor>();
        health = GetComponent<PlayerHealth>();
        footsteps = GetComponent<MechFootsteps>();
    }

    public static bool CanBeOnFoot()
    {
        RunDirector director = RunDirector.Instance;
        if (director != null && !director.RunInProgress)
        {
            return true;
        }

        TeamTrain train = TeamTrain.Current;
        return train != null && train.StationOpen;
    }

    private void Update()
    {
        if (network == null || !network.IsSpawned)
        {
            return;
        }

        mech ??= transform.Find("Mech");
        if (network.IsOwner)
        {
            UpdateOwner();
        }

        bool wanted = network.OnFootSynced;
        if (wanted != shownOnFoot)
        {
            Apply(wanted);
        }

        if (shownOnFoot)
        {
            hideRefresh -= Time.deltaTime;
            if (hideRefresh <= 0f)
            {
                hideRefresh = 0.5f;
                HideMech();
            }

            AnimateWalker(Time.deltaTime);
        }
    }

    private void UpdateOwner()
    {
        bool onFoot = network.OnFootSynced;
        bool allowed = CanBeOnFoot() && (health == null || !health.IsDown) && (motor == null || !motor.IsGhost);
        if (onFoot && !allowed)
        {
            network.SetOnFoot(false, network.ParkedMechSynced);
            return;
        }

        bool pressed = ((Keyboard.current != null && Keyboard.current.oKey.wasPressedThisFrame) || GamepadInput.EyeWalk) && !PlayerInputReader.ExtraMenuOpen;
        if (!onFoot)
        {
            if (allowed && pressed)
            {
                HopOut();
            }

            return;
        }

        Vector4 park = network.ParkedMechSynced;
        Vector3 parkSpot = new Vector3(park.x, park.y, park.z);
        float distance = Vector3.Distance(transform.position, parkSpot);
        if (distance <= EnterReach)
        {
            ScreenPrompt.Show("Press O to climb back into your mech", new Color(0.6f, 1f, 0.7f));
            if (pressed)
            {
                network.SetOnFoot(false, park);
                network.TeleportOwner(parkSpot + Vector3.up * 0.05f);
                transform.rotation = Quaternion.Euler(0f, park.w, 0f);
            }
        }
        else if (pressed)
        {
            ScreenPrompt.Show("Walk back to your parked mech to climb in", new Color(0.8f, 0.8f, 0.8f));
        }
    }

    private void HopOut()
    {
        Vector4 park = new Vector4(transform.position.x, transform.position.y, transform.position.z, transform.eulerAngles.y);
        Vector3 spot = transform.position;
        foreach (Vector3 direction in new[] { transform.forward, transform.right, -transform.right, -transform.forward })
        {
            Vector3 candidate = transform.position + direction * 1.5f;
            if (!Physics.CheckSphere(candidate + Vector3.up * 0.45f, 0.35f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                spot = candidate;
                break;
            }
        }

        network.SetOnFoot(true, park);
        network.TeleportOwner(spot + Vector3.up * 0.05f);
        SynthSounds.PlayAt("pop", transform.position + Vector3.up, 0.6f, 1.4f, 20f);
    }

    private void Apply(bool onFoot)
    {
        shownOnFoot = onFoot;
        if (motor != null)
        {
            motor.SetOnFoot(onFoot);
        }

        if (footsteps != null)
        {
            footsteps.enabled = !onFoot;
        }

        if (onFoot)
        {
            BuildParked();
            HideMech();
            BuildWalker();
            walker.gameObject.SetActive(true);
            lastPosition = transform.position;
        }
        else
        {
            ShowMech();
            if (walker != null)
            {
                walker.gameObject.SetActive(false);
            }

            if (parked != null)
            {
                Destroy(parked);
                parked = null;
            }

            SynthSounds.PlayAt("thud", transform.position + Vector3.up, 0.5f, 1.4f, 20f);
        }
    }

    private void HideMech()
    {
        if (mech == null)
        {
            return;
        }

        foreach (Renderer renderer in mech.GetComponentsInChildren<Renderer>(true))
        {
            if (!renderer.forceRenderingOff)
            {
                renderer.forceRenderingOff = true;
                hidden.Add(renderer);
            }
        }
    }

    private void ShowMech()
    {
        foreach (Renderer renderer in hidden)
        {
            if (renderer != null)
            {
                renderer.forceRenderingOff = false;
            }
        }

        hidden.Clear();
    }

    private void BuildParked()
    {
        if (parked != null)
        {
            Destroy(parked);
        }

        if (mech == null)
        {
            return;
        }

        Vector4 park = network.ParkedMechSynced;
        Vector3 spot = new Vector3(park.x, park.y, park.z);
        if (spot == Vector3.zero)
        {
            spot = transform.position;
        }

        parked = new GameObject("ParkedMech");
        Transform root = parked.transform;
        root.SetPositionAndRotation(spot, Quaternion.Euler(0f, park.w, 0f));
        Quaternion fromPlayer = Quaternion.Inverse(transform.rotation);
        foreach (MeshRenderer renderer in mech.GetComponentsInChildren<MeshRenderer>())
        {
            if (!renderer.enabled || renderer.forceRenderingOff || InPilotParts(renderer.transform) || renderer.transform.name.StartsWith("Eye") || renderer.transform.name.StartsWith("Little") || renderer.transform.name == "Iris" || renderer.transform.name == "Pupil")
            {
                continue;
            }

            MeshFilter filter = renderer.GetComponent<MeshFilter>();
            if (filter == null || filter.sharedMesh == null)
            {
                continue;
            }

            GameObject copy = new GameObject(renderer.name);
            copy.transform.SetParent(root, false);
            copy.transform.localPosition = fromPlayer * (renderer.transform.position - transform.position);
            copy.transform.localRotation = fromPlayer * renderer.transform.rotation;
            copy.transform.localScale = renderer.transform.lossyScale;
            copy.AddComponent<MeshFilter>().sharedMesh = filter.sharedMesh;
            MeshRenderer drawn = copy.AddComponent<MeshRenderer>();
            drawn.sharedMaterials = renderer.sharedMaterials;
            drawn.shadowCastingMode = ShadowCastingMode.On;
            drawn.renderingLayerMask = renderer.renderingLayerMask;
        }

        TextMesh label = Prims.Label(root, "ParkedLabel", Vector3.up * 3f, 0.012f, new Color(0.7f, 1f, 0.8f), "EMPTY MECH");
        label.gameObject.AddComponent<FaceCameraLabel>();
    }

    private bool InPilotParts(Transform part)
    {
        for (Transform node = part; node != null && node != mech && node != transform; node = node.parent)
        {
            if (node.name == "Pilot" || node.name.StartsWith("Eye") || node.name.StartsWith("Little"))
            {
                return true;
            }
        }

        return false;
    }

    private void BuildWalker()
    {
        if (walker != null)
        {
            return;
        }

        Material white = RuntimeMaterials.Lit(new Color(0.96f, 0.95f, 0.92f), "Pilot_EyeWhite");
        Material iris = RuntimeMaterials.Glow(new Color(0.35f, 0.85f, 0.45f), "Pilot_EyeIris", 0.4f);
        Material pupil = RuntimeMaterials.Lit(new Color(0.03f, 0.03f, 0.04f), "Pilot_EyePupil");
        Material limb = RuntimeMaterials.Lit(new Color(0.45f, 0.9f, 0.35f), "AlienGreenLimb");
        GameObject holder = new GameObject("WalkingEye");
        holder.transform.SetParent(transform, false);
        holder.transform.localPosition = new Vector3(0f, EyePilot.EyeSize * 0.9f, 0f);
        EyePilot.BuildEyeball(holder.transform, "Eyeball", white, iris, pupil, true, limb, out walkerGaze, out _);
        walker = holder.transform;
        foreach (Transform child in walker.GetComponentsInChildren<Transform>(true))
        {
            if (child.name == "LittleLeg" || child.name == "LittleFoot")
            {
                legs.Add(child);
            }
            else if (child.name == "LittleArm" || child.name == "LittleHand")
            {
                arms.Add(child);
            }
        }

        bool owner = network != null && network.IsOwner;
        foreach (Renderer renderer in walker.GetComponentsInChildren<Renderer>(true))
        {
            renderer.shadowCastingMode = owner ? ShadowCastingMode.ShadowsOnly : ShadowCastingMode.On;
            renderer.renderingLayerMask = uint.MaxValue;
        }
    }

    private void AnimateWalker(float deltaTime)
    {
        if (walker == null || deltaTime <= 0f)
        {
            return;
        }

        bool owner = network != null && network.IsOwner;
        bool thirdPerson = owner && PlayerGear.Local != null && PlayerGear.Local.ThirdPerson;
        ShadowCastingMode mode = owner && !thirdPerson ? ShadowCastingMode.ShadowsOnly : ShadowCastingMode.On;
        foreach (Renderer renderer in walker.GetComponentsInChildren<Renderer>(true))
        {
            if (renderer.shadowCastingMode != mode)
            {
                renderer.shadowCastingMode = mode;
            }
        }

        Vector3 moved = transform.position - lastPosition;
        lastPosition = transform.position;
        moved.y = 0f;
        float speed = moved.magnitude / deltaTime;
        bool walking = speed > WalkSpeedForBob;
        stride += deltaTime * (walking ? Mathf.Clamp(speed, 1f, 8f) * 2.2f : 0f);
        float swing = walking ? Mathf.Sin(stride) : 0f;
        walker.localPosition = new Vector3(0f, EyePilot.EyeSize * 0.9f + (walking ? Mathf.Abs(Mathf.Cos(stride)) * 0.06f : 0f), 0f);
        walker.localRotation = Quaternion.Euler(walking ? 6f : 0f, 0f, swing * 5f);
        for (int i = 0; i < legs.Count; i++)
        {
            float side = legs[i].localPosition.x < 0f ? 1f : -1f;
            Vector3 position = legs[i].localPosition;
            position.z = (legs[i].name == "LittleFoot" ? 0.03f : 0f) + swing * side * 0.07f;
            legs[i].localPosition = position;
        }

        for (int i = 0; i < arms.Count; i++)
        {
            float side = arms[i].localPosition.x < 0f ? -1f : 1f;
            Vector3 position = arms[i].localPosition;
            position.y = (arms[i].name == "LittleHand" ? -EyePilot.EyeSize * 0.22f : -EyePilot.EyeSize * 0.12f) + swing * side * 0.04f;
            arms[i].localPosition = position;
        }

        if (walkerGaze != null)
        {
            Transform view = transform.Find("CameraRoot");
            Quaternion look = view != null ? Quaternion.Inverse(walker.rotation) * view.rotation : Quaternion.identity;
            walkerGaze.localRotation = Quaternion.Slerp(walkerGaze.localRotation, look, Mathf.Min(1f, deltaTime * 10f));
        }
    }

    private void OnDestroy()
    {
        if (parked != null)
        {
            Destroy(parked);
        }
    }
}
