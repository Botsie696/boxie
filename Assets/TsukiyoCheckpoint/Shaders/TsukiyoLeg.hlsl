#ifndef TSUKIYO_CP_LEG_INCLUDED
#define TSUKIYO_CP_LEG_INCLUDED

// Level 17 "Tsukiyo" legs (NeonLeg.hlsl hands design 9 here). Every leg is ONE street front of an old Japanese hometown
// at night, painted along the whole leg (u = 0..L from _ToonLeg) - never a pattern per cube - and both long sides differ:
//   0 kura        white plaster storehouse over namako tiles (white grout lattice), an inked family crest
//   1 calligraphy cream plaster wall with big brush kanji along the leg and a red hanko seal
//   2 machiya     dark wooden koshi lattice with warm light behind, an indigo noren, a red chochin lantern
//   3 shoji       timber posts, glowing paper screens with kumiko grids (now and then a cat's shadow on one)
//   4 ishigaki    fitted castle stones with moss under a white plaster coping
//   5 yakisugi    charred cedar boards with a hanging kanban sign
//   6 wave mural  a long indigo wave with seigaiha rings and a white curling crest
//   7 shrine      vermilion lacquer, renji windows with warm light, a shimenawa rope with white shide papers
//   8 moon mural  an indigo night with a full moon over layered peaks (the level's own view, painted on a wall)
//   9 takegaki    a bamboo fence with black bindings
// Depth (checkpoint 5 style): a kawara-tile eave runs along the top of every side with a shadow under it, a stone or
// timber skirting at the foot, dark posts at both ends, a bold ink outline round the side and a gradient toward the foot.
// Tops are the brightest thing on screen (the path): pale flagstones, hinoki planks, raked gravel or tatami - each with
// a white lip and an ink rim. The camera shows a cube at ~34 px on a phone: every motif is cube-sized, lines >= 0.03.

#include "Assets/TsukiyoCheckpoint/Shaders/TsukiyoCommon.hlsl"
#include "Assets/FinaleCheckpoint/Shaders/FinaleLeg.hlsl"   // FnSeigaiha / FnSpiral / FnSakura patterns

// Voronoi stones: distance to the nearest joint (cell units) and the stone's id 0..1.
float TyStones(float2 p, out float id)
{
    float2 g = floor(p), f = frac(p);
    float d1 = 8.0, d2 = 8.0;
    float2 best = 0;
    [unroll] for (int y = -1; y <= 1; y++)
    [unroll] for (int x = -1; x <= 1; x++)
    {
        float2 o = float2(x, y);
        float2 r = o + float2(NlHash(g + o), NlHash(g + o + 17.3)) * 0.75 + 0.125 - f;
        float d = dot(r, r);
        if (d < d1) { d2 = d1; d1 = d; best = g + o; }
        else if (d < d2) d2 = d;
    }
    id = NlHash(best + 3.7);
    return (sqrt(d2) - sqrt(d1)) * 0.5;
}

// Two-glyph words for the walls (atlas indices): 月夜 山里 花祭 夢道 静風 光魂 桜月 雲山 灯里 風花
static const int kTyWords[20] = { 0, 1, 2, 14, 4, 10, 8, 13, 6, 7, 5, 11, 9, 0, 3, 2, 12, 14, 7, 4 };

// ---------------------------------------------------------------- the wall designs (x along 0..LL, y 0..1 up the side)
void TyWall(int d, float x, float y, float LL, float serial, float h1, float h2, float h3, float aa, float fw, float t,
            inout half3 c, inout half3 e, out int eaveKind, out int skirtKind)
{
    half3 ink = TyHex(18, 14, 20);
    float mid = LL * 0.5;
    eaveKind = 0;     // 0 kawara tiles, 1 copper (shrine), 2 none (bamboo rail)
    skirtKind = 0;    // 0 stone plinth, 1 dark timber
    if (d == 0)
    {
        // kura: white plaster over namako tiles, an inked crest
        c = TyHex(238, 232, 218) * (half)(1.0 - 0.07 * SrNoise2(float2(x * 2.5, y * 4.0) + serial));
        if (y < 0.44)
        {
            float2 q = float2(x, y) / 0.21;
            float2 r = float2(q.x + q.y, q.x - q.y) * 0.70710678;
            float2 fr = abs(frac(r) - 0.5);
            float gl = (0.5 - max(fr.x, fr.y)) * 0.21 * 0.70710678;
            c = lerp(TyHex(50, 56, 68), TyHex(72, 78, 92), (half)NlHash(floor(r) + serial));
            c = lerp(c, TyHex(242, 238, 228), SrFill(gl - 0.02, aa));
        }
        c = lerp(c, ink, SrFill(abs(y - 0.44) - 0.016, aa));
        int crests = LL > 3.5 ? 2 : 1;
        for (int i = 0; i < crests; i++)
        {
            float cx = crests == 1 ? mid : LL * (i == 0 ? 0.3 : 0.7);
            float2 cq = float2(x - cx, y - 0.63);
            c = lerp(c, ink, SrLine(length(cq) - 0.145, 0.022, aa));
            int idx = (int)floor(NlHash1(serial + i * 3.1) * 4.0);
            idx = idx == 0 ? 0 : idx == 1 ? 14 : idx == 2 ? 2 : 9;
            c = lerp(c, ink, TyKanji(idx, float2(-cq.x, cq.y) / 0.2 + 0.5, log2(max(fw * 256.0 / 0.2, 1.0))));
        }
    }
    else if (d == 1)
    {
        // calligraphy wall: aged cream plaster, big brush kanji, a red seal
        c = TyHex(233, 222, 196) * (half)(1.0 - 0.1 * SrFbm(float2(x * 1.4, y * 2.0) + serial));
        int n = (int)max(1.0, floor(LL / 1.5));
        float stp = LL / n;
        int w = (int)floor(h1 * 10.0);
        float lod = log2(max(fw * 256.0 / 0.62, 1.0));
        for (int i = 0; i < 6; i++)
        {
            if (i >= n) break;
            float gx = (i + 0.5) * stp;
            int idx = kTyWords[w * 2 + (i & 1)];
            if (i >= 2) idx = kTyWords[(int)fmod(w + i, 10.0) * 2 + (i & 1)];
            float2 q = float2(-(x - gx), y - 0.47) / 0.62 + 0.5;
            c = lerp(c, TyHex(20, 16, 18), TyBrush(idx, q, lod, serial + i));
        }
        float sx = n * stp - 0.22;
        float2 sq = float2(x - sx, y - 0.25);
        if (LL < 1.5) sq = float2(x - 0.82, y - 0.24);
        half seal = SrFill(SrBox(sq, float2(0.075, 0.075)), aa);
        c = lerp(c, TyHex(200, 36, 30), seal);
        c = lerp(c, TyHex(248, 236, 226), TyKanji(0, float2(-sq.x, sq.y) / 0.12 + 0.5, log2(max(fw * 256.0 / 0.12, 1.0))) * seal);
    }
    else if (d == 2)
    {
        // machiya: koshi lattice with warm light behind, a noren, a red chochin
        skirtKind = 1;
        half glow = (half)(0.75 + 0.25 * sin(t * 1.7 + x * 0.9 + serial));
        float slat = frac(x / 0.13);
        bool wood = slat < 0.6 || y < 0.17 || y > 0.76;
        c = wood ? TyHex(84, 54, 36) * (half)lerp(0.8, 1.1, smoothstep(0.0, 0.6, slat)) : TyHex(250, 176, 88);
        if (!wood) e += TyHex(255, 150, 60) * 0.3h * glow;
        c = lerp(c, TyHex(44, 28, 20), SrFill(abs(y - 0.17) - 0.02, aa));
        c = lerp(c, TyHex(44, 28, 20), SrFill(abs(y - 0.76) - 0.02, aa));
        // noren: three indigo panels with a white crest
        float nx = x - mid;
        if (abs(nx) < 0.5 && y > 0.4 && y < 0.78)
        {
            float pf = frac((nx + 0.5) / 0.3333);
            if (pf > 0.04 && pf < 0.96)
            {
                c = TyHex(30, 42, 92) * (half)lerp(0.85, 1.05, (y - 0.4) / 0.38);
                e = 0;
            }
            float2 kq = float2(nx, y - 0.57);
            c = lerp(c, TyHex(240, 236, 226), SrLine(length(kq) - 0.1, 0.018, aa));
            c = lerp(c, TyHex(240, 236, 226), TyKanji(h2 > 0.5 ? 12 : 14, float2(-kq.x, kq.y) / 0.15 + 0.5, log2(max(fw * 256.0 / 0.15, 1.0))));
        }
        // chochin near one end
        float lx = h3 > 0.5 ? 0.42 : LL - 0.42;
        if (LL > 1.5)
        {
            float2 lq = float2(x - lx, y - 0.5);
            float body = SrEllipse(lq, float2(0.13, 0.17));
            half lb = SrFill(body, aa);
            c = lerp(c, TyHex(226, 48, 34), lb);
            c = lerp(c, TyHex(150, 24, 20), SrLine(frac(y * 14.0) / 14.0 - 0.035, 0.005, aa) * lb);
            e += TyHex(255, 70, 30) * lb * 0.45h * glow;
            c = lerp(c, ink, SrFill(SrBox(lq - float2(0.0, 0.17), float2(0.07, 0.022)), aa));
            c = lerp(c, ink, SrFill(SrBox(lq + float2(0.0, 0.17), float2(0.07, 0.022)), aa));
            c = lerp(c, ink, SrLine(lq.x, 0.008, aa) * step(0.19, lq.y));
        }
    }
    else if (d == 3)
    {
        // shoji: posts, glowing paper, kumiko grid, a cat's shadow now and then
        skirtKind = 1;
        float bays = max(1.0, round(LL / 1.25));
        float bw = LL / bays;
        float bi = floor(x / bw);
        float bx = x - bi * bw;
        bool lit = NlHash1(serial * 3.3 + bi) > 0.25;
        half glow = (half)(0.8 + 0.2 * sin(t * 1.3 + bi * 2.1 + serial));
        if (y < 0.3) c = TyHex(92, 62, 40) * (half)(0.9 + 0.12 * SrNoise2(float2(x * 8.0, y * 30.0)));
        else
        {
            c = lit ? TyHex(250, 226, 170) : TyHex(214, 206, 188);
            if (lit) e += TyHex(255, 170, 70) * 0.28h * glow;
            float gx = abs(frac(bx / 0.2) - 0.5) * 0.2, gy = abs(frac((y - 0.3) / 0.16) - 0.5) * 0.16;
            half grid = max(SrLine(gx, 0.012, aa), SrLine(gy, 0.012, aa));
            c = lerp(c, TyHex(70, 46, 30), grid);
            e *= 1.0h - grid;
            // a cat's shadow on one lit panel
            if (lit && NlHash1(serial + bi * 7.0) > 0.78)
            {
                float2 cq = float2(bx - bw * 0.5, y - 0.42);
                float cat = SrEllipse(cq, float2(0.11, 0.08));
                cat = min(cat, length(cq - float2(0.06, 0.12)) - 0.055);
                cat = min(cat, SrSeg(cq, float2(0.035, 0.16), float2(0.04, 0.2)) - 0.012);
                cat = min(cat, SrSeg(cq, float2(0.085, 0.16), float2(0.09, 0.2)) - 0.012);
                cat = min(cat, SrSeg(cq, float2(-0.1, -0.02), float2(-0.17, 0.08)) - 0.014);
                half cs = SrFill(cat, aa * 2.0) * 0.7h;
                c = lerp(c, TyHex(120, 70, 40), cs);
                e *= 1.0h - cs;
            }
        }
        c = lerp(c, TyHex(46, 30, 22), SrFill(abs(y - 0.3) - 0.018, aa));
        float post = min(bx, bw - bx);
        c = lerp(c, TyHex(46, 30, 22), SrFill(post - 0.045, aa));
        e *= 1.0h - SrFill(post - 0.045, aa);
    }
    else if (d == 4)
    {
        // ishigaki: fitted castle stones, moss, a white coping band
        float id;
        float j = TyStones(float2(x, y * 1.15) / 0.27 + serial * 2.3, id);
        c = lerp(TyHex(118, 124, 134), TyHex(170, 174, 182), (half)id);
        c *= (half)(0.9 + 0.15 * SrNoise2(float2(x, y) * 9.0 + id * 10.0));
        c = lerp(c, TyHex(36, 38, 44), SrFill(j * 0.27 - 0.016, aa));
        half moss = (half)smoothstep(0.62, 0.8, SrNoise2(float2(x * 3.0, y * 4.0) + serial) + y * 0.25);
        c = lerp(c, TyHex(70, 96, 66), moss * 0.8h);
        if (y > 0.66) c = TyHex(236, 232, 222);
        c = lerp(c, ink, SrFill(abs(y - 0.66) - 0.014, aa));
    }
    else if (d == 5)
    {
        // yakisugi: charred cedar boards, a hanging kanban sign
        skirtKind = 1;
        float bx = frac(x / 0.24);
        float id;
        float j = TyStones(float2(x * 9.0, y * 4.0) + serial, id);
        c = TyHex(30, 30, 36) * (half)lerp(0.85, 1.15, smoothstep(0.0, 0.5, bx) * (1.0 - smoothstep(0.5, 1.0, bx)));
        c = lerp(c, TyHex(70, 72, 84), SrFill(j - 0.05, aa * 9.0) * 0.6h);
        c = lerp(c, TyHex(12, 12, 16), SrLine(min(bx, 1.0 - bx) * 0.24, 0.008, aa));
        if (LL > 1.5 || h2 > 0.5)
        {
            float kx = LL > 1.5 ? (h3 > 0.5 ? LL * 0.34 : LL * 0.66) : 0.5;
            float2 kq = float2(x - kx, y - 0.46);
            float board = SrBox(kq, float2(0.3, 0.2));
            c = lerp(c, TyHex(214, 192, 146), SrFill(board, aa));
            c = lerp(c, TyHex(96, 66, 40), SrLine(board, 0.02, aa));
            int idx = kTyWords[(int)floor(h1 * 10.0) * 2];
            int idx2 = kTyWords[(int)floor(h1 * 10.0) * 2 + 1];
            float lod = log2(max(fw * 256.0 / 0.3, 1.0));
            c = lerp(c, ink, TyKanji(idx, float2(-(kq.x - 0.13), kq.y) / 0.3 + 0.5, lod) * SrFill(board, aa));
            c = lerp(c, ink, TyKanji(idx2, float2(-(kq.x + 0.13), kq.y) / 0.3 + 0.5, lod) * SrFill(board, aa));
            c = lerp(c, TyHex(170, 150, 110), SrLine(SrSeg(kq, float2(-0.22, 0.2), float2(-0.16, 0.36)), 0.012, aa));
            c = lerp(c, TyHex(170, 150, 110), SrLine(SrSeg(kq, float2(0.22, 0.2), float2(0.16, 0.36)), 0.012, aa));
        }
    }
    else if (d == 6)
    {
        // wave mural: an indigo wave along the leg with seigaiha rings and a white curl
        c = TyHex(232, 226, 210) * (half)(1.0 - 0.06 * SrNoise2(float2(x * 3.0, y * 3.0) + serial));
        float crest = 0.44 + 0.1 * sin(x * 2.3 + h1 * 6.28) + 0.04 * sin(x * 5.7 + h2 * 6.28);
        half below = SrFill(y - crest, aa);
        half wv = FnSeigaiha(float2(x, y) * 3.2, 2.0, 0.035 * 3.2, aa * 3.2);
        half3 sea = lerp(TyHex(26, 54, 108), TyHex(92, 140, 196), wv);
        c = lerp(c, sea, below);
        c = lerp(c, TyHex(250, 250, 246), SrLine(y - crest, 0.026, aa));
        c = lerp(c, TyHex(26, 54, 108), SrLine(y - crest - 0.045, 0.012, aa));
        // foam dots above the crest
        float2 fq = float2(frac(x / 0.17) - 0.5, y - crest - 0.08) * float2(0.17, 1.0);
        c = lerp(c, TyHex(70, 110, 170), SrFill(length(fq) - 0.018, aa) * step(0.5, NlHash(float2(floor(x / 0.17), serial))));
        // a great curl at the middle
        float2 cq = float2(x - mid, y - 0.56);
        float sp = FnSpiral(cq, 0.2, 0.065, h3 * 6.28);
        half inS = length(cq) < 0.2 ? 1.0h : 0.0h;
        c = lerp(c, TyHex(26, 54, 108), SrFill(length(cq) - 0.21, aa));
        c = lerp(c, TyHex(250, 250, 246), SrLine(sp, 0.018, aa) * inS);
    }
    else if (d == 7)
    {
        // shrine wall: vermilion lacquer, renji windows with warm light, a shimenawa with shide
        eaveKind = 1;
        c = TyHex(196, 52, 38) * (half)(0.92 + 0.1 * SrNoise2(float2(x * 2.0, y * 6.0) + serial));
        float wins = max(1.0, round(LL / 1.4));
        float ww = LL / wins;
        float wx = x - (floor(x / ww) + 0.5) * ww;
        float2 wq = float2(wx, y - 0.42);
        float win = SrBox(wq, float2(0.2, 0.15));
        half inWin = SrFill(win, aa);
        half bars = SrLine((frac(wx / 0.075) - 0.5) * 0.075, 0.014, aa);
        c = lerp(c, lerp(TyHex(250, 190, 110), TyHex(240, 232, 214), bars), inWin);
        e += TyHex(255, 150, 70) * inWin * (1.0h - bars) * 0.3h;
        c = lerp(c, TyHex(30, 20, 20), SrLine(win, 0.02, aa));
        c = lerp(c, TyHex(232, 186, 80), SrFill(length(abs(wq) - float2(0.2, 0.15)) - 0.025, aa));
        // shimenawa: a twisted straw rope, white zigzag papers hanging from it
        float ry = y - 0.72;
        half rope = SrFill(abs(ry) - 0.035, aa);
        half twist = (half)step(0.5, frac((x + ry * 1.2) / 0.09));
        c = lerp(c, lerp(TyHex(214, 192, 128), TyHex(170, 146, 86), twist), rope);
        float si = floor(x / 0.62 + 0.5);
        float sx = x - si * 0.62;
        if (abs(sx) < 0.06 && ry < -0.03 && ry > -0.26)
        {
            float zz = -ry;
            float zx = (abs(frac(zz / 0.08) - 0.5) * 4.0 - 1.0) * 0.02;
            c = lerp(c, TyHex(250, 250, 248), SrFill(abs(sx - zx) - 0.022, aa));
        }
        if (y < 0.2) c = TyHex(28, 22, 22);
    }
    else if (d == 8)
    {
        // moon mural: indigo night, a full moon over layered peaks, two cranes
        c = lerp(TyHex(24, 30, 58), TyHex(54, 66, 104), (half)saturate((y - 0.15) / 0.65));
        float mx = LL > 1.5 ? LL * (0.3 + 0.4 * h2) : 0.5;
        float2 mq = float2(x - mx, y - 0.58);
        c = lerp(c, TyHex(120, 130, 160), (half)(exp(-max(length(mq) - 0.17, 0.0) * 9.0) * 0.55));
        c = lerp(c, TyHex(244, 236, 214), SrFill(length(mq) - 0.17, aa));
        float r1 = 0.2 + 0.26 * pow(1.0 - abs(frac(x * 0.55 + h1) - 0.5) * 2.0, 1.6);
        float r2 = 0.14 + 0.18 * pow(1.0 - abs(frac(x * 0.9 + h3 + 0.3) - 0.5) * 2.0, 1.4);
        c = lerp(c, TyHex(70, 82, 112), SrFill(y - r1, aa));
        c = lerp(c, TyHex(30, 36, 56), SrFill(y - r2, aa));
        for (int i = 0; i < 2; i++)
        {
            float2 bq = float2(x - mx - 0.42 - i * 0.2, y - 0.66 + i * 0.08);
            float wing = min(SrSeg(bq, float2(-0.06, 0.03), float2(0.0, 0.0)), SrSeg(bq, float2(0.0, 0.0), float2(0.06, 0.03)));
            c = lerp(c, TyHex(240, 240, 236), SrLine(wing, 0.012, aa));
        }
        float2 sq = float2(frac(x / 0.31) - 0.5, frac(y / 0.27) - 0.5);
        c = lerp(c, TyHex(220, 224, 240), SrFill(length(sq * float2(0.31, 0.27)) - 0.008, aa) * step(0.8, NlHash(floor(float2(x / 0.31, y / 0.27)) + serial)) * step(r1 + 0.05, y));
    }
    else
    {
        // takegaki: bamboo poles, nodes, black bindings
        eaveKind = 2;
        float pi = floor(x / 0.105);
        float pf = frac(x / 0.105);
        half round_ = (half)(1.0 - pow(abs(pf - 0.5) * 2.0, 2.0));
        c = lerp(TyHex(120, 110, 50), TyHex(206, 190, 104), round_);
        float nodeY = 0.28 + 0.3 * NlHash(float2(pi, serial));
        c = lerp(c, TyHex(96, 84, 36), SrLine(y - nodeY, 0.012, aa));
        c = lerp(c, TyHex(96, 84, 36), SrLine(y - nodeY - 0.3, 0.012, aa));
        c = lerp(c, TyHex(40, 34, 18), SrLine(min(pf, 1.0 - pf) * 0.105, 0.007, aa));
        for (int i = 0; i < 2; i++)
        {
            float by = i == 0 ? 0.3 : 0.64;
            half bar = SrFill(abs(y - by) - 0.028, aa);
            c = lerp(c, TyHex(110, 88, 40), bar);
            float2 kq = float2((frac(x / 0.42) - 0.5) * 0.42, y - by);
            float knot = min(SrSeg(kq, float2(-0.03, -0.04), float2(0.03, 0.04)), SrSeg(kq, float2(-0.03, 0.04), float2(0.03, -0.04)));
            c = lerp(c, ink, SrLine(knot, 0.01, aa));
        }
        if (y > 0.82) c = lerp(TyHex(120, 110, 50), TyHex(206, 190, 104), (half)(1.0 - pow(abs(y - 0.88) / 0.06, 2.0)));
    }
}

// ---------------------------------------------------------------- a vertical leg: one hometown piece over the whole column

// a = 0..1 left to right as seen, hb = height above the leg's foot (FnColumnFrame). Three pieces, picked per leg:
// 0 a kakejiku (hanging scroll: silk mount, moon, a brush word, ink mountains at its foot), 1 a vermilion shrine pillar
// with a black-lacquer foot, gold bands and a name plaque, 2 an indigo festival nobori (moon crest, white writing, waves).
half3 TyColumn(int kind, float a, float hb, float L, float serial, float h1, float h2, float t, float aa, float fw, inout half3 e)
{
    half3 ink = TyHex(18, 14, 20), cream = TyHex(236, 226, 200), gold = TyHex(226, 182, 92);
    float s = saturate(hb / L);
    float lod = log2(max(fw * 256.0 / 0.52, 1.0));
    int w = (int)floor(h1 * 10.0);
    int g0 = kTyWords[w * 2], g1 = kTyWords[w * 2 + 1];
    half3 c;
    if (kind == 0)
    {
        // silk mount round a paper panel, wooden rollers at both ends
        half3 silk = h2 < 0.33 ? TyHex(70, 84, 62) : h2 < 0.66 ? TyHex(44, 54, 88) : TyHex(104, 40, 44);
        bool paper = abs(a - 0.5) < 0.33 && hb > 0.9 && hb < L - 1.2;
        c = silk * (half)(0.9 + 0.1 * sin(a * 40.0));
        if (paper)
        {
            c = cream * (half)(1.0 - 0.08 * SrFbm(float2(a * 3.0, hb * 0.8) + serial));
            // ink mountains along the foot of the scroll, a pale far range behind
            float ridge = 0.9 + L * 0.26 + L * 0.12 * (SrFbm(float2(a * 2.2 + serial, 0.0)) - 0.5) + 0.35 * sin(a * 7.0 + h2 * 6.0);
            float far = ridge + 0.6 + L * 0.08 + 0.45 * sin(a * 5.0 + h1 * 9.0);
            // a band of mist between the ranges
            c = lerp(c, TyHex(246, 242, 232), (half)(0.5 * smoothstep(1.2, 0.0, abs(hb - (ridge + 0.35)))));
            c = lerp(c, TyHex(170, 168, 160), SrFill(hb - far, aa) * 0.8h);
            c = lerp(c, lerp(TyHex(70, 70, 72), TyHex(120, 118, 114), (half)saturate((ridge - hb) / max(L * 0.2, 0.5))), SrFill(hb - ridge, aa));
            // the moon near the top, the word under it
            float my = L - 2.0;
            c = lerp(c, TyHex(214, 204, 176), SrFill(length(float2(a - 0.5, hb - my)) - 0.2, aa));
            c = lerp(c, ink, SrLine(length(float2(a - 0.5, hb - my)) - 0.2, 0.01, aa));
            if (L > 4.0)
            {
                c = lerp(c, ink, TyBrush(g0, float2(a - 0.5, hb - (my - 0.75)) / 0.5 + 0.5, lod, serial));
                c = lerp(c, ink, TyBrush(g1, float2(a - 0.5, hb - (my - 1.3)) / 0.5 + 0.5, lod, serial + 1.0));
                c = lerp(c, TyHex(200, 36, 30), SrFill(SrBox(float2(a - 0.62, hb - (my - 1.75)), float2(0.055, 0.055)), aa));
            }
            c = lerp(c, ink, SrLine(abs(a - 0.5) - 0.33, 0.008, aa));
        }
        // the rollers
        half roll = SrFill(hb - 0.28, aa) + SrFill((L - hb) - 0.3, aa);
        c = lerp(c, TyHex(52, 34, 24) * (half)lerp(0.8, 1.15, sin(a * 3.14159)), saturate(roll));
    }
    else if (kind == 1)
    {
        // vermilion lacquer, a black foot, gold bands near the head, a framed name plaque
        c = TyHex(198, 58, 36);
        c = lerp(c, TyHex(30, 26, 28), SrFill(hb - min(1.1, L * 0.2), aa));
        float bandY = L - 0.7;
        c = lerp(c, TyHex(30, 26, 28), SrFill(abs(hb - bandY) - 0.2, aa));
        c = lerp(c, gold, SrFill(abs(abs(hb - bandY) - 0.2) - 0.035, aa));
        if (L > 3.5)
        {
            float py = L * 0.58, ph = min(1.1, L * 0.18);
            float2 pq = float2(a - 0.5, hb - py);
            half plank = SrFill(SrBox(pq, float2(0.27, ph)), aa);
            c = lerp(c, TyHex(30, 26, 28), SrFill(SrBox(pq, float2(0.31, ph + 0.05)), aa));
            c = lerp(c, TyHex(42, 36, 32), plank);
            c = lerp(c, gold, TyKanji(g0, float2(pq.x, pq.y - ph * 0.45) / 0.46 + 0.5, lod) * plank);
            c = lerp(c, gold, TyKanji(g1, float2(pq.x, pq.y + ph * 0.45) / 0.46 + 0.5, lod) * plank);
        }
        e += TyHex(255, 120, 60) * 0.04h * (half)(0.6 + 0.4 * sin(t * 1.3 + serial));
    }
    else
    {
        // indigo nobori: white waves at the foot, a moon crest, white writing
        c = TyHex(34, 46, 92) * (half)(0.92 + 0.08 * SrNoise2(float2(a * 6.0, hb * 1.5) + serial));
        float wv = min(2.2, L * 0.3);
        if (hb < wv) c = lerp(c, TyHex(214, 222, 232), FnSeigaiha(float2(a * 2.0, hb * 2.0), 3.0, 0.025, aa * 2.0) * 0.85h);
        c = lerp(c, TyHex(214, 222, 232), SrLine(hb - wv, 0.03, aa));
        float my = L - 1.0;
        float2 mq = float2(a - 0.5, hb - my);
        c = lerp(c, TyHex(236, 230, 210), SrFill(length(mq) - 0.3, aa));
        c = lerp(c, TyHex(34, 46, 92), TyKanji(0, mq / 0.4 + 0.5, lod));
        if (L > 3.5)
        {
            c = lerp(c, TyHex(240, 236, 226), TyBrush(g0, float2(a - 0.5, hb - (my - 0.85)) / 0.52 + 0.5, lod, serial));
            c = lerp(c, TyHex(240, 236, 226), TyBrush(g1, float2(a - 0.5, hb - (my - 1.45)) / 0.52 + 0.5, lod, serial + 1.0));
        }
        // the pole cap
        c = lerp(c, TyHex(52, 34, 24), SrFill((L - hb) - 0.2, aa));
    }
    // depth: rounded into the vertical edges, a moonlit lip on the left, shade gathering toward the foot, ink outline
    float ed = min(a, 1.0 - a);
    c *= (half)lerp(0.68, 1.04, smoothstep(0.0, 0.32, ed));
    c = lerp(c, lerp(c, TyHex(236, 240, 250), 0.5h), SrFill(abs(a - 0.065) - 0.016, aa) * 0.75h);
    c *= (half)lerp(0.5, 1.0, smoothstep(0.0, min(3.5, L * 0.45), hb));
    c = lerp(c, ink, SrFill(a - 0.03, aa));
    c = lerp(c, ink, SrFill(0.97 - a, aa));
    c = lerp(c, ink, SrFill(hb - 0.04, aa));
    c = lerp(c, ink, SrFill((L - hb) - 0.04, aa));
    return c;
}

// ---------------------------------------------------------------- the leg

half3 TyLegColor(float3 posOS, float3 nOS, float3 nWS, float3 wp, half3 col, half3 lLeft, half3 lRight, half3 tint, float4 leg)
{
    half tintMax = max(max(tint.r, tint.g), max(tint.b, 1e-3h));
    float fw = length(fwidth(wp));
    float aa = max(fw * 0.75, 1e-4);
    float t = _NlBackdrop.y;

    float3 origin = float3(unity_ObjectToWorld._m03, unity_ObjectToWorld._m13, unity_ObjectToWorld._m23);
    float3 legW = normalize(float3(unity_ObjectToWorld._m02, unity_ObjectToWorld._m12, unity_ObjectToWorld._m22));
    bool hasLeg = leg.w > 0.5;
    float L = hasLeg ? max(leg.y, 1.0) : 6.0;
    float u = hasLeg ? leg.x + posOS.z : frac((dot(origin, legW) + posOS.z) / 6.0) * 6.0;
    float3 lateral = origin - legW * dot(origin, legW);
    float serial = hasLeg ? floor(leg.z + 0.5) : floor(frac(dot(round(lateral * 2.0), float3(0.173, 0.311, 0.071))) * 977.0);
    float h1 = NlHash1(serial * 1.31 + 7.0), h2 = NlHash1(serial * 2.17 + 3.0), h3 = NlHash1(serial * 0.73 + 11.0), h4 = NlHash1(serial * 3.71 + 1.0);

    float3 an = abs(nOS);
    bool cap = an.z > 0.5;
    float3 upOS = normalize(mul((float3x3)unity_WorldToObject, float3(0, 1, 0)));
    bool lvl = abs(upOS.z) < 0.5;
    float3 latOS = lvl ? normalize(cross(upOS, float3(0, 0, 1))) : float3(1, 0, 0);
    float v = dot(posOS, upOS) + 0.5;
    float lat = dot(posOS, latOS) + 0.5;
    float endD = hasLeg && lvl ? min(u, L - u) : 1.0;

    half lumMax = max(max(PixLum(lLeft), PixLum(lRight)) * tintMax, 1e-3h);
    half k = saturate(PixLum(col) / lumMax);
    half shadeMul = lerp(0.62h, 1.0h, k) * tintMax;

    half3 ink = TyHex(16, 14, 20);
    half3 c, e = 0;
    if (nWS.y > 0.6)
    {
        // ------------------------------------------------ top: the path - pale, calm, a white lip and an ink rim
        float edge = (lvl && !cap) ? min(lat, 1.0 - lat) : 0.5 - max(abs(posOS.x), abs(posOS.y));
        edge = min(edge, endD);
        float2 p = (lvl && !cap) ? float2(u, lat) : posOS.xy + 0.5;
        int top = (int)floor(h3 * 4.0);
        half3 base;
        if (top == 0)
        {
            // ishidatami: pale cut stones
            float id;
            float j = TyStones(float2(p.x * 2.4, p.y * 3.0) + serial * 1.7, id);
            base = lerp(TyHex(196, 188, 168), TyHex(236, 230, 214), (half)id);
            base = lerp(base, TyHex(92, 86, 76), SrFill(j / 2.7 - 0.03, aa));
        }
        else if (top == 1)
        {
            // engawa: hinoki planks across the leg
            float pf = frac(p.x / 0.26);
            float pi = floor(p.x / 0.26);
            base = lerp(TyHex(214, 186, 140), TyHex(232, 208, 164), (half)NlHash(float2(pi, serial)));
            base *= (half)(0.94 + 0.1 * SrNoise2(float2(pi * 7.0, p.y * 14.0)));
            base = lerp(base, TyHex(104, 78, 50), SrLine(min(pf, 1.0 - pf) * 0.26, 0.022, aa));
            base = lerp(base, TyHex(110, 84, 56), SrFill(length(float2((pf - 0.5) * 0.26, abs(p.y - 0.5) - 0.32)) - 0.016, aa));
        }
        else if (top == 2)
        {
            // raked gravel along the leg, a stepping stone now and then
            base = TyHex(228, 222, 206);
            float rk = abs(frac(p.y / 0.17 + 0.04 * sin(p.x * 1.3 + serial)) - 0.5) * 0.17;
            base = lerp(base, TyHex(184, 176, 156), SrLine(rk, 0.026, aa));
            float si = floor(p.x / 1.7 + 0.5);
            float2 sq = float2(p.x - si * 1.7, p.y - 0.5);
            float st = SrEllipse(sq, float2(0.2, 0.16));
            if (NlHash(float2(si, serial)) > 0.35)
            {
                base = lerp(base, TyHex(150, 150, 150), SrFill(st, aa));
                base = lerp(base, TyHex(176, 176, 172), SrFill(st + 0.04, aa));
            }
        }
        else
        {
            // tatami: woven straw with indigo heri borders along both edges
            base = TyHex(206, 198, 140) * (half)(0.95 + 0.08 * step(0.5, frac(p.x / 0.09)));
            float mat = frac(p.x / 1.8);
            base = lerp(base, TyHex(150, 140, 90), SrLine(min(mat, 1.0 - mat) * 1.8, 0.01, aa));
            half heri = SrFill(abs(edge - 0.15) - 0.05, aa) * (half)step(0.07, edge);
            base = lerp(base, TyHex(44, 52, 86), heri);
            base = lerp(base, TyHex(220, 214, 190), SrFill(length(float2((frac(p.x / 0.16) - 0.5) * 0.16, edge - 0.15)) - 0.014, aa) * heri);
        }
        // a few fallen maple leaves (amber, never danger red)
        float li = floor(p.x / 0.9);
        float lh = NlHash(float2(li, serial + 5.0));
        if (lh > 0.6)
        {
            float2 lq = float2(p.x - (li + 0.5) * 0.9 - (lh - 0.8) * 0.5, p.y - 0.3 - lh * 0.4);
            float leaf = FnSakura(SrRot(lq, lh * 9.0), 0.07, 0.0);
            base = lerp(base, lh > 0.8 ? TyHex(232, 132, 40) : TyHex(214, 90, 40), SrFill(leaf, aa) * 0.9h);
        }
        c = base * (half)lerp(0.9, 1.06, smoothstep(0.0, 0.35, edge));
        c = lerp(c, TyHex(255, 248, 230), SrFill(edge - 0.075, aa));
        c = lerp(c, ink, SrFill(edge - 0.035, aa));
        c *= tintMax;
    }
    else if (nWS.y < -0.6)
    {
        c = TyHex(26, 24, 30) * tintMax;
    }
    else if (!lvl)
    {
        // ------------------------------------------------ a vertical leg: one piece over the whole column, never per cube
        float a, hb;
        FnColumnFrame(posOS, nWS, legW, u, L, a, hb);
        c = TyColumn((int)fmod(serial, 3.0), a, hb, L, serial, h1, h2, t, aa, fw, e);
        c *= shadeMul;
        e *= lerp(0.8h, 1.0h, k) * tintMax;
    }
    else
    {
        // ------------------------------------------------ sides: one street front along the whole leg
        float x = cap ? lat : u;
        float y = v;
        bool sideA = cap ? true : dot(nOS, latOS) > 0.0;
        float LL = !cap ? L : 1.0;
        int dA = (int)fmod(serial * 3.0 + floor(serial / 10.0), 10.0);
        int d = sideA ? dA : (int)fmod(dA + 3.0 + floor(h4 * 5.0), 10.0);
        int eaveKind, skirtKind;
        c = 0;
        TyWall(d, x, y, LL, serial, h1, h2, h3, aa, fw, t, c, e, eaveKind, skirtKind);

        // the eave: kawara tiles (or copper on the shrine), round tile ends along its lip; a shadow under it
        const float eave = 0.84;
        if (eaveKind < 2)
        {
            if (y > eave)
            {
                half3 roof = eaveKind == 1 ? TyHex(70, 130, 116) : TyHex(62, 68, 84);
                float tx = frac(x / 0.2);
                c = roof * (half)lerp(0.78, 1.12, sin(tx * 3.14159));
                c = lerp(c, TyHex(184, 196, 216), SrFill(abs(y - 0.935) - 0.012, aa) * 0.8h);
                float2 cq = float2((tx - 0.5) * 0.2, y - (eave + 0.028));
                c = lerp(c, roof * 1.35h, SrFill(length(cq) - 0.042, aa));
                c = lerp(c, ink, SrLine(length(cq) - 0.042, 0.008, aa));
                e = 0;
            }
            else if (y > eave - 0.06)
            {
                half sh = (half)smoothstep(eave - 0.06, eave, y);
                c *= lerp(1.0h, 0.42h, sh);
                e *= 1.0h - sh;
            }
            c = lerp(c, ink, SrLine(y - eave, 0.01, aa));
        }
        // the skirting
        if (y < 0.12)
        {
            if (skirtKind == 0)
            {
                float bi = floor(x / 0.36 + (y < 0.08 ? 0.5 : 0.0));
                c = lerp(TyHex(112, 114, 120), TyHex(146, 148, 152), (half)NlHash(float2(bi, serial)));
                c = lerp(c, TyHex(50, 50, 56), SrLine((frac(x / 0.36 + (y < 0.08 ? 0.5 : 0.0)) - 0.5) * 0.36 - 0.18, 0.008, aa));
            }
            else c = TyHex(52, 34, 24);
            e = 0;
            c = lerp(c, ink, SrLine(y - 0.12, 0.008, aa));
        }
        // posts at both ends of the leg
        if (lvl && !cap)
        {
            half post = SrFill(endD - 0.075, aa);
            c = lerp(c, TyHex(48, 32, 24), post);
            e *= 1.0h - post;
        }
        // ink outline round the side + the depth gradient
        c = lerp(c, ink, SrFill(0.955 - y, aa));
        c = lerp(c, ink, SrFill(y - 0.035, aa));
        if (lvl && !cap) c = lerp(c, ink, SrFill(endD - 0.035, aa));
        c *= lerp(0.5h, 1.0h, (half)smoothstep(0.0, 0.8, y));
        c *= shadeMul;
        e *= lerp(0.8h, 1.0h, k) * tintMax;
    }
    return c + e;
}

// ---------------------------------------------------------------- the obstacle: a stack of red paper lanterns (red = danger)

half3 TyObstacle(int block, float3 d, float3 n)
{
    float t = _NlBackdrop.y;
    bool top = n.y > 0.7, bottom = n.y < -0.7;
    float3 right = normalize(cross(abs(n.y) > 0.7 ? float3(0, 0, 1) : n, float3(0, 1, 0)));
    float2 uv = top || bottom ? d.xz + 0.5 : float2(dot(d, right), d.y) + 0.5;
    float2 q = uv - 0.5;
    float aa = max(fwidth(uv.x) + fwidth(uv.y), 1e-4);
    half pulse = (half)(0.5 + 0.5 * sin(t * 3.2));
    half3 red = TyHex(222, 34, 28), ink = TyHex(18, 12, 12), gold = TyHex(238, 192, 84);
    if (block == 0) return TyHex(255, 60, 36) * 1.6h;
    if (top || bottom)
    {
        float r = length(q);
        half3 c = TyHex(34, 22, 22);
        c = lerp(c, gold, SrLine(r - 0.32, 0.03, aa));
        c = lerp(c, red, SrFill(r - 0.17, aa));
        return c * (top ? 1.0h : 0.4h) + red * SrFill(r - 0.17, aa) * (0.3h + 0.3h * pulse);
    }
    float ay = abs(q.y);
    half3 c = red * (half)lerp(0.72, 1.1, 1.0 - q.y * q.y * 2.4);
    c = lerp(c, red * 0.55h, SrLine(frac(uv.y * 9.0) / 9.0 - 0.0555, 0.006, aa));
    float lod = log2(max(aa * 256.0 / 0.56, 1.0));
    half kj = TyKanji(15, float2(-q.x, q.y) / 0.56 + 0.5, lod);
    c = lerp(c, TyHex(255, 246, 232), kj);
    half capB = SrFill(0.38 - ay, aa);
    c = lerp(c, ink, capB);
    c = lerp(c, gold, SrLine(ay - 0.38, 0.016, aa));
    half3 glow = TyHex(255, 80, 36) * (1.0h - kj) * (1.0h - capB) * (0.3h + 0.3h * pulse);
    return c * (bottom ? 0.4h : 0.88h) + glow;
}

#endif
