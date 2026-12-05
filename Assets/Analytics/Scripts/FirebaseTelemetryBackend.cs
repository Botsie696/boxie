#if FIREBASE_SDK
using System;
using System.Collections.Generic;
using Firebase;
using Firebase.Analytics;
#if FIREBASE_CRASHLYTICS
using Firebase.Crashlytics;
#endif
using UnityEngine;

// Firebase Analytics (+ Crashlytics only with the FIREBASE_CRASHLYTICS define: SKIPPED by the user 2026-12-04, so go-live
// imports FirebaseAnalytics (+ FirebaseRemoteConfig) and leaves that define off). Compiled only with the FIREBASE_SDK define
// and used only when TelemetryConfig.UseDebugAnalytics = false (see TelemetryConfig for the go-live steps).
// Everything said before Firebase is ready (the dependency check is async, shared with Remote Config in FirebaseBoot) is
// queued and replayed in order.
//
// Crashlytics (when on) gets: native crashes and uncaught C# exceptions on its own (reported as fatal), every Telemetry event as a
// breadcrumb line (the last steps before a crash), custom keys (scene, level, skin, session, playtime) and the
// Debug.LogError lines TelemetrySession forwards as non-fatals.
public class FirebaseTelemetryBackend : ITelemetryBackend
{
    bool ready, failed;
    readonly Queue<Action> queue = new Queue<Action>();

    public void Init()
    {
        FirebaseBoot.WhenReady(ok =>
        {
            if (!ok)
            {
                failed = true;
                queue.Clear();
                Debug.LogError("[Telemetry] Firebase not available - nothing is sent this launch");
                return;
            }
            FirebaseApp app = FirebaseApp.DefaultInstance;   // the default app (reads GoogleService-Info / google-services)
#if FIREBASE_CRASHLYTICS
            Crashlytics.ReportUncaughtExceptionsAsFatal = true;
#endif
            FirebaseAnalytics.SetAnalyticsCollectionEnabled(true);
            FirebaseAnalytics.SetSessionTimeoutDuration(TimeSpan.FromSeconds(TelemetryConfig.SessionTimeoutSeconds));
            ready = true;
            Debug.Log("[Telemetry] Firebase ready (" + app.Name + "), replaying " + queue.Count + " queued calls");
            while (queue.Count > 0)
            {
                try { queue.Dequeue()(); }
                catch (Exception e) { Debug.LogWarning("[Telemetry] Firebase replay: " + e.Message); }
            }
        });
    }

    void Do(Action a)
    {
        if (failed) return;
        if (ready) a();
        else if (queue.Count < 500) queue.Enqueue(a);
    }

    public void Event(string name, List<KeyValuePair<string, object>> ps)
    {
        var arr = new Parameter[ps.Count];
        for (int i = 0; i < ps.Count; i++)
        {
            object v = ps[i].Value;
            arr[i] = v is long l ? new Parameter(ps[i].Key, l)
                   : v is double d ? new Parameter(ps[i].Key, d)
                   : new Parameter(ps[i].Key, v?.ToString() ?? "");
        }
        Do(() =>
        {
            FirebaseAnalytics.LogEvent(name, arr);
#if FIREBASE_CRASHLYTICS
            Crashlytics.Log(name + (ps.Count > 0 ? " " + Short(ps) : ""));
#endif
        });
    }

    public void UserProperty(string name, string value) => Do(() => FirebaseAnalytics.SetUserProperty(name, value));

    public void UserId(string id) => Do(() =>
    {
        FirebaseAnalytics.SetUserId(id);
#if FIREBASE_CRASHLYTICS
        Crashlytics.SetUserId(id);
#endif
    });

#if FIREBASE_CRASHLYTICS
    public void CrashKey(string key, string value) => Do(() => Crashlytics.SetCustomKey(key, value));
    public void Breadcrumb(string line) => Do(() => Crashlytics.Log(line));

    public void NonFatal(string type, string message, string stack) => Do(() =>
        Crashlytics.LogException(new LoggedError(type + ": " + message, stack)));
#else
    public void CrashKey(string key, string value) { }
    public void Breadcrumb(string line) { }
    public void NonFatal(string type, string message, string stack) { }
#endif

    public void Consent(bool analytics, bool ads) => Do(() =>
        FirebaseAnalytics.SetConsent(new Dictionary<ConsentType, ConsentStatus>
        {
            { ConsentType.AnalyticsStorage, analytics ? ConsentStatus.Granted : ConsentStatus.Denied },
            { ConsentType.AdStorage, ads ? ConsentStatus.Granted : ConsentStatus.Denied },
            { ConsentType.AdUserData, ads ? ConsentStatus.Granted : ConsentStatus.Denied },
            { ConsentType.AdPersonalization, ads ? ConsentStatus.Granted : ConsentStatus.Denied },
        }));

    static string Short(List<KeyValuePair<string, object>> ps)
    {
        var parts = new List<string>(ps.Count);
        foreach (var kv in ps) parts.Add(kv.Key + "=" + Telemetry.Format(kv.Value));
        string s = string.Join(" ", parts);
        return s.Length > 300 ? s.Substring(0, 300) : s;
    }

    // An error line from the console, reported with the stack Unity gave it.
    class LoggedError : Exception
    {
        readonly string stack;
        public LoggedError(string message, string stack) : base(message) { this.stack = stack; }
        public override string StackTrace => string.IsNullOrEmpty(stack) ? base.StackTrace : stack;
    }
}
#endif
