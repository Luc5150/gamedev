using System.Collections.Generic;
using UnityEngine;

public class ReturnFlag : MonoBehaviour
{
    [SerializeField] private float deliverRadius = 2.5f;
    [SerializeField] private float deliverHeight = 2f;

    private TextMesh prompt;

    private static readonly List<ReturnFlag> all = new List<ReturnFlag>();

    public static IReadOnlyList<ReturnFlag> All => all;
    public bool IsCopy { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetList()
    {
        all.Clear();
    }

    public void MarkAsCopy()
    {
        IsCopy = true;
    }

    public static bool AnyPlayerAtAnyFlag()
    {
        foreach (ReturnFlag flag in all)
        {
            if (flag != null && flag.AnyPlayerAtFlag())
            {
                return true;
            }
        }

        return false;
    }

    private void Awake()
    {
        all.Add(this);
        Transform existing = transform.Find("ReturnPrompt");
        if (existing != null)
        {
            prompt = existing.GetComponent<TextMesh>();
            return;
        }

        GameObject promptObject = new GameObject("ReturnPrompt");
        promptObject.transform.SetParent(transform, false);
        promptObject.transform.localPosition = new Vector3(0f, 3.6f, 0f);
        Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        prompt = promptObject.AddComponent<TextMesh>();
        prompt.font = font;
        prompt.fontSize = 100;
        prompt.characterSize = 0.02f;
        prompt.anchor = TextAnchor.MiddleCenter;
        prompt.alignment = TextAlignment.Center;
        prompt.color = new Color(1f, 0.9f, 0.3f);
        promptObject.GetComponent<MeshRenderer>().sharedMaterial = WorldTextMaterial.For(font);
    }

    private void OnDestroy()
    {
        all.Remove(this);
    }

    private void LateUpdate()
    {
        UpdatePrompt();
    }

    private void UpdatePrompt()
    {
        MissionState mission = MissionState.Instance;
        PlayerNetwork local = PlayerNetwork.Local;
        bool inRun = RunDirector.Instance != null && RunDirector.Instance.RunInProgress;
        bool near = local != null && local.Motor != null && !local.Motor.IsDown && IsAtFlag(local.transform.position);
        string text = string.Empty;

        if (inRun && near && mission != null)
        {
            text = mission.RunGoalReached ? "Press F to return to ship" : "Score " + mission.Score + " / " + mission.ScoreToFinishRun + " to leave";
            PlayerInputReader input = local.GetComponent<PlayerInputReader>();
            if (mission.RunGoalReached && input != null && input.enabled && input.Current.Leave)
            {
                mission.RequestReturnToShipRpc();
            }
        }

        if (prompt.text != text)
        {
            prompt.text = text;
        }

        Camera view = Camera.main;
        if (view != null && text.Length > 0)
        {
            prompt.transform.rotation = Quaternion.LookRotation(prompt.transform.position - view.transform.position);
        }
    }

    private void Update()
    {
        MissionState mission = MissionState.Instance;
        if (mission == null || !Net.IsServer || RunDirector.Instance == null || !RunDirector.Instance.RunInProgress)
        {
            return;
        }

        if (mission.PartCollected)
        {
            TryDeliverPart(mission);
        }

    }

    private void TryDeliverPart(MissionState mission)
    {
        foreach (ShipPartPickup pickup in ShipPartPickup.All)
        {
            PlayerMotor carrier = pickup.Carrier;
            if (carrier != null && IsAtFlag(carrier.transform.position))
            {
                mission.DeliverPart();
                pickup.Deliver();
                return;
            }
        }
    }

    public bool AnyPlayerAtFlag()
    {
        foreach (PlayerMotor player in PlayerMotor.All)
        {
            if (!player.IsDown && IsAtFlag(player.transform.position))
            {
                return true;
            }
        }

        return false;
    }

    private bool IsAtFlag(Vector3 position)
    {
        Vector3 offset = position - transform.position;
        float heightDifference = Mathf.Abs(offset.y);
        offset.y = 0f;
        return offset.magnitude <= deliverRadius && heightDifference <= deliverHeight;
    }

    private void OnDrawGizmos()
    {
        Gizmos.color = Color.green;
        Gizmos.DrawWireSphere(transform.position, deliverRadius);
    }
}
