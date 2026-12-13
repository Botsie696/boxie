// "Up" for the runner's flat camera-relative shading (2026-12-12). The game lights a character's faces by where they point
// (TotemPlayer, HeroTone, SoulTone, the capes): faces pointing up brightest, the camera's lit side, the shade side, the bottom
// darkest. On a CURVE level the runner rides any face of a twisting beam - on its side, upside down under it - so there "up"
// is the face it stands on: CurveGame sets _RunnerUp (xyz = that face's normal, w = 1) while a curve level runs and clears it
// when it ends. Every other scene leaves it zero = world up: exactly the shading as before (the camera never rolls, so its
// right vector is already level and the side axis below is unchanged).
#ifndef SHADE_UP_INCLUDED
#define SHADE_UP_INCLUDED

float4 _RunnerUp;

float3 ShadeUp() { return _RunnerUp.w > 0.5 ? normalize(_RunnerUp.xyz) : float3(0, 1, 0); }

// The axis the lit / shade sides are read along: the camera's right made square to `up` (the camera's up when the runner
// stands on a face that points straight at the screen's side).
float3 ShadeSide(float3 up)
{
    float3 r = normalize(UNITY_MATRIX_V[0].xyz);
    float3 s = r - up * dot(r, up);
    float l = length(s);
    if (l < 0.25)
    {
        float3 u = normalize(UNITY_MATRIX_V[1].xyz);
        s = u - up * dot(u, up);
        l = length(s);
    }
    return s / max(l, 1e-4);
}

// Signed side (-1 shade .. +1 lit, before the _DCPlayer flip) and the up / down shares of normal n for that up.
float ShadeSideOf(float3 n, float3 up)
{
    float3 flat = n - up * dot(n, up);
    return dot(flat, ShadeSide(up)) / max(length(flat), 1e-4);
}
#endif
