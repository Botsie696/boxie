#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Text;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.Profiling;
using UnityEngine.SceneManagement;

/// <summary>
/// Editor-only QA probe (2026-12-05 production test pass of 3.15). Never ships: the whole file is UNITY_EDITOR.
/// QAProbe315.Begin(file) survives scene loads and writes: per-scene frame stats (avg / worst / hitches > 50 ms),
/// GC allocated per frame (worst + frames over 1 KB), every error / exception / warning (deduped, with counts),
/// and Snapshot(label) lines with object / memory counts for leak checks across restarts and menu trips.
/// </summary>
public class QAProbe315 : MonoBehaviour
{
    public static QAProbe315 Instance;
    static string path;

    class SceneStats
    {
        public int frames, over33, over50, over100, gcFrames, gcOver1k, gcOver10k;
        public double dtSum, worst, gcSum, gcWorst;
        public string worstAt = "", gcWorstAt = "";
    }

    readonly Dictionary<string, SceneStats> stats = new Dictionary<string, SceneStats>();
    readonly Dictionary<string, int> logCounts = new Dictionary<string, int>();
    readonly List<string> logOrder = new List<string>();
    readonly List<string> hitches = new List<string>();
    ProfilerRecorder gcRec, mainRec;
    public string Tag = "";
    float sinceLoad;

    /// <summary>Arm with EditorPrefs "QAProbe315.File" = a path: the probe then starts with Play, before the first scene.</summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void AutoBegin()
    {
        Instance = null;
        string f = UnityEditor.EditorPrefs.GetString("QAProbe315.File", "");
        if (f.Length > 0) Begin(f);
    }

    public static void Begin(string file)
    {
        path = file;
        if (Instance != null) return;
        var go = new GameObject("QAProbe315");
        DontDestroyOnLoad(go);
        Instance = go.AddComponent<QAProbe315>();
        File.WriteAllText(path, "QAProbe315 started " + System.DateTime.Now + "\n");
    }

    void OnEnable()
    {
        gcRec = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame");
        mainRec = ProfilerRecorder.StartNew(ProfilerCategory.Internal, "Main Thread", 1);
        Application.logMessageReceived += OnLog;
        SceneManager.sceneLoaded += OnLoaded;
    }

    void OnDisable()
    {
        gcRec.Dispose();
        mainRec.Dispose();
        Application.logMessageReceived -= OnLog;
        SceneManager.sceneLoaded -= OnLoaded;
    }

    void OnLoaded(Scene s, LoadSceneMode m) { sinceLoad = 0f; Append("[scene] loaded " + s.name + " at " + Time.realtimeSinceStartup.ToString("F1")); }

    void OnLog(string msg, string stack, LogType type)
    {
        if (type == LogType.Log) return;
        string first = msg.Length > 220 ? msg.Substring(0, 220) : msg;
        string key = type + ": " + first;
        if (logCounts.ContainsKey(key)) { logCounts[key]++; return; }
        logCounts[key] = 1;
        logOrder.Add(key);
        string st = stack ?? "";
        if (type == LogType.Exception || type == LogType.Error)
        {
            var lines = st.Split('\n');
            st = string.Join(" | ", lines, 0, Mathf.Min(5, lines.Length));
            Append("[" + type + "] (" + SceneManager.GetActiveScene().name + " " + Tag + ") " + first + "  @ " + st);
        }
    }

    void Update()
    {
        sinceLoad += Time.unscaledDeltaTime;
        string scene = SceneManager.GetActiveScene().name + (Tag.Length > 0 ? "/" + Tag : "");
        if (!stats.TryGetValue(scene, out SceneStats s)) stats[scene] = s = new SceneStats();
        double dt = Time.unscaledDeltaTime * 1000.0;
        if (sinceLoad < 1.0f) return;   // load frames are judged by the hitch list only
        s.frames++;
        s.dtSum += dt;
        if (dt > 33) s.over33++;
        if (dt > 50) s.over50++;
        if (dt > 100) s.over100++;
        if (dt > s.worst) { s.worst = dt; s.worstAt = Time.realtimeSinceStartup.ToString("F1"); }
        if (dt > 100 && hitches.Count < 400) hitches.Add(scene + " t=" + Time.realtimeSinceStartup.ToString("F1") + " dt=" + dt.ToString("F0") + "ms ts=" + Time.timeScale.ToString("F2"));
        if (gcRec.Valid)
        {
            double gc = gcRec.LastValue;
            if (gc > 0) s.gcFrames++;
            if (gc > 1024) s.gcOver1k++;
            if (gc > 10240) s.gcOver10k++;
            s.gcSum += gc;
            if (gc > s.gcWorst) { s.gcWorst = gc; s.gcWorstAt = Time.realtimeSinceStartup.ToString("F1"); }
        }
    }

    static void Append(string line)
    {
        if (path == null) return;
        File.AppendAllText(path, line + "\n");
    }

    /// <summary>Object / memory counts now (for leaks: compare the same moment across restarts).</summary>
    public static string Snapshot(string label)
    {
        System.GC.Collect();
        var sb = new StringBuilder();
        sb.Append("[snap] ").Append(label).Append(" scene=").Append(SceneManager.GetActiveScene().name);
        sb.Append(" GO=").Append(FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length);
        sb.Append(" tex=").Append(Resources.FindObjectsOfTypeAll<Texture>().Length);
        sb.Append(" rt=").Append(Resources.FindObjectsOfTypeAll<RenderTexture>().Length);
        sb.Append(" mat=").Append(Resources.FindObjectsOfTypeAll<Material>().Length);
        sb.Append(" mesh=").Append(Resources.FindObjectsOfTypeAll<Mesh>().Length);
        sb.Append(" audioSrc=").Append(Resources.FindObjectsOfTypeAll<AudioSource>().Length);
        sb.Append(" clip=").Append(Resources.FindObjectsOfTypeAll<AudioClip>().Length);
        sb.Append(" canvases=").Append(FindObjectsByType<Canvas>(FindObjectsSortMode.None).Length);
        sb.Append(" ddol=").Append(Instance != null ? Instance.gameObject.scene.GetRootGameObjects().Length : -1);
        sb.Append(" mono=").Append((Profiler.GetMonoUsedSizeLong() / 1048576f).ToString("F1")).Append("MB");
        sb.Append(" alloc=").Append((Profiler.GetTotalAllocatedMemoryLong() / 1048576f).ToString("F1")).Append("MB");
        sb.Append(" gfx=").Append((Profiler.GetAllocatedMemoryForGraphicsDriver() / 1048576f).ToString("F1")).Append("MB");
        sb.Append(" ts=").Append(Time.timeScale.ToString("F2"));
        sb.Append(" listenerPause=").Append(AudioListener.pause).Append(" vol=").Append(AudioListener.volume.ToString("F2"));
        Append(sb.ToString());
        return sb.ToString();
    }

    /// <summary>Writes the frame stats, hitches and log summary so far.</summary>
    public static string Report()
    {
        if (Instance == null) return "no probe";
        var sb = new StringBuilder();
        sb.AppendLine("==== report " + Time.realtimeSinceStartup.ToString("F1"));
        foreach (var kv in Instance.stats)
        {
            var s = kv.Value;
            if (s.frames == 0) continue;
            sb.AppendLine(kv.Key + ": frames=" + s.frames + " avg=" + (s.dtSum / s.frames).ToString("F1") + "ms worst=" + s.worst.ToString("F0") + "@" + s.worstAt
                + " >33=" + s.over33 + " >50=" + s.over50 + " >100=" + s.over100
                + " | GC frames=" + s.gcFrames + " >1KB=" + s.gcOver1k + " >10KB=" + s.gcOver10k + " avg=" + (s.gcSum / s.frames).ToString("F0") + "B worst=" + (s.gcWorst / 1024).ToString("F1") + "KB@" + s.gcWorstAt);
        }
        sb.AppendLine("-- hitches >100ms: " + Instance.hitches.Count);
        foreach (string h in Instance.hitches) sb.AppendLine("  " + h);
        sb.AppendLine("-- logs (warn/error/exception), deduped:");
        foreach (string k in Instance.logOrder) sb.AppendLine("  x" + Instance.logCounts[k] + " " + k);
        Append(sb.ToString());
        return sb.ToString();
    }

    public static void ResetStats()
    {
        if (Instance == null) return;
        Instance.stats.Clear();
        Instance.hitches.Clear();
    }
}
#endif
