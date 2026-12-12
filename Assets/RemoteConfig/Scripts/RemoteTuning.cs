using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using UnityEngine;
using UnityEngine.SceneManagement;

// REMOTE CONFIG front door: change tuning numbers for players already playing, with no app update.
// Values come from Firebase Remote Config (project bloop-ca080) when the FIREBASE_REMOTE_CONFIG define is on; until then
// (and on top, in the editor / Development builds) from a local override file. Nothing set remotely = the game exactly as built.
//
// Who changes them: RemoteConfig/rc.mjs at the project root (skill "remote-config") or the Firebase console.
// Every key, its built-in value and its safe range: RemoteConfig/catalog.json. Go-live steps: RemoteConfig/README.md.
//
// Keys (Firebase keys allow letters, digits and _ only):
//   diff_<field>   any public field of the game scene's DifficultyProfile (Scene3_12_CheckpointDifficulty, e.g. diff_firstLevelSpeedRise315)
//   auto_<field>   any public field of AutoTuning312 (Difficulty312.tuning, e.g. auto_stuckFrom)
//   fork_<name>    the 3.15 branch settings on the path generator: fork_chance -> forkChance (fork* fields only)
//   mode_*, ads_*  read by name where they are used (DifficultySettings312.FixedLevel, AdsConfig)
//   ab_<name>      A/B test label (A, B ...): reported to Analytics as the user property "ab" (e.g. ab=lvl1=B)
//   rc_rev         stamp written by rc.mjs on every publish (shows which publish a player had)
//
// When values change: never during play. The values are LOCKED for the session the first time the game scene uses them
// (scene load). A fetch that finishes before that (first launch: during the splash) is used at once; a later one is saved
// and used on the next launch. Applied only in the 3.15 game scene (the build's game scene); in the editor the
// ScriptableObject values are put back when play stops.
public static class RemoteTuning
{
    public interface IBackend { string Name { get; } void Fetch(Action<Dictionary<string, string>, string> done); }

    // ---- switches ----
    public static readonly bool UseFirebase = true;        // with FIREBASE_REMOTE_CONFIG: fetch from Firebase. false = local file only
    public const int FetchEveryMinutes = 60;               // store builds; Development builds fetch on every launch
    public const string GameScene = GameLaunchRequest.BranchTestScene;   // "MainScene prop camera 3.15"

    // ---- state ----
    static Dictionary<string, string> values = new Dictionary<string, string>();       // in use this session
    static Dictionary<string, string> local = new Dictionary<string, string>();        // local override file (editor / dev)
    static readonly Dictionary<string, float> floats = new Dictionary<string, float>();
    static readonly HashSet<string> warned = new HashSet<string>();
    static bool booted, locked;
    static IBackend backend;

    public static bool Locked => locked;
    /// <summary>Where this session's values came from: built-in (nothing set), cache (last launch's fetch), firebase (fetched now) [+ local].</summary>
    public static string Source { get; private set; } = "built-in";
    public static string BackendName => backend != null ? backend.Name : "none";
    public static string FetchStatus { get; private set; } = "not fetched";
    public static IReadOnlyDictionary<string, string> Values => values;
    /// <summary>"lvl1=B" style label of the A/B tests this player is in (the "ab" user property), "" when none.</summary>
    public static string AbTag { get; private set; } = "";
    public static string Rev => values.TryGetValue("rc_rev", out string r) ? r : "";

    public static string CachePath => Path.Combine(Application.persistentDataPath, "remote_config.json");
    public static string LocalOverridePath => Application.isEditor
        ? Path.GetFullPath(Path.Combine(Application.dataPath, "..", "RemoteConfig", "local_override.json"))
        : Path.Combine(Application.persistentDataPath, "remote_override.json");

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        values = new Dictionary<string, string>(); local = new Dictionary<string, string>();
        floats.Clear(); warned.Clear();
        booted = locked = false; backend = null;
        Source = "built-in"; FetchStatus = "not fetched"; AbTag = "";
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Boot()
    {
        if (booted) return;
        booted = true;
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
#if UNITY_EDITOR
        UnityEditor.EditorApplication.playModeStateChanged -= OnPlayMode;
        UnityEditor.EditorApplication.playModeStateChanged += OnPlayMode;
#endif
        var cached = ReadFlatJson(CachePath);
        if (Application.isEditor || Debug.isDebugBuild) local = ReadFlatJson(LocalOverridePath);
        Use(cached, cached.Count > 0 ? "cache" : "built-in");
        if (Verbose) Debug.Log("[RemoteConfig] boot: " + Source + " (" + values.Count + " values)" + (local.Count > 0 ? ", " + local.Count + " from " + LocalOverridePath : ""));

#if FIREBASE_REMOTE_CONFIG
        if (UseFirebase) backend = new FirebaseRemoteTuningBackend();
#endif
        if (backend != null)
        {
            FetchStatus = "fetching";
            try { backend.Fetch(OnFetched); }
            catch (Exception e) { FetchStatus = "error: " + e.Message; Debug.LogWarning("[RemoteConfig] fetch: " + e.Message); }
        }
    }

    static bool Verbose => Application.isEditor || Debug.isDebugBuild;

    // fresh = every remote value the backend has active now (null = the fetch failed: keep the cache as it is)
    static void OnFetched(Dictionary<string, string> fresh, string status)
    {
        FetchStatus = status;
        if (fresh == null) { if (Verbose) Debug.Log("[RemoteConfig] fetch: " + status + " - keeping " + Source); return; }
        WriteFlatJson(CachePath, fresh);
        if (!locked) Use(fresh, fresh.Count > 0 ? "firebase" : "built-in");
        if (Verbose) Debug.Log("[RemoteConfig] fetch: " + status + ", " + fresh.Count + " values" + (locked ? " - saved for the next launch (this session is locked)" : " - in use now"));
    }

    static void Use(Dictionary<string, string> remote, string source)
    {
        values = new Dictionary<string, string>(remote);
        foreach (var kv in local) values[kv.Key] = kv.Value;
        floats.Clear();
        Source = local.Count > 0 ? source + " + local" : source;
    }

    // ------------------------------------------------------------------ typed reads (never lock)

    public static bool Has(string key) => values.ContainsKey(key);

    public static float Float(string key, float builtIn, float min = float.MinValue, float max = float.MaxValue)
    {
        if (values.Count == 0) return builtIn;
        if (!floats.TryGetValue(key, out float v))
        {
            v = values.TryGetValue(key, out string s) && TryFloat(s, out float f) ? f : float.NaN;
            floats[key] = v;
        }
        return float.IsNaN(v) ? builtIn : Mathf.Clamp(v, min, max);
    }

    public static int Int(string key, int builtIn, int min = int.MinValue, int max = int.MaxValue)
    {
        float v = Float(key, float.NaN);
        return float.IsNaN(v) ? builtIn : Mathf.Clamp(Mathf.RoundToInt(v), min, max);
    }

    public static bool Bool(string key, bool builtIn) =>
        values.Count > 0 && values.TryGetValue(key, out string s) && TryBool(s, out bool b) ? b : builtIn;

    public static string Text(string key, string builtIn) =>
        values.Count > 0 && values.TryGetValue(key, out string s) ? s : builtIn;

    // ------------------------------------------------------------------ applying to the game

    /// <summary>Difficulty312.Awake: AutoTuning312 before Auto is built from it.</summary>
    public static void ApplyAuto(AutoTuning312 tuning, Scene scene)
    {
        if (tuning == null || !GameLaunchRequest.Is315Family(scene.name)) return;
        Lock();
        Apply(tuning, "auto_", null, null);
    }

    // sceneLoaded comes after the scene's Awakes and before its Starts (the first path is laid in Start).
    static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (!GameLaunchRequest.Is315Family(scene.name)) return;
        var gen = UnityEngine.Object.FindFirstObjectByType<DynamicPathGenerator>();
        if (gen == null) return;
        Lock();
        Apply(gen, "fork_", n => "fork" + char.ToUpperInvariant(n[0]) + n.Substring(1), null);
        DifficultyProfile p = gen.difficultyProfile != null ? gen.difficultyProfile : DifficultyProfile.Active;
        ApplyDiff(p);
        // start-level A/B group B: its lessons are paced by the profile as authored - give it the same values, so the
        // lessons stay identical to group A's under any diff_ change
        if (p is Scene310DifficultyProfile sp && sp.tutorialPace != null && sp.tutorialPace != p) ApplyDiff(sp.tutorialPace);
    }

    static void ApplyDiff(DifficultyProfile p)
    {
        if (p != null && Apply(p, "diff_", null, p) > 0)
        {
            // the profiles cache per-level numbers (cleared in OnValidate / OnEnable)
            MethodInfo m = p.GetType().GetMethod("OnValidate", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            try { m?.Invoke(p, null); } catch (Exception e) { Debug.LogWarning("[RemoteConfig] profile refresh: " + e.Message); }
        }
    }

    static void Lock()
    {
        if (locked) return;
        locked = true;
        var ab = new List<string>();
        foreach (var kv in values)
            if (kv.Key.StartsWith("ab_", StringComparison.Ordinal) && !string.IsNullOrEmpty(kv.Value)
                && kv.Key != "ab_" + StartLevelAB.TestName)   // that test's group is the app's own (below)
                ab.Add(kv.Key.Substring(3) + "=" + kv.Value);
        // the start-level A/B/C is assigned in the app (StartLevelAB: new installs, sticky): start=A / start=B / start=C
        string startAb = StartLevelAB.Label;
        if (startAb.Length > 0) ab.Add(startAb);
        ab.Sort(StringComparer.Ordinal);
        AbTag = string.Join(",", ab);
        Telemetry.SetUserProperty("ab", AbTag.Length > 0 ? AbTag : "none");
        Telemetry.Event("remote_config", ("source", Source), ("values", values.Count), ("ab", AbTag.Length > 0 ? AbTag : "none"),
            ("rev", Rev.Length > 0 ? Rev : "none"), ("fetch", FetchStatus));
        if (Verbose)
        {
            var sb = new StringBuilder();
            foreach (var kv in values) sb.Append(sb.Length > 0 ? ", " : "").Append(kv.Key).Append('=').Append(kv.Value);
            Debug.Log("[RemoteConfig] locked for this session: " + Source + (AbTag.Length > 0 ? ", ab " + AbTag : "") + (sb.Length > 0 ? " - " + sb : " - nothing set, the game as built"));
        }
    }

    /// <summary>Sets every public field of target named by a key "prefix + name" (name mapped by fieldName). Clamped to the
    /// field's [Range] / [Min]. Returns how many fields were set.</summary>
    static int Apply(object target, string prefix, Func<string, string> fieldName, UnityEngine.Object restoreInEditor)
    {
        int n = 0;
        foreach (var kv in values)
        {
            if (!kv.Key.StartsWith(prefix, StringComparison.Ordinal) || kv.Key.Length == prefix.Length) continue;
            string name = kv.Key.Substring(prefix.Length);
            if (fieldName != null) name = fieldName(name);
            FieldInfo f = target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.Public);
            if (f == null || f.IsInitOnly || f.IsLiteral) { Warn(kv.Key, "no field " + name + " on " + target.GetType().Name); continue; }
            if (!TryConvert(kv.Value, f, out object v)) { Warn(kv.Key, "cannot read '" + kv.Value + "' as " + f.FieldType.Name); continue; }
            object old = f.GetValue(target);
            if (Equals(old, v)) continue;
#if UNITY_EDITOR
            if (restoreInEditor != null) Remember(restoreInEditor, f, old);
#endif
            f.SetValue(target, v);
            n++;
            if (Verbose) Debug.Log("[RemoteConfig] " + target.GetType().Name + "." + name + " " + Format(old) + " -> " + Format(v));
        }
        return n;
    }

    static void Warn(string key, string why)
    {
        if (warned.Add(key)) Debug.LogWarning("[RemoteConfig] " + key + " ignored: " + why);
    }

    static bool TryConvert(string s, FieldInfo f, out object v)
    {
        v = null;
        Type t = f.FieldType;
        if (t == typeof(float))
        {
            if (!TryFloat(s, out float x)) return false;
            var r = f.GetCustomAttribute<RangeAttribute>();
            if (r != null) x = Mathf.Clamp(x, r.min, r.max);
            var m = f.GetCustomAttribute<MinAttribute>();
            if (m != null) x = Mathf.Max(x, m.min);
            v = x; return true;
        }
        if (t == typeof(int))
        {
            if (!TryFloat(s, out float x)) return false;
            int i = Mathf.RoundToInt(x);
            var r = f.GetCustomAttribute<RangeAttribute>();
            if (r != null) i = Mathf.Clamp(i, Mathf.CeilToInt(r.min), Mathf.FloorToInt(r.max));
            var m = f.GetCustomAttribute<MinAttribute>();
            if (m != null) i = Mathf.Max(i, Mathf.CeilToInt(m.min));
            v = i; return true;
        }
        if (t == typeof(bool)) { if (!TryBool(s, out bool b)) return false; v = b; return true; }
        if (t == typeof(string)) { v = s; return true; }
        if (t.IsEnum)
        {
            try { v = TryFloat(s, out float x) ? Enum.ToObject(t, Mathf.RoundToInt(x)) : Enum.Parse(t, s.Trim(), true); return true; }
            catch { return false; }
        }
        if (t == typeof(float[]) || t == typeof(int[]))
        {
            string[] parts = s.Trim().TrimStart('[').TrimEnd(']').Split(',');
            var fl = new List<float>();
            foreach (string p in parts) { if (p.Trim().Length == 0) continue; if (!TryFloat(p, out float x)) return false; fl.Add(x); }
            if (fl.Count == 0) return false;
            if (t == typeof(float[])) v = fl.ToArray();
            else { var ia = new int[fl.Count]; for (int i = 0; i < ia.Length; i++) ia[i] = Mathf.RoundToInt(fl[i]); v = ia; }
            return true;
        }
        return false;
    }

    static bool TryFloat(string s, out float f) =>
        float.TryParse(s.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out f) && !float.IsNaN(f) && !float.IsInfinity(f);

    static bool TryBool(string s, out bool b)
    {
        string t = s.Trim().ToLowerInvariant();
        if (t == "true" || t == "1" || t == "yes" || t == "on") { b = true; return true; }
        if (t == "false" || t == "0" || t == "no" || t == "off") { b = false; return true; }
        b = false; return false;
    }

    static string Format(object o)
    {
        if (o is float f) return f.ToString("0.###", CultureInfo.InvariantCulture);
        if (o is Array a) { var p = new List<string>(); foreach (object x in a) p.Add(Format(x)); return "[" + string.Join(",", p) + "]"; }
        return o != null ? o.ToString() : "null";
    }

#if UNITY_EDITOR
    // Assets changed in play mode stay changed in the editor: put them back when play stops.
    static readonly List<(UnityEngine.Object target, FieldInfo field, object value)> originals = new List<(UnityEngine.Object, FieldInfo, object)>();

    static void Remember(UnityEngine.Object target, FieldInfo f, object old)
    {
        foreach (var o in originals) if (o.target == target && o.field == f) return;
        originals.Add((target, f, old));
    }

    static void OnPlayMode(UnityEditor.PlayModeStateChange s)
    {
        if (s != UnityEditor.PlayModeStateChange.ExitingPlayMode || originals.Count == 0) return;
        foreach (var o in originals) if (o.target != null) o.field.SetValue(o.target, o.value);
        Debug.Log("[RemoteConfig] put back " + originals.Count + " asset values changed in play mode");
        originals.Clear();
    }
#endif

    // ------------------------------------------------------------------ flat JSON files { "key": value, ... }

    public static Dictionary<string, string> ReadFlatJson(string path)
    {
        var d = new Dictionary<string, string>();
        try
        {
            if (!File.Exists(path)) return d;
            string s = File.ReadAllText(path);
            int i = s.IndexOf('{') + 1;
            if (i <= 0) return d;
            while (i < s.Length)
            {
                i = Skip(s, i);
                if (i >= s.Length || s[i] == '}') break;
                if (s[i] == ',') { i++; continue; }
                string key = ReadString(s, ref i);
                i = Skip(s, i);
                if (i >= s.Length || s[i] != ':') break;
                i = Skip(s, i + 1);
                string val;
                if (s[i] == '"') val = ReadString(s, ref i);
                else
                {
                    int start = i, depth = 0;
                    while (i < s.Length && (depth > 0 || (s[i] != ',' && s[i] != '}')))
                    {
                        if (s[i] == '[') depth++; else if (s[i] == ']') depth--;
                        i++;
                    }
                    val = s.Substring(start, i - start).Trim();
                }
                if (key.Length > 0 && !key.StartsWith("//", StringComparison.Ordinal) && val != "null") d[key] = val;
            }
        }
        catch (Exception e) { Debug.LogWarning("[RemoteConfig] could not read " + path + ": " + e.Message); }
        return d;
    }

    static int Skip(string s, int i)
    {
        while (i < s.Length && char.IsWhiteSpace(s[i])) i++;
        return i;
    }

    static string ReadString(string s, ref int i)
    {
        var sb = new StringBuilder();
        i++;   // opening quote
        while (i < s.Length && s[i] != '"')
        {
            if (s[i] == '\\' && i + 1 < s.Length)
            {
                i++;
                char c = s[i];
                if (c == 'n') sb.Append('\n');
                else if (c == 't') sb.Append('\t');
                else if (c == 'u' && i + 4 < s.Length) { sb.Append((char)Convert.ToInt32(s.Substring(i + 1, 4), 16)); i += 4; }
                else sb.Append(c);
            }
            else sb.Append(s[i]);
            i++;
        }
        i++;   // closing quote
        return sb.ToString();
    }

    static void WriteFlatJson(string path, Dictionary<string, string> d)
    {
        try
        {
            var sb = new StringBuilder("{\n");
            int n = 0;
            foreach (var kv in d)
            {
                sb.Append("  \"").Append(Escape(kv.Key)).Append("\": \"").Append(Escape(kv.Value)).Append('"');
                sb.Append(++n < d.Count ? ",\n" : "\n");
            }
            sb.Append("}\n");
            File.WriteAllText(path, sb.ToString());
        }
        catch (Exception e) { Debug.LogWarning("[RemoteConfig] could not save " + path + ": " + e.Message); }
    }

    static string Escape(string s) => s.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\n", "\\n");
}
