// Boxy character importer: Tools > Boxy > Setup All Characters
// For every "<Name>/<Name>_info.json" under Assets it:
//   1. configures the FBX (Generic rig, blendshapes, Bake Axis Conversion, looping Idle/Run clips)
//   2. builds flat materials from the info file (URP Lit if URP is active, else Standard) and remaps them onto the FBX
//   3. creates <Name>.controller (Idle default, Run when bool "Run" is true)
//   4. creates <Name>.prefab (Animator + BoxyFace wired up)
// Safe to run again at any time (re-creates controller/prefab, keeps edited materials unless "Rebuild Materials").
#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.Rendering;

namespace Boxy.EditorTools
{
    [Serializable] public class BoxyMatInfo { public string name; public string hex; public float emission; public string texture; }
    [Serializable] public class BoxyInfo
    {
        public string name; public string description; public BoxyMatInfo[] materials;
        public float pupil_range; public int eye_count; public string[] clips; public string[] blendshapes;
    }

    public static class BoxyCharacterSetup
    {
        const string ShaderPrefKey = "Boxy.ShaderName";

        [MenuItem("Tools/Boxy/Setup All Characters")]
        public static void SetupAll() { Run(false); }

        [MenuItem("Tools/Boxy/Setup All Characters (Rebuild Materials)")]
        public static void SetupAllRebuild() { Run(true); }

        [MenuItem("Tools/Boxy/Set Material Shader...")]
        public static void SetShader()
        {
            var sel = Selection.activeObject as Shader;
            if (sel != null) { EditorPrefs.SetString(ShaderPrefKey, sel.name); Debug.Log("[Boxy] Material shader set to " + sel.name + " (run Rebuild Materials)"); }
            else Debug.Log("[Boxy] Select a Shader asset in the Project window first, then run this. Current: " + ShaderName());
        }

        static string ShaderName()
        {
            var pref = EditorPrefs.GetString(ShaderPrefKey, "");
            if (!string.IsNullOrEmpty(pref) && Shader.Find(pref) != null) return pref;
            return GraphicsSettings.currentRenderPipeline != null ? "Universal Render Pipeline/Lit" : "Standard";
        }

        static void Run(bool rebuildMaterials)
        {
            var infos = AssetDatabase.FindAssets("_info t:TextAsset")
                .Select(AssetDatabase.GUIDToAssetPath).Where(p => p.EndsWith("_info.json")).ToList();
            int ok = 0;
            try
            {
                for (int i = 0; i < infos.Count; i++)
                {
                    EditorUtility.DisplayProgressBar("Boxy", infos[i], (float)i / infos.Count);
                    try { SetupOne(infos[i], rebuildMaterials); ok++; }
                    catch (Exception ex) { Debug.LogError("[Boxy] " + infos[i] + ": " + ex); }
                }
            }
            finally { EditorUtility.ClearProgressBar(); }
            AssetDatabase.SaveAssets();
            Debug.Log("[Boxy] Set up " + ok + " / " + infos.Count + " characters.");
        }

        public static void SetupOne(string infoPath, bool rebuildMaterials)
        {
            var info = JsonUtility.FromJson<BoxyInfo>(File.ReadAllText(infoPath));
            string folder = Path.GetDirectoryName(infoPath).Replace('\\', '/');
            string model = folder + "/Models/" + info.name + ".fbx";
            var imp = (ModelImporter)AssetImporter.GetAtPath(model);
            if (imp == null) throw new Exception("FBX not found: " + model);

            // --- materials
            string matDir = folder + "/Materials";
            if (!AssetDatabase.IsValidFolder(matDir)) AssetDatabase.CreateFolder(folder, "Materials");
            var shader = Shader.Find(ShaderName());
            foreach (var m in info.materials)
            {
                string mp = matDir + "/" + m.name + ".mat";
                var mat = AssetDatabase.LoadAssetAtPath<Material>(mp);
                bool fresh = mat == null;
                if (fresh) { mat = new Material(shader); AssetDatabase.CreateAsset(mat, mp); }
                if (fresh || rebuildMaterials)
                {
                    if (!fresh) mat.shader = shader;
                    ColorUtility.TryParseHtmlString(m.hex, out var col);
                    SetColor(mat, col);
                    if (!string.IsNullOrEmpty(m.texture))
                    {
                        var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(folder + "/Textures/" + m.texture);
                        if (tex != null) { if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex); if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", tex); }
                        SetColor(mat, Color.white);   // texture already carries the colour
                    }
                    if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0f);
                    if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", 0f);
                    if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0f);
                    if (mat.HasProperty("_SpecularHighlights")) mat.SetFloat("_SpecularHighlights", 0f);
                    if (mat.HasProperty("_EnvironmentReflections")) mat.SetFloat("_EnvironmentReflections", 0f);
                    if (m.emission > 0f && mat.HasProperty("_EmissionColor"))
                    {
                        mat.EnableKeyword("_EMISSION");
                        mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                        mat.SetColor("_EmissionColor", col * m.emission);
                    }
                    EditorUtility.SetDirty(mat);
                }
                imp.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), m.name), mat);
            }

            // --- model import settings
            imp.animationType = ModelImporterAnimationType.Generic;
            imp.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            imp.importBlendShapes = true;
            imp.importAnimation = true;
            imp.bakeAxisConversion = true;
            imp.globalScale = 1f;
            imp.useFileScale = true;
            imp.optimizeGameObjects = false;            // keep Totem3D / EyeWhite / Pupil transforms for code
            imp.importNormals = ModelImporterNormals.Import;
            imp.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
            imp.SaveAndReimport();
            var clips = imp.defaultClipAnimations;
            foreach (var c in clips)
            {
                c.loopTime = true;
                c.loopPose = false;
                c.name = c.takeName.Contains("|") ? c.takeName.Substring(c.takeName.LastIndexOf('|') + 1) : c.takeName;
            }
            imp.clipAnimations = clips;
            imp.SaveAndReimport();

            // --- animator controller
            var allClips = AssetDatabase.LoadAllAssetsAtPath(model).OfType<AnimationClip>()
                .Where(c => !c.name.StartsWith("__preview__")).ToList();
            string ctrlPath = folder + "/" + info.name + ".controller";
            AssetDatabase.DeleteAsset(ctrlPath);
            var ctrl = AnimatorController.CreateAnimatorControllerAtPath(ctrlPath);
            ctrl.AddParameter("Run", AnimatorControllerParameterType.Bool);
            var sm = ctrl.layers[0].stateMachine;
            AnimatorState idle = null, run = null;
            foreach (var c in allClips)
            {
                var st = sm.AddState(c.name);
                st.motion = c;
                if (c.name == "Idle") idle = st;
                if (c.name == "Run") run = st;
            }
            if (idle != null) sm.defaultState = idle;
            if (idle != null && run != null)
            {
                var t1 = idle.AddTransition(run); t1.hasExitTime = false; t1.duration = 0.2f; t1.AddCondition(AnimatorConditionMode.If, 0, "Run");
                var t2 = run.AddTransition(idle); t2.hasExitTime = false; t2.duration = 0.25f; t2.AddCondition(AnimatorConditionMode.IfNot, 0, "Run");
            }

            // --- prefab (variant of the FBX so re-exports flow through)
            var src = AssetDatabase.LoadAssetAtPath<GameObject>(model);
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(src);
            var anim = inst.GetComponent<Animator>() ?? inst.AddComponent<Animator>();
            anim.runtimeAnimatorController = ctrl;
            anim.applyRootMotion = false;
            anim.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
            var face = inst.GetComponent<Boxy.BoxyFace>() ?? inst.AddComponent<Boxy.BoxyFace>();
            face.pupilRange = info.pupil_range > 0 ? info.pupil_range : 0.05f;
            face.AutoWire();
            PrefabUtility.SaveAsPrefabAsset(inst, folder + "/" + info.name + ".prefab");
            UnityEngine.Object.DestroyImmediate(inst);
        }

        static void SetColor(Material mat, Color c)
        {
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", c);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", c);
        }
    }
}
#endif
