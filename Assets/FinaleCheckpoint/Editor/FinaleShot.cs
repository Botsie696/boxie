#if UNITY_EDITOR
using UnityEngine;
using UnityEngine.Rendering;
using UnityEditor;

/// <summary>Dev helper: renders the finale backdrop's acts (FinaleController.Acts) side by side to a PNG (edit mode, no play needed).
/// FinaleShot.Composite(path, debug, gazeX, gazeY, time, w, h, pan) - debug tints the warp regions green; pan -1..1 slides
/// the parallax layers as a camera turn does.</summary>
public static class FinaleShot
{
    /// <summary>One frame of the backdrop: act `from` wiping to act `to` at progress `prog` (from == to: a still act).</summary>
    public static Texture2D Render(int from, int to, float prog, float gx, float gy, float time, int w, int h)
    {
        var mat = AssetDatabase.LoadAssetAtPath<Material>(FinaleBuilder.Root + "/Materials/M_Finale_Backdrop.mat");
        var camGo = new GameObject("FinaleShotCam") { hideFlags = HideFlags.HideAndDontSave };
        var cam = camGo.AddComponent<Camera>();
        cam.transform.SetPositionAndRotation(new Vector3(0f, 50000f, 0f), Quaternion.Euler(-90f, 0f, 0f));
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = Color.magenta;
        var quad = new GameObject("FinaleShotQuad") { hideFlags = HideFlags.HideAndDontSave };
        quad.transform.SetParent(camGo.transform, false);
        quad.transform.localPosition = new Vector3(0f, 0f, 500f);
        var mesh = new Mesh { vertices = new[] { new Vector3(-0.5f, -0.5f, 0f), new Vector3(0.5f, -0.5f, 0f), new Vector3(-0.5f, 0.5f, 0f), new Vector3(0.5f, 0.5f, 0f) }, uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 1), new Vector2(1, 1) }, triangles = new[] { 0, 2, 1, 2, 3, 1 } };
        mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 100000f);
        quad.AddComponent<MeshFilter>().sharedMesh = mesh;
        quad.AddComponent<MeshRenderer>().sharedMaterial = mat;
        var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        cam.targetTexture = rt;
        Vector4 oldLook = Shader.GetGlobalVector("_NlLook");
        Shader.SetGlobalVector("_NlLook", new Vector4(8, 0, 8, 0));
        Shader.SetGlobalVector("_LTWipe", Vector4.zero);
        Shader.SetGlobalVector("_NlBackdrop", new Vector4(0, time, 0, 0));
        Shader.SetGlobalVector("_FnPan", Vector4.zero);
        Shader.SetGlobalVector("_FnGaze", new Vector4(gx, gy, 0, 0));
        Shader.SetGlobalTexture("_FnKanji", AssetDatabase.LoadAssetAtPath<Texture2D>(FinaleBuilder.Root + "/Textures/FinaleKanji.png"));
        Shader.SetGlobalVector("_FnTear", new Vector4(from, to, prog, prog));
        var req = new RenderPipeline.StandardRequest { destination = rt };
        if (RenderPipeline.SupportsRenderRequest(cam, req)) RenderPipeline.SubmitRenderRequest(cam, req); else cam.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
        tex.Apply();
        RenderTexture.active = null;
        Shader.SetGlobalVector("_NlLook", oldLook);
        Shader.SetGlobalVector("_FnTear", Vector4.zero);
        cam.targetTexture = null;
        Object.DestroyImmediate(rt);
        Object.DestroyImmediate(mesh);
        Object.DestroyImmediate(camGo);
        return tex;
    }

    public static void Composite(string path, bool debug, float gx, float gy, float time, int w = 360, int h = 780, float pan = 0f)
    {
        var mat = AssetDatabase.LoadAssetAtPath<Material>(FinaleBuilder.Root + "/Materials/M_Finale_Backdrop.mat");
        var kanji = AssetDatabase.LoadAssetAtPath<Texture2D>(FinaleBuilder.Root + "/Textures/FinaleKanji.png");
        var camGo = new GameObject("FinaleShotCam") { hideFlags = HideFlags.HideAndDontSave };
        var cam = camGo.AddComponent<Camera>();
        cam.transform.position = new Vector3(0f, 50000f, 0f);
        cam.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = Color.magenta;
        cam.nearClipPlane = 0.3f; cam.farClipPlane = 1000f;
        var quad = new GameObject("FinaleShotQuad") { hideFlags = HideFlags.HideAndDontSave };
        quad.transform.SetParent(camGo.transform, false);
        quad.transform.localPosition = new Vector3(0f, 0f, 500f);
        var mesh = new Mesh();
        mesh.vertices = new[] { new Vector3(-0.5f, -0.5f, 0f), new Vector3(0.5f, -0.5f, 0f), new Vector3(-0.5f, 0.5f, 0f), new Vector3(0.5f, 0.5f, 0f) };
        mesh.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 1), new Vector2(1, 1) };
        mesh.triangles = new[] { 0, 2, 1, 2, 3, 1 };
        mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 100000f);
        quad.AddComponent<MeshFilter>().sharedMesh = mesh;
        var mr = quad.AddComponent<MeshRenderer>();
        mr.sharedMaterial = mat;

        var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        cam.targetTexture = rt;
        int[] acts = FinaleController.Acts;
        var outTex = new Texture2D(acts.Length * (w + 10) - 10, h, TextureFormat.RGB24, false);
        var px = new Color[outTex.width * outTex.height];
        for (int i = 0; i < px.Length; i++) px[i] = Color.black;
        outTex.SetPixels(px);

        Vector4 oldLook = Shader.GetGlobalVector("_NlLook"), oldWipe = Shader.GetGlobalVector("_LTWipe");
        mat.SetFloat("_Debug", debug ? 1f : 0f);
        Shader.SetGlobalVector("_NlLook", new Vector4(8, 0, 8, 0));
        Shader.SetGlobalVector("_LTWipe", Vector4.zero);
        Shader.SetGlobalVector("_NlBackdrop", new Vector4(0, time, 0, 0));
        Shader.SetGlobalVector("_FnPan", new Vector4(pan, 0, 0, 0));
        Shader.SetGlobalVector("_FnGaze", new Vector4(gx, gy, 0, 0));
        Shader.SetGlobalTexture("_FnKanji", kanji);
        var read = new Texture2D(w, h, TextureFormat.RGB24, false);
        for (int ai = 0; ai < acts.Length; ai++)
        {
            int act = acts[ai];
            Shader.SetGlobalVector("_FnTear", new Vector4(act, act, 1, 1));
            var req = new RenderPipeline.StandardRequest { destination = rt };
            if (RenderPipeline.SupportsRenderRequest(cam, req)) RenderPipeline.SubmitRenderRequest(cam, req);
            else cam.Render();
            RenderTexture.active = rt;
            read.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            read.Apply();
            outTex.SetPixels(ai * (w + 10), 0, w, h, read.GetPixels());
        }
        RenderTexture.active = null;
        outTex.Apply();
        System.IO.File.WriteAllBytes(path, outTex.EncodeToPNG());
        mat.SetFloat("_Debug", 0f);
        Shader.SetGlobalVector("_NlLook", oldLook);
        Shader.SetGlobalVector("_LTWipe", oldWipe);
        Shader.SetGlobalVector("_FnTear", Vector4.zero);
        cam.targetTexture = null;
        Object.DestroyImmediate(rt);
        Object.DestroyImmediate(read);
        Object.DestroyImmediate(outTex);
        Object.DestroyImmediate(mesh);
        Object.DestroyImmediate(camGo);
    }
}
#endif
