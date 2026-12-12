using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Tools > Characters > Apply Shop Line-up (2026-12-04): the shop's order and the early characters' prices.
/// - Benched: the plain material skins and two soul cubes the user dropped from the shop. Their assets stay (a save that
///   owns or wears one falls back to the Totem via SkinCatalog.Find); builders skip re-adding them (IsBenched).
/// - Kept from the old tail (Pixel, Pip, Momo, Nori, Zuri, Fuzzo, Gloop, Parcel, Heech): repriced and moved in among the
///   early characters by price.
/// - Then the whole list after the Totem is ordered by asset price (stable, so equal prices keep their order).
/// Character builders call Place(skin) so a rebuild drops a skin straight into its price slot.
/// </summary>
public static class ShopLineup
{
    const string CatalogPath = "Assets/Checkpoints/Resources/SkinCatalog.asset";

    public static readonly HashSet<string> Benched = new HashSet<string>
    {
        "neon", "glass", "gold", "lava", "ice", "galaxy", "soul_cubert", "soul_bolt",
        // 2026-12-07: dropped from the shop by the user (assets kept)
        "pixel", "hero_boxley", "totem_curly", "totem_lovely", "totem_nova",
        // 2026-12-11: dropped by the user (Squish -> Sudsy the sponge, a Soul Cube)
        "soul_momo", "hero_squish", "hero_dozer", "totem_dread", "f1_nitro", "f1_sunset",
        // 2026-12-11 (later): Swift, the capeless Totem, dropped by the user (asset + trail + aura kept)
        "swift_totem",
    };

    // id -> (price, rarity). The soul builders carry the same numbers so a rebuild keeps them.
    static readonly Dictionary<string, (int price, SkinRarity rarity)> Prices = new Dictionary<string, (int, SkinRarity)>
    {
        { "soul_parcel", (800, SkinRarity.Common) },
        { "soul_gloop",  (1000, SkinRarity.Common) },
        { "soul_fuzzo",  (1400, SkinRarity.Common) },
        { "soul_pip",    (2400, SkinRarity.Common) },
        { "soul_zuri",   (4500, SkinRarity.Rare) },
        { "soul_momo",   (5200, SkinRarity.Rare) },
        { "soul_nori",   (7500, SkinRarity.Rare) },
        { "soul_heech",  (26000, SkinRarity.Epic) },
    };

    public static bool IsBenched(string id) => !string.IsNullOrEmpty(id) && Benched.Contains(id);

    [MenuItem("Tools/Characters/Apply Shop Line-up")]
    public static void ApplyMenu() => Debug.Log(Apply());

    public static string Apply()
    {
        var catalog = AssetDatabase.LoadAssetAtPath<SkinCatalog>(CatalogPath);
        if (catalog == null) return "ShopLineup: no catalog";
        int removed = catalog.skins.RemoveAll(s => s == null || IsBenched(s.id));
        int repriced = 0;
        foreach (CubeSkin s in catalog.skins)
            if (Prices.TryGetValue(s.id, out var p) && (s.price != p.price || s.rarity != p.rarity))
            {
                s.price = p.price; s.rarity = p.rarity;
                EditorUtility.SetDirty(s);
                repriced++;
            }
        Sort(catalog);
        EditorUtility.SetDirty(catalog);
        AssetDatabase.SaveAssets();
        var names = new List<string>();
        foreach (CubeSkin s in catalog.skins) names.Add(s.displayName + " " + s.price);
        return "ShopLineup: benched " + removed + ", repriced " + repriced + ", " + catalog.skins.Count + " skins:\n" + string.Join(" | ", names);
    }

    /// <summary>Adds (or moves) a skin into its price slot.</summary>
    public static void Place(CubeSkin skin)
    {
        var catalog = AssetDatabase.LoadAssetAtPath<SkinCatalog>(CatalogPath);
        if (catalog == null || skin == null || IsBenched(skin.id)) return;
        if (!catalog.skins.Contains(skin)) catalog.skins.Add(skin);
        Sort(catalog);
        EditorUtility.SetDirty(catalog);
    }

    // The Totem (the default skin) stays first; everything after it by asset price, stable.
    static void Sort(SkinCatalog catalog)
    {
        var list = catalog.skins;
        list.RemoveAll(s => s == null);
        CubeSkin first = list.Find(s => s.id == SaveSystem.DefaultSkin);
        var rest = new List<(CubeSkin s, int i)>();
        for (int i = 0; i < list.Count; i++) if (list[i] != first) rest.Add((list[i], i));
        rest.Sort((a, b) => a.s.price != b.s.price ? a.s.price.CompareTo(b.s.price) : a.i.CompareTo(b.i));
        list.Clear();
        if (first != null) list.Add(first);
        foreach (var r in rest) list.Add(r.s);
    }
}
