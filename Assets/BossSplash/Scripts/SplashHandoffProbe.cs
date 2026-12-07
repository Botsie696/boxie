#if UNITY_EDITOR
using System.Collections;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

/// <summary>
/// EDITOR ONLY: records the BOSS GAMES splash -> first-run game hand-off (SplashMatchCut close-up, the candy starter
/// bridge, the music landing on the splash's closing note) so it can be judged without watching it live.
///   SplashHandoffProbe.Arm(dir) in edit mode, then enter Play on the BossSplash scene (a new player: TutorialCompleted
///   cleared). It writes to `dir`: shots (hold + times after the iris starts to open, named by the real time), a per-frame
///   log of the camera / runner / bridge for the first seconds, audio.wav (the final mix from the hold on) and report.txt.
///   drive = true adds Tut2026Probe after the opening, so the side rolls get tapped and the bridge release is shot too.
/// One shot: Arm is cleared as play starts.
/// </summary>
[DefaultExecutionOrder(3000)]
public class SplashHandoffProbe : MonoBehaviour
{
    const string Key = "SplashHandoffProbe.Dir";
    public string dir;
    public bool drive;
    public float[] times = { 0f, 0.1f, 0.2f, 0.3f, 0.45f, 0.65f, 0.9f, 1.2f, 1.6f, 2.1f, 2.8f, 4f, 6f };
    public int shotWidth = 432;

    public static void Arm(string dir, bool drive = false, string times = "")
    {
        UnityEditor.EditorPrefs.SetString(Key, dir);
        UnityEditor.EditorPrefs.SetBool(Key + ".Drive", drive);
        UnityEditor.EditorPrefs.SetString(Key + ".Times", times ?? "");
        Debug.Log("[SplashProbe] armed -> " + dir + (drive ? " (drive)" : ""));
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Boot()
    {
        string d = UnityEditor.EditorPrefs.GetString(Key, "");
        if (string.IsNullOrEmpty(d)) return;
        UnityEditor.EditorPrefs.DeleteKey(Key);
        var go = new GameObject("SplashHandoffProbe");
        DontDestroyOnLoad(go);
        var p = go.AddComponent<SplashHandoffProbe>();
        p.dir = d;
        p.drive = UnityEditor.EditorPrefs.GetBool(Key + ".Drive", false);
        string t = UnityEditor.EditorPrefs.GetString(Key + ".Times", "");
        if (!string.IsNullOrEmpty(t))
        {
            string[] parts = t.Split(',');
            p.times = new float[parts.Length];
            for (int i = 0; i < parts.Length; i++) float.TryParse(parts[i], NumberStyles.Float, CultureInfo.InvariantCulture, out p.times[i]);
        }
    }

    readonly StringBuilder log = new StringBuilder();
    float revealAt = -1f, holdShotAt = -1f;
    bool sawHolding, audioOn, released, done;
    double audioBeginDsp, landDsp, revealDsp;
    int shot;
    float releaseAt = -1f;
    CubeRailRunner runner;
    DynamicPathGenerator gen;

    void Start()
    {
        Directory.CreateDirectory(dir);
        foreach (string f in Directory.GetFiles(dir)) File.Delete(f);
        Line("probe start, frame " + Time.frameCount + ", tutorial done " + TutorialManager.Completed + ", A/B " + StartLevelAB.Describe());
        StartCoroutine(Run());
    }

    void Line(string s) => log.Append(Time.realtimeSinceStartup.ToString("0.000", CultureInfo.InvariantCulture)).Append("  ").AppendLine(s);

    IEnumerator Run()
    {
        float t0 = Time.realtimeSinceStartup;
        // Play entered on another scene (the editor's open scene): start over from the splash, as a cold start does -
        // without the music player the first scene made (it is made again, held under the splash).
        if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().name != BossSplash.SceneName)
        {
            yield return null;
            if (GameAudio.I != null) Destroy(GameAudio.I.gameObject);
            Line("play started on " + UnityEngine.SceneManagement.SceneManager.GetActiveScene().name + " - loading the splash");
            UnityEngine.SceneManagement.SceneManager.LoadScene(BossSplash.SceneName);
        }
        // the hold: the finished logo
        while (!SplashGate.HasFocus)
        {
            if (SplashGate.Holding) sawHolding = true;
            if (Time.realtimeSinceStartup > t0 + 60f) { Line("no splash focus within 60 s"); Finish(); yield break; }
            yield return null;
        }
        Line("screen " + Screen.width + "x" + Screen.height);
        Line("focus " + SplashGate.Focus.ToString("F3") + " totem height " + SplashGate.FocusHeight.ToString("F3") + " intoGame " + SplashGate.IntoGame);
        yield return Shot("hold");
        // the audio: from when the game scene is in (its camera's listener is the live one; the splash's goes with it)
        while (SplashGate.Holding && UnityEngine.SceneManagement.SceneManager.GetActiveScene().name == BossSplash.SceneName) yield return null;
        if (AutoPlayHotkey.IsOn) { AutoPlayHotkey.Toggle(); Line("auto-play was on - switched off for a clean run"); }
        AudioCapture.Begin(14f);
        audioBeginDsp = AudioSettings.dspTime;
        audioOn = true;
        Line("audio capture from scene " + UnityEngine.SceneManagement.SceneManager.GetActiveScene().name + (SplashGate.Holding ? " (under the splash)" : " (splash already open!)"));

        while (SplashGate.Holding) yield return null;
        revealAt = Time.unscaledTime;
        revealDsp = AudioSettings.dspTime;
        landDsp = SplashGate.LandDsp;
        Line("reveal; dsp " + revealDsp.ToString("0.0000") + " land dsp " + landDsp.ToString("0.0000"));
        foreach (float t in times)
        {
            while (Time.unscaledTime - revealAt < t) yield return null;
            yield return Shot("r" + ((int)((Time.unscaledTime - revealAt) * 1000f)).ToString("0000"));
        }
        if (drive)
        {
            var tp = gameObject.AddComponent<Tut2026Probe>();
            tp.dir = Path.Combine(dir, "tut");
            tp.shots = false;
            Directory.CreateDirectory(tp.dir);
            Line("driving the lessons (Tut2026Probe)");
            float until = Time.unscaledTime + 40f;
            while (!released && Time.unscaledTime < until) yield return null;
            if (released)
            {
                foreach (float t in new[] { 0f, 0.15f, 0.3f, 0.5f, 0.8f, 1.3f, 2f })
                {
                    while (Time.unscaledTime - releaseAt < t) yield return null;
                    yield return Shot("x" + ((int)((Time.unscaledTime - releaseAt) * 1000f)).ToString("0000"));
                }
                float corner = Time.unscaledTime + 6f;
                while (Time.unscaledTime < corner) yield return null;
                yield return Shot("y_later");
            }
            else Line("no bridge release within 40 s");
        }
        Finish();
    }

    void LateUpdate()
    {
        if (done) return;
        if (runner == null) runner = FindFirstObjectByType<CubeRailRunner>();
        if (gen == null) gen = FindFirstObjectByType<DynamicPathGenerator>();
        if (!released && gen != null && gen.tutorialBridgeLearned && revealAt >= 0f)
        {
            released = true;
            releaseAt = Time.unscaledTime;
            Line("bridge released");
        }
        float since = revealAt >= 0f ? Time.unscaledTime - revealAt : -1f;
        bool logNow = (revealAt < 0f && SplashGate.HasFocus) || (since >= 0f && since < 3.5f) || (releaseAt >= 0f && Time.unscaledTime - releaseAt < 1.5f);
        if (!logNow) return;
        Camera cam = Camera.main;
        var sb = new StringBuilder();
        sb.Append("t ").Append(since.ToString("0.000"));
        if (cam != null)
        {
            sb.Append(" ortho ").Append(cam.orthographicSize.ToString("0.00"));
            if (runner != null)
            {
                Vector3 vp = cam.WorldToViewportPoint(runner.transform.position);
                sb.Append(" runnerVP ").Append(vp.x.ToString("0.000")).Append(',').Append(vp.y.ToString("0.000"));
            }
            var cut = cam.GetComponentInParent<SplashMatchCut>();
            sb.Append(cut != null ? " cut z0 " + cut.StartZoom.ToString("0.000") : " cut -");
        }
        if (runner != null) sb.Append(" speed ").Append(runner.forwardSpeed.ToString("0.00"));
        if (gen != null)
        {
            var seg = gen.TutorialSegment(0);
            if (seg != null)
            {
                int hidden = 0, small = 0, n = 0;
                foreach (GameObject c in seg.cubes)
                {
                    if (c == null) continue;
                    Transform v = c.transform.Find("PathVisual");
                    if (v == null) continue;
                    n++;
                    var r = v.GetComponent<Renderer>();
                    if (r != null && !r.enabled) hidden++;
                    else if (v.localScale.x < 0.98f || v.localScale.x > 1.02f) small++;
                }
                sb.Append(" bridge ").Append(n).Append(" hidden ").Append(hidden).Append(" popping/shrunk ").Append(small);
            }
        }
        var ga = GameAudio.I;
        if (ga != null) sb.Append(" music ").Append(ga.MusicPlaying ? "on" : "off").Append(ga.IntroSource != null && ga.IntroSource.isPlaying ? " intro " + ga.IntroSource.time.ToString("0.000") : "");
        Line(sb.ToString());
    }

    IEnumerator Shot(string name)
    {
        yield return new WaitForEndOfFrame();
        Texture2D tex = ScreenCapture.CaptureScreenshotAsTexture();
        if (tex == null) yield break;
        int f = Mathf.Max(1, Mathf.CeilToInt(tex.width / (float)Mathf.Max(64, shotWidth)));
        int w = tex.width / f, h = tex.height / f;
        Color32[] src = tex.GetPixels32();
        var dst = new Color32[w * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int r = 0, g = 0, b = 0;
                for (int dy = 0; dy < f; dy++)
                    for (int dx = 0; dx < f; dx++)
                    {
                        Color32 c = src[(y * f + dy) * tex.width + x * f + dx];
                        r += c.r; g += c.g; b += c.b;
                    }
                int nn = f * f;
                dst[y * w + x] = new Color32((byte)(r / nn), (byte)(g / nn), (byte)(b / nn), 255);
            }
        Destroy(tex);
        var outTex = new Texture2D(w, h, TextureFormat.RGB24, false);
        outTex.SetPixels32(dst);
        outTex.Apply();
        string file = (shot++).ToString("00") + "_" + name + ".png";
        File.WriteAllBytes(Path.Combine(dir, file), outTex.EncodeToPNG());
        Destroy(outTex);
        Line("shot " + file);
    }

    void Finish()
    {
        if (done) return;
        done = true;
        if (audioOn)
        {
            Line("audio: begin dsp " + audioBeginDsp.ToString("0.0000") + ", reveal at +" + (revealDsp - audioBeginDsp).ToString("0.000") +
                 " s, land at +" + (landDsp > 0 ? (landDsp - audioBeginDsp).ToString("0.000") : "?") + " s; " + AudioCapture.Save(Path.Combine(dir, "audio.wav")));
        }
        File.WriteAllText(Path.Combine(dir, "report.txt"), log.ToString());
        Debug.Log("[SplashProbe] done -> " + dir);
    }

    void OnDestroy() { if (!done && log.Length > 0) Finish(); }
}
#endif
