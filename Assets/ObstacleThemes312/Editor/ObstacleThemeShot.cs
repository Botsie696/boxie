using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Edit-mode preview of the 3.12 themed obstacles (no Play mode, nothing saved in the scene): every theme stands on a
/// short grey rail, one on the top face and one on the right face, under an orthographic camera like the game's, and the
/// frame is written to a PNG. Menu: Tools > Neon Levels > Obstacle themes preview (writes to the project's Temp folder).
///   ObstacleThemeShot.Render(path, w, h, tint)   tint = the stage colour the main parts take (LegStageColors)
/// </summary>
public static class ObstacleThemeShot
{
    [MenuItem("Tools/Neon Levels/Obstacle themes preview")]
    static void Menu() => Debug.Log("[ObstacleThemeShot] " + Render(Path.GetFullPath("Temp/ObstacleThemes312.png"), 2400, 900, new Color(0.9f, 0.28f, 0.3f)));

    public static string Render(string path, int w, int h, Color tint)
    {
        var root = new GameObject("~ObstacleThemeShot") { hideFlags = HideFlags.HideAndDontSave };
        root.transform.position = new Vector3(0f, -2000f, 0f);
        Material mat = ObstacleThemes312.Material;
        var block = new MaterialPropertyBlock();
        block.SetColor("_BaseColor", tint);
        var grey = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { hideFlags = HideFlags.HideAndDontSave };
        grey.SetColor("_BaseColor", new Color(0.55f, 0.6f, 0.7f));
        int count = (int)ObstacleTheme312.BarnSilo;
        const float pitch = 3.2f;
        try
        {
            for (int i = 1; i <= count; i++)
            {
                var col = new GameObject(((ObstacleTheme312)i).ToString());
                col.transform.SetParent(root.transform, false);
                col.transform.localPosition = new Vector3((i - 1) * pitch, 0f, 0f);
                for (int z = -2; z <= 2; z++)
                {
                    var c = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    Object.DestroyImmediate(c.GetComponent<Collider>());
                    c.transform.SetParent(col.transform, false);
                    c.transform.localPosition = new Vector3(0f, 0f, z);
                    c.GetComponent<MeshRenderer>().sharedMaterial = grey;
                }
                for (int face = 0; face < 2; face++)
                {
                    var holder = new GameObject("Face" + face);
                    holder.transform.SetParent(col.transform, false);
                    holder.transform.localRotation = Quaternion.AngleAxis(-90f * face, Vector3.forward);
                    holder.transform.localPosition = holder.transform.localRotation * new Vector3(0f, 0.5f, face == 0 ? -1f : 1f);
                    var go = new GameObject("Body");
                    go.transform.SetParent(holder.transform, false);
                    go.AddComponent<MeshFilter>().sharedMesh = ObstacleThemes312.Body((ObstacleTheme312)i);
                    var mr = go.AddComponent<MeshRenderer>();
                    mr.sharedMaterial = mat;
                    mr.SetPropertyBlock(block);
                }
                if (i == 1)
                {
                    var band = new GameObject("Band");
                    band.transform.SetParent(col.transform, false);
                    band.transform.localPosition = new Vector3(0f, 0f, 1f);
                    band.AddComponent<MeshFilter>().sharedMesh = ObstacleThemes312.RotorBand(new Color(1f, 0.86f, 0.42f));
                    band.AddComponent<MeshRenderer>().sharedMaterial = mat;
                }
            }
            var camGo = new GameObject("Cam");
            camGo.transform.SetParent(root.transform, false);
            var cam = camGo.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = 4.6f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.16f, 0.17f, 0.22f);
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 200f;
            float mid = (count - 1) * pitch * 0.5f;
            camGo.transform.rotation = Quaternion.Euler(28f, -32f, 0f);
            camGo.transform.position = root.transform.position + new Vector3(mid, 1.6f, 0f) - camGo.transform.forward * 60f;
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            cam.targetTexture = rt;
            cam.aspect = (float)w / h;
            cam.orthographicSize = Mathf.Max(4.6f, (count * pitch) / cam.aspect * 0.5f);
            bool fog = RenderSettings.fog;
            RenderSettings.fog = false;
            cam.Render();
            RenderSettings.fog = fog;
            RenderTexture prev = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;
            cam.targetTexture = null;
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            rt.Release();
            Object.DestroyImmediate(rt);
            return path;
        }
        finally
        {
            Object.DestroyImmediate(root);
            Object.DestroyImmediate(grey);
        }
    }
}
