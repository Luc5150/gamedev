using UnityEngine;

public class FlickerLight : MonoBehaviour
{
    private Light lamp;
    private float baseIntensity;
    private float timer;
    private float seed;

    private void Awake()
    {
        lamp = GetComponent<Light>();
        seed = Random.value * 100f;
    }

    private void Update()
    {
        if (lamp == null)
        {
            return;
        }

        if (baseIntensity <= 0f || (lamp.intensity > baseIntensity * 1.05f))
        {
            baseIntensity = lamp.intensity;
        }

        timer -= Time.deltaTime;
        float noise = Mathf.PerlinNoise(seed, Time.time * 3f);
        bool dip = timer < 0f && noise < 0.25f;
        if (timer < -0.25f)
        {
            timer = Random.Range(1.5f, 6f);
        }

        lamp.enabled = !dip;
    }
}
