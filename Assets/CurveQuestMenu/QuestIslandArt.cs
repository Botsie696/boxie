using System.Collections.Generic;
using CurveLevel.Quest;
using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// The side quests' floating islands for the journey map: each quest's island (QuestProps.Island - a soft top, rocky
/// underside, the world's emblem: swirl / donuts / Christmas tree / falling blocks / paper rocket) rendered ONCE into a
/// small RenderTexture with a 3/4 perspective camera, then shown as a RawImage (the map bobs it). It is rendered twice -
/// over black into the left half, over white into the right half - and the RawImage's material (Resources/M_QuestIslandKey,
/// CurveQuest/IslandKey) cuts it out from the difference, so the cut-out never depends on the pipeline keeping alpha.
/// One texture per quest, kept for the session (512 x 256). Island material: Resources/M_QuestIsland (CurveLevel/Prop).
/// </summary>
public static class QuestIslandArt
{
    static readonly Vector3 Origin = new Vector3(-9000f, 4000f, 0f);
    static readonly Dictionary<string, RenderTexture> cache = new Dictionary<string, RenderTexture>();
    static Material mat, key;

    /// <summary>The RawImage material that cuts the island out (null: show the texture as it is).</summary>
    public static Material KeyMaterial => key != null ? key : key = Resources.Load<Material>("M_QuestIslandKey");

    /// <summary>Show quest d's island in img (the black | white texture + the cut-out material).</summary>
    public static void Apply(UnityEngine.UI.RawImage img, QuestDef d)
    {
        img.texture = For(d);
        bool keyed = KeyMaterial != null && SystemInfo.copyTextureSupport != UnityEngine.Rendering.CopyTextureSupport.None;
        img.material = keyed ? KeyMaterial : null;
        img.uvRect = new Rect(0f, 0f, 0.5f, 1f);
    }

    public static Texture For(QuestDef d, int size = 256)
    {
        if (d == null) return null;
        if (cache.TryGetValue(d.id, out RenderTexture combo) && combo != null && combo.IsCreated()) return combo;
        if (mat == null) mat = Resources.Load<Material>("M_QuestIsland");
        if (mat == null) return null;
        combo = new RenderTexture(size * 2, size, 0, RenderTextureFormat.ARGB32) { name = "QuestIsland_" + d.id };
        combo.Create();
        RenderTexture rt = RenderTexture.GetTemporary(size, size, 16, RenderTextureFormat.ARGB32);
        var holder = new GameObject("QuestIslandRig");
        holder.transform.position = Origin;
        var camGo = new GameObject("IslandCam");
        camGo.transform.SetParent(holder.transform, false);
        var cam = camGo.AddComponent<Camera>();
        cam.enabled = false;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0f, 0f, 0f, 0f);
        cam.fieldOfView = 26f;
        cam.nearClipPlane = 0.1f;
        cam.farClipPlane = 30f;
        // the menu's backdrop layer draws full-screen into every camera (as in the shop's icon camera)
        cam.cullingMask = ~(1 << MenuDioramaRig.BackdropLayer);
        var data = camGo.AddComponent<UniversalAdditionalCameraData>();
        data.renderPostProcessing = false;
        data.renderShadows = false;
        // a 3/4 look down at the island
        camGo.transform.localPosition = Quaternion.Euler(24f, -28f, 0f) * new Vector3(0f, 0f, -7.4f) + new Vector3(0f, 0.25f, 0f);
        camGo.transform.LookAt(holder.transform.position + new Vector3(0f, 0.25f, 0f));

        Mesh mesh = QuestProps.Island(d.id, 7 + d.id.Length);
        var island = new GameObject("Island", typeof(MeshFilter), typeof(MeshRenderer));
        island.transform.SetParent(holder.transform, false);
        island.GetComponent<MeshFilter>().sharedMesh = mesh;
        island.GetComponent<MeshRenderer>().sharedMaterial = mat;

        bool fog = RenderSettings.fog;
        RenderSettings.fog = false;
        cam.targetTexture = rt;
        bool copy = SystemInfo.copyTextureSupport != UnityEngine.Rendering.CopyTextureSupport.None;
        for (int pass = 0; pass < (copy ? 2 : 1); pass++)
        {
            cam.backgroundColor = pass == 0 ? new Color(0f, 0f, 0f, 0f) : new Color(1f, 1f, 1f, 0f);
            // cleared by hand: the pipeline does not always clear an off-screen render (a pooled texture kept old pixels)
            RenderTexture prev = RenderTexture.active;
            RenderTexture.active = rt;
            GL.Clear(true, true, cam.backgroundColor);
            RenderTexture.active = prev;
            cam.Render();
            if (copy) Graphics.CopyTexture(rt, 0, 0, 0, 0, size, size, combo, 0, 0, pass * size, 0);
            else Graphics.Blit(rt, combo);
        }
        cam.targetTexture = null;
        RenderSettings.fog = fog;
        RenderTexture.ReleaseTemporary(rt);
        island.SetActive(false);
        Object.Destroy(holder);
        Object.Destroy(mesh);
        cache[d.id] = combo;
        return combo;
    }
}
