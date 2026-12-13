// Heroes: the shading every hero shader shares - the totem's (DepthCues37/TotemPlayer): one flat tone per facing relative
// to the camera (faces pointing up brightest, the lit camera side, the shade side, the bottom darkest), so a hero reads as a
// solid in the same light as the rail under an orthographic camera. _DCPlayer.x picks which camera side is lit.
#ifndef HERO_SHADING_INCLUDED
#define HERO_SHADING_INCLUDED

float4 _DCFace2;     // w = runner rim strength
float4 _DCRunnerP;   // xyz point on the ridden face, w contact strength
float4 _DCRunnerN;   // xyz ridden face normal
float4 _DCContact;   // rgb contact colour (linear)
float4 _DCPlayer;    // x = +1 the camera's right side is the lit one, -1 the left
#include "Assets/Characters/Heroes/Shaders/ShadeUp.hlsl"

half HeroTone(float3 n, half topShade, half litShade, half shadeShade, half bottomShade, half sharp, half soft)
{
    float3 upAxis = ShadeUp();   // world up; the ridden face's normal on a curve level
    float side = ShadeSideOf(n, upAxis) * (_DCPlayer.x < 0 ? -1.0 : 1.0);
    half sideTone = lerp(shadeShade, litShade, smoothstep(-soft, soft, side));
    float ny = dot(n, upAxis);
    half up = pow(saturate(ny), sharp);
    half down = pow(saturate(-ny), sharp);
    return lerp(lerp(sideTone, topShade, up), bottomShade, down);
}

// The edges standing on the rail take the contact colour, like the totem.
half3 HeroContact(half3 col, float3 n, float3 positionWS)
{
    half contactOn = _DCRunnerP.w * _DCFace2.w;
    if (contactOn > 0.002)
    {
        float h = dot(positionWS - _DCRunnerP.xyz, _DCRunnerN.xyz);
        half standing = 1.0h - smoothstep(0.3h, 0.6h, abs(dot(n, _DCRunnerN.xyz)));
        half low = 1.0h - smoothstep(0.05, 0.2, h);
        col = lerp(col, _DCContact.rgb, saturate(standing * low * contactOn));
    }
    return col;
}
#endif
