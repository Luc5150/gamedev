using UnityEngine;

public class PhantomEye : MonoBehaviour
{
    private const float OrbitDistance = 4.2f;

    private PlayerHealth health;
    private PlayerInputReader input;
    private PlayerLook look;
    private Transform ghost;
    private Transform ghostGaze;
    private Camera phantomCamera;
    private AudioListener phantomEars;
    private Camera hiddenCamera;
    private AudioListener hiddenEars;
    private bool active;
    private float yaw;
    private float pitch = 15f;
    private float bob;
    private float hopTimer;
    private Vector3 lastPerch;

    public static bool LocalIsPhantom { get; private set; }

    private void Awake()
    {
        health = GetComponent<PlayerHealth>();
        input = GetComponent<PlayerInputReader>();
        look = GetComponent<PlayerLook>();
    }

    private void OnDisable()
    {
        if (active)
        {
            Leave();
        }
    }

    private void BuildGhost()
    {
        Material white = RuntimeMaterials.Ghost(new Color(0.75f, 0.95f, 1f), "Phantom_White", 0.45f);
        Material iris = RuntimeMaterials.Ghost(new Color(0.4f, 1f, 0.9f), "Phantom_Iris", 0.6f);
        Material pupil = RuntimeMaterials.Ghost(new Color(0.05f, 0.1f, 0.15f), "Phantom_Pupil", 0.7f);
        Transform holder = new GameObject("PhantomEyeball").transform;
        holder.SetParent(null, false);
        ghost = EyePilot.BuildEyeball(holder, "Eyeball", white, iris, pupil, true, white, out ghostGaze, out _);
        ghost = holder;
        ghost.localScale = Vector3.one * 0.8f;
        Light glow = Prims.PointLight(holder, Vector3.zero, new Color(0.5f, 0.9f, 1f), 3f, 0.8f);
        Prims.LightLayers(glow);
        foreach (Collider collider in holder.GetComponentsInChildren<Collider>(true))
        {
            Destroy(collider);
        }
    }

    private void OnDestroy()
    {
        if (ghost != null)
        {
            Destroy(ghost.gameObject);
        }

        if (phantomCamera != null)
        {
            Destroy(phantomCamera.gameObject);
        }
    }

    private PlayerHealth NextLiving(PlayerHealth after)
    {
        var all = PlayerHealth.All;
        int start = 0;
        for (int i = 0; i < all.Count; i++)
        {
            if (all[i] == after)
            {
                start = i + 1;
                break;
            }
        }

        for (int k = 0; k < all.Count; k++)
        {
            PlayerHealth candidate = all[(start + k) % all.Count];
            if (candidate != null && candidate != health && !candidate.IsDown && !candidate.IsGhost)
            {
                return candidate;
            }
        }

        return null;
    }

    private void Update()
    {
        if (health == null || !health.IsSpawned)
        {
            return;
        }

        bool down = health.IsDown && !health.IsGhost;
        if (down && ghost == null)
        {
            BuildGhost();
        }

        if (ghost != null && ghost.gameObject.activeSelf != down)
        {
            ghost.gameObject.SetActive(down);
            if (down)
            {
                SynthSounds.PlayAt("sparkle", transform.position + Vector3.up * 2f, 0.7f, 1.4f, 25f);
            }
        }

        if (health.IsOwner)
        {
            OwnerUpdate(down);
        }
    }

    private void OwnerUpdate(bool down)
    {
        if (down && !active)
        {
            Enter();
        }
        else if (!down && active)
        {
            Leave();
        }

        if (!active)
        {
            return;
        }

        PlayerHealth target = health.SpectateTarget;
        if (target == null || target.IsDown || target.IsGhost)
        {
            PlayerHealth next = NextLiving(target);
            health.SetSpectating(next != null ? next.NetworkObjectId : 0);
        }

        if (input != null)
        {
            PlayerInputState state = input.Current;
            yaw += state.Look.x;
            pitch = Mathf.Clamp(pitch - state.Look.y, -30f, 70f);
            if (state.Jump && DevSettings.SpaceRespawn)
            {
                health.DevRespawnRpc();
            }
            else if (state.Attack || state.Jump)
            {
                PlayerHealth next = NextLiving(health.SpectateTarget);
                if (next != null && next != health.SpectateTarget)
                {
                    health.SetSpectating(next.NetworkObjectId);
                    SynthSounds.Play2D("whoosh", 0.4f, 1.6f);
                }
            }
        }
    }

    private void Enter()
    {
        active = true;
        LocalIsPhantom = true;
        yaw = transform.eulerAngles.y;
        if (look != null)
        {
            look.enabled = false;
        }

        Transform cameraRoot = transform.Find("CameraRoot");
        hiddenCamera = PlayerGear.Local != null ? PlayerGear.Local.ActiveCamera : (cameraRoot != null ? cameraRoot.GetComponent<Camera>() : null);
        hiddenEars = cameraRoot != null ? cameraRoot.GetComponent<AudioListener>() : null;
        if (phantomCamera == null)
        {
            GameObject holder = new GameObject("PhantomCamera");
            phantomCamera = holder.AddComponent<Camera>();
            if (hiddenCamera != null)
            {
                phantomCamera.CopyFrom(hiddenCamera);
            }

            phantomEars = holder.AddComponent<AudioListener>();
        }

        phantomCamera.gameObject.SetActive(true);
        if (hiddenCamera != null)
        {
            hiddenCamera.enabled = false;
        }

        if (hiddenEars != null)
        {
            hiddenEars.enabled = false;
        }

        HazardFx.Popup("You are a PHANTOM EYEBALL. Click to switch who you ride. Get carried onto a toll booth pad to come back." + (DevSettings.SpaceRespawn ? "  (Dev: press Space to respawn.)" : string.Empty), new Color(0.6f, 0.95f, 1f));
    }

    private void Leave()
    {
        active = false;
        LocalIsPhantom = false;
        if (look != null)
        {
            look.enabled = true;
        }

        if (phantomCamera != null)
        {
            phantomCamera.gameObject.SetActive(false);
        }

        if (hiddenCamera != null)
        {
            hiddenCamera.enabled = true;
        }

        if (hiddenEars != null)
        {
            hiddenEars.enabled = true;
        }

        if (health != null && health.IsSpawned && health.IsOwner)
        {
            health.SetSpectating(0);
        }
    }

    private void LateUpdate()
    {
        if (ghost == null || !ghost.gameObject.activeSelf)
        {
            return;
        }

        PlayerHealth target = health.SpectateTarget;
        Vector3 perch;
        Vector3 facing;
        if (target != null)
        {
            Transform rider = target.transform;
            Transform riderMech = rider.Find("Mech");
            Transform riderPilot = riderMech != null ? riderMech.Find("Pilot") : null;
            Transform frame = riderMech != null ? riderMech : rider;
            Vector3 head = riderPilot != null ? riderPilot.position : rider.position + Vector3.up * 1.9f;
            perch = head + frame.right * 0.48f + Vector3.up * 0.12f;
            facing = frame.forward;
        }
        else
        {
            perch = transform.position + Vector3.up * 2.6f;
            facing = transform.forward;
        }

        if ((perch - lastPerch).sqrMagnitude > 9f)
        {
            hopTimer = 0.35f;
        }

        lastPerch = perch;
        bob += Time.deltaTime * 3f;
        Vector3 wanted = perch + Vector3.up * (Mathf.Sin(bob) * 0.06f);
        if (hopTimer > 0f)
        {
            hopTimer -= Time.deltaTime;
            ghost.position = Vector3.Lerp(ghost.position, wanted + Vector3.up * 0.8f, Mathf.Min(1f, Time.deltaTime * 8f));
        }
        else
        {
            ghost.position = wanted;
        }

        Vector3 lookDirection = facing;
        if (health.IsOwner && active)
        {
            lookDirection = Quaternion.Euler(pitch, yaw, 0f) * Vector3.forward;
        }

        ghost.rotation = Quaternion.Slerp(ghost.rotation, Quaternion.LookRotation(lookDirection, Vector3.up), Mathf.Min(1f, Time.deltaTime * 10f));
        if (ghostGaze != null)
        {
            ghostGaze.localRotation = Quaternion.identity;
        }

        if (health.IsOwner && active && phantomCamera != null)
        {
            Quaternion orbit = Quaternion.Euler(pitch, yaw, 0f);
            Vector3 pivot = ghost.position;
            Vector3 back = orbit * new Vector3(0.4f, 0.35f, -OrbitDistance);
            float distance = back.magnitude;
            Vector3 direction = back / distance;
            if (Physics.SphereCast(pivot, 0.25f, direction, out RaycastHit hit, distance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                distance = Mathf.Max(0.6f, hit.distance - 0.1f);
            }

            phantomCamera.transform.SetPositionAndRotation(pivot + direction * distance, orbit);
        }
    }
}
