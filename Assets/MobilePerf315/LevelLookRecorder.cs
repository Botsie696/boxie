#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

/// <summary>
/// Editor-only (2026-12-07): records DoorWarmup's lists - every mesh shader set-up seen in view while each level plays -
/// into Assets/Resources/ShaderWarmup/Look_LNN.asset (NN = art level). In Play in the game scene:
/// LevelLookRecorder.Begin(fromLevel, toLevel, timeScale, secondsPerLevel). The bot plays; each level runs
/// secondsPerLevel (game time) and then its door is pulled a few legs ahead; a death restarts at that level. Report:
/// Temp/LaunchProbe/looklists.txt. Re-record after big look changes or new levels (it touches the save: back it up).
/// </summary>
public class LevelLookRecorder : MonoBehaviour
{
    public static string Report = "";
    int from, to;
    float scale, perLevel;
    CubeRailRunner runner;
    DynamicPathGenerator gen;
    CheckpointRunController ctl;
    readonly Dictionary<int, List<FirstSightSpec>> byLevel = new Dictionary<int, List<FirstSightSpec>>();
    readonly Dictionary<int, HashSet<string>> keys = new Dictionary<int, HashSet<string>>();
    readonly Dictionary<int, int> deaths = new Dictionary<int, int>();
    readonly Plane[] planes = new Plane[6];
    readonly StringBuilder log = new StringBuilder();
    int level = -1;
    float enteredGame, overSince = -1f, t0;
    bool pulled, finished;

    public static void Begin(int fromLevel, int toLevel, float timeScale = 1.5f, float secondsPerLevel = 22f)
    {
        var p = new GameObject("LevelLookRecorder").AddComponent<LevelLookRecorder>();
        p.from = Mathf.Max(1, fromLevel); p.to = toLevel; p.scale = timeScale; p.perLevel = secondsPerLevel;
    }

    void Start()
    {
        t0 = Time.realtimeSinceStartup;
        runner = FindFirstObjectByType<CubeRailRunner>();
        gen = FindFirstObjectByType<DynamicPathGenerator>();
        ctl = FindFirstObjectByType<CheckpointRunController>();
        if (runner != null && runner.GetComponent<AutoPlayer>() == null) runner.gameObject.AddComponent<AutoPlayer>();
        if (ctl != null) ctl.RestartAt(from);
        TimeScaleMixer.Set(TimeScaleMixer.Source.Debug, scale);
        Line("recording levels " + from + ".." + to + " at x" + scale + ", " + perLevel + " s a level, group " + StartLevelAB.Group);
    }

    void Line(string s)
    {
        log.Append((Time.realtimeSinceStartup - t0).ToString("0.0")).Append("  ").Append(s).Append('\n');
        Directory.CreateDirectory(LaunchHitchProbe.Dir);
        File.WriteAllText(Path.Combine(LaunchHitchProbe.Dir, "looklists.txt"), log.ToString());
    }

    void LateUpdate()
    {
        if (finished || gen == null || runner == null) return;
        int now = Mathf.Max(from, gen.PortalsTaken + 1);
        if (now != level)
        {
            if (level > 0) Line("level " + level + ": " + (byLevel.TryGetValue(level, out var l) ? l.Count : 0) + " set-ups");
            level = now;
            enteredGame = Time.time;
            pulled = false;
            if (level > to) { Finish("done"); return; }
        }
        if (Time.time - enteredGame > perLevel * 4f) { Finish("no door for a long time at level " + level); return; }

        // a death: start this level again
        if (runner.IsGameOver)
        {
            if (overSince < 0f) overSince = Time.realtimeSinceStartup;
            else if (Time.realtimeSinceStartup - overSince > 1.5f && ctl != null)
            {
                deaths[level] = deaths.TryGetValue(level, out int d) ? d + 1 : 1;
                overSince = -1f;
                ctl.RestartAt(level);
                enteredGame = Time.time;
                pulled = false;
            }
            return;
        }
        overSince = -1f;

        if (!pulled && Time.time - enteredGame > perLevel) Pull();
        if (Time.frameCount % 2 == 0) Scan();
    }

    void Pull()
    {
        var bf = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
        var next = typeof(DynamicPathGenerator).GetField("nextPortalSerial", bf);
        var ser = typeof(DynamicPathGenerator).GetField("segmentSerial", bf);
        if (next == null || ser == null) return;
        int s = (int)ser.GetValue(gen), n = (int)next.GetValue(gen);
        if (n > s + 3) next.SetValue(gen, s + 3);
        pulled = true;
    }

    void Scan()
    {
        var rig = FindFirstObjectByType<CameraParentRotator>();
        Camera cam = rig != null && rig.boomCamera != null ? rig.boomCamera : Camera.main;
        if (cam == null) return;
        if (!byLevel.TryGetValue(level, out var list)) { byLevel[level] = list = new List<FirstSightSpec>(); keys[level] = new HashSet<string>(); }
        var ks = keys[level];
        GeometryUtility.CalculateFrustumPlanes(cam, planes);
        float t = Time.time - enteredGame;
        foreach (MeshRenderer r in FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
        {
            if (!r.enabled || !r.gameObject.activeInHierarchy || (cam.cullingMask & (1 << r.gameObject.layer)) == 0) continue;
            if (!GeometryUtility.TestPlanesAABB(planes, r.bounds)) continue;
            var mf = r.GetComponent<MeshFilter>();
            Mesh mesh = mf != null ? mf.sharedMesh : null;
            if (mesh == null) continue;
            foreach (Material m in r.sharedMaterials)
            {
                if (m == null || m.shader == null) continue;
                FirstSightSpec sp = FirstDrawProbe.SpecOf(m, mesh, r, t);
                if (ks.Add(sp.Key())) list.Add(sp);
            }
        }
    }

    void Finish(string why)
    {
        finished = true;
        TimeScaleMixer.Set(TimeScaleMixer.Source.Debug, 1f);
        string dir = "Assets/Resources/ShaderWarmup";
        int files = 0;
        foreach (var kv in byLevel)
        {
            if (kv.Value.Count == 0) continue;
            int art = StartLevelAB.ArtLevel(kv.Key);
            string path = dir + "/Look_L" + art.ToString("00") + ".asset";
            var asset = ScriptableObject.CreateInstance<FirstSightList>();
            asset.artLevel = art;
            asset.recorded = System.DateTime.Now.ToString("yyyy-MM-dd HH:mm") + ", level " + kv.Key + ", group " + StartLevelAB.Group + ", " + kv.Value.Count + " set-ups";
            asset.specs.AddRange(kv.Value);
            UnityEditor.AssetDatabase.DeleteAsset(path);
            UnityEditor.AssetDatabase.CreateAsset(asset, path);
            files++;
            Line("saved " + path + " (" + kv.Value.Count + " set-ups" + (deaths.TryGetValue(kv.Key, out int d) ? ", " + d + " deaths" : "") + ")");
        }
        UnityEditor.AssetDatabase.SaveAssets();
        Line("finished: " + why + ", " + files + " lists");
        Report = log.ToString();
        Destroy(gameObject);
    }
}
#endif
