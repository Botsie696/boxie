using System.Reflection;
using UnityEngine;

/// <summary>
/// Editor-only test helpers for scene 3.13 tutorial (called from MCP while playing): a camera snapshot to a PNG,
/// a crop around the runner, a tap, and a one-line state report.
/// </summary>
public static class Tut313Shot
{
    /// <summary>Renders Camera.main at the game view's aspect (height capped) to `path`.</summary>
    public static string Snap(string path, int maxH = 1200)
    {
        Camera cam = Camera.main;
        if (cam == null) return "no camera";
        int w = Mathf.Max(64, Screen.width), h = Mathf.Max(64, Screen.height);
        float s = maxH / (float)h;   // up or down: the camera keeps its framing at the same aspect
        w = Mathf.RoundToInt(w * s); h = Mathf.RoundToInt(h * s);
        Texture2D tex = Render(cam, w, h);
        System.IO.File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        return path + " " + w + "x" + h;
    }

    /// <summary>Renders at full game-view size and crops a box of `boxH` px (and the screen's aspect) round the runner.</summary>
    public static string SnapRunner(string path, float boxFrac = 0.45f, float upFrac = 0.12f, int renderH = 1800)
    {
        Camera cam = Camera.main;
        var runner = Object.FindFirstObjectByType<CubeRailRunner>();
        if (cam == null || runner == null) return "no camera/runner";
        int sw = Mathf.Max(64, Screen.width), shh = Mathf.Max(64, Screen.height);
        int h = renderH, w = Mathf.RoundToInt(sw * (renderH / (float)shh));
        Texture2D full = Render(cam, w, h);
        Vector3 sp = cam.WorldToScreenPoint(runner.transform.position);
        sp.x *= w / (float)sw; sp.y *= h / (float)shh;
        int bh = Mathf.RoundToInt(h * boxFrac), bw = Mathf.Min(w, Mathf.RoundToInt(bh * 0.8f));
        int x0 = Mathf.Clamp(Mathf.RoundToInt(sp.x - bw * 0.5f), 0, w - bw);
        int y0 = Mathf.Clamp(Mathf.RoundToInt(sp.y - bh * (0.5f - upFrac)), 0, h - bh);
        var crop = new Texture2D(bw, bh, TextureFormat.RGB24, false);
        crop.SetPixels(full.GetPixels(x0, y0, bw, bh));
        crop.Apply();
        System.IO.File.WriteAllBytes(path, crop.EncodeToPNG());
        Object.DestroyImmediate(full);
        Object.DestroyImmediate(crop);
        return path + " crop " + bw + "x" + bh + " of " + w + "x" + h;
    }

    static Texture2D Render(Camera cam, int w, int h)
    {
        var rt = RenderTexture.GetTemporary(w, h, 24, RenderTextureFormat.ARGB32);
        RenderTexture prev = cam.targetTexture;
        cam.targetTexture = rt;
        cam.Render();
        cam.targetTexture = prev;
        var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
        RenderTexture a = RenderTexture.active;
        RenderTexture.active = rt;
        tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
        tex.Apply();
        RenderTexture.active = a;
        RenderTexture.ReleaseTemporary(rt);
        return tex;
    }

    public static void Tap(int dir)
    {
        var runner = Object.FindFirstObjectByType<CubeRailRunner>();
        if (runner != null) runner.SimulateTap(dir);
    }

    public static string State()
    {
        var runner = Object.FindFirstObjectByType<CubeRailRunner>();
        var gen = Object.FindFirstObjectByType<DynamicPathGenerator>();
        var tm = Object.FindFirstObjectByType<TutorialManager>();
        if (runner == null || gen == null) return "no runner/gen";
        string stage = "-", failing = "-";
        if (tm != null)
        {
            var bf = BindingFlags.Instance | BindingFlags.NonPublic;
            stage = typeof(TutorialManager).GetField("stage", bf)?.GetValue(tm)?.ToString();
            failing = typeof(TutorialManager).GetField("failing", bf)?.GetValue(tm)?.ToString();
        }
        int leg = gen.TutorialLegOf(gen.PlayerSegment);
        GameObject b = GameObject.Find("Tut313BuddyRig");
        string bs = b == null ? "none" : (b.activeInHierarchy ? "pos " + b.transform.position.ToString("F2") + " up " + b.transform.up.ToString("F1") : "hidden");
        int decoys = 0;
        foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsSortMode.None)) if (t.name.StartsWith("DecoyCube_Tut313")) decoys++;
        return "t " + Time.time.ToString("F1") + " ts " + Time.timeScale.ToString("F2") + " running " + TutorialManager.Running + " stage " + stage + " failing " + failing +
               " leg " + leg + " side " + runner.currentSideIndex + " flying " + runner.isFlying + " cube " + (runner.currentCube != null ? runner.currentCube.name : "-") +
               " runner " + runner.transform.position.ToString("F2") + " | buddy " + bs + " | fakeCubes " + decoys + " | screen " + Screen.width + "x" + Screen.height;
    }
}
