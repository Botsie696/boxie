using UnityEngine;

/// <summary>
/// FirstArrival315's colours per level (2026-12-06 user: "the name and ui and color should match the level theme"), picked
/// from each level's own look (its door / accent glow, HUD pills, sky) and keyed by the level's NAME, so the A/B start
/// swap and line-up moves keep each world's colours. A level not in the table (a new one) gets colours made from its
/// look (accent glow, sky for the scrim), so it is never off-theme.
///   top / bottom  the name's vertical gradient       outline  the name's outline (a deep tone of the world)
///   kicker        "NEW WORLD", its hairlines, half the sparkles
///   glow          the soft light behind the name     spark    the other sparkles
///   scrim         the soft backing (dark on most worlds; parchment on the paper worlds, with ink lettering)
/// </summary>
public class ArrivalTheme
{
    public Color top = Color.white, bottom = Color.white, outline = new Color32(14, 16, 34, 255);
    public Color kicker = ChUI.Gold, glow = ChUI.Gold, spark = Color.white, sub = Color.white;
    public Color scrim = new Color(0.02f, 0.03f, 0.08f, 0.42f);
    public bool paper;

    static Color C(string hex, float a = 1f) { ColorUtility.TryParseHtmlString(hex, out Color c); c.a = a; return c; }

    // Dark worlds: light lettering, outline + scrim in the world's deep tone.
    static ArrivalTheme Dark(string top, string bottom, string outline, string kicker, string glow, string scrim, float scrimA = 0.42f)
    {
        var t = new ArrivalTheme { top = C(top), bottom = C(bottom), outline = C(outline), kicker = C(kicker), glow = C(glow),
                                   scrim = C(scrim, scrimA) };
        t.spark = Color.Lerp(t.glow, Color.white, 0.45f);
        t.sub = Color.Lerp(Color.white, t.bottom, 0.35f);
        return t;
    }

    // Paper worlds (Storybook, Sketchbook): ink lettering with a paper-coloured outline on a parchment scrim, like their HUD.
    static ArrivalTheme Paper(string ink, string inkLow, string paperHex, string kicker, string glow, float scrimA = 0.62f)
    {
        var t = new ArrivalTheme { top = C(ink), bottom = C(inkLow), outline = C(paperHex), kicker = C(kicker), glow = C(glow),
                                   scrim = C(paperHex, scrimA), paper = true };
        t.spark = C(kicker);
        t.sub = C(ink);
        return t;
    }

    public static ArrivalTheme For(string levelName, CheckpointProfile prof)
    {
        switch ((levelName ?? "").Trim().ToLowerInvariant())
        {
            case "crimson":          return Dark("#FFFFFF", "#FFD0DE", "#2A1240", "#FF8FA8", "#FF5A4A", "#1A1030");
            case "overgrown ruins":  return Dark("#F6FFE4", "#BFE68A", "#17271C", "#FF9A4D", "#86C25A", "#10201A");
            case "verdant spires":   return Dark("#FFFFFF", "#D8F5A8", "#173622", "#FCE45A", "#8FD86A", "#0E2418", 0.38f);
            case "storybook keep":   return Paper("#4A3626", "#6B4A2E", "#F3E6C8", "#C8902E", "#FFF2C8");
            case "blossom vale":     return Dark("#FFFFFF", "#FFC4DE", "#3A1830", "#F27BB5", "#F27BB5", "#22402B", 0.38f);
            case "brick meadow":     return Dark("#FFFFFF", "#FFE680", "#262626", "#7BD85E", "#F6C82E", "#2E2E2E", 0.38f);
            case "sketchbook":       return Paper("#2E2C2A", "#4A4744", "#F2EFE7", "#6E6E70", "#FFFFFF", 0.66f);
            case "rogue planet":     return Dark("#FFFFFF", "#C8CCFF", "#0C1240", "#EC7440", "#6F90FF", "#0C1240", 0.45f);
            case "spice route":      return Dark("#FFF6DE", "#FFD890", "#3A1030", "#E9A53C", "#E0A83A", "#531C36", 0.45f);
            case "lantern peaks":    return Dark("#FFF4E0", "#FFB860", "#16203E", "#FFB050", "#FF9A40", "#16203E", 0.45f);
            case "the mooooo":       return Dark("#FFFFFF", "#FFF0A8", "#D81E86", "#FFD23F", "#FF6FC0", "#1A3050", 0.30f);
            case "apocalypse":       return Dark("#FFF0D0", "#FFB43C", "#2A2018", "#FFB43C", "#FF8A2A", "#1A1A14", 0.45f);
            case "chicago":          return Dark("#FFFFFF", "#FFE08A", "#101820", "#FFC83C", "#FFC83C", "#0E2A2C", 0.42f);
            case "cyber city":       return Dark("#E8FFFF", "#22E2FF", "#0B0A24", "#73FF14", "#22E2FF", "#05061A", 0.50f);
            case "atlantis":         return Dark("#F0FFFC", "#60F0E0", "#06182A", "#FFE8A8", "#60F0E0", "#06182A", 0.45f);
            case "jellyfish grotto": return Dark("#FFFFFF", "#B4FCFF", "#10035F", "#FF9AD8", "#7DF0F9", "#10035F", 0.45f);
            case "las vegas":        return Dark("#FFFFFF", "#FFD43C", "#141A4E", "#FFD43C", "#FF3C6E", "#141A4E", 0.45f);
            case "ocean drive":      return Dark("#FFFFFF", "#FFC0E4", "#2C1A5A", "#11D3FF", "#FF3CAC", "#2C1A5A", 0.42f);
            case "smoke show":       return Dark("#FFFFFF", "#81C4FF", "#0E1A3C", "#FF4A56", "#81C4FF", "#0E1A3C", 0.45f);
            case "toy kingdom":      return Dark("#FFFFFF", "#FFE14A", "#1E3FA8", "#FF4A3C", "#FFCB1F", "#1E3FA8", 0.36f);
            case "block rain":       return Dark("#FFFFFF", "#7CF4EC", "#1A164E", "#FFC43A", "#9E64FF", "#1A164E", 0.42f);
        }
        return FromLook(prof);
    }

    /// <summary>A level with no entry: accent from its door glow / menu tease colour, deep tone from its sky.</summary>
    static ArrivalTheme FromLook(CheckpointProfile prof)
    {
        var t = new ArrivalTheme();
        if (prof == null) return t;
        Color acc = prof.look != null ? prof.look.doorGlowColor : prof.lockedTeaseColor;
        if (acc.maxColorComponent > 1f) acc /= acc.maxColorComponent;   // HDR glow -> display colour
        acc.a = 1f;
        if (acc.maxColorComponent < 0.35f) acc = ChUI.Gold;
        Color deep = prof.look != null ? prof.look.skyTopColor : new Color(0.05f, 0.06f, 0.12f);
        Color.RGBToHSV(deep, out float h, out float s, out _);
        deep = Color.HSVToRGB(h, Mathf.Min(s, 0.7f), 0.14f);
        t.top = Color.white;
        t.bottom = Color.Lerp(Color.white, acc, 0.4f);
        t.outline = deep;
        t.kicker = acc;
        t.glow = acc;
        t.spark = Color.Lerp(acc, Color.white, 0.45f);
        t.sub = Color.Lerp(Color.white, acc, 0.25f);
        t.scrim = new Color(deep.r, deep.g, deep.b, 0.42f);
        return t;
    }
}
