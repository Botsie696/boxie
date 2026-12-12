using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SwiftTotem.Build
{
    /// <summary>
    /// Tools > Characters > Build Swift Totem (2026-12-11): the default Totem without its cape - the Curve level runner's look,
    /// which the user asked for in the shop. Writes
    ///   Characters/SwiftTotem/SwiftTotem.prefab   TotemCharacter.prefab (unpacked) minus the Cape, PlayerTotem swapped for
    ///                                             SwiftTotemEye (same eye: camera face, blink, gaze) + CubeCover on the root
    ///   Characters/SwiftTotem/Skin_swift_totem    a copy of the classic skin (squash, burst...) as a CHARACTER skin (not the
    ///                                             scene Totem), its aura, and in the catalog by price (ShopLineup.Place)
    /// The trail is a painted Paper.io trail like every other character (char_trails.py swift_totem + CharacterTrailBuilder),
    /// not the Totem ribbon: the id deliberately does not start with "totem_" so the trail builder takes it.
    /// </summary>
    public static class SwiftTotemBuilder
    {
        public const string Id = "swift_totem";
        const string Dir = "Assets/Characters/SwiftTotem";
        const string PrefabPath = Dir + "/SwiftTotem.prefab";
        const string SkinPath = Dir + "/Skin_" + Id + ".asset";
        const string TotemPrefab = "Assets/Characters/Prefabs/TotemCharacter.prefab";

        [MenuItem("Tools/Characters/Build Swift Totem")]
        public static void BuildMenu() => Debug.Log(Build());

        public static string Build()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return "[Swift] leave Play mode first";
            var totem = AssetDatabase.LoadAssetAtPath<GameObject>(TotemPrefab);
            var catalog = SkinCatalog.Load();
            if (totem == null) return "[Swift] " + TotemPrefab + " missing";
            if (catalog == null) return "[Swift] no skin catalog";
            CubeSkin classic = catalog.skins.Find(s => s != null && s.id == "classic");
            if (classic == null) return "[Swift] no classic skin to copy";

            // ---- prefab
            Scene scene = EditorSceneManager.NewPreviewScene();
            GameObject prefab;
            string note;
            try
            {
                var go = (GameObject)PrefabUtility.InstantiatePrefab(totem, scene);
                PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                go.name = "SwiftTotem";
                var pt = go.GetComponent<PlayerTotem>();
                if (pt == null) return "[Swift] TotemCharacter has no PlayerTotem";
                Transform eyeWhite = pt.eyeWhite, pupil = pt.pupil;
                Renderer body = pt.body;
                var tuning = new { pt.switchMargin, pt.lookAhead, pt.maxPupilOffset, pt.straightGaze, pt.pupilSmooth, pt.idleWander, pt.blinkEvery, pt.blinkSeconds };
                int capes = 0;
                foreach (RunnerCape cape in go.GetComponentsInChildren<RunnerCape>(true)) { Object.DestroyImmediate(cape.gameObject); capes++; }
                Transform capeChild = go.transform.Find("Cape");
                if (capeChild != null) { Object.DestroyImmediate(capeChild.gameObject); capes++; }
                Object.DestroyImmediate(pt);
                var eye = go.AddComponent<SwiftTotemEye>();
                eye.eyeWhite = eyeWhite; eye.pupil = pupil; eye.body = body;
                eye.switchMargin = tuning.switchMargin; eye.lookAhead = tuning.lookAhead; eye.maxPupilOffset = tuning.maxPupilOffset;
                eye.straightGaze = tuning.straightGaze; eye.pupilSmooth = tuning.pupilSmooth; eye.idleWander = tuning.idleWander;
                eye.blinkEvery = tuning.blinkEvery; eye.blinkSeconds = tuning.blinkSeconds;
                if (go.GetComponent<CubeCover>() == null) go.AddComponent<CubeCover>();
                System.IO.Directory.CreateDirectory(Dir);
                prefab = PrefabUtility.SaveAsPrefabAsset(go, PrefabPath);
                note = capes + " cape part(s) removed, eye " + (eyeWhite != null ? eyeWhite.parent.name : "MISSING");
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
            if (prefab == null) return "[Swift] prefab save failed";

            // ---- skin: the classic skin's feel, as a character
            var skin = AssetDatabase.LoadAssetAtPath<CubeSkin>(SkinPath);
            bool fresh = skin == null;
            Material keepTrail = skin != null ? skin.trailMaterial : null;   // the painted trail (CharacterTrailBuilder) survives a rebuild
            if (fresh) { skin = ScriptableObject.CreateInstance<CubeSkin>(); AssetDatabase.CreateAsset(skin, SkinPath); }
            EditorUtility.CopySerialized(classic, skin);
            skin.name = "Skin_" + Id;
            skin.id = Id;
            skin.displayName = "Swift";
            skin.tagline = "No cape. No drag. All eye.";
            skin.rarity = SkinRarity.Common;
            skin.price = 900;
            skin.diamondPrice = 0;
            skin.sceneCharacter = false;
            skin.characterPrefab = prefab;
            skin.mesh = null;
            skin.keepSceneLook = true;
            skin.uiColor = new Color(1f, 0.45f, 0.65f);
            skin.overrideTrail = true;                        // the Curve runner's colours: white -> pink -> purple
            skin.trailHead = new Color(1f, 0.92f, 0.96f);
            skin.trailMid = new Color(1f, 0.45f, 0.65f);
            skin.trailTail = new Color(0.55f, 0.3f, 0.8f, 0f);
            skin.trailMaterial = keepTrail;
            skin.attachedParticles = CharacterAuras.Build.CharacterAuraBuilder.Find(Id);
            EditorUtility.SetDirty(skin);
            if (ShopLineup.IsBenched(Id)) catalog.skins.RemoveAll(s => s == skin);
            else ShopLineup.Place(skin);
            AssetDatabase.SaveAssets();
            return "[Swift] " + (fresh ? "made" : "rebuilt") + ": " + note + ", price " + skin.price + ", aura " + (skin.attachedParticles != null);
        }
    }
}
