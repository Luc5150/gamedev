using System.Collections.Generic;
using UnityEngine;

public class Mine : MonoBehaviour
{
    private static readonly List<Mine> all = new List<Mine>();

    public static IReadOnlyList<Mine> All => all;
    public int Index { get; private set; }
    public bool Mystery { get; private set; }
    public bool Armed { get; set; } = true;
    public float FuseTimer { get; set; } = -1f;

    private Renderer blinker;
    private Light glow;
    private Material onMaterial;
    private Material offMaterial;

    public static Mine Create(int index, bool mystery, Vector3 position, Transform parent)
    {
        GameObject root = new GameObject(mystery ? "MysteryMine_" + index : "Mine_" + index);
        root.transform.SetParent(parent, false);
        root.transform.position = position;
        Mine mine = root.AddComponent<Mine>();
        mine.Index = index;
        mine.Mystery = mystery;
        Color light = mystery ? new Color(0.75f, 0.35f, 1f) : new Color(1f, 0.15f, 0.1f);
        Material body = RuntimeMaterials.Lit(mystery ? new Color(0.28f, 0.2f, 0.35f) : new Color(0.2f, 0.21f, 0.2f), mystery ? "Hazard_MysteryMine" : "Hazard_Mine");
        Prims.Tube(root.transform, "Plate", new Vector3(0f, 0.06f, 0f), new Vector3(0.9f, 0.06f, 0.9f), body);
        Prims.Tube(root.transform, "Cap", new Vector3(0f, 0.15f, 0f), new Vector3(0.4f, 0.04f, 0.4f), body);
        mine.onMaterial = RuntimeMaterials.Glow(light, mystery ? "Hazard_MysteryOn" : "Hazard_MineOn", 3f);
        mine.offMaterial = RuntimeMaterials.Lit(light * 0.3f, mystery ? "Hazard_MysteryOff" : "Hazard_MineOff");
        mine.blinker = Prims.Ball(root.transform, "Blinker", new Vector3(0f, 0.22f, 0f), Vector3.one * 0.12f, mine.offMaterial).GetComponent<Renderer>();
        if (mystery)
        {
            TextMesh mark = Prims.Label(root.transform, "Mark", new Vector3(0f, 0.6f, 0f), 0.05f, light, "?");
            mark.gameObject.AddComponent<FaceCameraLabel>();
        }

        mine.glow = Prims.PointLight(root.transform, new Vector3(0f, 0.5f, 0f), light, mystery ? 3.5f : 2.2f, 0.8f);
        all.Add(mine);
        return mine;
    }

    private void OnDestroy()
    {
        all.Remove(this);
    }

    private void Update()
    {
        if (!Armed)
        {
            return;
        }

        float rate = FuseTimer >= 0f ? 12f : (Mystery ? 1.2f : 0.8f);
        bool on = Mathf.Repeat(Time.time * rate + Index * 0.37f, 1f) < (FuseTimer >= 0f ? 0.5f : 0.15f);
        Material wanted = on ? onMaterial : offMaterial;
        if (blinker.sharedMaterial != wanted)
        {
            blinker.sharedMaterial = wanted;
        }

        glow.intensity = on ? 1.4f : 0.35f;
    }

    public void Disarm()
    {
        Armed = false;
        gameObject.SetActive(false);
    }
}
