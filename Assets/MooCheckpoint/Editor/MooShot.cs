#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// "The Mooooo" in EDIT mode, no Play needed: MooShot.Render(path, w, h) lays the six hangout islands with their critters
/// (eyes turned to each other), a zigzag of legs with every design (and a vertical column), the sky behind, and renders
/// them through a temporary orthographic camera at the game's angle. Much cheaper than Play for look checks.
/// </summary>
public static class MooShot
{
    const string Mats = MooBuilder.Root + "/Materials/";

    static Material M(string n) => AssetDatabase.LoadAssetAtPath<Material>(Mats + n + ".mat");

    public static void Render(string path, int w = 1080, int h = 1600, float yaw = 40f, float pitch = 35f, float ortho = 13f, float time = 3f, bool islands = true, bool legs = true, float pan = 0f)
    {
        var root = new GameObject("MooShotTmp") { hideFlags = HideFlags.DontSave };
        var made = new List<Object>();
        Material toon = M("M_Mo_Toon");
        Quaternion camRot = Quaternion.Euler(pitch, yaw, 0f);
        Vector3 right = camRot * Vector3.right; right.y = 0f; right.Normalize();
        Vector3 fwd = camRot * Vector3.forward; fwd.y = 0f; fwd.Normalize();
        Vector3 centre = new Vector3(0f, 0f, 0f);

        if (islands && toon != null)
        {
            var rigs = new List<List<MooCritters.Rig>>();
            for (int v = 0; v < MooCritters.IslandVariants; v++)
            {
                var go = new GameObject("Island" + v);
                go.transform.SetParent(root.transform, false);
                Mesh ground = MooCritters.Island(v, out MooCritters.Slot[] slots);
                go.AddComponent<MeshFilter>().sharedMesh = ground;
                go.AddComponent<MeshRenderer>().sharedMaterial = toon;
                go.transform.localScale = Vector3.one * 1.1f;
                int col = v % 3, row = v / 3;
                go.transform.position = centre + right * (col - 1) * 8.6f - fwd * (row - 0.5f) * 11f + Vector3.up * (row == 0 ? 2.5f : -2.5f);
                Vector3 toCam = -fwd;
                go.transform.rotation = Quaternion.Euler(0f, Mathf.Atan2(toCam.x, toCam.z) * Mathf.Rad2Deg + (v * 7 % 20 - 10), 0f);
                var list = new List<MooCritters.Rig>();
                int b = 0;
                foreach (var s in slots)
                {
                    var r = MooCritters.Build(s.species, s.species == MooCritters.Species.Bird ? s.variant + b++ : s.variant, go.transform, toon);
                    Vector3 p = s.pos;
                    if (s.species == MooCritters.Species.Bird) { r.root.localScale = Vector3.one * 1.6f; p.y += 0.26f; }
                    else r.root.localScale = Vector3.one * 1.25f;
                    r.root.localPosition = p;
                    r.root.localRotation = Quaternion.Euler(0f, s.yaw, 0f);
                    list.Add(r);
                }
                rigs.Add(list);
            }
            // pose: each one looks at the next one on its island (heads half way, eyes all the way)
            foreach (var list in rigs)
                for (int i = 0; i < list.Count; i++)
                {
                    var r = list[i];
                    var o = list[(i + 1) % list.Count];
                    if (o == r || r.head == null) continue;
                    Vector3 target = o.eyeL != null ? (o.eyeL.position + o.eyeR.position) * 0.5f : o.root.position + Vector3.up;
                    Vector3 local = Quaternion.Inverse(r.head.parent.rotation * r.head.localRotation) * (target - r.head.position);
                    float y = Mathf.Clamp(Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg, -60f, 60f) * 0.6f;
                    r.head.localRotation = r.head.localRotation * Quaternion.Euler(0f, y, 0f);
                    foreach (Transform e in new[] { r.eyeL, r.eyeR })
                    {
                        if (e == null) continue;
                        Vector3 dl = Quaternion.Inverse(e.parent.rotation) * (target - e.position);
                        e.localRotation = Quaternion.RotateTowards(Quaternion.identity, Quaternion.LookRotation(dl.normalized, Vector3.up), 34f);
                    }
                }
        }

        if (legs)
        {
            var src = AssetDatabase.LoadAssetAtPath<Material>(NeonLevelsBuilder.Root + "/Materials/M_Nl_Moo_Leg.mat");
            var legMat = new Material(Shader.Find("PixelCheckpoint/FlatFaceBlockPixel"));
            if (src != null) legMat.CopyPropertiesFromMaterial(src);
            legMat.SetFloat("_LTRole", 0f);
            made.Add(legMat);
            var cube = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            var mpb = new MaterialPropertyBlock();
            Vector3 p = islands ? centre - right * 9f + fwd * 9f + Vector3.up * 6f : centre - right * 2f - fwd * 16f;
            int[] lens = { 6, 5, 7, 4, 6, 5, 6, 5 };
            for (int k = 0; k < lens.Length; k++)
            {
                Vector3 d = ((k & 1) == 0 ? right + fwd : fwd - right).normalized;   // up-right, up-left: as the game frames them
                int L = lens[k];
                float serial = 200 + k;
                Quaternion q = Quaternion.LookRotation(d, Vector3.up);
                for (int i = 0; i < L; i++)
                {
                    var c = new GameObject("leg" + k + "_" + i);
                    c.transform.SetParent(root.transform, false);
                    c.transform.SetPositionAndRotation(p + d * (i + 0.5f), q);
                    c.AddComponent<MeshFilter>().sharedMesh = cube;
                    var mr = c.AddComponent<MeshRenderer>();
                    mr.sharedMaterial = legMat;
                    mpb.Clear();
                    mpb.SetVector("_ToonLeg", new Vector4(i + 0.5f, L, serial, 1f));
                    mr.SetPropertyBlock(mpb);
                }
                p += d * L;
                if (k == 3)
                {
                    // a vertical column going down
                    Quaternion qv = Quaternion.LookRotation(Vector3.down, Vector3.back);
                    for (int i = 0; i < 6; i++)
                    {
                        var c = new GameObject("col_" + i);
                        c.transform.SetParent(root.transform, false);
                        c.transform.SetPositionAndRotation(p + Vector3.down * (i + 0.5f) + d * 0.5f, qv);
                        c.AddComponent<MeshFilter>().sharedMesh = cube;
                        var mr = c.AddComponent<MeshRenderer>();
                        mr.sharedMaterial = legMat;
                        mpb.Clear();
                        mpb.SetVector("_ToonLeg", new Vector4(i + 0.5f, 6f, 300f + i * 0f, 1f));
                        mr.SetPropertyBlock(mpb);
                    }
                    p += Vector3.down * 6f + d;
                }
            }
        }

        var camGo = new GameObject("MooShotCam") { hideFlags = HideFlags.DontSave };
        var cam = camGo.AddComponent<Camera>();
        cam.orthographic = true;
        cam.orthographicSize = ortho;
        cam.transform.rotation = camRot;
        cam.transform.position = centre - (camRot * Vector3.forward) * 90f;
        cam.nearClipPlane = 0.3f;
        cam.farClipPlane = 300f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.1f, 0.08f, 0.07f, 1f);
        var bd = M("M_Mo_Backdrop");
        if (bd != null)
        {
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Object.DestroyImmediate(q.GetComponent<Collider>());
            q.transform.SetParent(camGo.transform, false);
            q.transform.localPosition = new Vector3(0f, 0f, 200f);
            q.GetComponent<MeshRenderer>().sharedMaterial = bd;
            made.Add(q);
        }

        Vector4 oldLook = Shader.GetGlobalVector("_NlLook");
        Shader.SetGlobalVector("_NlLook", new Vector4(10, 0, 10, 0));
        Shader.SetGlobalVector("_LTWipe", Vector4.zero);
        Shader.SetGlobalVector("_NlBackdrop", new Vector4(0f, time, 0f, 0f));
        Shader.SetGlobalVector("_NlEye", new Vector4(-5f, -5f, 0f, 0f));
        Shader.SetGlobalVector("_MoSlab", Vector4.zero);
        Shader.SetGlobalVector("_MoPan", new Vector4(pan, 0f, 0f, 0f));
        Shader.SetGlobalVector("_MoGazeA", new Vector4(1088f, 1476f, 580f, 1978f));   // panda -> cow, mallard -> duckling
        Shader.SetGlobalVector("_MoGazeB", new Vector4(1030f, 602f, 430f, 1055f));    // cow -> panda, duckling -> mallard
        Shader.SetGlobalVector("_MoBlink", Vector4.zero);
        Shader.SetGlobalVector("_MoGazeC", new Vector4(370f, 312f, 0f, 0f));          // the chimp looks at you
        Vector3 rr = right, ff = fwd;
        Vector3 l = (-rr * 0.55f + Vector3.up * 0.85f - ff * 0.45f).normalized;
        Shader.SetGlobalVector("_MoLight", new Vector4(l.x, l.y, l.z, 0.35f));
        Color vc = new Color(0.86f, 0.93f, 0.95f, 1f).linear;
        Shader.SetGlobalVector("_MoVeil", new Vector4(vc.r, vc.g, vc.b, 0.2f));
        Shader.SetGlobalVector("_MoFocus", new Vector4(0.35f, 0.1f, 0.34f, 0.12f));
        Color rc = new Color(1f, 0.78f, 0.5f, 1f).linear;
        Shader.SetGlobalVector("_MoRim", new Vector4(rc.r, rc.g, rc.b, 0f));

        var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
        cam.targetTexture = rt;
        var req = new RenderPipeline.StandardRequest { destination = rt };
        if (RenderPipeline.SupportsRenderRequest(cam, req)) RenderPipeline.SubmitRenderRequest(cam, req); else cam.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
        tex.Apply();
        RenderTexture.active = null;
        File.WriteAllBytes(path, tex.EncodeToPNG());
        Shader.SetGlobalVector("_NlLook", oldLook);
        cam.targetTexture = null;
        Object.DestroyImmediate(tex);
        rt.Release();
        Object.DestroyImmediate(rt);
        Object.DestroyImmediate(camGo);
        Object.DestroyImmediate(root);
        foreach (var o in made) if (o != null) Object.DestroyImmediate(o);
        Debug.Log("[MooShot] " + path);
    }
}
#endif
