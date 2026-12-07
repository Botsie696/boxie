using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>
/// FIRST-RUN SHADER WARM-UP (2026-12-07). User: "when i freshly installed and played tutorial, the first leg when it
/// touched, the screen got stuck for 0.5s ... only on phone, release mode". On a fresh install an iPhone compiles every
/// shader variant + render set-up the first time it is drawn (later launches find them in iOS's shader cache). A probe of
/// the tutorial (FirstDrawProbe) showed what is drawn for the first time around the bridge's end and the first corner:
/// coins, the corner tree + tile, the turn chevrons, the turret obstacle, then the see-through "ghost" path blocks and tree
/// as the camera turns - each one a compile on the spot, mid-play.
///
/// Now, in the game scene's first frames while the BOSS GAMES splash still covers the screen (SplashGate.Holding - the
/// splash waits for calm frames before its iris opens, and for this), every set-up on the level's list is drawn ONCE,
/// as a tiny triangle in front of the game camera through the real render pipeline (Graphics.RenderMesh: same camera,
/// passes, targets and shadows as the real objects). So the compiles happen under the held logo and the tutorial plays
/// smooth. Only for the cold-start run into the game (a new player, or a RESET); a menu launch has its own warm-up
/// (ShaderWarmup's collections) and its own black curtain.
///
/// Lists: Resources/ShaderWarmup/FirstSight_LNN.asset (NN = the art level of level 1, StartLevelAB). Recorded in the
/// editor: Tools > Mobile Perf > Record First-Sight Lists (plays a fresh tutorial per start group).
/// </summary>
public class FirstSightWarmup : MonoBehaviour
{
    public const string ResourcePrefix = "ShaderWarmup/FirstSight_L";
    public static string ResourceName(int artLevel) => ResourcePrefix + artLevel.ToString("00");

    /// <summary>True while the warm-up is drawing (the splash keeps its logo up meanwhile, with its own cap).</summary>
    public static bool Busy { get; private set; }
    public static int LastDrawn { get; private set; }

    const int Frames = 2;   // each set-up is drawn on two frames (the first may meet a camera not placed yet)

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { Busy = false; LastDrawn = 0; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Hook()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode != LoadSceneMode.Single || !SplashGate.Holding || !SplashGate.IntoGame) return;
        if (!GameLaunchRequest.IsGameScene(scene.name) && scene.name != GameLaunchRequest.BranchTestScene) return;
        var list = Resources.Load<FirstSightList>(ResourceName(StartLevelAB.ArtLevel(1)));
        if (list == null || list.specs.Count == 0) return;
        Busy = true;
        var go = new GameObject("FirstSightWarmup");
        SceneManager.MoveGameObjectToScene(go, scene);
        go.AddComponent<FirstSightWarmup>().list = list;
    }

    FirstSightList list;
    readonly List<(Mesh mesh, Material mat, bool shadows)> items = new List<(Mesh, Material, bool)>();

    IEnumerator Start()
    {
        try { Build(); }
        catch (System.Exception e) { Debug.LogException(e); }
        for (int f = 0; f < Frames && items.Count > 0; f++)
        {
            DrawAll();
            yield return null;
        }
        LastDrawn = items.Count;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        Debug.Log("[FirstSightWarmup] drew " + items.Count + " shader set-ups of " + list.name + " under the splash");
#endif
        Busy = false;
        Destroy(gameObject);
    }

    void OnDestroy()
    {
        Busy = false;
        foreach (var it in items) { if (it.mesh != null) Destroy(it.mesh); if (it.mat != null) Destroy(it.mat); }
        items.Clear();
    }

    void Build()
    {
        var meshes = new Dictionary<string, Mesh>();
        foreach (FirstSightSpec s in list.specs)
        {
            Material mat = s.MakeMaterial();
            if (mat == null) continue;
            string key = string.Join(",", s.layout);
            if (!meshes.TryGetValue(key, out Mesh mesh)) meshes[key] = mesh = TriangleWith(s.layout);
            if (mesh == null) { Destroy(mat); continue; }
            items.Add((mesh, mat, s.castShadows));
        }
    }

    // A 3-vertex mesh with exactly this vertex layout (attribute formats, dimensions and streams), positions filled in.
    internal static Mesh TriangleWith(int[] q)
    {
        int n = q.Length / 4;
        var attrs = new VertexAttributeDescriptor[n];
        for (int i = 0; i < n; i++)
            attrs[i] = new VertexAttributeDescriptor((VertexAttribute)q[i * 4], (VertexAttributeFormat)q[i * 4 + 1], q[i * 4 + 2], q[i * 4 + 3]);
        var mesh = new Mesh { name = "FirstSightTri", hideFlags = HideFlags.DontSave };
        try { mesh.SetVertexBufferParams(3, attrs); }
        catch (System.Exception e) { Debug.LogWarning("[FirstSightWarmup] layout: " + e.Message); Destroy(mesh); return null; }
        for (int stream = 0; stream < 4; stream++)
        {
            int stride = mesh.GetVertexBufferStride(stream);
            if (stride <= 0) continue;
            var bytes = new byte[stride * 3];
            if (mesh.GetVertexAttributeStream(VertexAttribute.Position) == stream && mesh.GetVertexAttributeFormat(VertexAttribute.Position) == VertexAttributeFormat.Float32)
            {
                int off = mesh.GetVertexAttributeOffset(VertexAttribute.Position);
                Vector3[] p = { new Vector3(0f, 0f, 0f), new Vector3(0f, 1f, 0f), new Vector3(1f, 0f, 0f) };
                for (int v = 0; v < 3; v++)
                {
                    System.Buffer.BlockCopy(System.BitConverter.GetBytes(p[v].x), 0, bytes, v * stride + off, 4);
                    System.Buffer.BlockCopy(System.BitConverter.GetBytes(p[v].y), 0, bytes, v * stride + off + 4, 4);
                    System.Buffer.BlockCopy(System.BitConverter.GetBytes(p[v].z), 0, bytes, v * stride + off + 8, 4);
                }
            }
            mesh.SetVertexBufferData(bytes, 0, 0, bytes.Length, stream, MeshUpdateFlags.DontValidateIndices | MeshUpdateFlags.DontRecalculateBounds);
        }
        mesh.SetIndexBufferParams(3, IndexFormat.UInt16);
        mesh.SetIndexBufferData(new ushort[] { 0, 1, 2 }, 0, 0, 3, MeshUpdateFlags.DontRecalculateBounds);
        mesh.subMeshCount = 1;
        mesh.SetSubMesh(0, new SubMeshDescriptor(0, 3), MeshUpdateFlags.DontRecalculateBounds);
        mesh.bounds = new Bounds(new Vector3(0.5f, 0.5f, 0f), Vector3.one * 2f);
        return mesh;
    }

    void DrawAll()
    {
        var rig = FindFirstObjectByType<CameraParentRotator>();
        Camera cam = rig != null && rig.boomCamera != null ? rig.boomCamera : Camera.main;
        if (cam == null) return;
        int layer = 0;
        for (int l = 0; l < 32; l++) if ((cam.cullingMask & (1 << l)) != 0) { layer = l; break; }
        Transform ct = cam.transform;
        Vector3 at = ct.position + ct.forward * (Mathf.Max(cam.nearClipPlane, 0f) + 2f);
        Matrix4x4 m = Matrix4x4.TRS(at, ct.rotation, Vector3.one * 0.05f);
        var bounds = new Bounds(at, Vector3.one);
        foreach (var it in items)
        {
            var rp = new RenderParams(it.mat)
            {
                camera = cam,
                layer = layer,
                worldBounds = bounds,
                shadowCastingMode = it.shadows ? ShadowCastingMode.On : ShadowCastingMode.Off,
                receiveShadows = true,
            };
            Graphics.RenderMesh(rp, it.mesh, 0, m);
        }
    }
}
