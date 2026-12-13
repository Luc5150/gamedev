using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

[InitializeOnLoad]
public static class ZzPlaytestTemp
{
    const string Dir = "C:/Users/lucca/AppData/Local/Temp/claude/s/994196320719/scratchpad/pt";
    static readonly Dictionary<string, int> logs = new Dictionary<string, int>();
    static int shot;
    static int lootIndex;
    static int enemyIndex;

    static ZzPlaytestTemp()
    {
        Directory.CreateDirectory(Dir);
        EditorApplication.update += Auto;
        Application.logMessageReceived += (msg, stack, type) =>
        {
            if (type == LogType.Log) return;
            string key = type + ": " + msg.Split('\n')[0] + " @ " + (stack ?? "").Split('\n').FirstOrDefault();
            logs[key] = logs.TryGetValue(key, out int n) ? n + 1 : 1;
        };
    }

    static double next;
    static int step;

    static void Auto()
    {
        if (!File.Exists(Dir + "/auto.txt")) return;
        if (!EditorApplication.isPlaying)
        {
            if (SessionState.GetInt("zpt", 0) == 0) { SessionState.SetInt("zpt", 1); EditorApplication.isPlaying = true; }
            return;
        }
        double now = EditorApplication.timeSinceStartup;
        if (now < next) return;
        string[] plan = File.ReadAllLines(Dir + "/auto.txt");
        if (step >= plan.Length) { File.Delete(Dir + "/auto.txt"); Report(); EditorApplication.isPlaying = false; return; }
        string cmd = plan[step];
        if (cmd == "waitlevel" && (FacilityGenerator.Instance == null || !FacilityGenerator.Instance.HasGenerated)) { next = now + 1; return; }
        step++;
        next = now + 2;
        File.AppendAllText(Dir + "/steps.txt", step + " " + cmd + "\n");
        try
        {
            if (cmd.StartsWith("wait ")) next = now + float.Parse(cmd.Substring(5));
            else if (cmd.StartsWith("shot ")) ScreenCapture.CaptureScreenshot(Dir + "/" + cmd.Substring(5) + ".png");
            else if (cmd.StartsWith("pitch ")) { var r = PlayerNetwork.Local.transform.Find("CameraRoot"); var look = PlayerNetwork.Local.GetComponent<PlayerLook>(); typeof(PlayerLook).GetField("pitch", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).SetValue(look, float.Parse(cmd.Substring(6))); }
            else if (cmd.StartsWith("yaw ")) { var t = PlayerNetwork.Local.transform; Motor.Teleport(t.position, t.eulerAngles.y + float.Parse(cmd.Substring(4))); }
            else if (cmd == "single") Single();
            else if (cmd == "launch") Launch();
            else if (cmd == "hammer") Hammer();
            else if (cmd == "stick") Stick();
            else if (cmd == "view") View();
            else if (cmd == "spider") Spider();
            else if (cmd == "loot") ToLoot();
            else if (cmd == "train") ToTrain();
            else if (cmd == "lamp") { var g = PlayerGear.Local; var f = typeof(PlayerGear).GetField("lampOn", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance); var v = (Unity.Netcode.NetworkVariable<bool>)f.GetValue(g); v.Value = !v.Value; }
            else if (cmd == "report") Report();
            else if (cmd == "worklamp")
            {
                var lamps = Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).Where(t => t.name == "WorkLamp").OrderBy(t => t.position.x).ToArray();
                var l = lamps[lamps.Length / 3];
                float floor = Physics.Raycast(l.position + Vector3.down * 0.5f, Vector3.down, out RaycastHit h, 20f) ? h.point.y : l.position.y - 8f;
                Vector3 at = new Vector3(l.position.x - 7f, floor + 0.2f, l.position.z);
                Motor.Teleport(at, 90f);
                File.AppendAllText(Dir + "/steps.txt", "  lamp at " + l.position + " floor " + floor + "\n");
            }
        }
        catch (System.Exception e) { File.AppendAllText(Dir + "/steps.txt", "  FAIL " + e.Message + "\n"); }
    }

    static PlayerMotor Motor => PlayerNetwork.Local != null ? PlayerNetwork.Local.GetComponent<PlayerMotor>() : null;

    static void Go(Vector3 p)
    {
        var m = Motor;
        if (m != null) m.Teleport(p, m.transform.eulerAngles.y);
    }

    [MenuItem("Tools/ZPT/Single")]
    static void Single() { var m = Object.FindAnyObjectByType<NetworkMenu>(); if (m != null) m.StartSinglePlayer(); }

    [MenuItem("Tools/ZPT/Hammer")]
    static void Hammer() { var c = PlayerNetwork.Local != null ? PlayerNetwork.Local.GetComponent<PlayerCarry>() : null; if (c != null) ItemNet.Instance.ServerSpawnGear(ItemKind.BigHammer, c, c.transform.position + Vector3.up); }

    [MenuItem("Tools/ZPT/Stick")]
    static void Stick() { var c = PlayerNetwork.Local != null ? PlayerNetwork.Local.GetComponent<PlayerCarry>() : null; if (c != null) ItemNet.Instance.ServerSpawnGear(ItemKind.HammerStick, c, c.transform.position + Vector3.up); }

    [MenuItem("Tools/ZPT/View")]
    static void View() { var g = PlayerGear.Local; if (g != null) typeof(PlayerGear).GetMethod("SetThirdPerson", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(g, new object[] { !g.ThirdPerson }); }

    [MenuItem("Tools/ZPT/Spider")]
    static void Spider() { HazardNet.Instance.DevSummonRpc((byte)MonsterKind.Spider); }

    [MenuItem("Tools/ZPT/Empty")]
    static void Empty() { var c = PlayerNetwork.Local != null ? PlayerNetwork.Local.GetComponent<PlayerCarry>() : null; if (c != null) typeof(PlayerCarry).GetMethod("SetEmptyHands", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance)?.Invoke(c, new object[] { false }); }

    [MenuItem("Tools/ZPT/Launch")]
    static void Launch() { if (RunDirector.Instance != null) RunDirector.Instance.RequestLaunchRpc(); }

    [MenuItem("Tools/ZPT/Shot")]
    static void Shot() { ScreenCapture.CaptureScreenshot(Dir + "/shot" + (shot++).ToString("00") + ".png"); }

    [MenuItem("Tools/ZPT/ToLoot")]
    static void ToLoot()
    {
        var all = Object.FindObjectsByType<LootItem>(FindObjectsSortMode.None).OrderBy(l => l.transform.position.x).ToArray();
        if (all.Length == 0) return;
        var t = all[lootIndex++ % all.Length].transform;
        Go(t.position + Vector3.up * 1.5f - Vector3.forward * 2f);
    }

    [MenuItem("Tools/ZPT/ToEnemy")]
    static void ToEnemy()
    {
        var all = Object.FindObjectsByType<EnemyHealth>(FindObjectsSortMode.None).OrderBy(l => l.transform.position.x).ToArray();
        if (all.Length == 0) return;
        var t = all[enemyIndex++ % all.Length].transform;
        Go(t.position + t.forward * 8f + Vector3.up * 1.5f);
    }

    [MenuItem("Tools/ZPT/ToTrain")]
    static void ToTrain() { if (TeamTrain.Current != null) Go(TeamTrain.Current.CargoCar.position + Vector3.up * 2.5f); }

    [MenuItem("Tools/ZPT/ToShop")]
    static void ToShop()
    {
        var s = Object.FindAnyObjectByType<StationShop>();
        if (s != null) Go(s.transform.position + s.transform.forward * 3f + Vector3.up * 1.5f);
    }

    [MenuItem("Tools/ZPT/Report")]
    static void Report()
    {
        var sb = new StringBuilder();
        var m = Motor;
        sb.AppendLine("time " + Time.time + " fps " + (1f / Time.smoothDeltaTime).ToString("0"));
        if (m != null) sb.AppendLine("player " + m.transform.position);
        if (RunDirector.Instance != null) sb.AppendLine("run " + RunDirector.Instance.RunInProgress + " level " + RunDirector.Instance.Level + "/" + RunDirector.Instance.LevelsInRun);
        if (TeamTrain.Current != null) sb.AppendLine("train pos " + TeamTrain.Current.Position + " speed " + TeamTrain.Current.Speed);
        sb.AppendLine("loot " + Object.FindObjectsByType<LootItem>(FindObjectsSortMode.None).Length);
        foreach (var e in Object.FindObjectsByType<EnemyHealth>(FindObjectsSortMode.None))
            sb.AppendLine("enemy " + e.name + " at " + e.transform.position + (m != null ? " dist " + Vector3.Distance(m.transform.position, e.transform.position).ToString("0") : ""));
        var listener = Object.FindAnyObjectByType<AudioListener>();
        foreach (var a in Object.FindObjectsByType<AudioSource>(FindObjectsSortMode.None).Where(a => a.isPlaying))
            sb.AppendLine("audio " + a.name + " clip " + (a.clip != null ? a.clip.name : "null") + " vol " + a.volume.ToString("0.00") + " loop " + a.loop + " 3d " + a.spatialBlend + (listener != null ? " dist " + Vector3.Distance(listener.transform.position, a.transform.position).ToString("0") : ""));
        sb.AppendLine("listeners " + Object.FindObjectsByType<AudioListener>(FindObjectsSortMode.None).Count(l => l.isActiveAndEnabled));
        foreach (var kv in logs) sb.AppendLine("LOG x" + kv.Value + " " + kv.Key);
        File.AppendAllText(Dir + "/report.txt", "=====\n" + sb);
    }
}
