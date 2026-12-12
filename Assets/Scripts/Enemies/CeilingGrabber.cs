using Unity.Netcode;
using UnityEngine;

public class CeilingGrabber : NetworkBehaviour
{
    private const byte Idle = 0;
    private const byte Grabbing = 1;
    private const byte Hiding = 2;

    [SerializeField] private float reach = 3.6f;
    [SerializeField] private float holdTime = 7f;
    [SerializeField] private float drop = 2.8f;

    private readonly NetworkVariable<byte> state = new NetworkVariable<byte>(Idle);
    private readonly NetworkVariable<ulong> victimId = new NetworkVariable<ulong>(ulong.MaxValue);
    private readonly NetworkVariable<bool> snatcher = new NetworkVariable<bool>(false);
    private Transform tentacle;
    private Renderer[] eyes;
    private Material eyeOn;
    private Material eyeOff;
    private float timer;
    private float tickTimer;
    private float cooldown = 10f;
    private float dripTimer;
    private float tentacleLength = 1.2f;

    public bool IsSnatcher => snatcher.Value;

    public void ServerScare()
    {
        if (!IsServer)
        {
            return;
        }

        if (state.Value == Grabbing)
        {
            PlayerCarry carry = Net.FindSpawned<PlayerCarry>(victimId.Value);
            if (carry != null && carry.TetherKind == PlayerCarry.TetherGrabber)
            {
                carry.ServerRelease(Vector3.down * 2f, true);
            }

            victimId.Value = ulong.MaxValue;
        }

        state.Value = Hiding;
        timer = 12f;
        cooldown = 20f;
        HideRpc();
    }

    public void ServerMakeSnatcher()
    {
        snatcher.Value = true;
        holdTime = 3.2f;
    }

    public override void OnNetworkSpawn()
    {
        if (snatcher.Value)
        {
            holdTime = 3.2f;
        }

        BuildVisual();
    }

    private void BuildVisual()
    {
        Material flesh = RuntimeMaterials.Lit(new Color(0.2f, 0.12f, 0.16f), "Grabber_Flesh");
        eyeOn = RuntimeMaterials.Glow(new Color(0.6f, 1f, 0.4f), "Grabber_EyeOn", 2.5f);
        eyeOff = RuntimeMaterials.Lit(new Color(0.15f, 0.2f, 0.12f), "Grabber_EyeOff");
        GameObject blob = Prims.Ball(transform, "Blob", new Vector3(0f, -0.35f, 0f), new Vector3(1.8f, 0.9f, 1.8f), flesh);
        blob.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        eyes = new Renderer[2];
        for (int i = 0; i < 2; i++)
        {
            eyes[i] = Prims.Ball(transform, "Eye", new Vector3(i == 0 ? -0.3f : 0.3f, -0.72f, 0.45f), Vector3.one * 0.16f, eyeOff).GetComponent<Renderer>();
        }

        GameObject pivot = new GameObject("TentaclePivot");
        pivot.transform.SetParent(transform, false);
        pivot.transform.localPosition = new Vector3(0f, -0.6f, 0f);
        Prims.Box(pivot.transform, "Tentacle", new Vector3(0f, -0.5f, 0f), new Vector3(0.22f, 1f, 0.22f), flesh);
        tentacle = pivot.transform;
        tentacle.localScale = new Vector3(1f, tentacleLength, 1f);
        Prims.SetLayers(transform, FacilityGenerator.CaveLightLayer);
    }

    private void Update()
    {
        UpdateVisual();
        if (!IsServer || !IsSpawned)
        {
            return;
        }

        float deltaTime = Time.deltaTime;
        timer -= deltaTime;
        cooldown -= deltaTime;
        switch (state.Value)
        {
            case Grabbing:
                PlayerCarry carry = Net.FindSpawned<PlayerCarry>(victimId.Value);
                if (carry == null || carry.TetherKind != PlayerCarry.TetherGrabber)
                {
                    Finish(12f);
                    break;
                }

                tickTimer -= deltaTime;
                if (tickTimer <= 0f)
                {
                    tickTimer = 2.5f;
                    PlayerHealth health = carry.GetComponent<PlayerHealth>();
                    if (health != null)
                    {
                        health.TakeHit(1);
                    }
                }

                if (timer <= 0f)
                {
                    Vector3 fling = snatcher.Value ? -transform.up * 6f + Vector3.up * 3f : Vector3.down * 3f + Random.insideUnitSphere * 2f;
                    carry.ServerRelease(fling, true);
                    Finish(snatcher.Value ? 30f : 25f);
                }

                break;
            case Hiding:
                if (timer <= 0f)
                {
                    state.Value = Idle;
                }

                break;
            default:
                if (cooldown > 0f)
                {
                    break;
                }

                if (snatcher.Value)
                {
                    ScanTrain();
                }
                else
                {
                    Scan();
                }

                break;
        }
    }

    private void Finish(float wait)
    {
        state.Value = Idle;
        victimId.Value = ulong.MaxValue;
        cooldown = wait;
    }

    private void Scan()
    {
        foreach (PlayerMotor player in PlayerMotor.All)
        {
            if (!Stealth.Visible(player))
            {
                continue;
            }

            Vector3 offset = player.transform.position - transform.position;
            float below = -offset.y;
            offset.y = 0f;
            float flat = offset.magnitude;
            PlayerGear gear = player.Gear;
            bool lookingUp = gear != null && gear.LookPitch < -28f;
            if (lookingUp && flat < 12f && below > 0f)
            {
                Vector3 toMe = transform.position - (player.transform.position + Vector3.up * 1.7f);
                Vector3 facing = player.transform.forward;
                toMe.y = 0f;
                if (toMe.sqrMagnitude < 4f || Vector3.Angle(facing, toMe) < 50f)
                {
                    state.Value = Hiding;
                    timer = 5f;
                    HideRpc();
                    return;
                }
            }

            if (flat > reach || below < 1.5f || below > 9f || lookingUp)
            {
                continue;
            }

            PlayerCarry carry = player.GetComponent<PlayerCarry>();
            if (carry == null || carry.IsTethered)
            {
                continue;
            }

            carry.ServerTether(NetworkObject, new Vector3(0f, -drop, 0f), PlayerCarry.TetherGrabber);
            victimId.Value = carry.NetworkObjectId;
            state.Value = Grabbing;
            timer = holdTime;
            tickTimer = 1.5f;
            GrabRpc();
            return;
        }
    }

    private void ScanTrain()
    {
        TeamTrain train = TeamTrain.Current;
        if (train == null || !train.Running)
        {
            return;
        }

        foreach (PlayerMotor player in PlayerMotor.All)
        {
            if (player == null || !Stealth.Visible(player) || !train.IsAboard(player.transform.position))
            {
                continue;
            }

            Vector3 offset = player.transform.position + Vector3.up * 1.2f - transform.position;
            if (offset.magnitude > reach + 1.5f)
            {
                continue;
            }

            Vector3 toMe = -offset;
            toMe.y = 0f;
            if (toMe.sqrMagnitude > 0.01f && Vector3.Angle(player.transform.forward, toMe) < 100f)
            {
                continue;
            }

            PlayerCarry carry = player.GetComponent<PlayerCarry>();
            if (carry == null || carry.IsTethered)
            {
                continue;
            }

            carry.ServerTether(NetworkObject, new Vector3(0f, -1.6f, -0.2f), PlayerCarry.TetherGrabber);
            victimId.Value = carry.NetworkObjectId;
            state.Value = Grabbing;
            timer = holdTime;
            tickTimer = 99f;
            GrabRpc();
            return;
        }
    }

    private void UpdateVisual()
    {
        if (tentacle == null)
        {
            return;
        }

        float wanted = snatcher.Value ? 0.3f : 1.2f + Mathf.Sin(Time.time * 1.7f) * 0.15f;
        if (state.Value == Grabbing)
        {
            wanted = drop - 0.3f;
            PlayerCarry victim = Net.FindSpawned<PlayerCarry>(victimId.Value);
            if (victim != null)
            {
                wanted = snatcher.Value ? 1.4f : Mathf.Clamp(transform.position.y - victim.transform.position.y - 1.6f, 0.4f, 9f);
            }
        }
        else if (state.Value == Hiding)
        {
            wanted = 0.15f;
        }

        tentacleLength = Mathf.MoveTowards(tentacleLength, wanted, Time.deltaTime * 6f);
        tentacle.localScale = new Vector3(1f, tentacleLength, 1f);
        tentacle.localRotation = Quaternion.Euler(Mathf.Sin(Time.time * 2.1f) * 8f, 0f, Mathf.Cos(Time.time * 1.6f) * 8f);

        PlayerNetwork local = PlayerNetwork.Local;
        float distance = local != null ? Vector3.Distance(local.transform.position, transform.position) : 99f;
        bool lit = state.Value == Grabbing || (state.Value == Idle && distance < 10f);
        foreach (Renderer eye in eyes)
        {
            Material material = lit ? eyeOn : eyeOff;
            if (eye.sharedMaterial != material)
            {
                eye.sharedMaterial = material;
            }
        }

        dripTimer -= Time.deltaTime;
        if (dripTimer <= 0f)
        {
            dripTimer = Random.Range(1.5f, 3.5f);
            if (distance < 18f && state.Value != Hiding)
            {
                SynthSounds.PlayMonsterAt("drip", transform.position + Vector3.down * 2f, 0.6f, Random.Range(0.8f, 1.2f), 16f);
            }
        }
    }

    [Rpc(SendTo.Everyone)]
    private void GrabRpc()
    {
        SynthSounds.PlayMonsterAt("whoosh", transform.position + Vector3.down * 2f, 1f, 0.7f, 30f);
        SynthSounds.PlayMonsterAt("growl", transform.position, 0.8f, 1.5f, 30f);
    }

    [Rpc(SendTo.Everyone)]
    private void HideRpc()
    {
        SynthSounds.PlayMonsterAt("chitter", transform.position, 0.6f, 0.6f, 20f);
    }
}
