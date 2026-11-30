using UnityEditor;
using UnityEngine;

/// <summary>
/// Tools > Characters > Collect Shop Prefabs: puts everything the shop sells into Assets/Characters/Prefabs.
///   - character skins (a characterPrefab): the prefab itself is MOVED here (GUID kept, so the shop's references hold)
///   - plain cube skins (Neon, Glass, Gold, Lava, Ice, Pixel, Galaxy...): a ready-to-drop display prefab is built in
///     CubeSkins/ - the cube with the skin's material and its following particles. The shop itself keeps reading the
///     CubeSkin assets, so these are for placing a skin in a scene, a menu or a trailer.
/// Re-runnable.
/// </summary>
public static class ShopCharacterPrefabs
{
    const string Dir = "Assets/Characters/Prefabs", CubeDir = Dir + "/CubeSkins";
    const string CatalogPath = "Assets/Checkpoints/Resources/SkinCatalog.asset";

    [MenuItem("Tools/Characters/Collect Shop Prefabs")]
    public static void Collect()
    {
        Ensure("Assets/Characters"); Ensure(Dir); Ensure(CubeDir);
        var catalog = AssetDatabase.LoadAssetAtPath<SkinCatalog>(CatalogPath);
        if (catalog == null) { Debug.LogError("Characters: no SkinCatalog at " + CatalogPath); return; }
        Mesh cube = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
        int moved = 0, built = 0;
        foreach (CubeSkin sk in catalog.skins)
        {
            if (sk == null) continue;
            if (sk.characterPrefab != null)
            {
                string from = AssetDatabase.GetAssetPath(sk.characterPrefab);
                string to = Dir + "/" + System.IO.Path.GetFileName(from);
                if (from != to)
                {
                    string err = AssetDatabase.MoveAsset(from, to);
                    if (string.IsNullOrEmpty(err)) moved++; else Debug.LogWarning("Characters: " + from + " -> " + err);
                }
                continue;
            }
            var go = new GameObject("Skin_" + sk.id);
            go.AddComponent<MeshFilter>().sharedMesh = sk.mesh != null ? sk.mesh : cube;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = sk.material;
            if (sk.attachedParticles != null)
            {
                var fx = (GameObject)PrefabUtility.InstantiatePrefab(sk.attachedParticles);
                fx.transform.SetParent(go.transform, false);
            }
            PrefabUtility.SaveAsPrefabAsset(go, CubeDir + "/Skin_" + sk.id + ".prefab");
            Object.DestroyImmediate(go);
            built++;
        }
        AssetDatabase.SaveAssets();
        Debug.Log("Characters: moved " + moved + " character prefab(s), built " + built + " cube-skin prefab(s) in " + Dir + ".");
    }

    static void Ensure(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        int cut = path.LastIndexOf('/');
        AssetDatabase.CreateFolder(path.Substring(0, cut), path.Substring(cut + 1));
    }
}
