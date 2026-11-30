#if UNITY_EDITOR
using UnityEngine;

/// <summary>Dev helper for "Atlantis" (Play mode, after NeonShot.Go(level)): UwShot.Snap(dir, tag) writes the whole frame
/// (720 wide), a full-resolution crop round the runner and the Game view with the HUD, and returns a state line.</summary>
public static class UwShot
{
    public static string Snap(string dir, string tag)
    {
        var r = Object.FindFirstObjectByType<CubeRailRunner>();
        string s = NeonShot.Snap(dir + tag + ".png", 720, 1560);
        var cam = Camera.main;
        int w = 1080, h = 2338;
        var rt = RenderTexture.GetTemporary(w, h, 24, RenderTextureFormat.ARGB32);
        var prev = cam.targetTexture;
        cam.targetTexture = rt; cam.Render(); cam.targetTexture = prev;
        Vector3 vp = cam.WorldToViewportPoint(r.transform.position);
        int cw = 760, ch = 900;
        int x0 = Mathf.Clamp(Mathf.RoundToInt(vp.x * w) - cw / 2, 0, w - cw), y0 = Mathf.Clamp(Mathf.RoundToInt(vp.y * h) - ch / 2, 0, h - ch);
        RenderTexture.active = rt;
        var tex = new Texture2D(cw, ch, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(x0, y0, cw, ch), 0, 0);
        tex.Apply();
        RenderTexture.active = null;
        RenderTexture.ReleaseTemporary(rt);
        System.IO.File.WriteAllBytes(dir + tag + "crop.png", tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        ScreenCapture.CaptureScreenshot(dir + tag + "hud.png");
        var root = GameObject.Find("AtlantisWorld");
        int ribbons = 0, city = 0, cars = 0;
        if (root != null)
            foreach (Transform t in root.transform)
            {
                if (!t.gameObject.activeSelf) continue;
                if (t.name == "UwRibbon") ribbons++;
                else if (t.name == "UwSubCar") cars++;
                else if (t.name == "UwCity") city++;
            }
        return s + " | gameOver " + r.IsGameOver + " | ortho " + cam.orthographicSize + " | ribbons " + ribbons + " city " + city + " cars " + cars
             + " | look " + Shader.GetGlobalVector("_NlLook") + " | runnerY " + r.transform.position.y;
    }
}
#endif
