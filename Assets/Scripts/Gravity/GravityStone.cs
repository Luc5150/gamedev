using UnityEngine;

public class GravityStone : MonoBehaviour
{
    private const float FlipSeconds = 20f;
    private const float TouchRange = 1.6f;
    private const float Cooldown = 3f;

    private Transform stone;
    private Light glow;
    private float cooldown;
    private GUIStyle style;
    private PlayerMotor flippedLocal;

    public static GravityStone Create(Vector3 point, Transform parent)
    {
        GameObject root = new GameObject("GravityStone");
        root.transform.SetParent(parent, false);
        root.transform.position = point;
        Material pedestal = RuntimeMaterials.Lit(new Color(0.25f, 0.22f, 0.3f), "GravityPedestal");
        Material glowing = RuntimeMaterials.Glow(new Color(0.75f, 0.35f, 1f), "GravityStoneGlow", 2.5f);
        Prims.Tube(root.transform, "Pedestal", new Vector3(0f, 0.3f, 0f), new Vector3(0.7f, 0.3f, 0.7f), pedestal, true);
        GameObject gem = Prims.Box(root.transform, "Stone", new Vector3(0f, 1.05f, 0f), new Vector3(0.4f, 0.4f, 0.4f), glowing);
        GravityStone component = root.AddComponent<GravityStone>();
        component.stone = gem.transform;
        component.glow = Prims.PointLight(root.transform, new Vector3(0f, 1.2f, 0f), new Color(0.75f, 0.35f, 1f), 6f, 1.5f);
        return component;
    }

    private void Update()
    {
        float time = Time.time;
        stone.localPosition = new Vector3(0f, 1.05f + Mathf.Sin(time * 1.4f) * 0.12f, 0f);
        stone.localRotation = Quaternion.Euler(time * 35f, time * 50f, 0f);
        glow.intensity = 1.2f + Mathf.Sin(time * 3f) * 0.4f;

        if (cooldown > 0f)
        {
            cooldown -= Time.deltaTime;
        }

        if (flippedLocal != null && !flippedLocal.GravityFlipped)
        {
            flippedLocal = null;
        }

        foreach (PlayerMotor motor in PlayerMotor.All)
        {
            if (motor == null || !motor.IsLocallyControlled || motor.IsGhost || motor.IsDown || motor.GravityFlipped || cooldown > 0f)
            {
                continue;
            }

            if (Vector3.Distance(motor.transform.position + Vector3.up, stone.position) <= TouchRange)
            {
                motor.FlipGravity(FlipSeconds);
                flippedLocal = motor;
                cooldown = Cooldown;
                SynthSounds.PlayAt("sparkle", stone.position, 0.8f, 0.5f, 25f);
            }
        }
    }

    private void OnGUI()
    {
        if (flippedLocal == null)
        {
            return;
        }

        style ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 20, fontStyle = FontStyle.Bold };
        style.normal.textColor = new Color(0.85f, 0.55f, 1f);
        GUI.Label(new Rect(Screen.width * 0.5f - 300f, 50f, 600f, 30f), "GRAVITY FLIPPED! " + Mathf.CeilToInt(flippedLocal.GravityFlipLeft) + "s (a teammate's grapple can pull you down)", style);
    }
}
