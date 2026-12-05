#if FIREBASE_SDK || FIREBASE_REMOTE_CONFIG
using System;
using System.Collections.Generic;
using Firebase;
using Firebase.Extensions;
using UnityEngine;

// Firebase's dependency check, done once for everything that uses Firebase (Analytics: FirebaseTelemetryBackend,
// Remote Config: FirebaseRemoteTuningBackend). Callers ask WhenReady and get true once the default app exists.
public static class FirebaseBoot
{
    static bool started, done, ok;
    static readonly List<Action<bool>> waiting = new List<Action<bool>>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { started = done = ok = false; waiting.Clear(); }

    public static bool Ready => done && ok;

    public static void WhenReady(Action<bool> then)
    {
        if (done) { then(ok); return; }
        waiting.Add(then);
        if (started) return;
        started = true;
        FirebaseApp.CheckAndFixDependenciesAsync().ContinueWithOnMainThread(task =>
        {
            ok = !task.IsFaulted && task.Result == DependencyStatus.Available;
            if (ok) { FirebaseApp app = FirebaseApp.DefaultInstance; Debug.Log("[Firebase] ready (" + app.Name + ")"); }
            else Debug.LogError("[Firebase] not available: " + (task.IsFaulted ? task.Exception?.Message : task.Result.ToString()));
            done = true;
            var list = new List<Action<bool>>(waiting);
            waiting.Clear();
            foreach (var a in list)
            {
                try { a(ok); }
                catch (Exception e) { Debug.LogWarning("[Firebase] ready callback: " + e.Message); }
            }
        });
    }
}
#endif
