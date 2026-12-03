// "Ocean Drive" (3.12, design 17): the painting's base colours, shared by the backdrop (OdBackdrop) and the islands /
// towers (OdProp). The islands' depth haze fades INTO the painting's own colour at that spot on screen (sky above the
// horizon, the bay below it), so a column rising from far below melts into the picture behind it - aerial perspective,
// never a flat violet slab and never a yellow fog. Include after OdCommon.hlsl.
#ifndef OD_PAINT_INCLUDED
#define OD_PAINT_INCLUDED

// golden hour -> pink sunset -> neon dusk
half3 Dusk3(half3 g, half3 p, half3 n, half d) { return d < 0.5h ? lerp(g, p, d * 2.0h) : lerp(p, n, d * 2.0h - 1.0h); }

// the sky colour at height s (0 = horizon, 1 = screen top)
half3 SkyAt(float s, half d)
{
    // the start of the level has the trailer's Vice blue overhead, melting into pink and gold; it deepens to violet
    half3 top = Dusk3(NlHex(60, 98, 196), NlHex(48, 36, 124), NlHex(18, 12, 54), d);
    half3 mid = Dusk3(NlHex(232, 96, 138), NlHex(196, 58, 144), NlHex(92, 30, 122), d);
    half3 low = Dusk3(NlHex(255, 176, 96), NlHex(255, 122, 88), NlHex(220, 64, 126), d);
    half3 c = lerp(low, mid, (half)smoothstep(0.0, 0.42, s));
    return lerp(c, top, (half)smoothstep(0.38, 1.0, s));
}

// the horizon's screen height (the far shore), as the backdrop draws it
float OdHorizon()
{
    float lift = clamp(_NlBackdrop.w * 0.1, -0.08, 0.08);
    return 0.36 - lift * 0.3;
}

// the deep bay colour far below the horizon
half3 OdDeepBay(half d) { return Dusk3(NlHex(70, 40, 130), NlHex(52, 26, 110), NlHex(20, 12, 56), d); }

// The painting's base colour at screen uv (0..1, y up): the sky gradient above the horizon, the bay (sky reflection
// deepening downward) below it. No skyline / life - just the tone things should melt into.
half3 OdPaintingAt(float2 uv, half d)
{
    float hy = OdHorizon();
    if (uv.y >= hy) return SkyAt(saturate((uv.y - hy) / (1.0 - hy)), d);
    float wy = hy - uv.y;
    half3 refl = SkyAt(saturate(wy * 2.2), d) * 0.78h;
    return lerp(refl, OdDeepBay(d), (half)smoothstep(0.02, 0.3, wy));
}

#endif
