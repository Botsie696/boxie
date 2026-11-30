#if UNITY_EDITOR
using System.Collections.Generic;
using System.Text;
using Unity.Profiling;
using UnityEngine;

/// <summary>
/// Editor-only perf probe for level-to-level transitions (3.12). Add it in Play mode (TransitionHitchProbe.Begin):
/// the bot plays, and around every real door crossing the per-frame PlayerLoop / GC cost is logged to
/// Logs/TransitionHitch.txt (frame offsets relative to the crossing). With stopProfilerAfter the Profiler window's
/// buffer is frozen right after the Nth crossing so the spike frames can be inspected.
/// </summary>
public class TransitionHitchProbe : MonoBehaviour
{
    public int transitionsWanted = 1;
    public float timeScale = 1f;
    public bool stopProfilerAfter = true;
    public static string LastReport = "";

    const int Ring = 900;
    readonly float[] ms = new float[Ring];
    readonly long[] gc = new long[Ring];
    readonly int[] frameNo = new int[Ring];
    int head;
    ProfilerRecorder loop, gcRec;
    PortalZoneController zones;
    readonly List<int> crossFrames = new List<int>();
    int dumpAtFrame = -1, done;
    readonly StringBuilder sb = new StringBuilder();

    public static void Begin(int startCheckpoint, int transitions = 1, float scale = 1f)
    {
        var go = new GameObject("TransitionHitchProbe");
        var p = go.AddComponent<TransitionHitchProbe>();
        p.transitionsWanted = transitions;
        p.timeScale = scale;
        if (startCheckpoint > 0)
        {
            var r = FindFirstObjectByType<CubeRailRunner>();
            if (r != null && r.GetComponent<AutoPlayer>() == null) r.gameObject.AddComponent<AutoPlayer>();
            FindFirstObjectByType<CheckpointRunController>().RestartAt(startCheckpoint);
        }
        else if (!AutoPlayHotkey.IsOn) AutoPlayHotkey.Toggle();
        if (scale != 1f) TimeScaleMixer.Set(TimeScaleMixer.Source.Debug, scale);
        UnityEditorInternal.ProfilerDriver.ClearAllFrames();
        UnityEngine.Profiling.Profiler.enabled = true;
        UnityEditorInternal.ProfilerDriver.enabled = true;
    }

    void OnEnable()
    {
        loop = ProfilerRecorder.StartNew(ProfilerCategory.Internal, "PlayerLoop", 1);
        gcRec = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame", 1);
        zones = FindFirstObjectByType<PortalZoneController>();
        if (zones != null) zones.DoorCrossed += OnCross;
    }

    void OnDisable()
    {
        loop.Dispose(); gcRec.Dispose();
        if (zones != null) zones.DoorCrossed -= OnCross;
    }

    void OnCross(int portal)
    {
        crossFrames.Add(Time.frameCount);
        sb.AppendLine("[Probe] door " + portal + " crossed at frame " + Time.frameCount + " t=" + Time.realtimeSinceStartup.ToString("F1"));
        dumpAtFrame = Time.frameCount + 240;
        shortcutAt = Time.realtimeSinceStartup + 8f;
    }

    /// <summary>Pull the next door to a few legs ahead (the transition itself is unchanged; the level is just shorter).</summary>
    public int shortcutLegs = 4;
    float shortcutAt = -1f;
    int shortcutPortals = -1;

    void Shortcut()
    {
        var gen = FindFirstObjectByType<DynamicPathGenerator>();
        if (gen == null || shortcutLegs <= 0) return;
        var bf = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
        var next = typeof(DynamicPathGenerator).GetField("nextPortalSerial", bf);
        var ser = typeof(DynamicPathGenerator).GetField("segmentSerial", bf);
        if (gen.PortalsTaken != shortcutPortals && Time.realtimeSinceStartup > shortcutAt)
        {
            int s = (int)ser.GetValue(gen), n = (int)next.GetValue(gen);
            if (n > s + shortcutLegs) next.SetValue(gen, s + shortcutLegs);
            shortcutPortals = gen.PortalsTaken;
            sb.AppendLine("[Probe] shortcut: door at serial " + next.GetValue(gen) + " (was " + n + ", now " + s + ")");
        }
    }

    void Update()
    {
        if (shortcutAt < 0f) shortcutAt = Time.realtimeSinceStartup + 4f;
        if (Time.realtimeSinceStartup > shortcutAt) Shortcut();
        // The recorders hold the previous frame's values.
        int i = head % Ring;
        ms[i] = loop.Valid ? loop.LastValue / 1e6f : Time.unscaledDeltaTime * 1000f;
        gc[i] = gcRec.Valid ? gcRec.LastValue : 0;
        frameNo[i] = Time.frameCount - 1;
        head++;

        if (dumpAtFrame > 0 && Time.frameCount >= dumpAtFrame)
        {
            dumpAtFrame = -1;
            Dump(crossFrames[crossFrames.Count - 1]);
            done++;
            if (done >= transitionsWanted)
            {
                if (stopProfilerAfter) UnityEditorInternal.ProfilerDriver.enabled = false;
                TimeScaleMixer.Set(TimeScaleMixer.Source.Debug, 1f);
                LastReport = sb.ToString();
                System.IO.File.WriteAllText("Logs/TransitionHitch.txt", LastReport);
                Debug.Log("[Probe] report written: Logs/TransitionHitch.txt");
                Destroy(gameObject);
            }
        }
    }

    void Dump(int cross)
    {
        var rows = new List<int>();
        var all = new List<float>();
        int n = Mathf.Min(head, Ring);
        for (int k = 0; k < n; k++)
        {
            int idx = (head - 1 - k) % Ring;
            int off = frameNo[idx] - cross;
            if (off < -600 || off > 240) continue;
            rows.Add(idx); all.Add(ms[idx]);
        }
        all.Sort();
        float med = all.Count > 0 ? all[all.Count / 2] : 0f;
        rows.Sort((a, b) => ms[b].CompareTo(ms[a]));
        sb.AppendLine("  median PlayerLoop " + med.ToString("F2") + " ms over " + all.Count + " frames; worst:");
        for (int k = 0; k < Mathf.Min(14, rows.Count); k++)
        {
            int idx = rows[k];
            sb.AppendLine("   frame " + frameNo[idx] + " (cross" + ((frameNo[idx] - cross) >= 0 ? "+" : "") + (frameNo[idx] - cross) + ")  "
                          + ms[idx].ToString("F2") + " ms  gc " + (gc[idx] / 1024f).ToString("F1") + " KB");
        }
    }
}
#endif
