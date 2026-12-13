using System.Collections.Generic;
using UnityEngine;

/// <summary>The obstacle-leg pillar each level builds (3.12, DynamicPathGenerator.BuildPillarBody). Totem = the 4 stacked
/// totem blocks every level used to share.</summary>
public enum ObstacleTheme312
{
    Totem, RuinColumn, CoralTower, CastleTurret, Tulip, VoxelTree, Pencil, Rocket, Minaret,
    LanternStack, Cairn, BookStack, NeonPagoda, BarnSilo, OvergrownTree, Tram, LampTower, NeonBollard, HoverTruck, SeaMines, Submarine, DomePod, JellyStack, LifeguardTower, CruiserCar,
    WaterTank, LTrainCar, TyreStack, F1Car, ConeTower, DriftCoupe, BrickTower, ToyCar, BlockStack, BlockSlider,
}

/// <summary>
/// THEMED OBSTACLES (MainScene prop camera 3.12, obstacle legs only). From level 3 on every level stands its OWN
/// obstacle on the rail instead of the shared totem pillar, so the world reads as new and the runway feels like it
/// is changing with the theme, while the footprint stays the totem's: one cube across, at most one cube along the leg,
/// ~3.5-3.9 cubes out of the face (the kill reach and every gap are unchanged, so the difficulty is too).
///   3 Overgrown Ruins   a broken fluted column, moss on its capital
///   4 Jellyfish Grotto  a coral mushroom tower with glowing spots
///   5 Storybook Keep    a limestone turret with a coloured cone roof and a pennant
///   6 Blossom Vale      a giant tulip on a leafy mound
///   7 Brick Meadow      a voxel tree in a brick planter
///   8 Sketchbook        a giant pencil, point out
///   9 Rogue Planet      a rocket with fins and a glowing porthole
///  10 Spice Route       a minaret with an onion dome
///  11 Tsukiyo           a stack of red paper lanterns (chochin) glowing from inside
///  12 Green Valley      a cairn of red sandstone, moss on top
///  11 Lantern Peaks     a red-lacquered lamp tower: braced posts, a glowing lookout cabin, a pagoda roof
///  17 Verdant Spires    a red-domed sentinel pod on an ochre tower stub, a glowing orb on a bracket
///  13 Apocalypse        a dead tree in danger-red leaf with a signal lamp; the MOVING obstacles are an orange tram
///     (Grimoire, benched, keeps its red spellbooks stacked under a glowing crystal)
///  14 Neo Edo           a black pagoda with red roofs and neon trim
///  14 Chicago (3.15)    a red rooftop water tank on a steel stand, a Chicago-flag band; the MOVING ones a red L car
///  12 The Mooooo        a red barn silo: white bands, a hayloft door with an X, a domed cap, a glowing bell (Green Valley,
///                       benched, keeps its cairn)
/// Levels 3-10 take the stage's obstacle colour (LegStageColors) on their main part, so the within-level colour stages
/// still read; levels 11-14 keep a fixed strong red (red = danger, as their textured totems did).
///
/// One shared mesh per theme (flat shaded, vertex coloured) and one material (Resources/ObstacleTheme312, shader
/// Boxie/ObstacleTheme312). Vertex colour rgb = the colour, a = how much the stage colour tints it; uv.x = glow.
/// </summary>
public static class ObstacleThemes312
{
    /// <summary>The theme for a checkpoint by its display name (Totem for levels without their own).</summary>
    public static ObstacleTheme312 ForName(string displayName)
    {
        if (string.IsNullOrEmpty(displayName)) return ObstacleTheme312.Totem;
        string s = displayName.ToLowerInvariant();
        if (s.Contains("ruin")) return ObstacleTheme312.RuinColumn;
        if (s.Contains("jelly") || s.Contains("grotto")) return ObstacleTheme312.CoralTower;
        if (s.Contains("storybook") || s.Contains("keep")) return ObstacleTheme312.CastleTurret;
        if (s.Contains("blossom") || s.Contains("flower")) return ObstacleTheme312.Tulip;
        if (s.Contains("brick") || s.Contains("voxel")) return ObstacleTheme312.VoxelTree;
        if (s.Contains("sketch") || s.Contains("pencil")) return ObstacleTheme312.Pencil;
        if (s.Contains("rogue") || s.Contains("planet") || s.Contains("space")) return ObstacleTheme312.Rocket;
        if (s.Contains("spice")) return ObstacleTheme312.Minaret;
        if (s.Contains("tsukiyo")) return ObstacleTheme312.LanternStack;
        if (s.Contains("valley")) return ObstacleTheme312.Cairn;
        if (s.Contains("grimoire")) return ObstacleTheme312.BookStack;
        if (s.Contains("edo")) return ObstacleTheme312.NeonPagoda;
        if (s.Contains("moo")) return ObstacleTheme312.BarnSilo;
        if (s.Contains("apocalypse")) return ObstacleTheme312.OvergrownTree;
        if (s.Contains("lantern peaks")) return ObstacleTheme312.LampTower;
        if (s.Contains("cyber")) return ObstacleTheme312.NeonBollard;
        if (s.Contains("atlantis")) return ObstacleTheme312.SeaMines;
        if (s.Contains("verdant")) return ObstacleTheme312.DomePod;
        if (s.Contains("new friend")) return ObstacleTheme312.JellyStack;
        if (s.Contains("ocean drive")) return ObstacleTheme312.LifeguardTower;
        if (s.Contains("chicago")) return ObstacleTheme312.WaterTank;
        if (s.Contains("vegas") || s.Contains("grand prix")) return ObstacleTheme312.TyreStack;
        if (s.Contains("smoke show")) return ObstacleTheme312.ConeTower;
        if (s.Contains("toy kingdom")) return ObstacleTheme312.BrickTower;
        if (s.Contains("block rain")) return ObstacleTheme312.BlockStack;
        return ObstacleTheme312.Totem;
    }

    static readonly Dictionary<ObstacleTheme312, Mesh> bodies = new Dictionary<ObstacleTheme312, Mesh>();
    static Mesh band;
    static Material material;

    public static Material Material
    {
        get
        {
            if (material != null) return material;
            material = Resources.Load<Material>("ObstacleTheme312");
            if (material == null)
            {
                Shader sh = Shader.Find("Boxie/ObstacleTheme312");
                if (sh != null) material = new Material(sh) { name = "ObstacleTheme312 (runtime)" };
            }
            return material;
        }
    }

    /// <summary>The theme's pillar, base on the face at y = 0, +y out of the face, +-z along the leg (cube units).</summary>
    public static Mesh Body(ObstacleTheme312 t)
    {
        if (t == ObstacleTheme312.Totem) return null;
        if (bodies.TryGetValue(t, out Mesh m) && m != null) return m;
        var b = new MB();
        switch (t)
        {
            case ObstacleTheme312.RuinColumn: RuinColumn(b); break;
            case ObstacleTheme312.CoralTower: CoralTower(b); break;
            case ObstacleTheme312.CastleTurret: CastleTurret(b); break;
            case ObstacleTheme312.Tulip: Tulip(b); break;
            case ObstacleTheme312.VoxelTree: VoxelTree(b); break;
            case ObstacleTheme312.Pencil: Pencil(b); break;
            case ObstacleTheme312.Rocket: Rocket(b); break;
            case ObstacleTheme312.Minaret: Minaret(b); break;
            case ObstacleTheme312.LanternStack: LanternStack(b); break;
            case ObstacleTheme312.Cairn: Cairn(b); break;
            case ObstacleTheme312.BookStack: BookStack(b); break;
            case ObstacleTheme312.NeonPagoda: NeonPagoda(b); break;
            case ObstacleTheme312.BarnSilo: BarnSilo(b); break;
            case ObstacleTheme312.OvergrownTree: OvergrownTree(b); break;
            case ObstacleTheme312.Tram: Tram(b); break;
            case ObstacleTheme312.LampTower: LampTower(b); break;
            case ObstacleTheme312.NeonBollard: NeonBollard(b); break;
            case ObstacleTheme312.HoverTruck: HoverTruck(b); break;
            case ObstacleTheme312.SeaMines: SeaMines(b); break;
            case ObstacleTheme312.Submarine: Submarine(b); break;
            case ObstacleTheme312.DomePod: DomePod(b); break;
            case ObstacleTheme312.JellyStack: JellyStack(b); break;
            case ObstacleTheme312.LifeguardTower: LifeguardTower(b); break;
            case ObstacleTheme312.CruiserCar: CruiserCar(b); break;
            case ObstacleTheme312.WaterTank: WaterTank(b); break;
            case ObstacleTheme312.LTrainCar: LTrainCar(b); break;
            case ObstacleTheme312.TyreStack: TyreStack(b); break;
            case ObstacleTheme312.F1Car: F1Car(b); break;
            case ObstacleTheme312.ConeTower: ConeTower(b); break;
            case ObstacleTheme312.DriftCoupe: DriftCoupe(b); break;
            case ObstacleTheme312.BrickTower: BrickTower(b); break;
            case ObstacleTheme312.ToyCar: ToyCar(b); break;
            case ObstacleTheme312.BlockStack: BlockStack(b); break;
            case ObstacleTheme312.BlockSlider: BlockSlider(b); break;
        }
        m = b.ToMesh("ObstacleTheme312_" + t);
        bodies[t] = m;
        return m;
    }

    /// <summary>The rotor band of a rotating obstacle: a thin dark ring hugging the cube with glowing chevrons that point
    /// clockwise (seen from behind the runner) on every face. Centred on the rail, cube units.</summary>
    public static Mesh RotorBand(Color glow)
    {
        if (band != null) return band;
        var b = new MB();
        const float h = 0.5f, t = 0.035f, d = 0.3f;
        b.Paint(Hex(0x1C1A24), 0f);
        b.Box(new Vector3(0f, h + t * 0.5f, 0f), new Vector3(1f + 2f * t, t, d));
        b.Box(new Vector3(0f, -h - t * 0.5f, 0f), new Vector3(1f + 2f * t, t, d));
        b.Box(new Vector3(h + t * 0.5f, 0f, 0f), new Vector3(t, 1f, d));
        b.Box(new Vector3(-h - t * 0.5f, 0f, 0f), new Vector3(t, 1f, d));
        b.Paint(glow, 0f, 1f);
        for (int f = 0; f < 4; f++)
        {
            Quaternion q = Quaternion.AngleAxis(-90f * f, Vector3.forward);   // face f; its +x = the clockwise way round
            float y = h + t + 0.004f;
            for (int k = -1; k <= 1; k += 2)
            {
                Vector3 tip = q * new Vector3(0.13f + k * 0.22f, y, 0f);
                Vector3 l = q * new Vector3(-0.03f + k * 0.22f, y, 0.11f);
                Vector3 r = q * new Vector3(-0.03f + k * 0.22f, y, -0.11f);
                b.Tri(tip, l, r, q * Vector3.up);
            }
        }
        band = b.ToMesh("ObstacleRotorBand312");
        return band;
    }

    // ------------------------------------------------------------------ the designs (cube units)

    static readonly Color White = Color.white;

    // 3 Overgrown Ruins: slate plinth, fluted column (stage colour) with a broken drum, capital, moss cap and drips.
    static void RuinColumn(MB b)
    {
        b.Paint(Hex(0x5E6B78), 0f);
        b.Box(new Vector3(0f, 0.14f, 0f), new Vector3(0.94f, 0.28f, 0.94f));
        b.Paint(Gray(0.86f), 1f);
        b.Lathe(Vector3.zero, new[] { 0.28f, 0.36f, 0.46f }, new[] { 0.43f, 0.43f, 0.36f }, 10);
        b.Paint(White, 1f);
        b.Lathe(Vector3.zero, new[] { 0.46f, 2.7f }, new[] { 0.33f, 0.3f }, 8, 22.5f);
        b.Paint(Gray(0.92f), 1f);
        b.Lathe(new Vector3(0.035f, 0f, -0.02f), new[] { 2.72f, 3.08f }, new[] { 0.3f, 0.29f }, 8, 36f);
        b.Paint(Hex(0x2A2F3A), 0f);
        b.Box(new Vector3(0.06f, 1.55f, 0.315f), new Vector3(0.05f, 0.55f, 0.02f), Quaternion.Euler(0f, 0f, 14f));
        b.Box(new Vector3(-0.315f, 2.2f, 0.04f), new Vector3(0.02f, 0.4f, 0.05f), Quaternion.Euler(-12f, 0f, 0f));
        b.Paint(Gray(0.78f), 1f);
        b.Box(new Vector3(0f, 3.2f, 0f), new Vector3(0.86f, 0.24f, 0.86f), Quaternion.Euler(0f, 6f, 0f));
        b.Paint(Hex(0x6DB33F), 0f);
        b.Sphere(new Vector3(0f, 3.3f, 0f), 0.44f, 0.42f, 8, 4);
        b.Box(new Vector3(0.4f, 3.02f, 0.18f), new Vector3(0.1f, 0.34f, 0.14f));
        b.Box(new Vector3(-0.3f, 2.98f, -0.4f), new Vector3(0.14f, 0.42f, 0.1f));
        b.Paint(Hex(0x5A9A34), 0f);
        b.Box(new Vector3(0.2f, 0.33f, 0.4f), new Vector3(0.3f, 0.12f, 0.12f));
        b.Box(new Vector3(-0.4f, 0.33f, -0.1f), new Vector3(0.12f, 0.12f, 0.34f));
    }

    // 4 Jellyfish Grotto: indigo rock, pale stem, three mushroom caps (stage colour) with glowing cyan spots.
    static void CoralTower(MB b)
    {
        b.Paint(Hex(0x3B3470), 0f);
        b.Sphere(new Vector3(0f, 0.06f, 0f), 0.46f, 0.48f, 7, 4);
        b.Paint(Hex(0xE8D8F0), 0.2f);
        b.Lathe(Vector3.zero, new[] { 0.1f, 3.1f }, new[] { 0.2f, 0.14f }, 6);
        float[] ys = { 0.95f, 1.95f, 2.85f };
        float[] rs = { 0.47f, 0.43f, 0.4f };
        float[] hs = { 0.36f, 0.36f, 0.72f };
        for (int k = 0; k < 3; k++)
        {
            float y = ys[k], r = rs[k], h = hs[k];
            b.Paint(k == 1 ? Gray(0.86f) : White, 1f);
            b.Lathe(Vector3.zero, new[] { y, y + 0.07f, y + h * 0.5f, y + h * 0.86f, y + h },
                                  new[] { 0.17f, r, r * 0.9f, r * 0.5f, 0f }, 7, 10f * k);
            b.Paint(Hex(0x6FE8FF), 0f, 1f);
            for (int s = 0; s < 3; s++)
            {
                float a = (40f * k + 120f * s) * Mathf.Deg2Rad, rr = r * 0.62f;
                b.Box(new Vector3(Mathf.Cos(a) * rr, y + h * 0.62f, Mathf.Sin(a) * rr), Vector3.one * 0.1f, Quaternion.Euler(0f, 30f * s, 0f));
            }
        }
    }

    // 5 Storybook Keep: limestone turret, slit windows, eave, cone roof and pennant in the stage colour.
    static void CastleTurret(MB b)
    {
        Color lime = Hex(0xEDE3CC), trim = Hex(0xC9BC9F);
        b.Paint(trim, 0.25f);
        b.Lathe(Vector3.zero, new[] { 0f, 0.3f }, new[] { 0.45f, 0.44f }, 10);
        b.Paint(lime, 0.25f);
        b.Lathe(Vector3.zero, new[] { 0.3f, 2.45f }, new[] { 0.41f, 0.38f }, 10);
        b.Paint(trim, 0.25f);
        b.Lathe(Vector3.zero, new[] { 1.48f, 1.56f }, new[] { 0.405f, 0.405f }, 10);
        b.Lathe(Vector3.zero, new[] { 2.42f, 2.54f }, new[] { 0.47f, 0.47f }, 10);
        b.Paint(Hex(0x3A2E2A), 0f);
        b.Box(new Vector3(0f, 1.95f, 0.385f), new Vector3(0.11f, 0.34f, 0.04f));
        b.Box(new Vector3(0f, 1.95f, -0.385f), new Vector3(0.11f, 0.34f, 0.04f));
        b.Box(new Vector3(0.4f, 0.95f, 0f), new Vector3(0.04f, 0.28f, 0.1f));
        b.Box(new Vector3(-0.4f, 0.95f, 0f), new Vector3(0.04f, 0.28f, 0.1f));
        b.Paint(White, 1f);
        b.Lathe(Vector3.zero, new[] { 2.54f, 3.56f }, new[] { 0.5f, 0f }, 10);
        b.Paint(Hex(0x5A4632), 0f);
        b.Box(new Vector3(0f, 3.7f, 0f), new Vector3(0.04f, 0.36f, 0.04f));
        b.Paint(Gray(0.9f), 1f);
        b.Box(new Vector3(0.13f, 3.8f, 0f), new Vector3(0.24f, 0.14f, 0.025f));
    }

    // 6 Blossom Vale: leafy mound, two leaves, stem, a big tulip bloom (stage colour) with three petal tips.
    static void Tulip(MB b)
    {
        b.Paint(Hex(0x5FAE3A), 0f);
        b.Lathe(Vector3.zero, new[] { 0f, 0.22f, 0.52f }, new[] { 0.4f, 0.44f, 0f }, 7);
        b.Paint(Hex(0x6CC24A), 0f);
        b.Box(new Vector3(0.2f, 0.95f, 0f), new Vector3(0.1f, 1.25f, 0.34f), Quaternion.Euler(0f, 0f, -20f));
        b.Box(new Vector3(-0.17f, 0.85f, 0.04f), new Vector3(0.1f, 1.05f, 0.3f), Quaternion.Euler(0f, 18f, 22f));
        b.Paint(Hex(0x4E9A33), 0f);
        b.Lathe(Vector3.zero, new[] { 0.3f, 2.3f }, new[] { 0.1f, 0.085f }, 6);
        b.Lathe(Vector3.zero, new[] { 2.22f, 2.4f }, new[] { 0.1f, 0.22f }, 6);
        b.Paint(White, 1f);
        b.Lathe(Vector3.zero, new[] { 2.34f, 2.55f, 3.05f, 3.28f }, new[] { 0.18f, 0.39f, 0.45f, 0.4f }, 6, 30f);
        b.Paint(Gray(0.88f), 1f);
        for (int k = 0; k < 3; k++)
        {
            float a = (120f * k + 30f) * Mathf.Deg2Rad;
            b.Lathe(new Vector3(Mathf.Cos(a) * 0.22f, 0f, Mathf.Sin(a) * 0.22f), new[] { 3.16f, 3.64f }, new[] { 0.2f, 0f }, 4, 120f * k);
        }
        b.Paint(Hex(0xFFE066), 0f);
        b.Sphere(new Vector3(0f, 3.3f, 0f), 0.11f, 1f, 5, 3);
    }

    // 7 Brick Meadow: a two-tone brick planter, square trunk, stacked voxel crown (stage colour).
    static void VoxelTree(MB b)
    {
        b.Paint(Hex(0xB5523B), 0f);
        b.Box(new Vector3(0f, 0.13f, 0f), new Vector3(0.88f, 0.26f, 0.88f));
        b.Paint(Hex(0x93412E), 0f);
        b.Box(new Vector3(0f, 0.38f, 0f), new Vector3(0.82f, 0.24f, 0.82f));
        b.Paint(Hex(0x7A4E2C), 0f);
        b.Box(new Vector3(0f, 1.2f, 0f), new Vector3(0.34f, 1.4f, 0.34f));
        b.Paint(White, 1f);
        b.Box(new Vector3(0f, 2.2f, 0f), new Vector3(0.92f, 0.62f, 0.92f));
        b.Paint(Gray(0.84f), 1f);
        b.Box(new Vector3(0f, 2.8f, 0f), new Vector3(0.7f, 0.58f, 0.7f));
        b.Paint(White, 1f);
        b.Box(new Vector3(0f, 3.3f, 0f), new Vector3(0.42f, 0.42f, 0.42f));
        b.Paint(Gray(0.72f), 1f);
        b.Box(new Vector3(0.36f, 2.6f, 0.22f), Vector3.one * 0.26f);
        b.Box(new Vector3(-0.34f, 1.98f, -0.26f), Vector3.one * 0.24f);
        b.Paint(Gray(1f), 0.35f);
        b.Box(new Vector3(0.22f, 2.36f, 0.465f), new Vector3(0.14f, 0.14f, 0.02f));
        b.Box(new Vector3(-0.465f, 2.1f, -0.1f), new Vector3(0.02f, 0.14f, 0.14f));
    }

    // 8 Sketchbook: eraser, ridged ferrule, hexagonal body (stage colour), bare wood cone, graphite point.
    static void Pencil(MB b)
    {
        b.Paint(Hex(0xD9D4CF), 0f);
        b.Lathe(Vector3.zero, new[] { 0f, 0.34f }, new[] { 0.38f, 0.38f }, 6);
        b.Paint(Hex(0x9A9A9A), 0f);
        b.Lathe(Vector3.zero, new[] { 0.34f, 0.62f }, new[] { 0.4f, 0.4f }, 12);
        b.Paint(Hex(0xC4C4C4), 0f);
        b.Lathe(Vector3.zero, new[] { 0.41f, 0.45f }, new[] { 0.415f, 0.415f }, 12);
        b.Lathe(Vector3.zero, new[] { 0.52f, 0.56f }, new[] { 0.415f, 0.415f }, 12);
        b.Paint(White, 1f);
        b.Lathe(Vector3.zero, new[] { 0.62f, 2.85f }, new[] { 0.4f, 0.4f }, 6);
        b.Paint(Hex(0xE8DCC4), 0f);
        b.Lathe(Vector3.zero, new[] { 2.85f, 3.42f }, new[] { 0.4f, 0.1f }, 6);
        b.Paint(Hex(0x2B2B2B), 0f);
        b.Lathe(Vector3.zero, new[] { 3.42f, 3.74f }, new[] { 0.1f, 0f }, 6);
    }

    // 9 Rogue Planet: nozzle, white hull, stripes / fins / nose cone in the stage colour, glowing portholes.
    static void Rocket(MB b)
    {
        b.Paint(Hex(0x3A3550), 0f);
        b.Lathe(Vector3.zero, new[] { 0f, 0.22f }, new[] { 0.3f, 0.2f }, 10);
        b.Paint(Hex(0xECE8F2), 0.15f);
        b.Lathe(Vector3.zero, new[] { 0.22f, 0.4f, 2.45f, 2.6f }, new[] { 0.32f, 0.37f, 0.37f, 0.36f }, 10);
        b.Paint(White, 1f);
        b.Lathe(Vector3.zero, new[] { 0.95f, 1.12f }, new[] { 0.38f, 0.38f }, 10);
        b.Lathe(Vector3.zero, new[] { 2.2f, 2.3f }, new[] { 0.38f, 0.38f }, 10);
        b.Lathe(Vector3.zero, new[] { 2.6f, 3.0f, 3.35f, 3.62f }, new[] { 0.36f, 0.3f, 0.15f, 0f }, 10);
        b.Paint(Gray(0.82f), 1f);
        for (int k = 0; k < 4; k++)
        {
            Quaternion q = Quaternion.Euler(0f, 45f + 90f * k, 0f);
            b.Box(q * new Vector3(0.4f, 0f, 0f) + Vector3.up * 0.58f, new Vector3(0.2f, 0.66f, 0.07f), q);
        }
        for (int s = -1; s <= 1; s += 2)
        {
            b.Paint(Hex(0x4A4466), 0f);
            b.Box(new Vector3(0f, 1.72f, 0.36f * s), new Vector3(0.27f, 0.27f, 0.04f));
            b.Paint(Hex(0x7FE3FF), 0f, 1f);
            b.Box(new Vector3(0f, 1.72f, 0.378f * s), new Vector3(0.19f, 0.19f, 0.02f));
        }
    }

    // 10 Spice Route: sandstone base and shaft, arched niches, a tile band and onion dome in the stage colour, gold finial.
    static void Minaret(MB b)
    {
        Color sand = Hex(0xE8B77A), dark = Hex(0xB97B45);
        b.Paint(Hex(0xD9A066), 0.3f);
        b.Box(new Vector3(0f, 0.2f, 0f), new Vector3(0.84f, 0.4f, 0.84f));
        b.Paint(dark, 0.3f);
        b.Box(new Vector3(0f, 0.43f, 0f), new Vector3(0.9f, 0.06f, 0.9f));
        b.Paint(sand, 0.3f);
        b.Lathe(Vector3.zero, new[] { 0.46f, 2.3f }, new[] { 0.3f, 0.26f }, 8, 22.5f);
        b.Paint(Hex(0x6B3A26), 0f);
        b.Box(new Vector3(0f, 1.25f, 0.285f), new Vector3(0.13f, 0.4f, 0.03f));
        b.Box(new Vector3(0f, 1.25f, -0.285f), new Vector3(0.13f, 0.4f, 0.03f));
        b.Box(new Vector3(0.285f, 1.25f, 0f), new Vector3(0.03f, 0.4f, 0.13f));
        b.Box(new Vector3(-0.285f, 1.25f, 0f), new Vector3(0.03f, 0.4f, 0.13f));
        b.Paint(White, 1f);
        b.Lathe(Vector3.zero, new[] { 1.78f, 1.9f }, new[] { 0.29f, 0.285f }, 8, 22.5f);
        b.Paint(dark, 0.3f);
        b.Lathe(Vector3.zero, new[] { 2.3f, 2.42f, 2.5f }, new[] { 0.27f, 0.43f, 0.43f }, 8, 22.5f);
        b.Paint(sand, 0.3f);
        b.Lathe(Vector3.zero, new[] { 2.5f, 2.95f }, new[] { 0.2f, 0.19f }, 8, 22.5f);
        b.Paint(White, 1f);
        b.Lathe(Vector3.zero, new[] { 2.95f, 3.03f, 3.15f, 3.3f, 3.45f, 3.56f }, new[] { 0.21f, 0.28f, 0.31f, 0.26f, 0.12f, 0.03f }, 10);
        b.Paint(Hex(0xF2C14E), 0f, 0.35f);
        b.Lathe(Vector3.zero, new[] { 3.54f, 3.88f }, new[] { 0.03f, 0.012f }, 6);
        b.Sphere(new Vector3(0f, 3.7f, 0f), 0.06f, 1f, 6, 3);
    }

    // 11 Tsukiyo: three red paper lanterns (ribbed, black caps) on a dark pole, warm light inside.
    static void LanternStack(MB b)
    {
        b.Paint(Hex(0x1E1A1C), 0f);
        b.Lathe(Vector3.zero, new[] { 0f, 0.16f }, new[] { 0.36f, 0.3f }, 8);
        b.Lathe(Vector3.zero, new[] { 0.16f, 3.55f }, new[] { 0.05f, 0.05f }, 6);
        float y = 0.22f;
        float[] hs = { 1.12f, 1.0f, 0.9f };
        float[] rs = { 0.45f, 0.43f, 0.4f };
        for (int k = 0; k < 3; k++)
        {
            float h = hs[k], r = rs[k];
            b.Paint(Hex(0x1E1A1C), 0f);
            b.Lathe(Vector3.zero, new[] { y, y + 0.1f }, new[] { r * 0.55f, r * 0.55f }, 8);
            b.Paint(Hex(0xE0283A), 0f);
            float y0 = y + 0.1f, y1 = y + h - 0.1f, m = (y0 + y1) * 0.5f, hh = (y1 - y0) * 0.5f;
            var ly = new float[7]; var lr = new float[7];
            for (int s = 0; s < 7; s++)
            {
                float a = Mathf.Lerp(-1f, 1f, s / 6f);
                ly[s] = m + a * hh;
                lr[s] = Mathf.Lerp(r * 0.55f, r, Mathf.Sqrt(Mathf.Max(0f, 1f - a * a)));
            }
            b.Lathe(Vector3.zero, ly, lr, 8, 22.5f * k, 1f, false, false);
            b.Paint(Hex(0xFF9A5A), 0f, 0.75f);
            b.Lathe(Vector3.zero, new[] { m - 0.035f, m + 0.035f }, new[] { r + 0.012f, r + 0.012f }, 8, 22.5f * k);
            b.Paint(Hex(0x1E1A1C), 0f);
            b.Lathe(Vector3.zero, new[] { y1, y1 + 0.1f }, new[] { r * 0.55f, r * 0.55f }, 8);
            y += h + 0.04f;
        }
        b.Paint(Hex(0xF2C14E), 0f, 0.3f);
        b.Sphere(new Vector3(0f, y + 0.08f, 0f), 0.09f, 1f, 6, 3);
    }

    // 12 Green Valley: a cairn of red sandstone with dark strata, moss on top, grass at its foot.
    static void Cairn(MB b)
    {
        float[] r = { 0.47f, 0.42f, 0.38f, 0.33f, 0.28f, 0.22f };
        float[] h = { 0.7f, 0.68f, 0.64f, 0.6f, 0.56f, 0.5f };
        float[] dx = { 0.02f, -0.04f, 0.04f, -0.02f, 0.03f, 0f };
        Color[] c = { Hex(0xB8483A), Hex(0xA33A30), Hex(0xC4553F), Hex(0xA8402F), Hex(0xBF4D3C), Hex(0xB04536) };
        float y = 0f;
        for (int k = 0; k < r.Length; k++)
        {
            float cy = y + h[k] * 0.5f;
            b.Paint(c[k], 0f);
            b.Sphere(new Vector3(dx[k], cy, -dx[k] * 0.5f), r[k], h[k] / (2f * r[k]), 7, 4, 23f * k);
            b.Paint(Hex(0x5A221C), 0f);
            b.Lathe(new Vector3(dx[k], 0f, -dx[k] * 0.5f), new[] { cy - 0.03f, cy + 0.03f }, new[] { r[k] * 0.985f, r[k] * 0.985f }, 7, 23f * k);
            y += h[k] * 0.84f;
        }
        b.Paint(Hex(0x6FA83E), 0f);
        b.Sphere(new Vector3(0f, y + 0.06f, 0f), 0.2f, 0.45f, 6, 3);
        b.Paint(Hex(0x7DB548), 0f);
        for (int k = 0; k < 6; k++)
        {
            float a = (60f * k + 15f) * Mathf.Deg2Rad;
            b.Lathe(new Vector3(Mathf.Cos(a) * 0.42f, 0f, Mathf.Sin(a) * 0.42f), new[] { 0f, 0.34f }, new[] { 0.06f, 0f }, 4, 30f * k);
        }
    }

    // 13 Grimoire: six red / crimson spellbooks (cream pages, darker spine, gold clasp) and a glowing rune crystal.
    static void BookStack(MB b)
    {
        Color[] cover = { Hex(0xB0202C), Hex(0x8E1A3A), Hex(0xC2302A), Hex(0x7A1828), Hex(0xA8243A), Hex(0xC23A30) };
        float y = 0f;
        for (int k = 0; k < 6; k++)
        {
            float h = 0.27f + 0.03f * ((k * 7) % 3), w = 0.88f - 0.03f * k, d = 0.68f - 0.025f * k;
            Quaternion q = Quaternion.Euler(0f, (k & 1) == 0 ? 7f + 3f * k : -9f - 2f * k, 0f);
            Vector3 o = new Vector3(0f, y, 0f);
            b.Paint(cover[k], 0f);
            b.Box(o + q * new Vector3(0f, 0.045f, 0f), new Vector3(w, 0.09f, d), q);
            b.Box(o + q * new Vector3(0f, h - 0.045f, 0f), new Vector3(w, 0.09f, d), q);
            b.Paint(cover[k] * 0.72f, 0f);
            b.Box(o + q * new Vector3(-w * 0.5f + 0.03f, h * 0.5f, 0f), new Vector3(0.06f, h, d), q);
            b.Paint(Hex(0xF1E6C8), 0f);
            b.Box(o + q * new Vector3(0.02f, h * 0.5f, 0f), new Vector3(w - 0.1f, h - 0.17f, d - 0.08f), q);   // recessed: red covers dominate (red = danger)
            b.Paint(Hex(0xE8B84A), 0f, 0.4f);
            b.Box(o + q * new Vector3(-w * 0.5f + 0.03f, h * 0.5f, 0f), new Vector3(0.07f, 0.05f, d * 0.6f), q);
            y += h;
        }
        b.Paint(Hex(0x64F2D0), 0f, 0.55f);
        b.Lathe(Vector3.zero, new[] { y, y + 0.55f, y + 1.75f }, new[] { 0.09f, 0.3f, 0f }, 5, 18f);
        b.Paint(Hex(0xFFD36B), 0f, 1f);
        for (int k = 0; k < 3; k++)
        {
            float a = (120f * k + 60f) * Mathf.Deg2Rad;
            b.Box(new Vector3(Mathf.Cos(a) * 0.38f, y + 0.45f + 0.3f * k, Mathf.Sin(a) * 0.38f), Vector3.one * 0.09f, Quaternion.Euler(45f, 30f * k, 0f));
        }
    }

    // 14 Neo Edo: a black three-tier pagoda, red roofs, neon trim (pink / cyan) and glowing windows, a ringed spire.
    static void NeonPagoda(MB b)
    {
        Color body = Hex(0x1E1828), red = Hex(0xE61C2A), pink = Hex(0xFF3FA8), cyan = Hex(0x3FF0FF), gold = Hex(0xF4C450);
        b.Paint(Hex(0x14101A), 0f);
        b.Box(new Vector3(0f, 0.12f, 0f), new Vector3(0.88f, 0.24f, 0.88f));
        float y = 0.24f;
        for (int k = 0; k < 3; k++)
        {
            float bh = 0.62f - 0.06f * k, w = 0.62f - 0.1f * k, rr = 0.66f - 0.08f * k;
            Color neon = (k & 1) == 0 ? pink : cyan;
            b.Paint(body, 0f);
            b.Box(new Vector3(0f, y + bh * 0.5f, 0f), new Vector3(w, bh, w));
            b.Paint(neon, 0f, 1f);
            b.Box(new Vector3(0f, y + bh * 0.55f, w * 0.5f + 0.006f), new Vector3(w * 0.6f, bh * 0.34f, 0.02f));
            b.Box(new Vector3(0f, y + bh * 0.55f, -w * 0.5f - 0.006f), new Vector3(w * 0.6f, bh * 0.34f, 0.02f));
            b.Box(new Vector3(w * 0.5f + 0.006f, y + bh * 0.55f, 0f), new Vector3(0.02f, bh * 0.34f, w * 0.6f));
            b.Box(new Vector3(-w * 0.5f - 0.006f, y + bh * 0.55f, 0f), new Vector3(0.02f, bh * 0.34f, w * 0.6f));
            b.Paint(red, 0f);
            b.Lathe(Vector3.zero, new[] { y + bh, y + bh + 0.08f, y + bh + 0.27f }, new[] { rr, rr - 0.02f, 0.3f - 0.05f * k }, 4, 45f);
            b.Paint(k == 1 ? gold : neon, 0f, 1f);
            b.Lathe(Vector3.zero, new[] { y + bh - 0.035f, y + bh }, new[] { rr + 0.01f, rr + 0.01f }, 4, 45f);
            y += bh + 0.27f;
        }
        b.Paint(body, 0f);
        b.Lathe(Vector3.zero, new[] { y - 0.05f, y + 0.8f }, new[] { 0.07f, 0.03f }, 6);
        for (int k = 0; k < 3; k++)
        {
            b.Paint((k & 1) == 0 ? red : gold, 0f, 0.8f);
            float ry = y + 0.15f + 0.2f * k;
            b.Lathe(Vector3.zero, new[] { ry, ry + 0.05f }, new[] { 0.13f - 0.02f * k, 0.13f - 0.02f * k }, 8);
        }
        b.Paint(cyan, 0f, 1f);
        b.Sphere(new Vector3(0f, y + 0.86f, 0f), 0.075f, 1f, 6, 3);
    }


    // Verdant Spires: a sentinel pod like the reference's red dome - an ochre tower stub with ring bands, a glowing orb on
    // a bracket, crowned by a big red dome with an antenna. Red = danger, as every level 11+ obstacle.
    static void DomePod(MB b)
    {
        Color ochre = Hex(0xD6A422), ochreD = Hex(0x9A7420), steel = Hex(0x3E4A34), red = Hex(0xF2321A), redD = Hex(0xB01E12), orb = Hex(0xFFF496);
        b.Paint(steel, 0f);
        b.Lathe(Vector3.zero, new[] { 0f, 0.18f }, new[] { 0.46f, 0.42f }, 10);
        b.Paint(ochre, 0f);
        b.Lathe(Vector3.zero, new[] { 0.18f, 1.2f, 2.3f }, new[] { 0.36f, 0.33f, 0.36f }, 10);
        b.Paint(steel, 0f);
        b.Lathe(Vector3.zero, new[] { 0.95f, 1.08f }, new[] { 0.4f, 0.4f }, 10);
        b.Lathe(Vector3.zero, new[] { 1.9f, 2.02f }, new[] { 0.4f, 0.4f }, 10);
        b.Paint(ochreD, 0f);
        b.Box(new Vector3(0.36f, 1.5f, 0f), new Vector3(0.22f, 0.4f, 0.3f));                      // a side pod
        b.Paint(steel, 0f);
        b.Box(new Vector3(0f, 1.62f, 0.42f), new Vector3(0.05f, 0.05f, 0.24f));                    // the orb's bracket
        b.Paint(orb, 0f, 1f);
        b.Sphere(new Vector3(0f, 1.52f, 0.56f), 0.1f, 1f, 8, 4);
        b.Paint(steel, 0f);
        b.Lathe(Vector3.zero, new[] { 2.3f, 2.42f }, new[] { 0.46f, 0.46f }, 10);                 // the dome's rim
        b.Paint(red, 0f, 0.15f);
        b.Sphere(new Vector3(0f, 2.42f, 0f), 0.46f, 0.85f, 12, 6);                               // the red dome
        b.Paint(redD, 0f);
        b.Lathe(Vector3.zero, new[] { 2.42f, 2.5f }, new[] { 0.47f, 0.45f }, 10);
        b.Paint(steel, 0f);
        b.Lathe(Vector3.zero, new[] { 2.8f, 3.6f }, new[] { 0.04f, 0.02f }, 6);                   // antenna
        b.Paint(red, 0f, 1f);
        b.Sphere(new Vector3(0f, 3.62f, 0f), 0.06f, 1f, 6, 3);
    }

    // Lantern Peaks: a red-lacquered wooden lamp tower like the reference's lattice towers - four posts with X-bracing, a
    // lookout cabin glowing from inside, a pagoda roof with a gold finial. Red = danger, as every level 11+ obstacle.
    static void LampTower(MB b)
    {
        Color red = Hex(0xE0302C), redD = Hex(0xA81E24), dark = Hex(0x26202A), gold = Hex(0xF0B848), lamp = Hex(0xFFC060), roof = Hex(0x3A4C78);
        b.Paint(dark, 0f);
        b.Lathe(Vector3.zero, new[] { 0f, 0.16f }, new[] { 0.48f, 0.42f }, 4, 45f);                       // the plinth
        b.Paint(red, 0f);
        foreach (float sx in new[] { -1f, 1f })
            foreach (float sz in new[] { -1f, 1f })
                b.Box(new Vector3(sx * 0.3f, 1.3f, sz * 0.3f), new Vector3(0.1f, 2.3f, 0.1f));               // the posts
        b.Paint(redD, 0f);
        for (int k = 0; k < 2; k++)
        {
            float y = 0.75f + k * 0.95f;
            foreach (float s in new[] { -1f, 1f })
            {
                b.Box(new Vector3(0f, y, s * 0.3f), new Vector3(0.78f, 0.06f, 0.05f), Quaternion.Euler(0f, 0f, 48f));   // X-bracing
                b.Box(new Vector3(0f, y, s * 0.3f), new Vector3(0.78f, 0.06f, 0.05f), Quaternion.Euler(0f, 0f, -48f));
                b.Box(new Vector3(s * 0.3f, y, 0f), new Vector3(0.05f, 0.06f, 0.78f), Quaternion.Euler(48f, 0f, 0f));
                b.Box(new Vector3(s * 0.3f, y, 0f), new Vector3(0.05f, 0.06f, 0.78f), Quaternion.Euler(-48f, 0f, 0f));
            }
        }
        b.Paint(dark, 0f);
        b.Box(new Vector3(0f, 2.5f, 0f), new Vector3(0.96f, 0.1f, 0.96f));                                  // the lookout floor
        b.Paint(red, 0f);
        b.Box(new Vector3(0f, 2.86f, 0f), new Vector3(0.62f, 0.62f, 0.62f));                                 // the cabin
        b.Paint(lamp, 0f, 1f);
        b.Box(new Vector3(0f, 2.88f, 0.315f), new Vector3(0.36f, 0.34f, 0.02f));                              // its lit windows
        b.Box(new Vector3(0f, 2.88f, -0.315f), new Vector3(0.36f, 0.34f, 0.02f));
        b.Box(new Vector3(0.315f, 2.88f, 0f), new Vector3(0.02f, 0.34f, 0.36f));
        b.Box(new Vector3(-0.315f, 2.88f, 0f), new Vector3(0.02f, 0.34f, 0.36f));
        b.Paint(roof, 0f);
        b.Lathe(Vector3.zero, new[] { 3.14f, 3.24f, 3.62f }, new[] { 0.5f, 0.42f, 0.08f }, 4, 45f);           // the pagoda roof
        b.Paint(gold, 0f, 0.6f);
        b.Sphere(new Vector3(0f, 3.72f, 0f), 0.08f, 1.2f, 6, 3);
        b.Paint(lamp, 0f, 1f);
        b.Sphere(new Vector3(0f, 2.24f, 0f), 0.12f, 1.3f, 6, 3);                                             // a lantern under the floor
    }

    // 12 The Mooooo: a red barn silo - white bands, a white hayloft door with an X brace, a domed grey cap, a glowing bell
    // and a weathervane on top. Red = danger, as every level 11+ obstacle.
    // 13 Apocalypse: a gnarled dead tree in danger-red autumn leaf, a rusted signal lamp glowing on its trunk.
    static void OvergrownTree(MB b)
    {
        Color bark = Hex(0x5E4032), barkD = Hex(0x3E2A26), red = Hex(0xE2362C), redD = Hex(0xB0222A), orange = Hex(0xFF7A2E);
        b.Paint(barkD, 0f);
        b.Lathe(Vector3.zero, new[] { 0f, 0.22f }, new[] { 0.42f, 0.2f }, 7, 10f);                  // the root flare
        b.Paint(bark, 0f);
        b.Lathe(Vector3.zero, new[] { 0.18f, 1.2f, 2.3f }, new[] { 0.2f, 0.15f, 0.11f }, 7, 25f);
        b.Box(new Vector3(0.2f, 1.75f, 0f), new Vector3(0.46f, 0.1f, 0.1f), Quaternion.Euler(0f, 0f, 38f));   // two boughs
        b.Box(new Vector3(-0.18f, 1.45f, 0.04f), new Vector3(0.4f, 0.09f, 0.09f), Quaternion.Euler(0f, 0f, -42f));
        // the crown: lumps of red leaf, darker underneath, orange where the sun catches
        b.Paint(redD, 0f);
        b.Sphere(new Vector3(0.3f, 2.0f, 0f), 0.24f, 0.85f, 7, 4);
        b.Sphere(new Vector3(-0.3f, 1.72f, 0.05f), 0.2f, 0.85f, 7, 4);
        b.Paint(red, 0f);
        b.Sphere(new Vector3(0f, 2.62f, 0f), 0.46f, 0.82f, 8, 5);
        b.Sphere(new Vector3(-0.14f, 3.12f, 0.1f), 0.36f, 0.85f, 8, 4);
        b.Paint(orange, 0f, 0.25f);
        b.Sphere(new Vector3(0.12f, 3.46f, -0.06f), 0.26f, 0.85f, 7, 4);
        b.Sphere(new Vector3(-0.26f, 2.86f, -0.2f), 0.2f, 0.85f, 6, 3);
        // the signal lamp
        b.Paint(barkD, 0f);
        b.Box(new Vector3(0f, 1.02f, 0.2f), new Vector3(0.2f, 0.34f, 0.12f));
        b.Box(new Vector3(0f, 1.02f, -0.2f), new Vector3(0.2f, 0.34f, 0.12f));
        b.Paint(Hex(0xFF4030), 0f, 1f);
        b.Sphere(new Vector3(0f, 1.06f, 0.27f), 0.075f, 1f, 6, 3);
        b.Sphere(new Vector3(0f, 1.06f, -0.27f), 0.075f, 1f, 6, 3);
    }

    // Cyber City: a hazard bollard - a dark octagonal column wrapped in glowing red neon rings, a red holo "X" panel on
    // both faces, a red beacon on top. Red = danger, as every level 11+ obstacle.
    static void NeonBollard(MB b)
    {
        Color dark = Hex(0x1E1A28), metal = Hex(0x3A3448), red = Hex(0xFF2440), redD = Hex(0x8A1426);
        b.Paint(dark, 0f);
        b.Lathe(Vector3.zero, new[] { 0f, 0.26f }, new[] { 0.46f, 0.42f }, 8, 22.5f);                    // the foot
        b.Paint(metal, 0f);
        b.Lathe(Vector3.zero, new[] { 0.26f, 3.1f }, new[] { 0.3f, 0.26f }, 8, 22.5f);                   // the column
        for (int k = 0; k < 4; k++)
        {
            float y = 0.55f + k * 0.68f;
            b.Paint(red, 0f, 1f);
            b.Lathe(Vector3.zero, new[] { y, y + 0.1f }, new[] { 0.33f - k * 0.01f, 0.33f - k * 0.01f }, 8, 22.5f);   // neon rings
        }
        // the holo panels, front and back
        foreach (float sz in new[] { 1f, -1f })
        {
            b.Paint(redD, 0f);
            b.Box(new Vector3(0f, 1.9f, sz * 0.3f), new Vector3(0.5f, 0.62f, 0.04f));
            b.Paint(red, 0f, 1f);
            b.Box(new Vector3(0f, 1.9f, sz * 0.33f), new Vector3(0.5f, 0.09f, 0.02f), Quaternion.Euler(0f, 0f, 45f));
            b.Box(new Vector3(0f, 1.9f, sz * 0.33f), new Vector3(0.5f, 0.09f, 0.02f), Quaternion.Euler(0f, 0f, -45f));
        }
        b.Paint(dark, 0f);
        b.Lathe(Vector3.zero, new[] { 3.1f, 3.22f }, new[] { 0.34f, 0.3f }, 8, 22.5f);
        b.Paint(red, 0f, 1f);
        b.Sphere(new Vector3(0f, 3.36f, 0f), 0.14f, 1f, 7, 4);                                           // the beacon
    }

    // Cyber City, the MOVING obstacles: a hover truck sliding down the leg - a gunmetal box with a cyan-glass cab at both
    // ends, a red light bar, red underglow and a red stripe (red = danger), white headlamps.
    static void HoverTruck(MB b)
    {
        Color body = Hex(0x2C2838), dark = Hex(0x16121E), glass = Hex(0x1E5A70), red = Hex(0xFF2440), white = Hex(0xF4F8FF);
        const float hl = 0.92f, hw = 0.47f;
        b.Paint(red, 0f, 1f);
        b.Box(new Vector3(0f, 0.14f, 0f), new Vector3(hw * 1.6f, 0.08f, hl * 1.8f));                     // underglow
        b.Paint(dark, 0f);
        b.Box(new Vector3(0f, 0.3f, 0f), new Vector3(hw * 2f, 0.24f, hl * 2f));                          // the hover skirt
        b.Paint(body, 0f);
        b.Box(new Vector3(0f, 1.1f, 0f), new Vector3(hw * 2f, 1.36f, hl * 2f));                          // the box
        b.Paint(red, 0f, 1f);
        b.Box(new Vector3(0f, 0.9f, 0f), new Vector3(hw * 2f + 0.03f, 0.1f, hl * 2f + 0.03f));          // the stripe
        b.Paint(dark, 0f);
        b.Box(new Vector3(0f, 1.86f, 0f), new Vector3(hw * 1.9f, 0.16f, hl * 1.9f));                     // the roof
        b.Paint(red, 0f, 1f);
        b.Box(new Vector3(0f, 2.02f, 0f), new Vector3(hw * 1.4f, 0.12f, 0.18f));                         // the light bar
        foreach (float sz in new[] { 1f, -1f })
        {
            float z = sz * hl;
            b.Paint(glass, 0f, 0.4f);
            b.Box(new Vector3(0f, 1.34f, z), new Vector3(hw * 1.7f, 0.5f, 0.05f));                       // the cab glass
            b.Paint(white, 0f, 1f);
            b.Box(new Vector3(-0.27f, 0.7f, z + sz * 0.02f), new Vector3(0.2f, 0.1f, 0.05f));            // headlamps
            b.Box(new Vector3(0.27f, 0.7f, z + sz * 0.02f), new Vector3(0.2f, 0.1f, 0.05f));
        }
        foreach (float sx in new[] { 1f, -1f })
        {
            b.Paint(glass, 0f, 0.4f);
            b.Box(new Vector3(sx * hw, 1.34f, 0f), new Vector3(0.04f, 0.36f, hl * 1.2f));                // side windows
        }
    }

    // 13 Apocalypse, the MOVING obstacles: the reference's orange tram coming down the rails - a cab at both ends (red
    // warning front, two windows, glowing headlamps), rusted skirts, a pantograph. It rides the face it blocks.
    static void Tram(MB b)
    {
        Color orange = Hex(0xF08C26), rust = Hex(0xA8501E), red = Hex(0xE2302A), dark = Hex(0x2E2630), glass = Hex(0x243C4C), cream = Hex(0xEADCB8);
        const float hl = 0.92f, hw = 0.47f;     // half length (along the leg), half width
        b.Paint(dark, 0f);
        b.Box(new Vector3(0f, 0.11f, 0f), new Vector3(hw * 1.7f, 0.22f, hl * 1.9f));               // bogies
        b.Paint(rust, 0f);
        b.Box(new Vector3(0f, 0.36f, 0f), new Vector3(hw * 2f, 0.3f, hl * 2f));                     // the skirt
        b.Paint(orange, 0f);
        b.Box(new Vector3(0f, 1.22f, 0f), new Vector3(hw * 2f, 1.44f, hl * 2f));                    // the body
        b.Paint(cream, 0f);
        b.Box(new Vector3(0f, 2.0f, 0f), new Vector3(hw * 2f + 0.03f, 0.1f, hl * 2f + 0.03f));     // the waist band
        b.Paint(Hex(0xB8B0A4), 0f);
        b.Box(new Vector3(0f, 2.36f, 0f), new Vector3(hw * 1.9f, 0.5f, hl * 1.94f));                // the roof
        b.Box(new Vector3(0f, 2.66f, 0f), new Vector3(hw * 1.5f, 0.12f, hl * 1.7f));
        b.Paint(glass, 0f);
        foreach (float sx in new[] { 1f, -1f })
            for (int k = -1; k <= 1; k++)
                b.Box(new Vector3(sx * hw, 1.5f, k * 0.56f), new Vector3(0.04f, 0.56f, 0.4f));      // side windows
        foreach (float sz in new[] { 1f, -1f })
        {
            float z = sz * hl;
            b.Paint(red, 0f);
            b.Box(new Vector3(0f, 0.86f, z), new Vector3(hw * 2f - 0.06f, 0.7f, 0.05f));            // the red warning front
            b.Paint(glass, 0f);
            b.Box(new Vector3(-0.21f, 1.56f, z), new Vector3(0.34f, 0.52f, 0.05f));
            b.Box(new Vector3(0.21f, 1.56f, z), new Vector3(0.34f, 0.52f, 0.05f));
            b.Paint(Hex(0xFFE9A8), 0f, 1f);
            b.Sphere(new Vector3(-0.27f, 0.82f, z + sz * 0.03f), 0.09f, 1f, 6, 3);                    // headlamps
            b.Sphere(new Vector3(0.27f, 0.82f, z + sz * 0.03f), 0.09f, 1f, 6, 3);
            b.Paint(Hex(0xFF4030), 0f, 1f);
            b.Box(new Vector3(0f, 2.16f, z + sz * 0.01f), new Vector3(0.4f, 0.12f, 0.05f));          // the destination light
            b.Paint(dark, 0f);
            b.Box(new Vector3(0f, 0.4f, z + sz * 0.04f), new Vector3(hw * 1.7f, 0.16f, 0.1f));       // the buffer
        }
        // the pantograph
        b.Paint(dark, 0f);
        b.Box(new Vector3(0f, 2.98f, 0.14f), new Vector3(0.05f, 0.62f, 0.05f), Quaternion.Euler(28f, 0f, 0f));
        b.Box(new Vector3(0f, 2.98f, -0.14f), new Vector3(0.05f, 0.62f, 0.05f), Quaternion.Euler(-28f, 0f, 0f));
        b.Box(new Vector3(0f, 3.28f, 0f), new Vector3(0.62f, 0.05f, 0.08f));
        // moss taking the roof
        b.Paint(Hex(0x5E9A34), 0f);
        b.Box(new Vector3(0.12f, 2.74f, 0.3f), new Vector3(0.4f, 0.08f, 0.5f));
        b.Box(new Vector3(-0.2f, 2.74f, -0.42f), new Vector3(0.3f, 0.08f, 0.36f));
    }

    static void BarnSilo(MB b)
    {
        Color red = Hex(0xE0303A), white = Hex(0xF6F0E4), cap = Hex(0x5A4A50), dark = Hex(0x3A2A2A);
        b.Paint(dark, 0f);
        b.Lathe(Vector3.zero, new[] { 0f, 0.18f }, new[] { 0.47f, 0.45f }, 12);
        b.Paint(red, 0f);
        b.Lathe(Vector3.zero, new[] { 0.18f, 2.75f }, new[] { 0.41f, 0.41f }, 12);
        b.Paint(white, 0f);
        for (int k = 0; k < 3; k++)
        {
            float y = 0.62f + k * 0.72f;
            b.Lathe(Vector3.zero, new[] { y, y + 0.08f }, new[] { 0.425f, 0.425f }, 12);
        }
        foreach (float sz in new[] { 1f, -1f })
        {
            float z = 0.405f * sz;
            b.Paint(white, 0f);
            b.Box(new Vector3(0f, 1.95f, z), new Vector3(0.36f, 0.5f, 0.04f));
            b.Paint(red, 0f);
            b.Box(new Vector3(0f, 1.95f, z + 0.012f * sz), new Vector3(0.27f, 0.41f, 0.04f));
            b.Paint(white, 0f);
            b.Box(new Vector3(0f, 1.95f, z + 0.024f * sz), new Vector3(0.05f, 0.5f, 0.04f), Quaternion.Euler(0f, 0f, 32f));
            b.Box(new Vector3(0f, 1.95f, z + 0.024f * sz), new Vector3(0.05f, 0.5f, 0.04f), Quaternion.Euler(0f, 0f, -32f));
        }
        b.Paint(cap, 0f);
        b.Lathe(Vector3.zero, new[] { 2.75f, 2.83f, 3.04f, 3.22f, 3.34f }, new[] { 0.47f, 0.46f, 0.37f, 0.21f, 0.05f }, 12);
        b.Paint(Hex(0xFFD24A), 0f, 1f);
        b.Sphere(new Vector3(0f, 3.42f, 0f), 0.1f, 1f, 8, 4);
        b.Paint(dark, 0f);
        b.Lathe(Vector3.zero, new[] { 3.3f, 3.78f }, new[] { 0.018f, 0.018f }, 6);
        b.Paint(red, 0f);
        b.Box(new Vector3(0.11f, 3.7f, 0f), new Vector3(0.22f, 0.11f, 0.02f));
    }

    // Atlantis: a chain of three spiked red sea mines rising from an anchor block, a warning lamp glowing on each, a little
    // coral on the anchor. Red = danger, as every level 11+ obstacle.
    static void SeaMines(MB b)
    {
        Color red = Hex(0xE2302A), redD = Hex(0xA81E26), dark = Hex(0x2A2630), chain = Hex(0x707884), lamp = Hex(0xFFE070), coral = Hex(0xFF9A3A);
        b.Paint(dark, 0f);
        b.Lathe(Vector3.zero, new[] { 0f, 0.22f }, new[] { 0.46f, 0.4f }, 6, 30f);                 // the anchor block
        b.Paint(coral, 0f, 0.15f);
        b.Sphere(new Vector3(0.28f, 0.26f, 0.12f), 0.12f, 0.8f, 6, 3);
        b.Sphere(new Vector3(-0.24f, 0.24f, -0.2f), 0.09f, 0.8f, 6, 3);
        b.Paint(chain, 0f);
        b.Lathe(Vector3.zero, new[] { 0.2f, 3.2f }, new[] { 0.045f, 0.045f }, 6);
        float[] ys = { 0.95f, 1.95f, 2.9f };
        float[] rs = { 0.42f, 0.38f, 0.33f };
        for (int k = 0; k < 3; k++)
        {
            float y = ys[k], r = rs[k];
            b.Paint(k == 1 ? redD : red, 0f);
            b.Sphere(new Vector3(0f, y, 0f), r, 1f, 10, 6, 18f * k);
            b.Paint(dark, 0f);
            for (int h = 0; h < 6; h++)   // horns round the middle
            {
                float a = (60f * h + 30f * k) * Mathf.Deg2Rad;
                Vector3 d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                b.Box(new Vector3(0f, y, 0f) + d * (r + 0.06f), new Vector3(0.07f, 0.07f, 0.16f), Quaternion.LookRotation(d));
            }
            b.Box(new Vector3(0f, y + r + 0.05f, 0f), new Vector3(0.07f, 0.14f, 0.07f));
            b.Paint(lamp, 0f, 1f);
            b.Sphere(new Vector3(0f, y + r + 0.15f, 0f), 0.06f, 1f, 6, 3);
        }
    }

    // Atlantis' MOVING obstacle: a red submarine on a keel - conning tower, periscope, brass portholes glowing, headlamps.
    static void Submarine(MB b)
    {
        Color red = Hex(0xE2302A), redD = Hex(0xA81E26), dark = Hex(0x2A2630), glass = Hex(0x9AF0FF), brass = Hex(0xE0B050);
        b.Paint(dark, 0f);
        b.Box(new Vector3(0f, 0.12f, 0f), new Vector3(0.5f, 0.24f, 1.4f));                           // the keel
        b.Paint(red, 0f);
        b.Box(new Vector3(0f, 1.0f, 0f), new Vector3(0.92f, 1.3f, 1.0f));                            // the hull
        b.Sphere(new Vector3(0f, 1.0f, 0.5f), 0.46f, 1.42f, 10, 6);
        b.Sphere(new Vector3(0f, 1.0f, -0.5f), 0.46f, 1.42f, 10, 6);
        b.Paint(redD, 0f);
        b.Box(new Vector3(0f, 1.95f, -0.05f), new Vector3(0.42f, 0.6f, 0.62f));                      // the conning tower
        b.Paint(dark, 0f);
        b.Box(new Vector3(0f, 2.45f, 0.12f), new Vector3(0.06f, 0.5f, 0.06f));                       // the periscope
        b.Box(new Vector3(0f, 2.68f, 0.2f), new Vector3(0.08f, 0.08f, 0.2f));
        b.Box(new Vector3(0f, 1.0f, 0f), new Vector3(1.24f, 0.08f, 0.32f));                          // side fins
        b.Paint(brass, 0f, 0.3f);
        foreach (float sx in new[] { 1f, -1f })
            for (int k = -1; k <= 1; k++) b.Sphere(new Vector3(sx * 0.47f, 1.15f, k * 0.34f), 0.11f, 1f, 8, 3);
        b.Paint(glass, 0f, 1f);
        foreach (float sx in new[] { 1f, -1f })
            for (int k = -1; k <= 1; k++) b.Sphere(new Vector3(sx * 0.5f, 1.15f, k * 0.34f), 0.075f, 1f, 8, 3);
        b.Paint(Hex(0xFFF0B0), 0f, 1f);
        b.Sphere(new Vector3(0f, 0.95f, 0.95f), 0.1f, 1f, 6, 3);                                     // headlamps, both ends
        b.Sphere(new Vector3(0f, 0.95f, -0.95f), 0.1f, 1f, 6, 3);
    }

    // New Friend: three red jelly blobs stacked like a snowman, sleepy eyes on each, a glowing drop on top.
    // Red = danger, as every level 11+ obstacle.
    static void JellyStack(MB b)
    {
        Color red = Hex(0xE42C34), redD = Hex(0xB01E2A), dark = Hex(0x3A1420), white = Hex(0xFFF4EC), glow = Hex(0xFFB050);
        b.Paint(dark, 0f);
        b.Lathe(Vector3.zero, new[] { 0f, 0.14f }, new[] { 0.46f, 0.42f }, 10);
        float[] ys = { 0.62f, 1.55f, 2.4f };
        float[] rs = { 0.47f, 0.41f, 0.34f };
        for (int k = 0; k < 3; k++)
        {
            float y = ys[k], r = rs[k];
            b.Paint(k == 1 ? redD : red, 0f);
            b.Sphere(new Vector3(0f, y, 0f), r, 1.05f, 12, 6, 15f * k);
            foreach (float sz in new[] { 1f, -1f })
            {
                b.Paint(white, 0f, 0.2f);
                b.Sphere(new Vector3(-r * 0.32f, y + r * 0.2f, sz * r * 0.9f), r * 0.17f, 0.6f, 8, 3);
                b.Sphere(new Vector3(r * 0.32f, y + r * 0.2f, sz * r * 0.9f), r * 0.17f, 0.6f, 8, 3);
                b.Paint(dark, 0f);
                b.Sphere(new Vector3(-r * 0.32f, y + r * 0.17f, sz * r * 0.96f), r * 0.08f, 0.6f, 6, 3);
                b.Sphere(new Vector3(r * 0.32f, y + r * 0.17f, sz * r * 0.96f), r * 0.08f, 0.6f, 6, 3);
            }
        }
        b.Paint(glow, 0f, 1f);
        b.Sphere(new Vector3(0f, 2.86f, 0f), 0.1f, 1.4f, 8, 4);
    }

    // 19 Ocean Drive: a red lifeguard tower - white stilts, a red deck and cabin with a white band, a red hip roof, a red
    // flag and a glowing lamp. Same footprint as the totem.
    static void LifeguardTower(MB b)
    {
        Color red = Hex(0xE8283C), redD = Hex(0xA81A30), white = Hex(0xFFF4EC), dark = Hex(0x2A1A2A), glow = Hex(0xFFC070), glass = Hex(0x203850);
        b.Paint(dark, 0f);
        b.Box(new Vector3(0f, 0.06f, 0f), new Vector3(0.92f, 0.12f, 0.92f));
        b.Paint(white, 0f);
        foreach (float sx in new[] { -0.36f, 0.36f })
            foreach (float sz in new[] { -0.36f, 0.36f })
                b.Box(new Vector3(sx, 0.86f, sz), new Vector3(0.1f, 1.5f, 0.1f));
        b.Box(new Vector3(0f, 0.8f, 0.36f), new Vector3(0.8f, 0.07f, 0.06f), Quaternion.Euler(0f, 0f, 35f));   // braces
        b.Box(new Vector3(0f, 0.8f, -0.36f), new Vector3(0.8f, 0.07f, 0.06f), Quaternion.Euler(0f, 0f, -35f));
        b.Paint(red, 0f);
        b.Box(new Vector3(0f, 1.66f, 0f), new Vector3(1.0f, 0.12f, 1.0f));                                    // the deck
        b.Box(new Vector3(0f, 2.22f, 0f), new Vector3(0.84f, 1.0f, 0.84f));                                    // the cabin
        b.Paint(white, 0f);
        b.Box(new Vector3(0f, 2.02f, 0f), new Vector3(0.86f, 0.14f, 0.86f));                                   // the band
        b.Paint(glass, 0f, 0.3f);
        foreach (float sz in new[] { 1f, -1f }) b.Box(new Vector3(0f, 2.42f, sz * 0.42f), new Vector3(0.56f, 0.26f, 0.04f));
        b.Paint(redD, 0f);
        b.Lathe(new Vector3(0f, 2.72f, 0f), new[] { 0f, 0.48f }, new[] { 0.7f, 0.05f }, 4, 45f);               // the roof
        b.Paint(white, 0f);
        b.Box(new Vector3(0.3f, 3.25f, 0.3f), new Vector3(0.04f, 0.62f, 0.04f));                               // the flag pole
        b.Paint(red, 0f, 0.5f);
        b.Box(new Vector3(0.3f, 3.42f, 0.5f), new Vector3(0.03f, 0.22f, 0.36f));                               // the flag
        b.Paint(glow, 0f, 1f);
        b.Sphere(new Vector3(0f, 3.3f, 0f), 0.11f, 1.2f, 8, 4);                                                // the lamp
    }

    // 19 Ocean Drive, the MOVING obstacles: a red classic cruiser - long low body, a white side stripe, whitewall wheels,
    // chrome bumpers, glowing head / tail lights and a pink neon underglow. It rides the face it blocks.
    static void CruiserCar(MB b)
    {
        Color red = Hex(0xE02838), redD = Hex(0x9C1828), white = Hex(0xFFF4EC), dark = Hex(0x1C1620), chrome = Hex(0xD8D4E0),
              glass = Hex(0x2A4A66), pink = Hex(0xFF3CAC), head = Hex(0xFFF2D8), tail = Hex(0xFF2050);
        const float hl = 0.92f, hw = 0.47f;
        b.Paint(pink, 0f, 1f);
        b.Box(new Vector3(0f, 0.1f, 0f), new Vector3(hw * 1.5f, 0.05f, hl * 1.7f));                            // underglow
        b.Paint(dark, 0f);
        foreach (float sx in new[] { -1f, 1f })
            foreach (float sz in new[] { -0.62f, 0.62f })
            {
                b.Paint(dark, 0f);
                b.Box(new Vector3(sx * (hw - 0.06f), 0.24f, sz), new Vector3(0.18f, 0.44f, 0.44f));
                b.Paint(white, 0f);
                b.Box(new Vector3(sx * (hw + 0.035f), 0.24f, sz), new Vector3(0.02f, 0.3f, 0.3f));                 // whitewalls
                b.Paint(chrome, 0f, 0.2f);
                b.Box(new Vector3(sx * (hw + 0.05f), 0.24f, sz), new Vector3(0.02f, 0.14f, 0.14f));               // hubcaps
            }
        b.Paint(red, 0f);
        b.Box(new Vector3(0f, 0.56f, 0f), new Vector3(hw * 2f, 0.46f, hl * 2f));                               // the body
        b.Paint(redD, 0f);
        b.Box(new Vector3(0f, 0.97f, -0.1f), new Vector3(hw * 1.7f, 0.36f, hl * 1.0f));                         // the cabin
        b.Paint(glass, 0f, 0.35f);
        b.Box(new Vector3(0f, 0.97f, -0.1f), new Vector3(hw * 1.74f, 0.24f, hl * 0.86f));                        // side windows
        b.Box(new Vector3(0f, 0.95f, 0.38f), new Vector3(hw * 1.6f, 0.28f, 0.05f), Quaternion.Euler(-30f, 0f, 0f));
        b.Paint(white, 0f);
        foreach (float sx in new[] { -1f, 1f }) b.Box(new Vector3(sx * (hw + 0.005f), 0.62f, 0f), new Vector3(0.02f, 0.06f, hl * 1.9f));   // side stripes
        b.Paint(chrome, 0f, 0.2f);
        foreach (float sz in new[] { 1f, -1f }) b.Box(new Vector3(0f, 0.38f, sz * (hl + 0.02f)), new Vector3(hw * 2.04f, 0.1f, 0.06f));   // bumpers
        b.Paint(head, 0f, 1f);
        foreach (float sx in new[] { -0.3f, 0.3f }) b.Box(new Vector3(sx, 0.62f, hl + 0.01f), new Vector3(0.18f, 0.1f, 0.04f));
        b.Paint(tail, 0f, 1f);
        foreach (float sx in new[] { -0.3f, 0.3f }) b.Box(new Vector3(sx, 0.62f, -hl - 0.01f), new Vector3(0.22f, 0.08f, 0.04f));
    }

    // 14 Chicago (3.15): a rooftop water tank - a dark steel stand with X braces and a catwalk, a red timber tank with iron
    // hoops and a Chicago-flag band (white, two sky-blue stripes), a conical roof, a ladder and a glowing beacon. Same
    // footprint as the totem.
    static void WaterTank(MB b)
    {
        Color red = Hex(0xD8283A), redD = Hex(0x9C1A2C), steel = Hex(0x343842), iron = Hex(0x26222A), white = Hex(0xF4F0E6),
              blue = Hex(0x7CC4EC), glow = Hex(0xFFD070);
        b.Paint(iron, 0f);
        b.Box(new Vector3(0f, 0.06f, 0f), new Vector3(0.92f, 0.12f, 0.92f));
        b.Paint(steel, 0f);
        foreach (float sx in new[] { -0.32f, 0.32f })
            foreach (float sz in new[] { -0.32f, 0.32f })
                b.Box(new Vector3(sx, 0.74f, sz), new Vector3(0.09f, 1.3f, 0.09f));                                // the legs
        foreach (float sd in new[] { -1f, 1f })
            foreach (float a in new[] { 38f, -38f })
            {
                b.Box(new Vector3(0f, 0.74f, sd * 0.32f), new Vector3(0.86f, 0.05f, 0.04f), Quaternion.Euler(0f, 0f, a));   // X braces
                b.Box(new Vector3(sd * 0.32f, 0.74f, 0f), new Vector3(0.04f, 0.05f, 0.86f), Quaternion.Euler(a, 0f, 0f));
            }
        b.Box(new Vector3(0f, 1.42f, 0f), new Vector3(1.0f, 0.1f, 1.0f));                                        // the catwalk
        b.Paint(red, 0f);
        b.Lathe(new Vector3(0f, 1.47f, 0f), new[] { 0f, 1.45f }, new[] { 0.44f, 0.4f }, 10);                       // the tank
        b.Paint(white, 0f);
        b.Lathe(new Vector3(0f, 2.2f, 0f), new[] { 0f, 0.3f }, new[] { 0.432f, 0.428f }, 10, 0f, 1f, false, false);   // flag band
        b.Paint(blue, 0f);
        foreach (float y in new[] { 2.23f, 2.44f })
            b.Lathe(new Vector3(0f, y, 0f), new[] { 0f, 0.04f }, new[] { 0.436f, 0.436f }, 10, 0f, 1f, false, false);
        b.Paint(iron, 0f);
        foreach (float y in new[] { 1.62f, 1.95f, 2.74f })
            b.Lathe(new Vector3(0f, y, 0f), new[] { 0f, 0.045f }, new[] { 0.45f, 0.45f }, 10, 0f, 1f, false, false);   // hoops
        b.Paint(redD, 0f);
        b.Lathe(new Vector3(0f, 2.9f, 0f), new[] { 0f, 0.52f }, new[] { 0.5f, 0.04f }, 10);                         // the roof
        b.Paint(steel, 0f);
        foreach (float sz in new[] { -0.1f, 0.1f }) b.Box(new Vector3(0.45f, 2.2f, sz), new Vector3(0.03f, 1.46f, 0.03f));   // ladder
        for (int k = 0; k < 6; k++) b.Box(new Vector3(0.45f, 1.6f + k * 0.24f, 0f), new Vector3(0.03f, 0.025f, 0.2f));
        b.Paint(glow, 0f, 1f);
        b.Sphere(new Vector3(0f, 3.52f, 0f), 0.1f, 1.2f, 8, 4);                                                    // the beacon
    }

    // 14 Chicago (3.15), the MOVING obstacles: a red L car - a red body with a white waist stripe, stainless roof with
    // an air-con pod, dark windows, an amber destination sign and headlamps at each end, two trucks with third-rail shoes.
    static void LTrainCar(MB b)
    {
        Color red = Hex(0xD62A36), redD = Hex(0x96182A), steel = Hex(0xC8CCD4), dark = Hex(0x1E1C24), glass = Hex(0x22384C),
              white = Hex(0xF4F0E6), sign = Hex(0xFFC83C), head = Hex(0xFFF2D8);
        const float hl = 0.92f, hw = 0.47f;
        b.Paint(dark, 0f);
        foreach (float sz in new[] { -0.52f, 0.52f })
        {
            b.Box(new Vector3(0f, 0.16f, sz), new Vector3(hw * 1.6f, 0.3f, 0.62f));                                   // trucks
            foreach (float sx in new[] { -1f, 1f }) b.Box(new Vector3(sx * hw * 0.95f, 0.12f, sz), new Vector3(0.1f, 0.06f, 0.3f));   // shoes
        }
        b.Paint(redD, 0f);
        b.Box(new Vector3(0f, 0.42f, 0f), new Vector3(hw * 1.94f, 0.18f, hl * 1.96f));                              // the skirt
        b.Paint(red, 0f);
        b.Box(new Vector3(0f, 1.2f, 0f), new Vector3(hw * 2f, 1.4f, hl * 2f));                                      // the body
        b.Paint(white, 0f);
        foreach (float sx in new[] { -1f, 1f }) b.Box(new Vector3(sx * (hw + 0.005f), 1.02f, 0f), new Vector3(0.02f, 0.08f, hl * 1.92f));
        b.Paint(glass, 0f, 0.3f);
        foreach (float sx in new[] { 1f, -1f })
            for (int k = -1; k <= 1; k++)
                b.Box(new Vector3(sx * hw, 1.46f, k * 0.56f), new Vector3(0.04f, 0.5f, 0.42f));                       // side windows
        b.Paint(steel, 0f);
        b.Box(new Vector3(0f, 2.0f, 0f), new Vector3(hw * 1.96f, 0.22f, hl * 1.98f));                               // the roof
        b.Box(new Vector3(0f, 2.2f, 0f), new Vector3(hw * 1.2f, 0.18f, hl * 0.9f));                                 // air-con pod
        foreach (float sz in new[] { 1f, -1f })
        {
            float z = sz * hl;
            b.Paint(glass, 0f, 0.3f);
            b.Box(new Vector3(0f, 1.48f, z), new Vector3(0.72f, 0.5f, 0.05f));                                       // windscreen
            b.Paint(sign, 0f, 1f);
            b.Box(new Vector3(0f, 1.82f, z + sz * 0.01f), new Vector3(0.5f, 0.13f, 0.05f));                         // destination sign
            b.Paint(head, 0f, 1f);
            b.Sphere(new Vector3(-0.28f, 0.8f, z + sz * 0.03f), 0.08f, 1f, 6, 3);                                    // headlamps
            b.Sphere(new Vector3(0.28f, 0.8f, z + sz * 0.03f), 0.08f, 1f, 6, 3);
            b.Paint(dark, 0f);
            b.Box(new Vector3(0f, 0.5f, z + sz * 0.04f), new Vector3(0.24f, 0.14f, 0.1f));                            // coupler
        }
    }

    // 19 Las Vegas Grand Prix (3.15): a trackside TYRE WALL - a tall stack of tyres in red / white (red = danger), each
    // with its dark tread and a white sidewall line, belted together with a red conveyor-belt skin, a white-and-red
    // marshal post on top waving a chequered flag, an amber warning light. Same footprint as the totem.
    static void TyreStack(MB b)
    {
        Color red = Hex(0xE0283A), redD = Hex(0x9C1A2A), white = Hex(0xF6F2EC), tyre = Hex(0x1E1E24), steel = Hex(0xC8CCD4),
              amber = Hex(0xFFB030), black = Hex(0x18181C);
        const int n = 9;
        const float th = 0.32f;
        for (int k = 0; k < n; k++)
        {
            float y = 0.02f + k * th;
            b.Paint(tyre, 0f);
            b.Lathe(new Vector3(0f, y, 0f), new[] { 0f, 0.04f, th - 0.04f, th }, new[] { 0.36f, 0.43f, 0.43f, 0.36f }, 12);
            b.Paint(k % 2 == 0 ? red : white, 0f);
            b.Lathe(new Vector3(0f, y + 0.06f, 0f), new[] { 0f, th - 0.12f }, new[] { 0.44f, 0.44f }, 12, 0f, 1f, false, false);   // the belt
            b.Paint(k % 2 == 0 ? white : redD, 0f);
            b.Lathe(new Vector3(0f, y + th * 0.5f - 0.015f, 0f), new[] { 0f, 0.03f }, new[] { 0.448f, 0.448f }, 12, 0f, 1f, false, false);
        }
        float top = 0.02f + n * th;
        b.Paint(black, 0f);
        b.Lathe(new Vector3(0f, top - 0.02f, 0f), new[] { 0f, 0.04f }, new[] { 0.3f, 0.3f }, 12);                 // the hole on top
        b.Paint(steel, 0f);
        b.Box(new Vector3(0.18f, top + 0.4f, 0f), new Vector3(0.04f, 0.84f, 0.04f));                             // the flag pole
        // a chequered flag
        for (int i = 0; i < 4; i++)
            for (int j = 0; j < 3; j++)
            {
                b.Paint((i + j) % 2 == 0 ? white : black, 0f);
                b.Box(new Vector3(0.18f, top + 0.66f + j * 0.1f, 0.06f + i * 0.1f), new Vector3(0.02f, 0.1f, 0.1f), Quaternion.Euler(0f, 0f, (i - 1.5f) * 2f));
            }
        b.Paint(amber, 0f, 1f);
        b.Sphere(new Vector3(-0.14f, top + 0.1f, 0f), 0.09f, 1.2f, 8, 4);                                         // the warning light
    }

    // 19 Las Vegas Grand Prix (3.15), the MOVING obstacles: a red F1 CAR racing down the face - a long low monocoque, a
    // white nose stripe, sidepods, big black tyres with yellow sidewall lines, front and rear wings (the rear one high),
    // the halo over the cockpit and a helmet, a glowing rain light at the back.
    static void F1Car(MB b)
    {
        Color red = Hex(0xE0283A), redD = Hex(0x9C1828), white = Hex(0xFFF4EC), dark = Hex(0x1C1A22), tyre = Hex(0x18181C),
              yellow = Hex(0xFFD43C), helmet = Hex(0xFFD43C), visor = Hex(0x223448), rain = Hex(0xFF2040), chrome = Hex(0xC8CCD4);
        const float hl = 0.92f, hw = 0.47f;
        // tyres: fat at the back, narrower at the front
        foreach (float sx in new[] { -1f, 1f })
            foreach (float sz in new[] { -0.58f, 0.6f })
            {
                bool rear = sz < 0f;
                float w = rear ? 0.24f : 0.2f, r = rear ? 0.27f : 0.24f;
                b.Paint(tyre, 0f);
                b.Box(new Vector3(sx * (hw - w * 0.5f + 0.02f), r, sz), new Vector3(w, r * 2f, r * 2f));
                b.Paint(yellow, 0f, 0.2f);
                b.Box(new Vector3(sx * (hw + 0.025f), r, sz), new Vector3(0.015f, r * 1.3f, r * 1.3f));
                b.Paint(chrome, 0f);
                b.Box(new Vector3(sx * (hw + 0.03f), r, sz), new Vector3(0.015f, r * 0.6f, r * 0.6f));
            }
        b.Paint(dark, 0f);
        b.Box(new Vector3(0f, 0.08f, 0f), new Vector3(hw * 1.2f, 0.06f, hl * 1.9f));                               // the floor / plank
        b.Paint(red, 0f);
        b.Box(new Vector3(0f, 0.32f, -0.05f), new Vector3(0.34f, 0.34f, 1.1f));                                    // the monocoque
        b.Box(new Vector3(0f, 0.26f, 0.68f), new Vector3(0.2f, 0.18f, 0.5f), Quaternion.Euler(6f, 0f, 0f));         // the nose
        foreach (float sx in new[] { -1f, 1f }) b.Box(new Vector3(sx * 0.27f, 0.27f, -0.12f), new Vector3(0.18f, 0.24f, 0.62f));   // sidepods
        b.Box(new Vector3(0f, 0.6f, -0.32f), new Vector3(0.2f, 0.3f, 0.6f));                                         // the engine cover
        b.Paint(white, 0f);
        b.Box(new Vector3(0f, 0.355f, 0.68f), new Vector3(0.06f, 0.02f, 0.5f), Quaternion.Euler(6f, 0f, 0f));      // nose stripe
        b.Box(new Vector3(0f, 0.755f, -0.32f), new Vector3(0.06f, 0.02f, 0.58f));                                    // engine stripe
        b.Paint(dark, 0f);
        b.Box(new Vector3(0f, 0.08f, hl - 0.02f), new Vector3(hw * 2f, 0.04f, 0.18f));                              // front wing
        foreach (float sx in new[] { -1f, 1f }) b.Box(new Vector3(sx * hw * 0.98f, 0.14f, hl - 0.04f), new Vector3(0.03f, 0.14f, 0.2f));   // endplates
        b.Paint(redD, 0f);
        b.Box(new Vector3(0f, 0.14f, hl - 0.1f), new Vector3(hw * 1.8f, 0.03f, 0.1f));
        b.Paint(dark, 0f);
        foreach (float sx in new[] { -0.2f, 0.2f }) b.Box(new Vector3(sx, 0.78f, -hl + 0.12f), new Vector3(0.04f, 0.4f, 0.06f));   // wing pillars
        b.Paint(red, 0f);
        b.Box(new Vector3(0f, 1.0f, -hl + 0.1f), new Vector3(hw * 1.7f, 0.06f, 0.24f));                             // the rear wing
        b.Paint(white, 0f);
        b.Box(new Vector3(0f, 1.08f, -hl + 0.1f), new Vector3(hw * 1.7f, 0.04f, 0.18f));
        b.Paint(dark, 0f);
        foreach (float sx in new[] { -1f, 1f }) b.Box(new Vector3(sx * hw * 0.86f, 0.96f, -hl + 0.1f), new Vector3(0.03f, 0.26f, 0.3f));
        b.Paint(helmet, 0f);
        b.Sphere(new Vector3(0f, 0.6f, 0.08f), 0.11f, 1f, 8, 4);                                                     // the helmet
        b.Paint(visor, 0f, 0.3f);
        b.Box(new Vector3(0f, 0.62f, 0.17f), new Vector3(0.16f, 0.05f, 0.04f));
        b.Paint(dark, 0f);
        b.Box(new Vector3(0f, 0.76f, 0.1f), new Vector3(0.26f, 0.035f, 0.26f));                                      // the halo
        b.Box(new Vector3(0f, 0.6f, 0.24f), new Vector3(0.04f, 0.3f, 0.04f));
        b.Paint(rain, 0f, 1f);
        b.Box(new Vector3(0f, 0.3f, -hl - 0.01f), new Vector3(0.1f, 0.08f, 0.04f));                                   // the rain light
    }

    // 20 Smoke Show (3.15): a DRIFT MARKER - a red traffic cone the size of a pillar standing on a stack of three red /
    // white tyres, white reflective bands round the cone, a black rubber base plate, an amber beacon spinning on the
    // tip. Same footprint as the totem.
    static void ConeTower(MB b)
    {
        Color red = Hex(0xE8283A), redD = Hex(0xA21A2C), white = Hex(0xF8F4EE), tyre = Hex(0x1C1C22), black = Hex(0x141418),
              amber = Hex(0xFFB028);
        const float th = 0.3f;
        for (int k = 0; k < 3; k++)
        {
            float y = 0.02f + k * th;
            b.Paint(tyre, 0f);
            b.Lathe(new Vector3(0f, y, 0f), new[] { 0f, 0.04f, th - 0.04f, th }, new[] { 0.38f, 0.45f, 0.45f, 0.38f }, 12);
            b.Paint(k % 2 == 0 ? white : red, 0f);
            b.Lathe(new Vector3(0f, y + th * 0.5f - 0.03f, 0f), new[] { 0f, 0.06f }, new[] { 0.458f, 0.458f }, 12, 0f, 1f, false, false);
        }
        float y0 = 0.02f + 3 * th;
        b.Paint(black, 0f);
        b.Box(new Vector3(0f, y0 + 0.04f, 0f), new Vector3(0.84f, 0.08f, 0.84f));                                  // the base plate
        b.Paint(red, 0f);
        b.Lathe(new Vector3(0f, y0 + 0.08f, 0f), new[] { 0f, 2.25f }, new[] { 0.38f, 0.07f }, 12);                   // the cone
        b.Paint(white, 0f, 0.15f);
        foreach (float yy in new[] { 0.55f, 1.2f })
        {
            float r = Mathf.Lerp(0.38f, 0.07f, yy / 2.25f) + 0.012f;
            float r2 = Mathf.Lerp(0.38f, 0.07f, (yy + 0.28f) / 2.25f) + 0.012f;
            b.Lathe(new Vector3(0f, y0 + 0.08f + yy, 0f), new[] { 0f, 0.28f }, new[] { r, r2 }, 12, 0f, 1f, false, false);   // reflective bands
        }
        b.Paint(redD, 0f);
        b.Lathe(new Vector3(0f, y0 + 2.28f, 0f), new[] { 0f, 0.06f }, new[] { 0.1f, 0.1f }, 10);
        b.Paint(amber, 0f, 1f);
        b.Sphere(new Vector3(0f, y0 + 2.44f, 0f), 0.11f, 1.3f, 8, 4);                                               // the beacon
    }

    // 20 Smoke Show (3.15), the MOVING obstacles: a red DRIFT COUPE sliding down the face - a low wide body with flared
    // arches, a white racing stripe over the roof, dark windows, a big rear wing on swan-neck mounts, fat tyres, glowing
    // headlights and red tail lights, a light-blue underglow (no logos, no badges).
    static void DriftCoupe(MB b)
    {
        Color red = Hex(0xE02838), redD = Hex(0x9C1828), white = Hex(0xFFF4EC), dark = Hex(0x1A1822), tyre = Hex(0x18181C),
              rim = Hex(0xC8CCD4), glass = Hex(0x23384E), head = Hex(0xEAF4FF), tail = Hex(0xFF2040), glow = Hex(0x81C4FF);
        const float hl = 0.92f, hw = 0.47f;
        b.Paint(glow, 0f, 1f);
        b.Box(new Vector3(0f, 0.08f, 0f), new Vector3(hw * 1.6f, 0.04f, hl * 1.7f));                                // underglow
        foreach (float sx in new[] { -1f, 1f })
            foreach (float sz in new[] { -0.6f, 0.6f })
            {
                b.Paint(tyre, 0f);
                b.Box(new Vector3(sx * (hw - 0.08f), 0.22f, sz), new Vector3(0.22f, 0.42f, 0.42f));
                b.Paint(rim, 0f, 0.1f);
                b.Box(new Vector3(sx * (hw + 0.035f), 0.22f, sz), new Vector3(0.02f, 0.26f, 0.26f));
                b.Paint(red, 0f);
                b.Box(new Vector3(sx * (hw - 0.02f), 0.44f, sz), new Vector3(0.16f, 0.08f, 0.5f));                   // flared arches
            }
        b.Paint(red, 0f);
        b.Box(new Vector3(0f, 0.42f, 0f), new Vector3(hw * 1.9f, 0.3f, hl * 2f));                                   // the body
        b.Box(new Vector3(0f, 0.3f, hl - 0.02f), new Vector3(hw * 1.8f, 0.16f, 0.1f));                              // front lip
        b.Paint(redD, 0f);
        b.Box(new Vector3(0f, 0.72f, -0.12f), new Vector3(hw * 1.5f, 0.3f, hl * 0.95f));                            // the cabin
        b.Paint(glass, 0f, 0.35f);
        b.Box(new Vector3(0f, 0.72f, -0.12f), new Vector3(hw * 1.54f, 0.2f, hl * 0.8f));                             // side windows
        b.Box(new Vector3(0f, 0.7f, 0.36f), new Vector3(hw * 1.4f, 0.24f, 0.05f), Quaternion.Euler(-34f, 0f, 0f));  // windscreen
        b.Paint(white, 0f);
        b.Box(new Vector3(0f, 0.575f, 0.45f), new Vector3(0.16f, 0.02f, 0.9f));                                     // stripe: bonnet
        b.Box(new Vector3(0f, 0.875f, -0.12f), new Vector3(0.16f, 0.02f, hl * 0.95f));                               //         roof
        b.Paint(dark, 0f);
        foreach (float sx in new[] { -0.26f, 0.26f })
            b.Box(new Vector3(sx, 0.76f, -hl + 0.12f), new Vector3(0.04f, 0.26f, 0.05f), Quaternion.Euler(14f, 0f, 0f));   // swan necks
        b.Box(new Vector3(0f, 0.9f, -hl + 0.06f), new Vector3(hw * 1.9f, 0.04f, 0.24f));                            // the rear wing
        foreach (float sx in new[] { -1f, 1f }) b.Box(new Vector3(sx * hw * 0.95f, 0.86f, -hl + 0.06f), new Vector3(0.03f, 0.18f, 0.28f));
        b.Paint(head, 0f, 1f);
        foreach (float sx in new[] { -0.3f, 0.3f }) b.Box(new Vector3(sx, 0.47f, hl + 0.01f), new Vector3(0.2f, 0.07f, 0.04f));
        b.Paint(tail, 0f, 1f);
        b.Box(new Vector3(0f, 0.5f, -hl - 0.01f), new Vector3(hw * 1.7f, 0.05f, 0.04f));                            // full-width tail bar
    }

    // 21 Toy Kingdom (3.15), the STANDING obstacles: a tower of red toy bricks (2x2, studs on every course's open edge),
    // white plates between them, a dark-red base plate, four studs on top and a glowing yellow round brick crowning it.
    static void BrickTower(MB b)
    {
        Color red = Hex(0xE3242B), redD = Hex(0xB01A22), white = Hex(0xF8F6F0), dark = Hex(0x6A1016), amber = Hex(0xFFC81F);
        b.Paint(dark, 0f);
        b.Box(new Vector3(0f, 0.06f, 0f), new Vector3(0.92f, 0.12f, 0.92f));                                           // base plate
        float y = 0.12f;
        const float bh = 0.56f, ph = 0.1f, w = 0.84f;
        for (int k = 0; k < 5; k++)
        {
            float ww = k % 2 == 0 ? w : w * 0.94f;
            b.Paint(k % 2 == 0 ? red : redD, 0f);
            b.Box(new Vector3(0f, y + bh * 0.5f, 0f), new Vector3(ww, bh, ww));
            y += bh;
            if (k < 4)
            {
                b.Paint(white, 0f);
                b.Box(new Vector3(0f, y + ph * 0.5f, 0f), new Vector3(ww * 0.9f, ph, ww * 0.9f));                      // plate seam
                y += ph;
            }
        }
        b.Paint(red, 0f);
        foreach (float sx in new[] { -0.21f, 0.21f })
            foreach (float sz in new[] { -0.21f, 0.21f })
                b.Lathe(new Vector3(sx, y, sz), new[] { 0f, 0.1f }, new[] { 0.14f, 0.14f }, 10);                       // studs
        b.Paint(amber, 0f, 0.9f);
        b.Lathe(new Vector3(0f, y + 0.1f, 0f), new[] { 0f, 0.26f }, new[] { 0.2f, 0.2f }, 12);                        // round brick
        b.Lathe(new Vector3(0f, y + 0.36f, 0f), new[] { 0f, 0.06f }, new[] { 0.11f, 0.11f }, 10);                     // its stud
    }

    // 21 Toy Kingdom (3.15), the MOVING obstacles: a red TOY CAR built of bricks sliding down the face - a chassis plate,
    // big black wheels with grey hubs, a red body brick, a clear blue windscreen, a yellow roof plate with studs, glowing
    // headlights and tail lights.
    static void ToyCar(MB b)
    {
        Color red = Hex(0xE3242B), redD = Hex(0xB01A22), yellow = Hex(0xFFCB1F), tyre = Hex(0x1A1A1E), hub = Hex(0xC8CCD4),
              glass = Hex(0x5EB8F0), grey = Hex(0x8A8F98), head = Hex(0xFFF6D8), tail = Hex(0xFF3040);
        const float hl = 0.9f, hw = 0.46f;
        b.Paint(grey, 0f);
        b.Box(new Vector3(0f, 0.24f, 0f), new Vector3(hw * 1.7f, 0.1f, hl * 2f));                                     // chassis plate
        foreach (float sx in new[] { -1f, 1f })
            foreach (float sz in new[] { -0.58f, 0.58f })
            {
                b.Paint(tyre, 0f);
                b.Box(new Vector3(sx * (hw - 0.06f), 0.22f, sz), new Vector3(0.2f, 0.42f, 0.42f));
                b.Box(new Vector3(sx * (hw - 0.06f), 0.22f, sz), new Vector3(0.2f, 0.3f, 0.48f));
                b.Box(new Vector3(sx * (hw - 0.06f), 0.22f, sz), new Vector3(0.2f, 0.48f, 0.3f));
                b.Paint(hub, 0f, 0.1f);
                b.Box(new Vector3(sx * (hw + 0.045f), 0.22f, sz), new Vector3(0.02f, 0.18f, 0.18f));
            }
        b.Paint(red, 0f);
        b.Box(new Vector3(0f, 0.47f, 0f), new Vector3(hw * 1.8f, 0.36f, hl * 2f));                                     // body brick
        foreach (float sx in new[] { -0.2f, 0.2f })
            foreach (float sz in new[] { 0.55f, 0.75f })
                b.Lathe(new Vector3(sx, 0.65f, sz), new[] { 0f, 0.07f }, new[] { 0.1f, 0.1f }, 8);                       // bonnet studs
        b.Paint(glass, 0f, 0.3f);
        b.Box(new Vector3(0f, 0.85f, 0.28f), new Vector3(hw * 1.6f, 0.36f, 0.06f), Quaternion.Euler(-18f, 0f, 0f));     // windscreen
        b.Paint(redD, 0f);
        b.Box(new Vector3(0f, 0.83f, -0.2f), new Vector3(hw * 1.6f, 0.36f, 0.9f));                                      // cabin brick
        b.Paint(glass, 0f, 0.3f);
        b.Box(new Vector3(0f, 0.86f, -0.2f), new Vector3(hw * 1.64f, 0.18f, 0.7f));                                     // side windows
        b.Paint(yellow, 0f);
        b.Box(new Vector3(0f, 1.05f, -0.15f), new Vector3(hw * 1.7f, 0.08f, 1.06f));                                     // roof plate
        foreach (float sx in new[] { -0.2f, 0.2f })
            foreach (float sz in new[] { -0.45f, -0.15f, 0.15f })
                b.Lathe(new Vector3(sx, 1.09f, sz), new[] { 0f, 0.07f }, new[] { 0.1f, 0.1f }, 8);
        b.Paint(head, 0f, 1f);
        foreach (float sx in new[] { -0.26f, 0.26f }) b.Box(new Vector3(sx, 0.5f, hl + 0.01f), new Vector3(0.16f, 0.12f, 0.04f));
        b.Paint(tail, 0f, 1f);
        foreach (float sx in new[] { -0.26f, 0.26f }) b.Box(new Vector3(sx, 0.5f, -hl - 0.01f), new Vector3(0.16f, 0.1f, 0.04f));
    }

    // 22 Block Rain (3.15), the STANDING obstacles: a column of hot red falling blocks - each a cube with a raised jewel square
    // on every side, dark seams between them - on a dark base plate, a glowing gold T piece of small blocks on top.
    static void BlockStack(MB b)
    {
        Color red = Hex(0xF0283C), coral = Hex(0xFF5A6A), dark = Hex(0x3A0E2A), gold = Hex(0xFFD23C);
        b.Paint(dark, 0f);
        b.Box(new Vector3(0f, 0.06f, 0f), new Vector3(0.92f, 0.12f, 0.92f));                                           // base plate
        float y = 0.12f;
        const float bh = 0.62f, w = 0.84f;
        for (int k = 0; k < 5; k++)
        {
            Color c = k % 2 == 0 ? red : coral;
            b.Paint(c, 0f);
            b.Box(new Vector3(0f, y + bh * 0.5f, 0f), new Vector3(w, bh - 0.06f, w));                                    // the block
            b.Paint(Color.Lerp(c, Color.white, 0.25f), 0f, 0.15f);
            b.Box(new Vector3(0f, y + bh * 0.5f, 0f), new Vector3(w * 0.62f, bh * 0.6f, w + 0.04f));                    // jewel squares front / back
            b.Box(new Vector3(0f, y + bh * 0.5f, 0f), new Vector3(w + 0.04f, bh * 0.6f, w * 0.62f));                    // ... left / right
            if (k < 4)
            {
                b.Paint(dark, 0f);
                b.Box(new Vector3(0f, y + bh - 0.03f, 0f), new Vector3(w * 0.92f, 0.06f, w * 0.92f));                    // seam
            }
            y += bh;
        }
        b.Paint(gold, 0f, 0.9f);
        const float s = 0.3f;
        foreach (float sx in new[] { -s, 0f, s }) b.Box(new Vector3(sx, y + s * 0.5f, 0f), Vector3.one * (s * 0.94f));   // T piece
        b.Box(new Vector3(0f, y + s * 1.5f, 0f), Vector3.one * (s * 0.94f));
    }

    // 22 Block Rain (3.15), the MOVING obstacles: a red T PIECE sliding down the face - three bevelled blocks in a row along
    // the leg and one on top, raised jewel squares, a glowing gold core in the top block, a dark base.
    static void BlockSlider(MB b)
    {
        Color red = Hex(0xF0283C), redL = Hex(0xFF6A78), dark = Hex(0x3A0E2A), gold = Hex(0xFFD23C);
        const float s = 0.6f;
        b.Paint(dark, 0f);
        b.Box(new Vector3(0f, 0.05f, 0f), new Vector3(0.86f, 0.1f, s * 3f));                                           // base
        foreach (float sz in new[] { -s, 0f, s })
        {
            b.Paint(red, 0f);
            b.Box(new Vector3(0f, 0.1f + s * 0.5f, sz), new Vector3(0.84f, s * 0.94f, s * 0.94f));
            b.Paint(redL, 0f, 0.2f);
            b.Box(new Vector3(0f, 0.1f + s * 0.5f, sz), new Vector3(0.88f, s * 0.56f, s * 0.56f));
        }
        b.Paint(red, 0f);
        b.Box(new Vector3(0f, 0.1f + s * 1.5f, 0f), new Vector3(0.84f, s * 0.94f, s * 0.94f));
        b.Paint(gold, 0f, 1f);
        b.Box(new Vector3(0f, 0.1f + s * 1.5f, 0f), new Vector3(0.88f, s * 0.42f, s * 0.42f));
    }

    // ------------------------------------------------------------------ Ocean Drive palms

    /// <summary>Ocean Drive's STANDING obstacles: cartoon palms in a red planter (red = danger), several designs, each
    /// leaning its own way; the fronds sway slowly in the wind (uv.y, Boxie/ObstacleTheme312). Same footprint and
    /// height as every themed pillar (one cube across, ~3.6 out of the face). The L-shapes keep the lifeguard tower.</summary>
    public const int PalmVariants = 4;
    static readonly Mesh[] palms = new Mesh[PalmVariants];

    public static Mesh Palm(int variant)
    {
        variant = ((variant % PalmVariants) + PalmVariants) % PalmVariants;
        if (palms[variant] != null) return palms[variant];
        var b = new MB();
        switch (variant)
        {
            case 0:   // one tall palm, a gentle lean
                PalmPot(b, 0.44f, 0.5f);
                PalmTree(b, new Vector3(0f, 0.48f, 0f), 2.66f, new Vector3(0.2f, 0f, 0.05f), 0.15f, 0.095f, 9, 0.84f, 9, 0.2f, 0);
                break;
            case 1:   // twins splaying apart
                PalmPot(b, 0.46f, 0.46f);
                PalmTree(b, new Vector3(-0.12f, 0.44f, 0.02f), 2.76f, new Vector3(-0.24f, 0f, 0.06f), 0.13f, 0.085f, 9, 0.72f, 8, 0.1f, 1);
                PalmTree(b, new Vector3(0.14f, 0.44f, -0.04f), 1.9f, new Vector3(0.26f, 0f, -0.08f), 0.115f, 0.08f, 7, 0.62f, 7, 0.4f, 2);
                break;
            case 2:   // a bunch of three in a planter box, a shrub at their feet
                PalmBox(b, 0.9f, 0.42f);
                PalmTree(b, new Vector3(-0.16f, 0.4f, 0.12f), 2.9f, new Vector3(-0.12f, 0f, 0.1f), 0.125f, 0.08f, 9, 0.68f, 8, 0f, 3);
                PalmTree(b, new Vector3(0.18f, 0.4f, 0.1f), 2.1f, new Vector3(0.24f, 0f, 0.06f), 0.11f, 0.075f, 7, 0.6f, 7, 0.5f, 4);
                PalmTree(b, new Vector3(0.02f, 0.4f, -0.2f), 1.35f, new Vector3(0.06f, 0f, -0.22f), 0.1f, 0.07f, 5, 0.52f, 6, 0.9f, 5);
                Shrub(b, new Vector3(0.22f, 0.42f, -0.18f), 0.2f);
                Shrub(b, new Vector3(-0.24f, 0.42f, -0.12f), 0.16f);
                break;
            default:  // a banana-curved leaner with a fan palm at its foot
                PalmPot(b, 0.44f, 0.5f);
                PalmTree(b, new Vector3(-0.08f, 0.48f, 0f), 2.72f, new Vector3(0.3f, 0f, 0f), 0.15f, 0.095f, 9, 0.82f, 9, 0.6f, 6, 0.25f);
                FanPalm(b, new Vector3(-0.1f, 0.5f, 0.08f), 0.6f, 6);
                break;
        }
        palms[variant] = b.ToMesh("ObstacleTheme312_Palm" + variant);
        return palms[variant];
    }

    /// <summary>Ocean Drive's corner props: palm clusters on a sand mound with a red-cement curb, several palms of
    /// different heights leaning different ways (~6 tall, crowns up to ~3 across, the foot one unit across). Built new
    /// each call (the builder saves them as assets). Same vertex layout as the obstacles: rgb colour, uv.x glow, uv.y wind.</summary>
    public const int CornerPalmVariants = 4;

    public static Mesh CornerPalms(int variant)
    {
        var b = new MB();
        // the island: a red-cement curb ring, a white lip, a sand mound, grass tufts
        b.Paint(Hex(0xC8483C), 0f);
        b.Lathe(Vector3.zero, new[] { 0f, 0.16f }, new[] { 0.5f, 0.48f }, 10, 18f);
        b.Paint(Hex(0xFFF4EC), 0f);
        b.Lathe(new Vector3(0f, 0.16f, 0f), new[] { 0f, 0.05f }, new[] { 0.49f, 0.47f }, 10, 18f);
        b.Paint(Hex(0xF2D6A2), 0f);
        b.Sphere(new Vector3(0f, 0.18f, 0f), 0.44f, 0.4f, 10, 4, 18f);
        switch (((variant % CornerPalmVariants) + CornerPalmVariants) % CornerPalmVariants)
        {
            case 0:   // three, fanning out
                PalmTree(b, new Vector3(-0.1f, 0.3f, 0.08f), 5.3f, new Vector3(-0.8f, 0f, 0.35f), 0.15f, 0.09f, 14, 1.25f, 9, 0.1f, 10, 0.5f);
                PalmTree(b, new Vector3(0.12f, 0.3f, -0.05f), 4.1f, new Vector3(0.9f, 0f, -0.2f), 0.13f, 0.085f, 11, 1.1f, 8, 0.45f, 11, 0.45f);
                PalmTree(b, new Vector3(0f, 0.3f, -0.16f), 2.7f, new Vector3(0.1f, 0f, -0.75f), 0.12f, 0.08f, 8, 0.95f, 8, 0.85f, 12, 0.5f);
                Shrub(b, new Vector3(0.2f, 0.3f, 0.2f), 0.24f);
                break;
            case 1:   // two tall ones crossing, a shrub
                PalmTree(b, new Vector3(-0.14f, 0.3f, 0f), 5.6f, new Vector3(0.9f, 0f, 0.15f), 0.15f, 0.09f, 14, 1.25f, 9, 0.2f, 13, 0.55f);
                PalmTree(b, new Vector3(0.14f, 0.3f, 0.04f), 4.7f, new Vector3(-0.95f, 0f, -0.1f), 0.14f, 0.085f, 12, 1.15f, 9, 0.7f, 14, 0.55f);
                Shrub(b, new Vector3(-0.18f, 0.3f, -0.2f), 0.26f);
                Shrub(b, new Vector3(0.22f, 0.3f, 0.16f), 0.18f);
                break;
            case 2:   // a bunch of four, tallest at the back
                PalmTree(b, new Vector3(-0.12f, 0.3f, 0.14f), 5.4f, new Vector3(-0.35f, 0f, 0.55f), 0.14f, 0.085f, 14, 1.15f, 9, 0f, 15, 0.4f);
                PalmTree(b, new Vector3(0.16f, 0.3f, 0.1f), 4.5f, new Vector3(0.7f, 0f, 0.3f), 0.13f, 0.08f, 12, 1.05f, 8, 0.3f, 16, 0.4f);
                PalmTree(b, new Vector3(-0.16f, 0.3f, -0.14f), 3.4f, new Vector3(-0.6f, 0f, -0.45f), 0.12f, 0.08f, 9, 0.95f, 8, 0.6f, 17, 0.45f);
                PalmTree(b, new Vector3(0.14f, 0.3f, -0.16f), 2.2f, new Vector3(0.35f, 0f, -0.6f), 0.11f, 0.075f, 7, 0.85f, 7, 0.9f, 18, 0.5f);
                FanPalm(b, new Vector3(0f, 0.32f, 0f), 0.75f, 19);
                break;
            default:  // one grand curved palm and a little one
                PalmTree(b, new Vector3(-0.06f, 0.3f, 0f), 5.9f, new Vector3(1.1f, 0f, 0.2f), 0.16f, 0.095f, 15, 1.35f, 10, 0.35f, 20, 0.15f);
                PalmTree(b, new Vector3(0.15f, 0.3f, -0.12f), 2.1f, new Vector3(-0.45f, 0f, -0.35f), 0.11f, 0.075f, 6, 0.85f, 7, 0.8f, 21, 0.5f);
                FanPalm(b, new Vector3(-0.15f, 0.32f, 0.15f), 0.7f, 22);
                break;
        }
        return b.ToMesh("OdCornerPalms" + variant);
    }

    // A red planter pot: a white band, a pink neon ring round the rim, dark soil.
    static void PalmPot(MB b, float r, float h)
    {
        b.sway = 0f;
        b.Paint(Hex(0xE8283C), 0f);
        b.Lathe(Vector3.zero, new[] { 0f, h * 0.8f }, new[] { r * 0.78f, r }, 10, 18f);
        b.Paint(Hex(0xFFF4EC), 0f);
        b.Lathe(new Vector3(0f, h * 0.36f, 0f), new[] { 0f, h * 0.16f }, new[] { r * 0.9f + 0.012f, r * 0.94f + 0.012f }, 10, 18f, 1f, false, false);
        b.Paint(Hex(0xB01A32), 0f);
        b.Lathe(new Vector3(0f, h * 0.8f, 0f), new[] { 0f, h * 0.2f }, new[] { r * 1.06f, r * 1.06f }, 10, 18f);
        b.Paint(Hex(0xFF5AB4), 0f, 1f);
        b.Lathe(new Vector3(0f, h * 0.86f, 0f), new[] { 0f, 0.04f }, new[] { r * 1.08f + 0.012f, r * 1.08f + 0.012f }, 10, 18f, 1f, false, false);
        b.Paint(Hex(0x4A2E26), 0f);
        b.Lathe(new Vector3(0f, h - 0.01f, 0f), new[] { 0f, 0.012f }, new[] { r * 0.98f, r * 0.98f }, 10, 18f);
    }

    // A red planter box for the bunch: white trim and a pink neon strip.
    static void PalmBox(MB b, float w, float h)
    {
        b.sway = 0f;
        b.Paint(Hex(0xE8283C), 0f);
        b.Box(new Vector3(0f, h * 0.5f, 0f), new Vector3(w, h, w));
        b.Paint(Hex(0xFFF4EC), 0f);
        b.Box(new Vector3(0f, h - 0.03f, 0f), new Vector3(w + 0.05f, 0.07f, w + 0.05f));
        b.Paint(Hex(0xFF5AB4), 0f, 1f);
        b.Box(new Vector3(0f, h * 0.42f, 0f), new Vector3(w + 0.02f, 0.045f, w + 0.02f));
        b.Paint(Hex(0x4A2E26), 0f);
        b.Box(new Vector3(0f, h + 0.005f, 0f), new Vector3(w - 0.06f, 0.012f, w - 0.06f));
    }

    /// <summary>A cartoon palm: a ringed trunk curving from `root` up `height` to root + lean (two tones per ring, each
    /// ring a little cup), coconuts under a crown of `fronds` creased fronds of length `fl`. phase turns the crown;
    /// seed varies frond length / lift; bend = where along the trunk the curve happens (0 even .. 1 all at the top).</summary>
    static void PalmTree(MB b, Vector3 root, float height, Vector3 lean, float r0, float r1, int rings, float fl, int fronds, float phase, int seed, float bend = 0.45f)
    {
        Color barkA = Hex(0xC98F55), barkB = Hex(0x9C6438), nut = Hex(0x6B3F22);
        Color[] tops = { Hex(0x5CD13C), Hex(0x3FB84A), Hex(0x78DC3A) };
        Color under = Hex(0x1F6B3A);
        Vector3 top = root + new Vector3(lean.x, height, lean.z);
        Vector3 ctrl = root + new Vector3(lean.x * (1f - bend) * 0.5f, height * Mathf.Lerp(0.45f, 0.75f, bend), lean.z * (1f - bend) * 0.5f);
        Vector3 Pt(float f) => (1 - f) * (1 - f) * root + 2f * (1 - f) * f * ctrl + f * f * top;
        const float swTop = 0.45f;
        for (int k = 0; k < rings; k++)
        {
            float f0 = k / (float)rings, f1 = (k + 1) / (float)rings;
            Vector3 a = Pt(f0), c = Pt(f1);
            float r = Mathf.Lerp(r0, r1, f0);
            b.Paint((k & 1) == 0 ? barkA : barkB, 0f);
            b.Tube(a, c, r * 1.14f, r * 0.86f, 7, swTop * f0 * f0, swTop * f1 * f1);
        }
        // the crown
        Vector3 head = top + Vector3.up * 0.02f;
        b.sway = swTop;
        b.Paint(barkB, 0f);
        b.Sphere(head, r1 * 1.5f, 0.9f, 7, 3);
        b.Paint(nut, 0f);
        for (int k = 0; k < 3; k++)
        {
            float a = (phase * 360f + 120f * k + 30f) * Mathf.Deg2Rad;
            b.Sphere(head + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * r1 * 1.4f - Vector3.up * r1 * 1.1f, fl * 0.11f, 1f, 6, 3);
        }
        var rng = new System.Random(seed * 7919 + 17);
        for (int k = 0; k < fronds; k++)
        {
            float a = (phase * 360f + 360f * k / fronds + (float)(rng.NextDouble() - 0.5) * 20f) * Mathf.Deg2Rad;
            Vector3 dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
            float len = fl * (0.85f + 0.3f * (float)rng.NextDouble());
            float lift = 0.35f + 0.35f * (float)rng.NextDouble();
            float droop = 0.75f + 0.5f * (float)rng.NextDouble();
            b.Frond(head, dir, len, fl * 0.2f, lift, droop, tops[k % tops.Length], under, swTop, 1f);
        }
        // the young fronds standing up in the middle
        for (int k = 0; k < 3; k++)
        {
            float a = (phase * 360f + 120f * k + 60f) * Mathf.Deg2Rad;
            b.Frond(head, new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)), fl * 0.5f, fl * 0.14f, 1.4f, 0.9f, tops[2], under, swTop, 0.8f);
        }
        b.sway = 0f;
    }

    // A low fan palm (a bush of short upright fronds).
    static void FanPalm(MB b, Vector3 root, float size, int seed)
    {
        Color under = Hex(0x1F6B3A);
        var rng = new System.Random(seed * 131 + 7);
        for (int k = 0; k < 8; k++)
        {
            float a = (45f * k + (float)rng.NextDouble() * 20f) * Mathf.Deg2Rad;
            b.Frond(root, new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)), size * (0.8f + 0.3f * (float)rng.NextDouble()), size * 0.22f, 1.5f, 1.2f, (k & 1) == 0 ? Hex(0x4FC444) : Hex(0x6CD83E), under, 0.05f, 0.6f);
        }
    }

    // A round shrub of three lumps.
    static void Shrub(MB b, Vector3 at, float r)
    {
        b.sway = 0.08f;
        b.Paint(Hex(0x2E9A44), 0f);
        b.Sphere(at + new Vector3(0f, r * 0.6f, 0f), r, 0.85f, 7, 4);
        b.Paint(Hex(0x4CC24A), 0f);
        b.Sphere(at + new Vector3(r * 0.6f, r * 0.45f, r * 0.2f), r * 0.7f, 0.85f, 6, 3);
        b.Sphere(at + new Vector3(-r * 0.5f, r * 0.4f, -r * 0.3f), r * 0.65f, 0.85f, 6, 3);
        b.sway = 0f;
    }

    // ------------------------------------------------------------------ helpers

    static Color Hex(int rgb) => new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f, 1f);
    static Color Gray(float g) => new Color(g, g, g, 1f);

    /// <summary>Flat-shaded mesh builder: every triangle gets its own vertices and face normal, oriented by a hint.</summary>
    sealed class MB
    {
        readonly List<Vector3> v = new List<Vector3>(1024);
        readonly List<Vector3> n = new List<Vector3>(1024);
        readonly List<Color> c = new List<Color>(1024);
        readonly List<Vector2> uv = new List<Vector2>(1024);
        readonly List<int> t = new List<int>(1024);
        Color col = Color.white;
        float glow;

        /// <summary>rgb = the colour (sRGB), tint = how much the stage colour multiplies it, glow = 0 lit .. 1 unlit bright.</summary>
        public void Paint(Color rgb, float tint, float glow = 0f)
        {
            col = QualitySettings.activeColorSpace == ColorSpace.Linear ? rgb.linear : rgb;
            col.a = Mathf.Clamp01(tint);
            this.glow = Mathf.Clamp01(glow);
        }

        /// <summary>Wind weight written to uv.y of what is built next (0 = rigid; the shader sways it slowly).</summary>
        public float sway;

        public void Tri(Vector3 a, Vector3 b, Vector3 cc, Vector3 outward) => TriS(a, b, cc, outward, sway, sway, sway);

        /// <summary>A triangle with its own wind weight per corner (bends: the root stays, the tip moves).</summary>
        public void TriS(Vector3 a, Vector3 b, Vector3 cc, Vector3 outward, float sa, float sb, float sc)
        {
            Vector3 nrm = Vector3.Cross(b - a, cc - a);
            if (nrm.sqrMagnitude < 1e-12f) return;
            if (Vector3.Dot(nrm, outward) < 0f) { Vector3 tmp = b; b = cc; cc = tmp; float ts = sb; sb = sc; sc = ts; nrm = -nrm; }
            nrm.Normalize();
            int i = v.Count;
            v.Add(a); v.Add(b); v.Add(cc);
            uv.Add(new Vector2(glow, sa)); uv.Add(new Vector2(glow, sb)); uv.Add(new Vector2(glow, sc));
            for (int k = 0; k < 3; k++) { n.Add(nrm); c.Add(col); t.Add(i + k); }
        }

        void Quad(Vector3 a, Vector3 b, Vector3 cc, Vector3 d, Vector3 outward) { Tri(a, b, cc, outward); Tri(a, cc, d, outward); }

        void QuadS(Vector3 a, Vector3 b, Vector3 cc, Vector3 d, Vector3 outward, float sa, float sb, float sc, float sd)
        {
            TriS(a, b, cc, outward, sa, sb, sc);
            TriS(a, cc, d, outward, sa, sc, sd);
        }

        /// <summary>A tapered tube from a (radius ra, wind sa) to bb (radius rb, wind sb), capped at both ends.</summary>
        public void Tube(Vector3 a, Vector3 bb, float ra, float rb, int sides, float sa, float sb)
        {
            Vector3 ax = (bb - a).normalized;
            Vector3 u = Vector3.Cross(ax, Mathf.Abs(ax.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
            Vector3 w = Vector3.Cross(ax, u);
            for (int s = 0; s < sides; s++)
            {
                float a0 = 2f * Mathf.PI * s / sides, a1 = 2f * Mathf.PI * (s + 1) / sides;
                Vector3 d0 = u * Mathf.Cos(a0) + w * Mathf.Sin(a0), d1 = u * Mathf.Cos(a1) + w * Mathf.Sin(a1);
                Vector3 dm = (d0 + d1).normalized;
                QuadS(a + d0 * ra, a + d1 * ra, bb + d1 * rb, bb + d0 * rb, dm, sa, sa, sb, sb);
                TriS(a, a + d0 * ra, a + d1 * ra, -ax, sa, sa, sa);
                TriS(bb, bb + d0 * rb, bb + d1 * rb, ax, sb, sb, sb);
            }
        }

        /// <summary>A cartoon palm frond from root along the horizontal `dir`: rises by lift, droops by droop (x len),
        /// a creased top in `top`, a darker flat underside, a notched (leaflet) edge. Wind grows toward the tip.</summary>
        public void Frond(Vector3 root, Vector3 dir, float len, float width, float lift, float droop, Color top, Color under, float swRoot, float swTip)
        {
            dir.y = 0f; dir.Normalize();
            Vector3 side = Vector3.Cross(Vector3.up, dir).normalized;
            const int segs = 6;
            var P = new Vector3[segs + 1];
            var W = new float[segs + 1];
            var S = new float[segs + 1];
            for (int k = 0; k <= segs; k++)
            {
                float f = k / (float)segs;
                P[k] = root + dir * (len * f) + Vector3.up * (len * (lift * f - droop * f * f));
                float prof = f < 0.3f ? Mathf.Lerp(0.3f, 1f, f / 0.3f) : Mathf.Pow(Mathf.Max(0f, (1f - f) / 0.7f), 0.8f);
                W[k] = width * prof * ((k & 1) == 1 ? 1f : 0.62f);   // the notches between leaflets
                S[k] = Mathf.Lerp(swRoot, swTip, f);
            }
            Color keep = col;
            for (int k = 0; k < segs; k++)
            {
                Vector3 a = P[k], b2 = P[k + 1];
                Vector3 la = a - side * W[k], ra = a + side * W[k], lb = b2 - side * W[k + 1], rb = b2 + side * W[k + 1];
                Vector3 ca = a + Vector3.up * (W[k] * 0.32f), cb = b2 + Vector3.up * (W[k + 1] * 0.32f);   // the crease
                Paint(top, 0f);
                QuadS(la, ca, cb, lb, Vector3.up - side * 0.6f, S[k], S[k], S[k + 1], S[k + 1]);
                QuadS(ca, ra, rb, cb, Vector3.up + side * 0.6f, S[k], S[k], S[k + 1], S[k + 1]);
                Paint(under, 0f);
                QuadS(la, ra, rb, lb, Vector3.down, S[k], S[k], S[k + 1], S[k + 1]);
            }
            col = keep;
        }

        public void Box(Vector3 centre, Vector3 size) => Box(centre, size, Quaternion.identity);

        public void Box(Vector3 centre, Vector3 size, Quaternion q)
        {
            Vector3 e = size * 0.5f;
            Vector3 X = q * new Vector3(e.x, 0f, 0f), Y = q * new Vector3(0f, e.y, 0f), Z = q * new Vector3(0f, 0f, e.z);
            for (int s = -1; s <= 1; s += 2)
            {
                Vector3 fx = centre + X * s, fy = centre + Y * s, fz = centre + Z * s;
                Quad(fx - Y - Z, fx + Y - Z, fx + Y + Z, fx - Y + Z, X * s);
                Quad(fy - X - Z, fy + X - Z, fy + X + Z, fy - X + Z, Y * s);
                Quad(fz - X - Y, fz + X - Y, fz + X + Y, fz - X + Y, Z * s);
            }
        }

        /// <summary>A surface of revolution about the vertical axis through `o`: rings at heights ys (above o) with radii rs,
        /// listed bottom to top along the outside. Optional flat caps where the end radius is not zero.</summary>
        public void Lathe(Vector3 o, float[] ys, float[] rs, int sides, float rotDeg = 0f, float squashZ = 1f, bool capBottom = true, bool capTop = true)
        {
            int m = Mathf.Min(ys.Length, rs.Length);
            Vector3 Dir(float deg) { float a = deg * Mathf.Deg2Rad; return new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a) * squashZ); }
            for (int k = 0; k + 1 < m; k++)
            {
                float y0 = ys[k], y1 = ys[k + 1], r0 = rs[k], r1 = rs[k + 1];
                for (int s = 0; s < sides; s++)
                {
                    float a0 = rotDeg + 360f * s / sides, a1 = rotDeg + 360f * (s + 1) / sides;
                    Vector3 d0 = Dir(a0), d1 = Dir(a1), dm = Dir((a0 + a1) * 0.5f).normalized;
                    Vector3 p00 = o + d0 * r0 + Vector3.up * y0, p01 = o + d1 * r0 + Vector3.up * y0;
                    Vector3 p10 = o + d0 * r1 + Vector3.up * y1, p11 = o + d1 * r1 + Vector3.up * y1;
                    Vector3 hint = dm * (y1 - y0) - Vector3.up * (r1 - r0);
                    if (r0 <= 1e-4f) Tri(p00, p10, p11, hint);
                    else if (r1 <= 1e-4f) Tri(p00, p01, p10, hint);
                    else Quad(p00, p01, p11, p10, hint);
                }
            }
            if (capBottom && rs[0] > 1e-4f) Cap(o + Vector3.up * ys[0], rs[0], sides, rotDeg, squashZ, -1f);
            if (capTop && rs[m - 1] > 1e-4f) Cap(o + Vector3.up * ys[m - 1], rs[m - 1], sides, rotDeg, squashZ, 1f);
        }

        void Cap(Vector3 centre, float r, int sides, float rotDeg, float squashZ, float up)
        {
            for (int s = 0; s < sides; s++)
            {
                float a0 = (rotDeg + 360f * s / sides) * Mathf.Deg2Rad, a1 = (rotDeg + 360f * (s + 1) / sides) * Mathf.Deg2Rad;
                Vector3 p0 = centre + new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0) * squashZ) * r;
                Vector3 p1 = centre + new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1) * squashZ) * r;
                Tri(centre, p0, p1, Vector3.up * up);
            }
        }

        /// <summary>A low-poly ellipsoid: radius r across, r x scaleY tall.</summary>
        public void Sphere(Vector3 centre, float r, float scaleY, int sides, int rings, float rotDeg = 0f)
        {
            var ys = new float[rings + 1];
            var rs = new float[rings + 1];
            for (int k = 0; k <= rings; k++)
            {
                float th = Mathf.PI * k / rings;
                ys[k] = -Mathf.Cos(th) * r * scaleY;
                rs[k] = Mathf.Sin(th) * r;
            }
            rs[0] = 0f; rs[rings] = 0f;
            Lathe(centre, ys, rs, sides, rotDeg);
        }

        public Mesh ToMesh(string name)
        {
            var mesh = new Mesh { name = name };
            if (v.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(v);
            mesh.SetNormals(n);
            mesh.SetColors(c);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(t, 0);
            mesh.RecalculateBounds();
            mesh.UploadMeshData(true);
            return mesh;
        }
    }
}
