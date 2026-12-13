using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// 3.16 ANDROID (2026-12-08). The leg shader (PixelCheckpoint/FlatFaceBlockPixel) carries every level's leg design in one
/// program; on Adreno (Galaxy S25) its ~1.4 MB SPIR-V fragment fails to link - no legs, stalls, leaked memory.
/// On Android the shader is built only as LEGSPLIT_ON variants: the base code + toon / pixel / voxel (small, always in)
/// + one design in slot A (LDA_*) + one in slot B (LDB_*) - the two sides of a door wipe. Just before each camera renders,
/// this reads the same look globals the shader reads (_SbLook.. _SrLook, _NlLook) and turns on the slot keywords of the
/// designs showing, so every pixel is drawn by the same code as the full program. LegSplitStripper316 keeps the singles and
/// the pairs listed in <see cref="LegSplitPairs316.Pairs"/> (doors of the level sets); an unlisted pair falls back to the
/// side the runner is on. Everywhere else (iOS, editor) nothing happens unless <see cref="ForceOn"/> is set.
/// </summary>
public sealed class LegDesignKeywords316 : MonoBehaviour
{
    public const string SplitKeyword = "LEGSPLIT_ON";
    /// <summary>The designs that have a slot keyword; index 0 = none. NLC = classic neon levels 1-7, NL8..NL22 = _NlLook level.</summary>
    public static readonly string[] Options =
        { "", "SB", "FL", "PC", "SP", "SR", "NLC", "NL8", "NL9", "NL10", "NL11", "NL12", "NL13", "NL14", "NL15", "NL16", "NL17", "NL18", "NL19", "NL20", "NL21", "NL22" };

    /// <summary>Editor / test: drive the split variants outside Android too.</summary>
    public static bool ForceOn;
    public static bool Running => instance != null;
    /// <summary>Last slots set ("A+B"), for probes / logs.</summary>
    public static string Current { get; private set; } = "";
    /// <summary>Times a pair was not built and one side was dropped (should stay 0).</summary>
    public static int Fallbacks { get; private set; }

    static LegDesignKeywords316 instance;
    static readonly int[] ClassicIds =
    {
        Shader.PropertyToID("_SbLook"), Shader.PropertyToID("_FlLook"), Shader.PropertyToID("_PcLook"),
        Shader.PropertyToID("_SpLook"), Shader.PropertyToID("_SrLook"),
    };
    static readonly int NlId = Shader.PropertyToID("_NlLook");
    static GlobalKeyword[] slotA, slotB;
    static GlobalKeyword split;
    static int lastA = -1, lastB = -1;

    static bool Wanted =>
#if UNITY_ANDROID && !UNITY_EDITOR
        true;
#elif UNITY_EDITOR
        ForceOn || EditorFast;
#else
        ForceOn;
#endif

    /// <summary>EDITOR PLAY (2026-12-12): the split variants instead of the full program. The full program is every level's
    /// leg design in one fragment; on Windows the editor compiles it with FXC (D3D11), whose optimiser needs 3-4 minutes
    /// after any leg-include edit - and every domain reload (a script change, pressing Play) waits for that compile
    /// ("Reloading Domain" for minutes, CreateAndSetChildDomain ~200 s in Editor.log). FXC cannot skip optimising it
    /// (X4505: over 4096 temp registers). A split variant (base + the two designs on screen) compiles in seconds and draws
    /// the same pixels (it is what Android phones run). Tools > Mobile Perf > Editor Play: Fast Leg Shader toggles it
    /// (EditorPrefs; off = the full program, as iPhone draws it).</summary>
    public const string EditorFastPref = "LegSplit.EditorFast";
#if UNITY_EDITOR
    public static bool EditorFast => UnityEditor.EditorPrefs.GetBool(EditorFastPref, true);
#else
    public static bool EditorFast => false;
#endif

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Boot()
    {
        lastA = lastB = -1;
        Current = "";
        Fallbacks = 0;
        if (Wanted) Start316();
    }

    /// <summary>Start driving the keywords (called at boot on Android; editor tests call it after setting ForceOn).</summary>
    public static void Start316()
    {
        if (instance != null) return;
        var go = new GameObject("LegDesignKeywords316") { hideFlags = HideFlags.HideAndDontSave };
        if (Application.isPlaying) DontDestroyOnLoad(go);
        instance = go.AddComponent<LegDesignKeywords316>();
    }

    /// <summary>Stop and go back to the full program (editor tests).</summary>
    public static void Stop316()
    {
        if (instance == null) return;
        if (Application.isPlaying) Destroy(instance.gameObject);
        else DestroyImmediate(instance.gameObject);
    }

    static void MakeKeywords()
    {
        if (slotA != null) return;
        slotA = new GlobalKeyword[Options.Length];
        slotB = new GlobalKeyword[Options.Length];
        for (int i = 1; i < Options.Length; i++)
        {
            slotA[i] = GlobalKeyword.Create("LDA_" + Options[i]);
            slotB[i] = GlobalKeyword.Create("LDB_" + Options[i]);
        }
        split = GlobalKeyword.Create(SplitKeyword);
    }

    void OnEnable()
    {
        MakeKeywords();
        Shader.EnableKeyword(split);
        lastA = lastB = -1;
        RenderPipelineManager.beginCameraRendering += OnBeginCamera;
        Apply();
    }

    void OnDisable()
    {
        RenderPipelineManager.beginCameraRendering -= OnBeginCamera;
        Shader.DisableKeyword(split);
        for (int i = 1; i < Options.Length; i++) { Shader.DisableKeyword(slotA[i]); Shader.DisableKeyword(slotB[i]); }
        lastA = lastB = -1;
        Current = "";
        if (instance == this) instance = null;
    }

    void OnDestroy() { if (instance == this) instance = null; }

    // Others (the menu dioramas) swap globals per camera in their own beginCameraRendering; subscribing again every frame
    // keeps this one last, so it sees the values that camera draws with.
    void LateUpdate()
    {
        RenderPipelineManager.beginCameraRendering -= OnBeginCamera;
        RenderPipelineManager.beginCameraRendering += OnBeginCamera;
    }

    static void OnBeginCamera(ScriptableRenderContext ctx, Camera cam) => Apply();

    static int NeonOption(float level)
    {
        int L = (int)(level + 0.5f);
        if (L < 1) return 0;
        if (L >= 8 && L <= 22) return 7 + (L - 8);   // "NL8" is Options[7]
        return 6;                                    // classic neon code (levels 1-7, anything else it would draw)
    }

    /// <summary>Reads the look globals and sets the slot keywords.</summary>
    public static void Apply()
    {
        MakeKeywords();
        // Side A (the look being wiped away / the only look) and side B (the look coming in), as the shader's *At() read them.
        int a = 0, b = 0, extra = 0;
        for (int i = 0; i < ClassicIds.Length; i++)
        {
            Vector4 l = Shader.GetGlobalVector(ClassicIds[i]);
            int opt = 1 + i;
            if (l.x > 0.001f) { if (a == 0) a = opt; else if (a != opt) extra = opt; }
            if (l.y > 0.001f) { if (b == 0) b = opt; else if (b != opt) extra = opt; }
            if (l.z > 0.001f && a != opt && b != opt) { if (a == 0) a = opt; else if (b == 0) b = opt; else extra = opt; }
        }
        Vector4 nl = Shader.GetGlobalVector(NlId);
        int na = NeonOption(nl.x), nb = NeonOption(nl.y);
        if (na != 0) { if (a == 0) a = na; else if (a != na) { if (b == 0) b = na; else extra = na; } }
        if (nb != 0) { if (b == 0) b = nb; else if (b != nb) { if (a == 0) a = nb; else extra = nb; } }

        int incoming = b != 0 ? b : a;
        if (a == b) b = 0;
        if (a == 0) { a = b; b = 0; }
        if (a > b && b != 0) { int t = a; a = b; b = t; }
        if (b != 0 && !LegSplitPairs316.Has(Options[a], Options[b]))
        {
            // Not built: keep the incoming look (the runner is heading into it); the other side shows the base colours.
            a = incoming; b = 0;
            Fallbacks++;
        }
        if (extra != 0) Fallbacks++;

        if (a == lastA && b == lastB) return;
        if (lastA > 0) Shader.DisableKeyword(slotA[lastA]);
        if (lastB > 0) Shader.DisableKeyword(slotB[lastB]);
        if (a > 0) Shader.EnableKeyword(slotA[a]);
        if (b > 0) Shader.EnableKeyword(slotB[b]);
        lastA = a; lastB = b;
        Current = (a > 0 ? Options[a] : "-") + (b > 0 ? "+" + Options[b] : "");
        if (Debug.isDebugBuild) Debug.Log("[LegSplit] designs " + Current + (Fallbacks > 0 ? "  (fallbacks " + Fallbacks + ")" : ""));
    }
}
