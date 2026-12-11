using UnityEngine;

public class MeltableDoor : ElementTarget
{
    private const int Steps = 10;
    private const int MeltedState = 100;
    private const float SinkTime = 0.8f;

    private static readonly Color ColdColor = new Color(0.45f, 0.2f, 0.08f);
    private static readonly Color HotColor = new Color(1f, 0.6f, 0.15f);

    private GameObject slab;
    private Renderer slabRenderer;
    private Collider slabCollider;
    private Vector3 slabScale;
    private Vector3 slabPosition;

    private float progress;
    private float heatTimer;
    private bool melted;
    private int reportedStep;

    private bool sinking;
    private float sinkAmount;

    public void Configure(GameObject doorSlab)
    {
        slab = doorSlab;
        slabRenderer = slab.GetComponent<Renderer>();
        slabCollider = slab.GetComponent<Collider>();
        slabScale = slab.transform.localScale;
        slabPosition = slab.transform.localPosition;
    }

    public override void ServerApply(Element element, float deltaTime)
    {
        if (melted)
        {
            return;
        }

        if (element == Element.Heat)
        {
            progress += deltaTime;
            heatTimer = 0.2f;
        }
        else if (element == Element.Cold)
        {
            progress = Mathf.Max(0f, progress - deltaTime * 2f);
        }
    }

    public override void ApplyState(int state)
    {
        if (state >= MeltedState)
        {
            sinking = true;
            slabCollider.enabled = false;
            slabRenderer.material.color = HotColor;
            return;
        }

        slabRenderer.material.color = Color.Lerp(ColdColor, HotColor, state / (float)Steps);
    }

    private void Update()
    {
        if (Net.IsServer && !melted)
        {
            ServerTick(Time.deltaTime);
        }

        if (sinking && slab.activeSelf)
        {
            sinkAmount = Mathf.MoveTowards(sinkAmount, 1f, Time.deltaTime / SinkTime);
            float height = slabScale.y * (1f - sinkAmount);
            slab.transform.localScale = new Vector3(slabScale.x * (1f + sinkAmount * 0.15f), Mathf.Max(0.01f, height), slabScale.z);
            slab.transform.localPosition = new Vector3(slabPosition.x, height * 0.5f, slabPosition.z);
            if (sinkAmount >= 1f)
            {
                slab.SetActive(false);
            }
        }
    }

    private void ServerTick(float deltaTime)
    {
        if (heatTimer > 0f)
        {
            heatTimer -= deltaTime;
        }
        else
        {
            progress = Mathf.Max(0f, progress - deltaTime * 0.5f);
        }

        float needed = ToolSettings.MeltSeconds;
        if (progress >= needed)
        {
            melted = true;
            Report(MeltedState);
            return;
        }

        int step = Mathf.FloorToInt(progress / needed * Steps);
        if (step != reportedStep)
        {
            reportedStep = step;
            Report(step);
        }
    }
}
