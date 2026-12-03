using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

// One front door for analytics + crash breadcrumbs. Game code only ever calls Telemetry.* - never Firebase - so going live
// is a config change (TelemetryConfig + the FIREBASE_SDK define), not a code hunt.
//
//   Telemetry.Event("level_end", ("level", 3), ("success", 1), ("seconds", 41.5));
//   Telemetry.SetUserProperty("highest_level", 5);
//   Telemetry.SetCrashKey("scene", "MainScene prop camera 3.12");
//
// Who calls it: TelemetrySession (launch, sessions, playtime, retention, errors, memory, fps) and TelemetryGameHooks
// (runs, levels, economy, skins, challenges, tutorial, FTUE funnel) - both listen to the game without editing it - plus
// Ads / Store / RemoveAdsSheet for monetization. Event dictionary: Assets/Analytics/README.md.
public interface ITelemetryBackend
{
    void Init();
    void Event(string name, List<KeyValuePair<string, object>> ps);   // values: string, long or double
    void UserProperty(string name, string value);
    void UserId(string id);
    void CrashKey(string key, string value);
    void Breadcrumb(string line);
    void NonFatal(string type, string message, string stack);
    void Consent(bool analytics, bool ads);
}

public static class Telemetry
{
    public struct Entry { public string time, name, text; }

    static readonly List<ITelemetryBackend> backends = new List<ITelemetryBackend>();
    static readonly List<Entry> recent = new List<Entry>();
    static readonly Dictionary<string, string> userProps = new Dictionary<string, string>();
    static readonly Dictionary<string, string> crashKeys = new Dictionary<string, string>();
    static bool inited;

    public static IReadOnlyList<Entry> Recent => recent;
    public static IReadOnlyDictionary<string, string> UserProperties => userProps;
    public static int EventCount { get; private set; }
    public static string BackendName { get; private set; } = "none";
    public static bool Verbose => Application.isEditor || Debug.isDebugBuild;
    public static string LogFilePath => Path.Combine(Application.persistentDataPath, "telemetry_log.jsonl");
    public static event Action Logged;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        backends.Clear(); recent.Clear(); userProps.Clear(); crashKeys.Clear();
        inited = false; EventCount = 0; BackendName = "none"; Logged = null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Boot() => Init();

    public static void Init()
    {
        if (inited) return;
        inited = true;
#if FIREBASE_SDK
        if (!TelemetryConfig.UseDebugAnalytics) backends.Add(new FirebaseTelemetryBackend());
#else
        if (!TelemetryConfig.UseDebugAnalytics) Debug.LogError("[Telemetry] UseDebugAnalytics is false but the FIREBASE_SDK define is missing - nothing is sent");
#endif
        backends.Add(new DebugTelemetryBackend());
        var names = new List<string>();
        foreach (var b in backends) { names.Add(b.GetType().Name.Replace("TelemetryBackend", "")); Safe(b.Init); }
        BackendName = string.Join(" + ", names);
        if (Verbose) Debug.Log("[Telemetry] backends: " + BackendName + " (debug build: console + " + LogFilePath + ")");
        TelemetrySession.Boot();   // stats, sessions, playtime, retention, the game hooks
    }

    // ------------------------------------------------------------------ events

    public static void Event(string name, params (string key, object value)[] ps)
    {
        Init();
        name = Clean(name);
        var list = new List<KeyValuePair<string, object>>(ps != null ? ps.Length : 0);
        if (ps != null)
            foreach (var p in ps)
            {
                if (list.Count >= 25) break;   // Firebase: 25 parameters per event
                object v = Value(p.value);
                if (v != null) list.Add(new KeyValuePair<string, object>(Clean(p.key), v));
            }
        EventCount++;
        foreach (var b in backends) { var bb = b; Safe(() => bb.Event(name, list)); }

        var sb = new StringBuilder();
        foreach (var kv in list) sb.Append(sb.Length > 0 ? " " : "").Append(kv.Key).Append('=').Append(Format(kv.Value));
        Remember(name, sb.ToString());
    }

    public static void SetUserProperty(string name, object value)
    {
        Init();
        name = Clean(name);
        if (name.Length > 24) name = name.Substring(0, 24);   // Firebase: user property names <= 24 chars
        string v = value == null ? null : Format(Value(value));
        if (v != null && v.Length > 36) v = v.Substring(0, 36);   // values <= 36 chars
        if (userProps.TryGetValue(name, out string old) && old == v) return;
        userProps[name] = v;
        foreach (var b in backends) { var bb = b; Safe(() => bb.UserProperty(name, v)); }
    }

    public static void SetUserId(string id)
    {
        Init();
        foreach (var b in backends) { var bb = b; Safe(() => bb.UserId(id)); }
    }

    // Shown on every Crashlytics report (what the player was doing when it crashed).
    public static void SetCrashKey(string key, object value)
    {
        Init();
        string v = value == null ? "" : Format(Value(value));
        if (crashKeys.TryGetValue(key, out string old) && old == v) return;
        crashKeys[key] = v;
        foreach (var b in backends) { var bb = b; Safe(() => bb.CrashKey(key, v)); }
    }

    public static void Breadcrumb(string line)
    {
        Init();
        foreach (var b in backends) { var bb = b; Safe(() => bb.Breadcrumb(line)); }
    }

    public static void NonFatal(string type, string message, string stack)
    {
        Init();
        foreach (var b in backends) { var bb = b; Safe(() => bb.NonFatal(type, message, stack)); }
    }

    // From the consent flow (UMP in AdMobAdsBackend): analytics storage, ad storage / personalisation.
    public static void SetConsent(bool analytics, bool ads)
    {
        Init();
        foreach (var b in backends) { var bb = b; Safe(() => bb.Consent(analytics, ads)); }
        Remember("consent", "analytics=" + analytics + " ads=" + ads);
    }

    // ------------------------------------------------------------------ helpers

    static void Remember(string name, string text)
    {
        recent.Add(new Entry { time = DateTime.Now.ToString("HH:mm:ss"), name = name, text = text });
        if (recent.Count > TelemetryConfig.RecentEventsKept) recent.RemoveAt(0);
        try { Logged?.Invoke(); } catch (Exception e) { Debug.LogException(e); }
    }

    // Firebase names: letters, digits and _, starting with a letter, <= 40 chars.
    public static string Clean(string s)
    {
        if (string.IsNullOrEmpty(s)) return "unnamed";
        var sb = new StringBuilder(Math.Min(s.Length, 40));
        foreach (char ch in s.ToLowerInvariant())
        {
            if (sb.Length >= 40) break;
            sb.Append((ch >= 'a' && ch <= 'z') || (ch >= '0' && ch <= '9') || ch == '_' ? ch : '_');
        }
        if (sb.Length == 0 || !(sb[0] >= 'a' && sb[0] <= 'z')) sb.Insert(0, 'e');
        return sb.Length > 40 ? sb.ToString(0, 40) : sb.ToString();
    }

    static object Value(object v)
    {
        switch (v)
        {
            case null: return null;
            case string s: return s.Length > 100 ? s.Substring(0, 100) : s;   // Firebase: string values <= 100 chars
            case bool b: return b ? 1L : 0L;
            case int i: return (long)i;
            case long l: return l;
            case short sh: return (long)sh;
            case byte by: return (long)by;
            case float f: return Math.Round((double)f, 3);
            case double d: return Math.Round(d, 3);
            case Enum e: return e.ToString();
            default:
                string t = v.ToString();
                return t.Length > 100 ? t.Substring(0, 100) : t;
        }
    }

    public static string Format(object v) =>
        v is double d ? d.ToString("0.###", CultureInfo.InvariantCulture) : v is long l ? l.ToString(CultureInfo.InvariantCulture) : v?.ToString();

    static void Safe(Action a)
    {
        try { a(); }
        catch (Exception e) { Debug.LogWarning("[Telemetry] " + e.GetType().Name + ": " + e.Message); }
    }
}

// Debug backend: the console (editor / Development builds) and a JSON-lines file you can pull off a test phone
// (Xcode > Devices > Download Container, or adb pull /sdcard/Android/data/<package>/files/telemetry_log.jsonl).
// Release builds: does nothing.
public class DebugTelemetryBackend : ITelemetryBackend
{
    bool on, console, file;

    public void Init()
    {
        on = Telemetry.Verbose;
        console = on && TelemetryConfig.LogToConsole;
        file = on && TelemetryConfig.WriteLocalFile;
        if (!file) return;
        try
        {
            var fi = new FileInfo(Telemetry.LogFilePath);
            if (fi.Exists && fi.Length > 2 * 1024 * 1024) File.Copy(fi.FullName, fi.FullName + ".old", true);   // keep ~2 MB + one old file
            if (fi.Exists && fi.Length > 2 * 1024 * 1024) File.Delete(fi.FullName);
        }
        catch (Exception) { file = false; }
    }

    public void Event(string name, List<KeyValuePair<string, object>> ps)
    {
        if (!on) return;
        if (console)
        {
            var sb = new StringBuilder("[Telemetry] ").Append(name);
            foreach (var kv in ps) sb.Append("  ").Append(kv.Key).Append('=').Append(Telemetry.Format(kv.Value));
            Debug.Log(sb.ToString());
        }
        if (file)
        {
            var sb = new StringBuilder("{\"t\":\"").Append(DateTime.UtcNow.ToString("o")).Append("\",\"event\":\"").Append(name).Append('"');
            foreach (var kv in ps)
            {
                sb.Append(",\"").Append(kv.Key).Append("\":");
                if (kv.Value is string s) sb.Append('"').Append(s.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\n", " ")).Append('"');
                else sb.Append(Telemetry.Format(kv.Value));
            }
            Append(sb.Append('}').ToString());
        }
    }

    public void UserProperty(string name, string value)
    {
        if (console) Debug.Log("[Telemetry] user property " + name + " = " + value);
        if (file) Append("{\"t\":\"" + DateTime.UtcNow.ToString("o") + "\",\"user_property\":\"" + name + "\",\"value\":\"" + value + "\"}");
    }

    public void UserId(string id) { if (console) Debug.Log("[Telemetry] user id " + id); }
    public void CrashKey(string key, string value) { }
    public void Breadcrumb(string line) { }
    public void NonFatal(string type, string message, string stack) { }
    public void Consent(bool analytics, bool ads) { if (console) Debug.Log("[Telemetry] consent analytics=" + analytics + " ads=" + ads); }

    void Append(string line)
    {
        try { File.AppendAllText(Telemetry.LogFilePath, line + "\n"); }
        catch (Exception) { file = false; }
    }
}
