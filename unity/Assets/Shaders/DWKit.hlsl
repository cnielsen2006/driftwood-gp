#ifndef DW_KIT_INCLUDED
#define DW_KIT_INCLUDED

// Shared helpers for the "kit" shaders (lava, ripples, aurora, GPU particles; ports of the ShaderMaterials in src/track/kit.js).
//
// COLOUR SPACE: the web ShaderMaterials do NOT include three's colorspace_fragment, so their linear-valued uniform colours are written to the
// framebuffer raw (displayed darker / more saturated than the same hex would look on a lit material), and fog is mixed in display space.
// To look identical in Unity's linear framebuffer these shaders do the same maths on the same (linear-valued) colours and finish with
// DWK_Out(): raw display colour -> fog (in display space, fog colour converted to sRGB) -> SRGBToLinear.
#include "DWCommon.hlsl"

float _DW_WaterTime;      // global clock, advanced by SceneEnvironment.Update (the web's per-material uTime)

float DWK_h21(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
float DWK_vn(float2 p)
{
    float2 i = floor(p), f = frac(p); f = f * f * (3.0 - 2.0 * f);
    return lerp(lerp(DWK_h21(i), DWK_h21(i + float2(1.0, 0.0)), f.x), lerp(DWK_h21(i + float2(0.0, 1.0)), DWK_h21(i + float2(1.0, 1.0)), f.x), f.y);
}
float DWK_fbm2(float2 p) { return 0.55 * DWK_vn(p) + 0.28 * DWK_vn(p * 2.03 + 7.1) + 0.17 * DWK_vn(p * 4.1 + 3.7); }

// exact sRGB transfer functions (own copies: URP's Color.hlsl is not guaranteed to be included by Core.hlsl)
float3 DWK_SrgbToLinear(float3 c) { return lerp(pow(max((c + 0.055) / 1.055, 0.0), 2.4), c / 12.92, step(c, 0.04045)); }
float3 DWK_LinearToSrgb(float3 c) { return lerp(1.055 * pow(max(c, 0.0), 1.0 / 2.4) - 0.055, c * 12.92, step(c, 0.0031308)); }
float3 DWK_FogSrgb() { return DWK_LinearToSrgb(_DW_FogColor.rgb); }

// raw (display-space) colour -> optional fog by view depth -> linear colour for the framebuffer
float3 DWK_Out(float3 raw, float viewDepth, float fogOn)
{
    if (fogOn > 0.5) raw = lerp(raw, DWK_FogSrgb(), DW_FogFactor(viewDepth));
    return DWK_SrgbToLinear(saturate(raw));
}

// pixels-per-metre-at-1m scale: viewport height * 0.5 * P[1][1] (three's uScale)
float DWK_Scale() { return _ScreenParams.y * 0.5 * abs(UNITY_MATRIX_P._m11); }

#endif
