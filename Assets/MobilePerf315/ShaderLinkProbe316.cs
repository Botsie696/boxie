using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>
/// DIAGNOSTIC (2026-12-08, Galaxy S25 / Adreno 830: "Failed to link shaders / Pipeline create failed" every few seconds,
/// the app stuck under the splash, native heap growing to 4+ GB). Development builds on Android only (or ForceOn): after
/// each scene loads, every material in it is drawn once, alone, into a small target; the draw is timed (a pipeline the
/// driver compiles takes long, one it cannot link takes seconds and draws nothing) and the target is read back to see
/// whether anything was drawn. One line per material in logcat: "[LinkProbe] ...". Release / store builds: never runs.
/// </summary>
public class ShaderLinkProbe316 : MonoBehaviour
{
    public static bool ForceOn;
    static readonly HashSet<string> seen = new HashSet<string>();
    static ShaderLinkProbe316 instance;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        bool on = ForceOn || (Debug.isDebugBuild && Application.platform == RuntimePlatform.Android);
        if (!on || instance != null) return;
        var go = new GameObject("ShaderLinkProbe316");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<ShaderLinkProbe316>();
        Debug.Log("[LinkProbe] on: " + SystemInfo.graphicsDeviceName + " / " + SystemInfo.graphicsDeviceVersion + " / " + SystemInfo.graphicsDeviceType);
    }

    readonly Queue<Scene> pending = new Queue<Scene>();
    bool busy;

    void OnEnable()
    {
        SceneManager.sceneLoaded += OnLoaded;
        pending.Enqueue(SceneManager.GetActiveScene());
    }

    void OnDisable() => SceneManager.sceneLoaded -= OnLoaded;

    void OnLoaded(Scene s, LoadSceneMode m) => pending.Enqueue(s);

    void Update()
    {
        if (!busy && pending.Count > 0) StartCoroutine(Probe(pending.Dequeue()));
    }

    IEnumerator Probe(Scene scene)
    {
        busy = true;
        yield return null;   // let the scene's Awake / Start make their runtime materials
        yield return null;
        var mats = new List<Material>();
        var keys = new HashSet<Material>();
        foreach (Renderer r in FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (r == null) continue;
            foreach (Material m in r.sharedMaterials)
                if (m != null && m.shader != null && keys.Add(m)) mats.Add(m);
        }
        Debug.Log("[LinkProbe] scene " + scene.name + ": " + mats.Count + " materials");

        var rt = new RenderTexture(16, 16, 24, RenderTextureFormat.ARGB32) { name = "LinkProbeRT" };
        rt.Create();
        var read = new Texture2D(16, 16, TextureFormat.RGBA32, false);
        Mesh quad = MakeQuad();
        var cmd = new CommandBuffer { name = "LinkProbe" };
        Color clear = new Color(0.1234f, 0.4567f, 0.7891f, 0.5f);
        int ok = 0, empty = 0, slow = 0;
        var worst = new List<string>();

        foreach (Material m in mats)
        {
            if (m == null) continue;
            string kw = string.Join(" ", m.shaderKeywords);
            string id = m.shader.name + "|" + kw;
            if (!seen.Add(id)) continue;
            for (int p = 0; p < m.passCount; p++)
            {
                string pass = m.GetPassName(p);
                if (pass == "ShadowCaster" || pass == "DepthOnly" || pass == "DepthNormals" || pass == "Meta" || pass == "MotionVectors"
                    || pass == "Universal2D" || pass == "DepthNormalsOnly" || pass == "SceneSelectionPass" || pass == "Picking") continue;
                double t0 = Time.realtimeSinceStartupAsDouble;
                cmd.Clear();
                cmd.SetRenderTarget(rt);
                cmd.ClearRenderTarget(true, true, clear);
                cmd.SetViewProjectionMatrices(Matrix4x4.identity, Matrix4x4.identity);
                cmd.DrawMesh(quad, Matrix4x4.identity, m, 0, p);
                Graphics.ExecuteCommandBuffer(cmd);
                RenderTexture prev = RenderTexture.active;
                RenderTexture.active = rt;
                read.ReadPixels(new Rect(0, 0, 16, 16), 0, 0, false);
                read.Apply(false);
                RenderTexture.active = prev;
                double ms = (Time.realtimeSinceStartupAsDouble - t0) * 1000.0;
                Color c = read.GetPixel(8, 8);
                bool drew = Mathf.Abs(c.r - clear.r) > 0.01f || Mathf.Abs(c.g - clear.g) > 0.01f || Mathf.Abs(c.b - clear.b) > 0.01f;
                if (drew) ok++; else empty++;
                if (ms > 400) slow++;
                string line = (ms > 400 ? "SLOW " : "") + (drew ? "drew " : "NOTHING ") + ms.ToString("F0") + " ms  " + m.shader.name + " / " + m.name + " pass " + p + " " + pass + " [" + kw + "]";
                Debug.Log("[LinkProbe] " + line);
                if (ms > 400 || !drew) worst.Add(line);
                yield return null;
            }
        }
        var sb = new StringBuilder("[LinkProbe] SUMMARY " + scene.name + ": drew " + ok + ", nothing " + empty + ", slow " + slow);
        foreach (string w in worst) sb.Append("\n  ").Append(w);
        Debug.Log(sb.ToString());
        cmd.Release();
        rt.Release();
        Destroy(rt); Destroy(read); Destroy(quad);
        busy = false;
    }

    static Mesh MakeQuad()
    {
        var q = new Mesh { name = "LinkProbeQuad" };
        q.vertices = new[] { new Vector3(-1, -1, 0.5f), new Vector3(1, -1, 0.5f), new Vector3(1, 1, 0.5f), new Vector3(-1, 1, 0.5f) };
        q.normals = new[] { Vector3.back, Vector3.back, Vector3.back, Vector3.back };
        q.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) };
        q.colors = new[] { Color.white, Color.white, Color.white, Color.white };
        q.tangents = new[] { new Vector4(1, 0, 0, 1), new Vector4(1, 0, 0, 1), new Vector4(1, 0, 0, 1), new Vector4(1, 0, 0, 1) };
        q.triangles = new[] { 0, 2, 1, 0, 3, 2, 0, 1, 2, 0, 2, 3 };   // both windings: culling never hides it
        q.bounds = new Bounds(Vector3.zero, Vector3.one * 1000f);
        return q;
    }
}
