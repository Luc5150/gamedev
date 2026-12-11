using UnityEngine;

public class FreezableWater : ElementTarget
{
    private const float SprayHeight = 2.5f;
    private const float WarningSeconds = 3f;

    private Renderer waterRenderer;
    private GameObject ice;
    private Renderer iceRenderer;
    private Color iceColor;
    private float half;
    private float islandHalf;

    private float freezeProgress;
    private float coldTimer;
    private bool frozen;
    private bool warned;
    private float thawTimer;

    private bool shownFrozen;
    private bool shownCracking;

    public void Configure(Renderer water, GameObject iceObject, float waterHalf, float island)
    {
        waterRenderer = water;
        ice = iceObject;
        iceRenderer = ice.GetComponent<Renderer>();
        iceColor = iceRenderer.sharedMaterial.color;
        half = waterHalf;
        islandHalf = island;
    }

    public override bool Contains(Vector3 point)
    {
        Vector3 local = transform.InverseTransformPoint(point);
        return InWater(local) && local.y > -0.3f && local.y < 0.8f;
    }

    public override void ServerApply(Element element, float deltaTime)
    {
        if (element == Element.Cold)
        {
            if (frozen)
            {
                thawTimer = ToolSettings.IceSeconds;
                if (warned)
                {
                    warned = false;
                    Report(1);
                }
            }
            else
            {
                freezeProgress += deltaTime;
                coldTimer = 0.2f;
            }
        }
        else if (element == Element.Heat && frozen)
        {
            Thaw();
        }
    }

    public override void ApplyState(int state)
    {
        shownFrozen = state > 0;
        shownCracking = state == 2;
        waterRenderer.enabled = !shownFrozen;
        ice.SetActive(shownFrozen);
        if (!shownCracking)
        {
            iceRenderer.material.color = iceColor;
        }
    }

    private void Update()
    {
        if (Net.IsServer)
        {
            ServerTick(Time.deltaTime);
        }

        if (shownCracking)
        {
            float flicker = Mathf.PingPong(Time.time * 4f, 1f);
            iceRenderer.material.color = Color.Lerp(iceColor, new Color(0.3f, 0.55f, 0.95f), flicker);
        }

        if (!shownFrozen)
        {
            PushLocalPlayerOut();
        }
    }

    private void ServerTick(float deltaTime)
    {
        if (!frozen)
        {
            if (coldTimer > 0f)
            {
                coldTimer -= deltaTime;
            }
            else
            {
                freezeProgress = Mathf.Max(0f, freezeProgress - deltaTime);
            }

            if (freezeProgress >= ToolSettings.FreezeSeconds)
            {
                frozen = true;
                warned = false;
                thawTimer = ToolSettings.IceSeconds;
                Report(1);
            }

            return;
        }

        thawTimer -= deltaTime;
        if (!warned && thawTimer <= WarningSeconds)
        {
            warned = true;
            Report(2);
        }

        if (thawTimer <= 0f)
        {
            Thaw();
        }
    }

    private void Thaw()
    {
        frozen = false;
        warned = false;
        freezeProgress = 0f;
        Report(0);
    }

    private bool InWater(Vector3 local)
    {
        bool insidePool = Mathf.Abs(local.x) < half && Mathf.Abs(local.z) < half;
        bool onIsland = Mathf.Abs(local.x) < islandHalf && Mathf.Abs(local.z) < islandHalf;
        return insidePool && !onIsland;
    }

    private void PushLocalPlayerOut()
    {
        PlayerNetwork local = PlayerNetwork.Local;
        if (local == null || local.Motor == null)
        {
            return;
        }

        PlayerMotor motor = local.Motor;
        if (motor.IsGhost || motor.IsDown || motor.IsBeingPulled)
        {
            return;
        }

        Vector3 feet = transform.InverseTransformPoint(motor.transform.position);
        if (!InWater(feet) || feet.y > SprayHeight || feet.y < -1f)
        {
            return;
        }

        Vector3 shore = PickShore(feet);
        motor.PullTowards(transform.TransformPoint(shore), 14f, 0.6f);
    }

    private Vector3 PickShore(Vector3 feet)
    {
        Vector3[] sides = { Vector3.right, Vector3.left, Vector3.forward, Vector3.back };
        float[] distances = new float[4];
        for (int i = 0; i < 4; i++)
        {
            distances[i] = half - Vector3.Dot(feet, sides[i]);
        }

        System.Array.Sort(distances, sides);
        foreach (Vector3 side in sides)
        {
            Vector3 shore = ShorePoint(feet, side);
            Vector3 from = transform.TransformPoint(new Vector3(feet.x, 1f, feet.z));
            Vector3 to = transform.TransformPoint(new Vector3(shore.x, 1f, shore.z));
            if (!Physics.Linecast(from, to, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                return shore;
            }
        }

        return ShorePoint(feet, Vector3.forward);
    }

    private Vector3 ShorePoint(Vector3 feet, Vector3 side)
    {
        Vector3 shore = new Vector3(feet.x, 0.6f, feet.z);
        if (side.x != 0f)
        {
            shore.x = side.x * (half + 1.2f);
        }
        else
        {
            shore.z = side.z * (half + 1.2f);
        }

        return shore;
    }
}
