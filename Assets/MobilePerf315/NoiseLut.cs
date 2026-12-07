using UnityEngine;

/// <summary>
/// The cheaper noise for the painted looks (PixelCommon.hlsl PIX_NOISE_LUT): a 256x256 RG lattice texture, so one
/// texture tap replaces 8 hashes in the heavy sky backdrops (Storybook, Sketchbook, Blossom Vale, Space, Voxel, Pixel)
/// and the full-screen paper / pen / line passes. Same look - the same smooth value noise with the same 0..1 spread - but
/// the blotches and cloud shapes fall in other places, so it is only switched when nobody can see the switch:
///   Want   set by FrameGuard (step 1+: the phone struggles or is hot).
///   Apply  at a run start / restart and at a level door (the look wipe brings a new world anyway) - never mid-level.
/// Off (the default) = every shader runs the exact noise as before.
/// </summary>
public static class NoiseLut
{
    static readonly int TexId = Shader.PropertyToID("_PixNoiseTex");
    static readonly int OnId = Shader.PropertyToID("_PixNoiseLut");
    static Texture2D tex;

    /// <summary>What FrameGuard asks for; takes effect at the next Apply.</summary>
    public static bool Want;
    /// <summary>The state the shaders are in now.</summary>
    public static bool On { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { Want = false; On = false; Shader.SetGlobalFloat(OnId, 0f); }

    /// <summary>Puts Want in force (a moment nobody sees it: run start, restart, level door).</summary>
    public static void Apply()
    {
        if (Want == On) return;
        if (Want) Shader.SetGlobalTexture(TexId, Texture());
        Shader.SetGlobalFloat(OnId, Want ? 1f : 0f);
        On = Want;
        if (Debug.isDebugBuild) Debug.Log("[NoiseLut] " + (On ? "cheap noise on" : "exact noise"));
    }

    /// <summary>R = a random lattice value per texel, G = the value one z-step up (R at +37,+17, wrapped).</summary>
    public static Texture2D Texture()
    {
        if (tex != null) return tex;
        const int N = 256;
        var r = new byte[N * N];
        var rng = new System.Random(9173);
        rng.NextBytes(r);
        var px = new byte[N * N * 2];
        for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                int i = (y * N + x) * 2;
                px[i] = r[y * N + x];
                px[i + 1] = r[((y + 17) & (N - 1)) * N + ((x + 37) & (N - 1))];
            }
        tex = new Texture2D(N, N, TextureFormat.RG16, false, true)
        {
            name = "PixNoiseLut",
            filterMode = FilterMode.Point,   // read with exact texel loads; the shader blends in float
            wrapMode = TextureWrapMode.Repeat,
            anisoLevel = 0,
            hideFlags = HideFlags.DontSave,
        };
        tex.SetPixelData(px, 0);
        tex.Apply(false, true);   // no readable copy kept on the CPU
        return tex;
    }
}
