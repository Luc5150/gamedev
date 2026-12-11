using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

public class LaserTrap : MonoBehaviour
{
    public const float Period = 7f;

    private static readonly List<LaserTrap> all = new List<LaserTrap>();

    public static IReadOnlyList<LaserTrap> All => all;
    public int Index { get; private set; }
    public float HalfWidth { get; private set; }
    public float BeamHeight { get; private set; }

    private float top;
    private float low;
    private float offset;
    private Transform beam;
    private Light beamLight;
    private AudioSource hum;

    public static LaserTrap Create(int index, Vector3 floorPoint, Vector3 along, float width, float headroom, Transform parent)
    {
        GameObject root = new GameObject("LaserTrap_" + index);
        root.transform.SetParent(parent, false);
        along.y = 0f;
        root.transform.SetPositionAndRotation(floorPoint, Quaternion.LookRotation(along.sqrMagnitude > 0.001f ? along.normalized : Vector3.forward));
        LaserTrap trap = root.AddComponent<LaserTrap>();
        trap.Index = index;
        trap.offset = index * 2.3f;
        float postHeight = Mathf.Clamp(headroom - 0.4f, 3.2f, 4f);
        trap.top = postHeight - 0.3f;
        trap.low = 1.25f;
        trap.HalfWidth = width * 0.5f - 0.35f;
        Material frame = RuntimeMaterials.Lit(new Color(0.22f, 0.22f, 0.25f), "Hazard_LaserFrame");
        Material red = RuntimeMaterials.Glow(new Color(1f, 0.1f, 0.08f), "Hazard_LaserBeam", 6f);
        Material stripe = RuntimeMaterials.Lit(new Color(0.95f, 0.75f, 0.15f), "Hazard_LaserStripe");
        foreach (float side in new[] { -1f, 1f })
        {
            float x = side * (trap.HalfWidth + 0.15f);
            Prims.Box(root.transform, "Post", new Vector3(x, postHeight * 0.5f, 0f), new Vector3(0.3f, postHeight, 0.3f), frame, true);
            Prims.Box(root.transform, "Stripe", new Vector3(x, 0.4f, -0.17f), new Vector3(0.3f, 0.2f, 0.02f), stripe);
        }

        trap.beam = Prims.Box(root.transform, "Beam", new Vector3(0f, trap.top, 0f), new Vector3(trap.HalfWidth * 2f, 0.05f, 0.05f), red).transform;
        trap.beamLight = Prims.PointLight(trap.beam, Vector3.zero, new Color(1f, 0.15f, 0.1f), 5f, 1.6f);
        trap.hum = SynthSounds.Loop(root, "hum", 14f);
        all.Add(trap);
        return trap;
    }

    private void OnDestroy()
    {
        all.Remove(this);
    }

    public static float Clock()
    {
        NetworkManager manager = NetworkManager.Singleton;
        return manager != null && manager.IsListening ? manager.ServerTime.TimeAsFloat : Time.time;
    }

    public float HeightAt(float time)
    {
        float t = Mathf.Repeat(time + offset, Period);
        if (t < 3f)
        {
            return top;
        }

        if (t < 4f)
        {
            return Mathf.Lerp(top, low, Mathf.SmoothStep(0f, 1f, t - 3f));
        }

        if (t < 5.5f)
        {
            return low + Mathf.Sin((t - 4f) * 6f) * 0.25f;
        }

        if (t < 6.5f)
        {
            return Mathf.Lerp(low, top, Mathf.SmoothStep(0f, 1f, t - 5.5f));
        }

        return top;
    }

    public bool Dangerous => BeamHeight < top - 0.4f;

    private void Update()
    {
        BeamHeight = HeightAt(Clock());
        beam.localPosition = new Vector3(0f, BeamHeight, 0f);
        bool danger = Dangerous;
        beamLight.intensity = danger ? 2.4f : 1.2f;
        if (hum != null)
        {
            hum.pitch = danger ? 1.4f : 0.9f;
            hum.volume = danger ? 0.5f : 0.25f;
        }
    }

    public bool Slices(Vector3 feet)
    {
        Vector3 local = transform.InverseTransformPoint(feet);
        if (Mathf.Abs(local.z) > 0.4f || Mathf.Abs(local.x) > HalfWidth + 0.2f)
        {
            return false;
        }

        float relative = BeamHeight - local.y;
        return relative > 0.5f && relative < 2.5f;
    }
}
