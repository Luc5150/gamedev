using UnityEngine;

public class ShockSwitch : ElementTarget
{
    private const float NewContactGap = 0.35f;

    private static readonly Color ClosedLamp = new Color(0.9f, 0.15f, 0.1f);
    private static readonly Color OpenLamp = new Color(0.2f, 0.9f, 0.3f);

    private GameObject gate;
    private Renderer gateRenderer;
    private Renderer lampRenderer;
    private Color gateColor;

    private bool open;
    private float lastShockTime = -10f;
    private bool shownOpen;
    private float sparkTimer;

    public void Configure(GameObject powerGate, Renderer lamp)
    {
        gate = powerGate;
        gateRenderer = gate.GetComponent<Renderer>();
        gateColor = gateRenderer.sharedMaterial.color;
        lampRenderer = lamp;
    }

    public override void ServerApply(Element element, float deltaTime)
    {
        if (element != Element.Shock)
        {
            return;
        }

        bool newContact = Time.time - lastShockTime > NewContactGap;
        lastShockTime = Time.time;
        if (newContact)
        {
            open = !open;
            Report(open ? 1 : 0);
        }
    }

    public override void ApplyState(int state)
    {
        shownOpen = state == 1;
        gate.SetActive(!shownOpen);
        lampRenderer.material.color = shownOpen ? OpenLamp : ClosedLamp;
        sparkTimer = 0.4f;
    }

    private void Update()
    {
        if (sparkTimer > 0f)
        {
            sparkTimer -= Time.deltaTime;
            lampRenderer.material.color = Mathf.Repeat(Time.time * 12f, 1f) > 0.5f ? Color.white : (shownOpen ? OpenLamp : ClosedLamp);
            if (sparkTimer <= 0f)
            {
                lampRenderer.material.color = shownOpen ? OpenLamp : ClosedLamp;
            }
        }

        if (!shownOpen && gateRenderer != null)
        {
            float pulse = 0.75f + 0.25f * Mathf.Sin(Time.time * 9f);
            Color color = gateColor * pulse;
            color.a = 1f;
            gateRenderer.material.color = color;
        }
    }
}
