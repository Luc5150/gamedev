using UnityEngine;

public class ComboLock : ElementTarget
{
    private const int Steps = 5;
    private const int OpenState = 1000;
    private const float BaseWindow = 0.2f;
    private const float RiseTime = 1f;

    private Element first;
    private Element second;
    private GameObject slab;
    private Renderer lampA;
    private Renderer lampB;
    private Vector3 restPosition;
    private Vector3 slabScale;
    private Vector3 slabPosition;

    private readonly float[] lastHit = { -10f, -10f, -10f, -10f };
    private float progress;
    private bool opened;
    private int reportedState;

    private bool rising;
    private float riseAmount;
    private int shownStep;

    public void Configure(Element firstElement, Element secondElement, GameObject doorSlab, Renderer firstLamp, Renderer secondLamp)
    {
        first = firstElement;
        second = secondElement;
        slab = doorSlab;
        lampA = firstLamp;
        lampB = secondLamp;
        restPosition = transform.localPosition;
        slabScale = slab.transform.localScale;
        slabPosition = slab.transform.localPosition;
    }

    public override void ServerApply(Element element, float deltaTime)
    {
        if (!opened && element != Element.None)
        {
            lastHit[(int)element] = Time.time;
        }
    }

    public override void ApplyState(int state)
    {
        if (state >= OpenState)
        {
            rising = true;
            foreach (Collider part in GetComponentsInChildren<Collider>())
            {
                part.enabled = false;
            }

            SetLamp(lampA, first, true);
            SetLamp(lampB, second, true);
            return;
        }

        SetLamp(lampA, first, (state & 1) != 0);
        SetLamp(lampB, second, (state & 2) != 0);
        shownStep = state >> 2;
    }

    private void Update()
    {
        if (Net.IsServer && !opened)
        {
            ServerTick(Time.deltaTime);
        }

        if (rising)
        {
            riseAmount = Mathf.MoveTowards(riseAmount, 1f, Time.deltaTime / RiseTime);
            transform.localPosition = restPosition;
            float height = slabScale.y * (1f - riseAmount);
            slab.transform.localScale = new Vector3(slabScale.x, Mathf.Max(0.01f, height), slabScale.z);
            slab.transform.localPosition = new Vector3(slabPosition.x, height * 0.5f, slabPosition.z);
            bool lampsVisible = height > lampA.transform.localPosition.y + lampA.transform.localScale.y * 0.5f + 0.02f;
            lampA.gameObject.SetActive(lampsVisible);
            lampB.gameObject.SetActive(lampsVisible);
            if (riseAmount >= 1f)
            {
                rising = false;
                gameObject.SetActive(false);
            }

            return;
        }

        float shake = shownStep > 0 ? Mathf.Sin(Time.time * 40f) * 0.015f * shownStep : 0f;
        transform.localPosition = restPosition + new Vector3(shake, shownStep * 0.04f, 0f);
    }

    private void ServerTick(float deltaTime)
    {
        float window = BaseWindow + ToolSettings.ComboWindow;
        bool firstOn = Time.time - lastHit[(int)first] <= window;
        bool secondOn = Time.time - lastHit[(int)second] <= window;

        if (firstOn && secondOn)
        {
            progress += deltaTime;
        }
        else
        {
            progress = Mathf.Max(0f, progress - deltaTime);
        }

        float needed = ToolSettings.ComboSeconds;
        if (progress >= needed)
        {
            opened = true;
            Report(OpenState);
            return;
        }

        int step = Mathf.Clamp(Mathf.FloorToInt(progress / needed * Steps), 0, Steps - 1);
        int state = (step << 2) | (firstOn ? 1 : 0) | (secondOn ? 2 : 0);
        if (state != reportedState)
        {
            reportedState = state;
            Report(state);
        }
    }

    private static void SetLamp(Renderer lamp, Element element, bool lit)
    {
        Color color = Elements.ColorOf(element);
        Color dim = color * 0.35f;
        dim.a = 1f;
        lamp.material.color = lit ? color : dim;
    }
}
