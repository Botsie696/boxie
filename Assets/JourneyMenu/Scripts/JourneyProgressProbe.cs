using UnityEngine;

/// <summary>
/// Game scene (dropped in by JourneyProgress): keeps JourneyProgress.Furthest = the furthest leg a normal run has reached.
/// Reads DynamicPathGenerator.Score once a frame; writes PlayerPrefs only when it grows, saves to disk when the scene ends or
/// the app is paused. Skipped: endless runs (their legs are not on the journey), and legs past the door of the level after
/// the real progress - a run cannot get there without unlocking it first, so those come only from editor debug starts.
/// </summary>
public class JourneyProgressProbe : MonoBehaviour
{
    DynamicPathGenerator gen;
    CheckpointSet set;
    int best;
    bool dirty;
    float lookFor;

    void Start()
    {
        best = JourneyProgress.Furthest;
        Find();
    }

    void Find()
    {
        gen = FindFirstObjectByType<DynamicPathGenerator>();
        var dir = FindFirstObjectByType<LookTransitionDirector>();
        set = dir != null ? StartLevelAB.Map(dir.checkpoints) : null;
    }

    void Update()
    {
        if (gen == null)
        {
            // a late-built generator: look again now and then, never every frame
            lookFor += Time.unscaledDeltaTime;
            if (lookFor < 1f) return;
            lookFor = 0f;
            Find();
            if (gen == null) return;
        }
        if (EndlessRun.Active) return;
        int s = gen.Score;
        if (s <= best) return;
        if (set != null && s > set.NominalLeg(SaveSystem.RealHighestCheckpoint + 1) + 5) return;   // a debug start past the real progress
        best = s;
        if (JourneyProgress.Record(s)) dirty = true;
    }

    void OnApplicationPause(bool paused) { if (paused) Flush(); }
    void OnDestroy() => Flush();

    void Flush()
    {
        if (!dirty) return;
        dirty = false;
        PlayerPrefs.Save();
    }
}
