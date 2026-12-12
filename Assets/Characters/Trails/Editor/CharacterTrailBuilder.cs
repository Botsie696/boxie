#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace CharacterTrails.Build
{
    /// <summary>
    /// Tools > Characters > Trails > Build All. Paper.io-style painted trails (2026-12-11) for every shop character that is not a
    /// Pal (Pals get theirs from PalsBuilder): Soul cubes, heroes, Lively, screen characters, F1 cars, Moo Cow / Lovely / Curly /
    /// Dreadeye. The tiles are painted in Blender by .claude/skills/blender-character-tuner/scripts/char_trails.py (one idea per
    /// character, 256 x 128, x along the trail) into Tiles/Trail_&lt;skin id&gt;.png, with Editor/TrailTable.json (head / mid / base
    /// colour and motif glow). This writes M_Trail_&lt;id&gt;.mat (Pals/PaperTrail) and sets CubeSkin.trailMaterial, the same path the
    /// Pals use (SkinApplier hands it to FaceHuggingTrail). The other character builders never touch trailMaterial, so a rebuild
    /// keeps it. A skin that already sets its own runner-trail colours keeps them; one that does not gets the tile's colours.
    /// The Totem and its hair variants keep the scene's own ribbon (user, 2026-12-11), benched skins are skipped.
    /// </summary>
    public static class CharacterTrailBuilder
    {
        public const string Dir = "Assets/Characters/Trails";
        const string Table = Dir + "/Editor/TrailTable.json";

        [System.Serializable] public class Row { public string id, @base, head, mid; public float glow; }
        [System.Serializable] class TableJson { public Row[] rows; }

        static string TilePath(string id) => Dir + "/Tiles/Trail_" + id + ".png";
        static string MatPath(string id) => Dir + "/Materials/M_Trail_" + id + ".mat";

        static bool Excluded(string id) => id == "totem" || id.StartsWith("totem_") || id.StartsWith("pal_") || ShopLineup.IsBenched(id);

        [MenuItem("Tools/Characters/Trails/Build All Character Trails")]
        public static void BuildMenu() { Debug.Log(BuildAll()); }

        /// <summary>Builds every row of the table, or only the comma-separated skin ids given.</summary>
        public static string BuildAll(string only = null)
        {
            if (!File.Exists(Table)) return "[Trails] no " + Table + " - run char_trails.py paint_char_trails() in Blender first";
            var rows = JsonUtility.FromJson<TableJson>(File.ReadAllText(Table)).rows;
            var want = string.IsNullOrEmpty(only) ? null : new HashSet<string>(only.Split(','));
            Directory.CreateDirectory(Dir + "/Materials");
            AssetDatabase.Refresh();

            var skins = new Dictionary<string, CubeSkin>();
            foreach (string guid in AssetDatabase.FindAssets("t:CubeSkin"))
            {
                var s = AssetDatabase.LoadAssetAtPath<CubeSkin>(AssetDatabase.GUIDToAssetPath(guid));
                if (s != null && !string.IsNullOrEmpty(s.id) && !skins.ContainsKey(s.id)) skins.Add(s.id, s);
            }

            var log = new List<string>();
            int done = 0;
            foreach (Row r in rows)
            {
                if (want != null && !want.Contains(r.id)) continue;
                if (Excluded(r.id)) { log.Add(r.id + ": skipped (totem / pal / benched)"); continue; }
                if (!skins.TryGetValue(r.id, out CubeSkin skin)) { log.Add(r.id + ": NO SKIN"); continue; }
                if (!File.Exists(TilePath(r.id))) { log.Add(r.id + ": NO TILE"); continue; }
                Texture(TilePath(r.id));
                Material mat = WriteMaterial(r);
                skin.trailMaterial = mat;
                if (!skin.overrideTrail)
                {
                    skin.overrideTrail = true;
                    skin.trailHead = Hex(r.head);
                    skin.trailMid = Hex(r.mid);
                    skin.trailTail = Hex(r.@base);
                }
                EditorUtility.SetDirty(skin);
                done++;
            }
            AssetDatabase.SaveAssets();
            return "[Trails] " + done + " character trails built" + (log.Count > 0 ? " | " + string.Join(" | ", log) : "");
        }

        /// <summary>Lists the shop skins with no painted trail (the Totem family is meant to have none).</summary>
        public static string Missing()
        {
            var miss = new List<string>();
            foreach (string guid in AssetDatabase.FindAssets("t:CubeSkin"))
            {
                var s = AssetDatabase.LoadAssetAtPath<CubeSkin>(AssetDatabase.GUIDToAssetPath(guid));
                if (s == null || string.IsNullOrEmpty(s.id) || s.trailMaterial != null) continue;
                if (s.id == "totem" || s.id.StartsWith("totem_") || ShopLineup.IsBenched(s.id)) continue;
                miss.Add(s.id);
            }
            return "[Trails] without a painted trail: " + (miss.Count == 0 ? "none" : string.Join(", ", miss));
        }

        static Material WriteMaterial(Row r)
        {
            string path = MatPath(r.id);
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            Shader sh = Shader.Find("Pals/PaperTrail");
            if (mat == null) { mat = new Material(sh); AssetDatabase.CreateAsset(mat, path); }
            else mat.shader = sh;
            mat.SetTexture("_PatternTex", AssetDatabase.LoadAssetAtPath<Texture2D>(TilePath(r.id)));
            mat.SetFloat("_TileLength", 1.7f);
            mat.SetFloat("_MotifGlow", r.glow > 0f ? r.glow : 0.3f);
            mat.renderQueue = 3160;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static void Texture(string path)   // same settings as the Pals' trail tiles
        {
            var ti = (TextureImporter)AssetImporter.GetAtPath(path);
            if (ti == null) { AssetDatabase.ImportAsset(path); ti = (TextureImporter)AssetImporter.GetAtPath(path); }
            if (ti == null) return;
            ti.textureType = TextureImporterType.Default;
            ti.sRGBTexture = true;
            ti.mipmapEnabled = true;
            ti.anisoLevel = 2;
            ti.maxTextureSize = 256;
            ti.alphaSource = TextureImporterAlphaSource.FromInput;
            ti.alphaIsTransparency = true;
            ti.wrapModeU = TextureWrapMode.Repeat;
            ti.wrapModeV = TextureWrapMode.Clamp;
            ti.textureCompression = TextureImporterCompression.CompressedHQ;
            foreach (string platform in new[] { "iPhone", "Android" })
            {
                var s = ti.GetPlatformTextureSettings(platform);
                s.overridden = true; s.maxTextureSize = 256; s.format = TextureImporterFormat.ASTC_6x6;
                ti.SetPlatformTextureSettings(s);
            }
            ti.SaveAndReimport();
        }

        static Color Hex(string h) { ColorUtility.TryParseHtmlString("#" + h, out Color c); return c; }
    }
}
#endif
