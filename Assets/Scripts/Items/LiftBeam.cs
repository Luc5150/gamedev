using UnityEngine;
using UnityEngine.InputSystem;

public class LiftBeam : MonoBehaviour
{
    public const float MaxWeight = 8f;
    private const float Range = 14f;
    private const float HoldDistance = 2.6f;
    private const float SendInterval = 0.1f;

    private PlayerCarry carry;
    private PlayerHealth health;
    private InputAction beamAction;
    private LootItem target;
    private float sendTimer;
    private LineRenderer line;
    private string prompt;
    private float promptTimer;
    private GUIStyle style;

    private void Awake()
    {
        carry = GetComponent<PlayerCarry>();
        health = GetComponent<PlayerHealth>();
        beamAction = new InputAction("LiftBeam", InputActionType.Button, "<Keyboard>/b");
        beamAction.AddBinding("<Gamepad>/leftShoulder");
    }

    private void OnEnable()
    {
        beamAction.Enable();
    }

    private void OnDisable()
    {
        beamAction.Disable();
        target = null;
        if (line != null)
        {
            line.enabled = false;
        }
    }

    private void OnDestroy()
    {
        beamAction.Dispose();
    }

    private Transform View
    {
        get
        {
            Transform root = transform.Find("CameraRoot");
            return root != null ? root : transform;
        }
    }

    private void Update()
    {
        if (health == null || !health.IsSpawned || !health.IsOwner || ItemNet.Instance == null)
        {
            return;
        }

        if (promptTimer > 0f)
        {
            promptTimer -= Time.deltaTime;
        }

        bool focused = Cursor.lockState == CursorLockMode.Locked;
        bool holding = focused && beamAction.IsPressed() && !health.IsDown && (carry == null || carry.CanAct);
        Transform view = View;
        if (!holding)
        {
            target = null;
            ShowLine(false, Vector3.zero, Vector3.zero);
            return;
        }

        if (target == null || target.IsHeld || target.Stowed)
        {
            target = FindTarget(view);
            if (target == null)
            {
                ShowLine(false, Vector3.zero, Vector3.zero);
                return;
            }
        }

        Vector3 hold = view.position + view.forward * HoldDistance;
        if (Vector3.Distance(target.transform.position, view.position) > Range + 3f)
        {
            target = null;
            return;
        }

        sendTimer -= Time.deltaTime;
        if (sendTimer <= 0f)
        {
            sendTimer = SendInterval;
            ItemNet.Instance.BeamRpc(target.Id, hold);
        }

        ShowLine(true, view.position + view.right * 0.35f - view.up * 0.3f, target.transform.position);
    }

    private LootItem FindTarget(Transform view)
    {
        LootItem best = null;
        float bestScore = 0.96f;
        foreach (LootItem item in ItemNet.Instance.Items)
        {
            if (item == null || item.IsHeld || item.Stowed)
            {
                continue;
            }

            Vector3 offset = item.transform.position - view.position;
            float distance = offset.magnitude;
            if (distance > Range || distance < 0.3f)
            {
                continue;
            }

            float aim = Vector3.Dot(view.forward, offset / distance);
            if (aim > bestScore)
            {
                if (item.Def.Weight > MaxWeight)
                {
                    prompt = ItemCatalog.Describe(item.Kind, item.Id) + " is too heavy for the lift beam. Carry it!";
                    promptTimer = 1.5f;
                    continue;
                }

                if (Physics.Linecast(view.position, item.transform.position, out RaycastHit hit, ~0, QueryTriggerInteraction.Ignore) && hit.collider.GetComponentInParent<LootItem>() != item && !hit.collider.transform.IsChildOf(transform))
                {
                    continue;
                }

                bestScore = aim;
                best = item;
            }
        }

        return best;
    }

    private void ShowLine(bool show, Vector3 from, Vector3 to)
    {
        if (!show)
        {
            if (line != null)
            {
                line.enabled = false;
            }

            return;
        }

        if (line == null)
        {
            GameObject holder = new GameObject("LiftBeamLine");
            holder.transform.SetParent(transform, false);
            line = holder.AddComponent<LineRenderer>();
            line.positionCount = 2;
            line.useWorldSpace = true;
            line.startWidth = 0.05f;
            line.endWidth = 0.18f;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.sharedMaterial = RuntimeMaterials.Ghost(new Color(0.55f, 1f, 0.85f), "LiftBeamGlow", 0.5f);
        }

        line.enabled = true;
        line.SetPosition(0, from);
        line.SetPosition(1, to);
    }

    private void OnGUI()
    {
        if (promptTimer <= 0f || string.IsNullOrEmpty(prompt))
        {
            return;
        }

        style ??= new GUIStyle(GUI.skin.label) { fontSize = 16, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
        style.normal.textColor = new Color(0.7f, 1f, 0.9f);
        GUI.Label(new Rect(0f, Screen.height * 0.62f, Screen.width, 26f), prompt, style);
    }
}
