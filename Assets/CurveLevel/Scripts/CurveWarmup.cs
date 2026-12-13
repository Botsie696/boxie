using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;

namespace CurveLevel
{
    /// <summary>
    /// First-draw stalls (2026-12-12): on a phone the GPU builds a pipeline the first time each material is drawn with a
    /// given mesh layout (Metal / Vulkan, tens of ms each). Most of a quest's materials first show up mid-run - the first
    /// letter, diamond, glow, obstacle, the cage, the confetti, the death shards - so each would hitch the run once.
    /// On the scene's first frames, under the quest's opening fade, this draws every one of them once: a speck at the
    /// middle of the camera's view, with the mesh layout it will be drawn with. Then it removes itself.
    /// </summary>
    public class CurveWarmup : MonoBehaviour
    {
        CurveGame game;
        readonly List<GameObject> specks = new List<GameObject>();
        readonly List<Mesh> made = new List<Mesh>();
        /// <summary>Tests: how many materials the last warm-up drew.</summary>
        public static int LastCount { get; private set; }

        public static void Run(CurveGame game)
        {
            if (game == null) return;
            var go = new GameObject("CurveWarmup");
            go.AddComponent<CurveWarmup>().game = game;
        }

        IEnumerator Start()
        {
            yield return null;   // after the scene's own Start: the track, pools and the runner exist
            Camera cam = game.cameraRig != null && game.cameraRig.cam != null ? game.cameraRig.cam : Camera.main;
            if (cam == null) { Destroy(gameObject); yield break; }
            Transform ct = cam.transform;
            transform.SetPositionAndRotation(ct.position + ct.forward * (cam.nearClipPlane + 3f), ct.rotation);

            var seen = new HashSet<Material>();
            CurveTrack track = game.track;
            Mesh box = Keep(CurveMeshes.Box(Color.white));
            if (track != null)
            {
                // what only exists later: obstacles, their shadows, the cage + confetti, gems, coin tokens, glows, carpet
                Add(box, track.hazardMaterial, seen);
                Add(box, track.shadowMaterial, seen);
                Add(box, track.cageMaterial, seen);
                Add(track.GemMesh, track.gemMaterial, seen);
                Add(track.QuadMesh, track.Glow("halo_warmup", 0, Color.white), seen);
                Add(track.QuadMesh, track.Glow("warmup", 0, Color.white), seen);
                if (track.coinMesh != null)
                {
                    if (track.coinMaterials != null) AddAll(track.coinMesh, track.coinMaterials, seen);
                    if (track.tokenMaterials != null && track.tokenMaterials.Length > 0) AddAll(track.coinMesh, track.tokenMaterials, seen);
                }
                Mesh strip = Keep(CurveMeshes.FaceStrip(track, 0, track.PieceAt(0f) != null ? track.PieceAt(0f).s0 : 0f, (track.PieceAt(0f) != null ? track.PieceAt(0f).s0 : 0f) + 1f, 0.5f, 0.01f, 1f));
                Add(strip, track.arrowMaterial, seen);
                Add(strip, track.carpetMaterial, seen);
                // a letter on its coin (TextMeshPro builds its own mesh)
                if (track.letterFont != null)
                {
                    var g = new GameObject("WarmLetter", typeof(RectTransform));
                    g.transform.SetParent(transform, false);
                    g.transform.localScale = Vector3.one * 0.01f;
                    var t = g.AddComponent<TextMeshPro>();
                    t.font = track.letterFont;
                    t.text = "A";
                    t.fontSize = 6f;
                    specks.Add(g);
                }
            }
            if (game.shards != null) Add(box, game.shards.material, seen);
            // every drawn mesh already in the scene, the inactive pools too (pickups, confetti, shards), once per material
            foreach (MeshRenderer r in FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (r == null || r.transform.IsChildOf(transform)) continue;
                if (!r.TryGetComponent(out MeshFilter mf) || mf.sharedMesh == null || r.GetComponent<TMP_Text>() != null) continue;
                foreach (Material m in r.sharedMaterials)
                    if (m != null && !seen.Contains(m)) { AddAll(mf.sharedMesh, r.sharedMaterials, seen); break; }
            }

            LastCount = seen.Count;
            // drawn on the next two frames (behind the fade), then gone
            yield return null;
            yield return null;
            foreach (GameObject s in specks) if (s != null) Destroy(s);
            foreach (Mesh m in made) if (m != null) Destroy(m);
            Destroy(gameObject);
        }

        Mesh Keep(Mesh m) { if (m != null) made.Add(m); return m; }

        void Add(Mesh mesh, Material mat, HashSet<Material> seen)
        {
            if (mesh == null || mat == null || seen.Contains(mat)) return;
            seen.Add(mat);
            Speck(mesh, new[] { mat });
        }

        void AddAll(Mesh mesh, Material[] mats, HashSet<Material> seen)
        {
            if (mesh == null || mats == null || mats.Length == 0) return;
            foreach (Material m in mats) if (m != null) seen.Add(m);
            Speck(mesh, mats);
        }

        void Speck(Mesh mesh, Material[] mats)
        {
            var g = new GameObject("Warm_" + mats[0].name);
            g.transform.SetParent(transform, false);
            // a speck: a few hundredths of a unit across whatever the mesh's own size
            float size = Mathf.Max(0.001f, mesh.bounds.size.magnitude);
            g.transform.localScale = Vector3.one * (0.03f / size);
            g.transform.localPosition = -mesh.bounds.center * (0.03f / size);
            g.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = g.AddComponent<MeshRenderer>();
            r.sharedMaterials = mats;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            specks.Add(g);
        }
    }
}
