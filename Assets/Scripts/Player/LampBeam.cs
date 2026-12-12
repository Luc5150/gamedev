using UnityEngine;
using UnityEngine.Rendering;

public class LampBeam : MonoBehaviour
{
    private const float Length = 15f;
    private const int Rings = 7;
    private const int Sides = 18;

    private PlayerGear gear;
    private Light lamp;
    private Light spill;
    private MeshRenderer beam;
    private Material beamMaterial;
    private Mesh beamMesh;

    public static void Attach(GameObject holder, PlayerGear gear, Light lamp, Color color)
    {
        LampBeam beam = holder.AddComponent<LampBeam>();
        beam.gear = gear;
        beam.lamp = lamp;
        beam.Build(color);
    }

    private void Build(Color color)
    {
        HazeKit.AddLamp(lamp);
        GameObject spillHolder = new GameObject("LampSpill");
        spillHolder.transform.SetParent(transform, false);
        spill = spillHolder.AddComponent<Light>();
        spill.type = LightType.Spot;
        spill.color = color;
        spill.range = 9f;
        spill.spotAngle = 110f;
        spill.innerSpotAngle = 45f;
        spill.intensity = 0.55f;
        spill.shadows = LightShadows.None;
        spill.renderingLayerMask = -1;

        GameObject beamHolder = new GameObject("LampShaft");
        beamHolder.transform.SetParent(transform, false);
        beamHolder.transform.localPosition = new Vector3(0f, 0f, 0.15f);
        beamMesh = BuildCone(Mathf.Tan(lamp.spotAngle * 0.36f * Mathf.Deg2Rad));
        beamHolder.AddComponent<MeshFilter>().sharedMesh = beamMesh;
        beam = beamHolder.AddComponent<MeshRenderer>();
        beamMaterial = HazeKit.Make("LampShaft", new Color(color.r * 0.05f, color.g * 0.05f, color.b * 0.05f, 1f), true, false, null);
        beam.sharedMaterial = beamMaterial;
        beam.shadowCastingMode = ShadowCastingMode.Off;
        beam.receiveShadows = false;
        beam.enabled = false;
    }

    private static Mesh BuildCone(float spread)
    {
        Mesh mesh = new Mesh();
        mesh.name = "LampShaft";
        int columns = Sides + 1;
        Vector3[] vertices = new Vector3[Rings * columns];
        Color[] colors = new Color[vertices.Length];
        int[] triangles = new int[(Rings - 1) * Sides * 6];
        for (int k = 0; k < Rings; k++)
        {
            float t = k / (float)(Rings - 1);
            float along = t * Length;
            float radius = 0.08f + spread * along;
            float alpha = Mathf.Min(1f, t * 7f) * Mathf.Pow(1f - t, 1.6f);
            for (int j = 0; j < columns; j++)
            {
                float angle = j / (float)Sides * Mathf.PI * 2f;
                vertices[k * columns + j] = new Vector3(Mathf.Cos(angle) * radius, Mathf.Sin(angle) * radius, along);
                colors[k * columns + j] = new Color(1f, 1f, 1f, alpha);
            }
        }

        int index = 0;
        for (int k = 0; k < Rings - 1; k++)
        {
            for (int j = 0; j < Sides; j++)
            {
                int a = k * columns + j;
                int b = a + 1;
                int c = a + columns;
                int d = c + 1;
                triangles[index++] = a;
                triangles[index++] = c;
                triangles[index++] = b;
                triangles[index++] = b;
                triangles[index++] = c;
                triangles[index++] = d;
            }
        }

        mesh.vertices = vertices;
        mesh.colors = colors;
        mesh.triangles = triangles;
        mesh.RecalculateBounds();
        return mesh;
    }

    private void LateUpdate()
    {
        if (lamp == null)
        {
            return;
        }

        bool on = lamp.enabled;
        spill.enabled = on;
        bool inRun = FacilityGenerator.Instance != null && FacilityGenerator.Instance.HasGenerated;
        bool seen = gear == null || !gear.IsOwner || gear.ThirdPerson;
        beam.enabled = on && inRun && seen;
    }

    private void OnDestroy()
    {
        HazeKit.RemoveLamp(lamp);
        if (beamMaterial != null)
        {
            Destroy(beamMaterial);
        }

        if (beamMesh != null)
        {
            Destroy(beamMesh);
        }
    }
}
