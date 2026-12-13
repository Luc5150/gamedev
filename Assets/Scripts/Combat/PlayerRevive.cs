using Unity.Netcode;
using UnityEngine;

public class PlayerRevive : NetworkBehaviour
{
    [SerializeField] private PlayerInputReader input;
    [SerializeField] private float reviveRange = 2.5f;
    [SerializeField] private float reviveTime = 3f;

    private PlayerHealth health;
    private PlayerHealth target;
    private float progress;

    private void Awake()
    {
        health = GetComponent<PlayerHealth>();
        if (input == null)
        {
            input = GetComponent<PlayerInputReader>();
        }
    }

    private void Update()
    {
        if (!IsSpawned || !IsOwner)
        {
            return;
        }

        PlayerHealth closest = FindDownedTeammate();
        bool holding = input != null && input.enabled && input.Current.InteractHeld;

        if (closest == null || closest != target || !holding || health == null || health.IsDown)
        {
            progress = 0f;
        }

        target = closest;
        if (target == null || !holding || health == null || health.IsDown)
        {
            return;
        }

        progress += Time.deltaTime;
        if (progress >= reviveTime)
        {
            progress = 0f;
            ReviveRpc(target.NetworkObject);
        }
    }

    private PlayerHealth FindDownedTeammate()
    {
        if (health == null || health.IsDown)
        {
            return null;
        }

        PlayerHealth best = null;
        float bestDistance = reviveRange;
        foreach (PlayerHealth other in PlayerHealth.All)
        {
            if (other == null || other == health || !other.IsDown)
            {
                continue;
            }

            float distance = Vector3.Distance(other.transform.position, transform.position);
            if (distance <= bestDistance)
            {
                bestDistance = distance;
                best = other;
            }
        }

        return best;
    }

    [Rpc(SendTo.Server)]
    private void ReviveRpc(NetworkObjectReference targetReference)
    {
        if (health == null || health.IsDown || !targetReference.TryGet(out NetworkObject targetObject))
        {
            return;
        }

        PlayerHealth other = targetObject.GetComponent<PlayerHealth>();
        if (other == null || !other.IsDown || Vector3.Distance(other.transform.position, transform.position) > reviveRange + 1.5f)
        {
            return;
        }

        other.ReviveFromDown();
        Debug.Log(name + " revived " + other.name + ".");
    }

    private void OnGUI()
    {
        if (!IsSpawned || !IsOwner || health == null)
        {
            return;
        }

        float scale = Mathf.Max(1f, Screen.height / 720f);
        GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
        float width = Screen.width / scale;
        float height = Screen.height / scale;
        Rect line = new Rect(width * 0.5f - 200f, height * 0.62f, 400f, 30f);
        GUIStyle style = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 18 };

        if (health.IsDown || target == null)
        {
            return;
        }

        string text = progress > 0f ? "Reviving... " + Mathf.RoundToInt(progress / reviveTime * 100f) + "%" : "Hold E to revive your teammate";
        GUI.Label(line, PadPrompts.Translate(text), style);
    }
}
