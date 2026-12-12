using UnityEngine;

public class FlickerLight : MonoBehaviour
{
    private Light lamp;
    private Renderer tube;
    private Material litTube;
    private Material deadTube;
    private float calmTimer;
    private float stutterTimer;
    private float blinkTimer;
    private bool lit = true;

    public void SetTube(Renderer renderer, Material on, Material off)
    {
        tube = renderer;
        litTube = on;
        deadTube = off;
    }

    private void Awake()
    {
        lamp = GetComponent<Light>();
        calmTimer = Random.Range(1f, 7f);
    }

    private void Update()
    {
        if (lamp == null)
        {
            return;
        }

        float deltaTime = Time.deltaTime;
        if (stutterTimer > 0f)
        {
            stutterTimer -= deltaTime;
            blinkTimer -= deltaTime;
            if (blinkTimer <= 0f)
            {
                blinkTimer = Random.Range(0.03f, 0.11f);
                SetLit(!lit);
            }

            if (stutterTimer <= 0f)
            {
                SetLit(Random.value > 0.25f);
                calmTimer = lit ? Random.Range(2f, 9f) : Random.Range(0.6f, 2.2f);
            }

            return;
        }

        calmTimer -= deltaTime;
        if (calmTimer > 0f)
        {
            return;
        }

        if (!lit)
        {
            stutterTimer = Random.Range(0.15f, 0.4f);
            return;
        }

        stutterTimer = Random.Range(0.2f, 0.8f);
    }

    private void SetLit(bool value)
    {
        lit = value;
        lamp.enabled = value;
        if (tube != null && litTube != null && deadTube != null)
        {
            tube.sharedMaterial = value ? litTube : deadTube;
        }
    }
}
