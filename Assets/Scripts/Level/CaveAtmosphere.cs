using System.Collections.Generic;
using UnityEngine;

public class CaveAtmosphere : MonoBehaviour
{
    public const float Haze = 0.1f;
    public const float ViewLimit = 75f;
    private const int DustCount = 650;
    private const float BoxHalf = 13f;
    private const float BoxHalfHeight = 6f;
    private const float LightRefresh = 0.5f;
    private static readonly Color DustColor = new Color(1f, 0.94f, 0.82f, 1f);

    private FacilityGenerator generator;
    private ParticleSystem dust;
    private ParticleSystem.Particle[] particles;
    private Material dustMaterial;
    private readonly List<Light> nearLights = new List<Light>();
    private float lightTimer;
    private float density = Haze;
    private readonly Dictionary<Camera, CameraState> touchedCameras = new Dictionary<Camera, CameraState>();
    private bool freeView;
    private Color savedAmbient;

    private struct CameraState
    {
        public float Far;
        public CameraClearFlags Clear;
        public Color Background;
    }

    public static float TargetDensity(float brightness)
    {
        float thin = Mathf.Lerp(1f, Mathf.Clamp(brightness, 0.5f, 2f), 0.3f);
        return Haze / thin;
    }

    public static Color FogColor(Color baseColor, float brightness)
    {
        Color color = baseColor * Mathf.Clamp(brightness, 0.5f, 1.5f);
        color.a = 1f;
        return color;
    }

    public static CaveAtmosphere Create(Transform parent, FacilityGenerator owner)
    {
        GameObject holder = new GameObject("CaveAtmosphere");
        holder.transform.SetParent(parent, false);
        CaveAtmosphere atmosphere = holder.AddComponent<CaveAtmosphere>();
        atmosphere.generator = owner;
        atmosphere.BuildDust();
        return atmosphere;
    }

    private void BuildDust()
    {
        GameObject holder = new GameObject("MoonDust");
        holder.transform.SetParent(transform, false);
        dust = holder.AddComponent<ParticleSystem>();
        dust.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        ParticleSystem.MainModule main = dust.main;
        main.loop = true;
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startLifetime = new ParticleSystem.MinMaxCurve(40f, 80f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.02f, 0.12f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.025f, 0.065f);
        main.startColor = new Color(1f, 1f, 1f, 0.02f);
        main.maxParticles = DustCount + 50;
        main.gravityModifier = 0f;
        ParticleSystem.EmissionModule emission = dust.emission;
        emission.rateOverTime = 12f;
        ParticleSystem.ShapeModule shape = dust.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(BoxHalf * 2f, BoxHalfHeight * 2f, BoxHalf * 2f);
        ParticleSystem.NoiseModule noise = dust.noise;
        noise.enabled = true;
        noise.strength = 0.12f;
        noise.frequency = 0.2f;
        noise.scrollSpeed = 0.08f;
        noise.quality = ParticleSystemNoiseQuality.Low;
        ParticleSystemRenderer renderer = holder.GetComponent<ParticleSystemRenderer>();
        dustMaterial = HazeKit.Make("MoonDust", DustColor, true, false, HazeKit.SoftDot());
        renderer.sharedMaterial = dustMaterial;
        renderer.renderMode = ParticleSystemRenderMode.Billboard;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        renderer.maxParticleSize = 0.05f;
        particles = new ParticleSystem.Particle[DustCount + 50];
        Camera view = Camera.main;
        if (view != null)
        {
            holder.transform.position = view.transform.position;
        }

        dust.Play();
        dust.Emit(DustCount);
    }

    private void LateUpdate()
    {
        if (generator == null || !generator.HasGenerated)
        {
            ReleaseCameras();
            return;
        }

        if (UpdateFreeView())
        {
            return;
        }

        float brightness = DevSettings.CaveBrightness;
        float target = TargetDensity(brightness);
        density = Mathf.MoveTowards(density, target, Time.deltaTime * 0.08f);
        float drift = 1f + 0.1f * Mathf.Sin(Time.time * 0.11f) + 0.08f * (Mathf.PerlinNoise(Time.time * 0.05f, 3.7f) - 0.5f);
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogDensity = density * drift;

        Camera view = Camera.main;
        HoldCamera(view);
        if (PlayerGear.Local != null)
        {
            HoldCamera(PlayerGear.Local.ActiveCamera);
        }

        if (dust == null || view == null)
        {
            return;
        }

        Vector3 center = view.transform.position;
        dust.transform.position = center;
        lightTimer -= Time.deltaTime;
        if (lightTimer <= 0f)
        {
            lightTimer = LightRefresh;
            RefreshNearLights(center);
        }

        IReadOnlyList<Light> lamps = HazeKit.Lamps;
        int count = dust.GetParticles(particles);
        for (int i = 0; i < count; i++)
        {
            Vector3 position = particles[i].position;
            Vector3 offset = position - center;
            if (offset.x > BoxHalf) position.x -= BoxHalf * 2f;
            else if (offset.x < -BoxHalf) position.x += BoxHalf * 2f;
            if (offset.z > BoxHalf) position.z -= BoxHalf * 2f;
            else if (offset.z < -BoxHalf) position.z += BoxHalf * 2f;
            if (offset.y > BoxHalfHeight) position.y -= BoxHalfHeight * 2f;
            else if (offset.y < -BoxHalfHeight) position.y += BoxHalfHeight * 2f;
            particles[i].position = position;

            float light = 0f;
            for (int l = 0; l < lamps.Count; l++)
            {
                light += HazeKit.SpotLight(lamps[l], position) * 0.07f;
            }

            for (int l = 0; l < nearLights.Count; l++)
            {
                light += HazeKit.SpotLight(nearLights[l], position) * 0.12f;
            }

            float alpha = Mathf.Clamp(0.012f + light, 0f, 0.8f);
            Color tint = DustColor;
            tint.a = alpha;
            particles[i].startColor = tint;
        }

        dust.SetParticles(particles, count);
    }

    private void RefreshNearLights(Vector3 center)
    {
        nearLights.Clear();
        IReadOnlyList<Light> lights = generator.CaveLights;
        for (int i = 0; i < lights.Count; i++)
        {
            Light light = lights[i];
            if (light != null && (light.transform.position - center).sqrMagnitude < (light.range + BoxHalf) * (light.range + BoxHalf))
            {
                nearLights.Add(light);
            }
        }
    }

    private bool UpdateFreeView()
    {
        PlayerNetwork local = PlayerNetwork.Local;
        PlayerHealth health = local != null ? local.GetComponent<PlayerHealth>() : null;
        bool free = health != null && health.IsGhost;
        if (free)
        {
            if (!freeView)
            {
                freeView = true;
                savedAmbient = RenderSettings.ambientLight;
            }

            RenderSettings.fog = false;
            RenderSettings.ambientLight = new Color(0.55f, 0.55f, 0.6f);
            OpenCamera(Camera.main);
            if (PlayerGear.Local != null)
            {
                OpenCamera(PlayerGear.Local.ActiveCamera);
            }

            if (dust != null)
            {
                dust.transform.position = Vector3.down * 5000f;
            }

            return true;
        }

        if (freeView)
        {
            freeView = false;
            RenderSettings.ambientLight = savedAmbient;
        }

        return false;
    }

    private void OpenCamera(Camera view)
    {
        if (view == null)
        {
            return;
        }

        if (!touchedCameras.ContainsKey(view))
        {
            touchedCameras[view] = new CameraState { Far = view.farClipPlane, Clear = view.clearFlags, Background = view.backgroundColor };
        }

        view.farClipPlane = Mathf.Max(touchedCameras[view].Far, 3000f);
        view.clearFlags = CameraClearFlags.SolidColor;
        view.backgroundColor = new Color(0.12f, 0.13f, 0.16f);
    }

    private void HoldCamera(Camera view)
    {
        if (view == null)
        {
            return;
        }

        if (!touchedCameras.ContainsKey(view))
        {
            touchedCameras[view] = new CameraState { Far = view.farClipPlane, Clear = view.clearFlags, Background = view.backgroundColor };
        }

        view.farClipPlane = Mathf.Min(touchedCameras[view].Far, ViewLimit);
        view.clearFlags = CameraClearFlags.SolidColor;
        view.backgroundColor = RenderSettings.fogColor;
    }

    private void ReleaseCameras()
    {
        freeView = false;

        foreach (KeyValuePair<Camera, CameraState> pair in touchedCameras)
        {
            if (pair.Key != null)
            {
                pair.Key.farClipPlane = pair.Value.Far;
                pair.Key.clearFlags = pair.Value.Clear;
                pair.Key.backgroundColor = pair.Value.Background;
            }
        }

        touchedCameras.Clear();
    }

    private void OnDisable()
    {
        ReleaseCameras();
    }

    private void OnDestroy()
    {
        ReleaseCameras();
        if (dustMaterial != null)
        {
            Destroy(dustMaterial);
        }
    }
}
