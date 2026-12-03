using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Scene 3.13 tutorial: the runner seen THROUGH the track. When the runner rides a face the camera cannot see (the
/// bottom or the back of a beam) - or is rolling round onto one - its shape is drawn again as a bright see-through
/// silhouette wherever the track hides it (Tut313/Silhouette, ZTest Greater), the usual "player behind a wall"
/// outline, so the player never loses sight of their own cube. Drawn with Graphics.DrawMesh on the runner's own
/// meshes (skinned ones are baked each frame they are needed); nothing is added to the runner.
/// </summary>
public class Tut313RunnerXray
{
    static readonly int ColorId = Shader.PropertyToID("_Color");

    readonly Transform root;
    readonly Material mat;
    readonly MaterialPropertyBlock mpb = new MaterialPropertyBlock();
    readonly List<Renderer> renderers = new List<Renderer>();
    readonly Dictionary<SkinnedMeshRenderer, Mesh> baked = new Dictionary<SkinnedMeshRenderer, Mesh>();
    float rescanT;
    public Color color;
    public bool Valid => mat != null && root != null;

    public Tut313RunnerXray(Transform runnerRoot, Color c)
    {
        root = runnerRoot;
        color = c;
        Shader s = Shader.Find("Tut313/Silhouette");
        if (s == null || !s.isSupported) return;
        mat = new Material(s) { name = "Tut313RunnerXray", hideFlags = HideFlags.DontSave };
    }

    public void Dispose()
    {
        if (mat != null) Object.Destroy(mat);
        foreach (var m in baked.Values) if (m != null) Object.Destroy(m);
        baked.Clear();
    }

    /// <summary>Draws the silhouette for this frame (alpha 0..1).</summary>
    public void Draw(float alpha)
    {
        if (!Valid || alpha <= 0.01f) return;
        if (Time.unscaledTime >= rescanT) Rescan();
        Color c = color;
        c.a *= Mathf.Clamp01(alpha);
        mpb.Clear();
        mpb.SetColor(ColorId, c);
        foreach (Renderer r in renderers)
        {
            if (r == null || !r.enabled || !r.gameObject.activeInHierarchy) continue;
            Mesh mesh;
            Matrix4x4 mx;
            if (r is SkinnedMeshRenderer smr)
            {
                if (smr.sharedMesh == null) continue;
                if (!baked.TryGetValue(smr, out mesh) || mesh == null)
                {
                    mesh = new Mesh { name = "Tut313RunnerXrayBake", hideFlags = HideFlags.DontSave };
                    baked[smr] = mesh;
                }
                smr.BakeMesh(mesh, true);
                mx = Matrix4x4.TRS(smr.transform.position, smr.transform.rotation, Vector3.one);
            }
            else
            {
                var mf = r.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null) continue;
                mesh = mf.sharedMesh;
                mx = r.transform.localToWorldMatrix;
            }
            for (int i = 0; i < mesh.subMeshCount; i++)
                Graphics.DrawMesh(mesh, mx, mat, 0, null, i, mpb, ShadowCastingMode.Off, false);
        }
    }

    // The runner's solid look only (its skin can change): no trails, particles, lines or see-through extras.
    void Rescan()
    {
        rescanT = Time.unscaledTime + 1.5f;
        renderers.Clear();
        foreach (Renderer r in root.GetComponentsInChildren<Renderer>(false))
        {
            if (!(r is MeshRenderer) && !(r is SkinnedMeshRenderer)) continue;
            Material m = r.sharedMaterial;
            if (m != null && m.renderQueue >= 3000) continue;   // glows, rims, shadow quads
            renderers.Add(r);
        }
    }
}
