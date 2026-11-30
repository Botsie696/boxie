#if UNITY_EDITOR
using UnityEngine;

/// <summary>Dev helpers for the neon levels (Play mode): jump to a checkpoint with the bot, grab the game camera to a PNG.</summary>
public static class NeonShot
{
    public static void Go(int checkpoint)
    {
        var r = Object.FindFirstObjectByType<CubeRailRunner>();
        if (r != null && r.GetComponent<AutoPlayer>() == null) r.gameObject.AddComponent<AutoPlayer>();
        Object.FindFirstObjectByType<CheckpointRunController>().RestartAt(checkpoint);
    }

    public static string Snap(string path, int w = 400, int h = 866)
    {
        var d = Object.FindFirstObjectByType<LookTransitionDirector>();
        var g = Object.FindFirstObjectByType<DynamicPathGenerator>();
        var cam = Camera.main;
        var rt = RenderTexture.GetTemporary(w, h, 24, RenderTextureFormat.ARGB32);
        var prev = cam.targetTexture;
        cam.targetTexture = rt;
        cam.Render();
        cam.targetTexture = prev;
        RenderTexture.active = rt;
        var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
        tex.Apply();
        RenderTexture.active = null;
        RenderTexture.ReleaseTemporary(rt);
        System.IO.File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        return (d.CurrentLook ? d.CurrentLook.name : "null") + " -> " + (d.NextLook ? d.NextLook.name : "null") + " score " + g.Score + " nl " + Shader.GetGlobalVector("_NlLook");
    }
}
#endif
