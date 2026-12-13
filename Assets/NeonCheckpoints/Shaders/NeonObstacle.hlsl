#ifndef NEON_CP_OBSTACLE_INCLUDED
#define NEON_CP_OBSTACLE_INCLUDED

// Levels 11-15 (3.12): the runway obstacles (TotemBlock pillar blocks + their cap) dressed for the level. Every design
// keeps a strong RED element (red = danger in this game) so a blocker reads instantly over any theme:
//   1 Haunted   cursed tombstones: dark slate, an arched carving, red-hot cracks glowing through
//   3 Shore     neon hazard pylons: glossy black, red neon characters, pink-red stripe bands
//   5 Offworld  reactor cores: red enamel, gold bands, a glowing teal porthole, rivets
//   6 Valley    red sandstone: strata, cracks, moss on top
//   7 Grimoire  spellbook stacks: red leather covers, cream page edges, gold runes on the spine
// d = block-local position (-0.5..0.5, world-oriented), n = face normal. block 0 = the small 3D discs on the totem.

#include "Assets/NeonCheckpoints/Shaders/NeonCommon.hlsl"
#include "Assets/FinaleCheckpoint/Shaders/FinaleLeg.hlsl"
#include "Assets/TsukiyoCheckpoint/Shaders/TsukiyoLeg.hlsl"   // level 17 Tsukiyo: red chochin lanterns
#include "Assets/MooCheckpoint/Shaders/MooLeg.hlsl"         // The Mooooo: red barn blocks
#include "Assets/ApocalypseCheckpoint/Shaders/ApLeg.hlsl"   // Apocalypse: rusted red warning blocks
#include "Assets/LanternPeaksCheckpoint/Shaders/LpLeg.hlsl"  // Lantern Peaks: red lacquer lantern blocks
#include "Assets/AtlantisCheckpoint/Shaders/UwLeg.hlsl"   // design 14 Atlantis
#include "Assets/CyberCheckpoint/Shaders/CyLeg.hlsl"         // Cyber City: red neon hazard blocks
#include "Assets/VerdantSpiresCheckpoint/Shaders/VsLeg.hlsl"  // Verdant Spires: red dome pods
#include "Assets/NewFriendCheckpoint/Shaders/NfLeg.hlsl"  // New Friend: red jelly blocks
#include "Assets/OceanDriveCheckpoint/Shaders/OdLeg.hlsl"  // Ocean Drive: red life-ring blocks
#include "Assets/ChicagoCheckpoint/Shaders/ChLeg.hlsl"  // Chicago: red railroad crossbuck blocks
#include "Assets/VegasCheckpoint/Shaders/VgLeg.hlsl"  // Las Vegas: red start-light blocks
#include "Assets/SmokeShowCheckpoint/Shaders/SmLeg.hlsl"  // Smoke Show: red hazard-chevron blocks
#include "Assets/ToyKingdomCheckpoint/Shaders/TkLeg.hlsl"  // Toy Kingdom: red toy bricks with studs
#include "Assets/BlockRainCheckpoint/Shaders/BrLeg.hlsl"  // Block Rain: hot red bevelled blocks with a white band

half3 NlObstacle(int L, int block, float3 d, float3 n)
{
    if (L == 8) return FnObstacle(block, d, n);   // level 16 finale
    if (L == 9) return TyObstacle(block, d, n);   // level 17 Tsukiyo
    if (L == 10) return MoObstacle(block, d, n);  // The Mooooo
    if (L == 11) return ApObstacle(block, d, n);  // Apocalypse
    if (L == 12) return LpObstacle(block, d, n);  // Lantern Peaks
    if (L == 14) return UwObstacle(block, d, n);  // Atlantis
    if (L == 13) return CyObstacle(block, d, n);  // Cyber City
    if (L == 15) return VsObstacle(block, d, n);  // Verdant Spires
    if (L == 16) return NfObstacle(block, d, n);  // New Friend
    if (L == 17) return OdObstacle(block, d, n);  // Ocean Drive
    if (L == 18) return ChObstacle(block, d, n);  // Chicago
    if (L == 19) return VgObstacle(block, d, n);  // Las Vegas
    if (L == 20) return SmObstacle(block, d, n);  // Smoke Show
    if (L == 21) return TkObstacle(block, d, n);  // Toy Kingdom
    if (L == 22) return BrObstacle(block, d, n);  // Block Rain
    float t = _NlBackdrop.y;
    bool top = n.y > 0.7, bottom = n.y < -0.7;
    float3 right = normalize(cross(abs(n.y) > 0.7 ? float3(0, 0, 1) : n, float3(0, 1, 0)));
    float2 uv = top || bottom ? d.xz + 0.5 : float2(dot(d, right), d.y) + 0.5;
    float2 q = uv - 0.5;
    float aa = max(fwidth(uv.x) + fwidth(uv.y), 1e-4);
    float key = floor(dot(round(float3(unity_ObjectToWorld._m03, unity_ObjectToWorld._m13, unity_ObjectToWorld._m23) * 2.0), float3(0.37, 0.71, 0.13)));
    bool faceA = abs(n.x) > abs(n.z);
    half3 c, e = 0;
    half3 red = NlHex(255, 40, 50);

    if (block == 0)   // the 3D discs: hot red glow
        return red * 1.6h;

    if (L == 1)
    {
        c = lerp(NlHex(46, 52, 56), NlHex(84, 92, 96), (half)SrNoise2(uv * 7.0 + key));
        if (!top && !bottom)
        {
            float arch = SrArch(q - float2(0.0, -0.4), 0.3, 0.55, 0.0);
            c = lerp(c, c * 0.65h, SrLine(arch, 0.025, aa));
            float crack = abs(SrNoise2(uv * float2(5.0, 9.0) + key * 3.1) - 0.5);
            half hot = SrLine(crack, 0.03, aa) * (half)step(0.35, SrNoise2(uv * 2.0 + key));
            half pulse = (half)(0.7 + 0.3 * sin(t * 3.0 + key));
            c = lerp(c, NlHex(60, 10, 10), hot);
            e += red * hot * 2.2h * pulse;
            if (faceA) e += red * SrFill(min(length(q - float2(-0.13, 0.1)), length(q - float2(0.13, 0.1))) - 0.06, aa) * 2.0h * pulse;   // two red eyes
        }
        else c = lerp(c, NlHex(60, 80, 50), (half)smoothstep(0.55, 0.8, SrNoise2(uv * 6.0 + key)));   // lichen
    }
    else if (L == 3)
    {
        c = NlHex(10, 10, 16) * (half)(0.9 + 0.2 * smoothstep(0.3, 0.0, abs(q.x + q.y * 0.3)));   // glossy streak
        if (!top && !bottom)
        {
            if (faceA)
            {
                half g = NlHanzi(uv * float2(1.0, 1.0) * 0.9 + 0.05, key + 3.0, 0.08, 0.04);
                e += red * g * 2.6h * (half)(0.85 + 0.15 * sin(t * 12.0 + key));
            }
            else
            {
                half band = (half)step(0.5, frac(uv.y * 3.0 + uv.x * 0.5 - t * 0.6));
                e += lerp(red, NlHex(255, 60, 150), band) * SrLine(frac(uv.y * 3.0 + uv.x * 0.5 - t * 0.6) - 0.5, 0.18, 0.03) * 1.6h;
            }
            e += red * SrLine(uv.y - 0.95, 0.025, aa) * 1.8h;
        }
        else e += red * SrLine(max(abs(q.x), abs(q.y)) - 0.42, 0.03, aa) * 2.0h;
    }
    else if (L == 5)
    {
        c = lerp(NlHex(170, 34, 24), NlHex(222, 64, 36), (half)(0.5 + 0.5 * sin(q.x * 3.0)));
        if (!top && !bottom)
        {
            half bands = (half)saturate(SrFill(abs(uv.y - 0.12) - 0.05, aa) + SrFill(abs(uv.y - 0.88) - 0.05, aa));
            c = lerp(c, NlHex(240, 190, 80), bands);
            if (faceA)
            {
                float r = length(q);
                c = lerp(c, NlHex(240, 200, 110), SrLine(r - 0.2, 0.03, aa));
                c = lerp(c, NlHex(10, 50, 60), SrFill(r - 0.17, aa));
                e += NlHex(80, 255, 230) * SrFill(r - 0.17, aa) * (half)(0.6 + 0.4 * sin(t * 4.0 + key)) * 1.2h;
            }
            else c = lerp(c, NlHex(250, 214, 120), SrFill(length(abs(q) - float2(0.34, 0.26)) - 0.04, aa));   // rivets
            e += red * 0.25h;
        }
        else c = lerp(c, NlHex(240, 190, 80), SrLine(length(q) - 0.3, 0.04, aa));
    }
    else if (L == 6)
    {
        float strata = sin(uv.y * 22.0 + SrNoise2(uv * 4.0 + key) * 3.0);
        c = lerp(NlHex(168, 52, 36), NlHex(214, 92, 60), (half)(0.5 + 0.5 * strata));
        c *= (half)(0.85 + 0.25 * SrNoise2(uv * 12.0 + key));
        c = lerp(c, c * 0.55h, SrLine(abs(SrNoise2(uv * float2(3.0, 6.0) + key) - 0.5), 0.02, aa));
        if (top) c = lerp(c, NlHex(90, 150, 60), (half)smoothstep(0.35, 0.65, SrNoise2(uv * 5.0 + key)));
        else if (!bottom) c = lerp(c, NlHex(80, 140, 50), SrFill(0.86 - 0.06 * sin(uv.x * 20.0 + key) - uv.y, aa) * 0.9h);   // moss lip
        e += red * 0.15h;
    }
    else
    {
        half3 leather = lerp(NlHex(150, 20, 28), NlHex(196, 40, 40), (half)SrNoise2(uv * 6.0 + key));
        if (top || bottom)
        {
            c = leather;
            c = lerp(c, NlHex(236, 186, 80), SrLine(max(abs(q.x), abs(q.y)) - 0.38, 0.02, aa));
            float emb = min(abs(length(q) - 0.16), SrSeg(q, float2(-0.1, -0.1), float2(0.1, 0.1)));
            e += NlHex(255, 170, 60) * SrLine(emb, 0.02, aa) * 0.9h;
        }
        else
        {
            // a closed book lying flat: covers top and bottom, page edges (or the spine) between
            half cover = (half)saturate(step(0.82, uv.y) + step(uv.y, 0.18));
            half3 pages = NlHex(236, 222, 190) * (half)(0.9 + 0.1 * step(0.5, frac(uv.y * 40.0)));
            c = faceA ? leather * 0.85h : pages;
            c = lerp(c, leather, cover);
            if (faceA)
            {
                float rune = min(SrSeg(q, float2(-0.15, -0.15), float2(0.0, 0.15)), SrSeg(q, float2(0.0, 0.15), float2(0.15, -0.15)));
                e += NlHex(255, 160, 50) * SrLine(min(rune, abs(length(q) - 0.25)), 0.02, aa) * (half)(0.7 + 0.3 * sin(t * 2.5 + key)) * 1.3h;
            }
            c = lerp(c, NlHex(236, 186, 80), SrLine(uv.y - 0.82, 0.012, aa) + SrLine(uv.y - 0.18, 0.012, aa));
        }
    }
    // flat face shading (top light, sides a little darker, bottom dark), then the glow on top
    half shade = top ? 1.0h : bottom ? 0.35h : (faceA ? 0.82h : 0.66h);
    return saturate(c) * shade + e;   // (NlHex colours are already linear)
}

#endif
