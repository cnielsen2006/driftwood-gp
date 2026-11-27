#ifndef DW_FX_INCLUDED
#define DW_FX_INCLUDED
// Shared helpers of the set-piece effect shaders (glow sprites, fireworks, waterfall, god-rays, ripples, fireflies, beams). These are ports of the
// three.js ShaderMaterials in src/track/glow.js, kit.js, jungle_deco.js and night_deco.js. Those web shaders write colours RAW (no colour-space
// conversion), so a colour value v is displayed as v; DW_Out converts to the linear value that the sRGB framebuffer shows as v.
#include "Assets/Shaders/DWCommon.hlsl"

CBUFFER_START(DWFxTime)
    float _DW_WaterTime;      // global clock advanced by SceneEnvironment.Update (the `t` the web updaters receive)
CBUFFER_END

float3 DW_Out(float3 displayColor) { return pow(max(displayColor, 0.0), 2.2); }
// ADDITIVE effects: the web adds colours in display (sRGB-encoded) space, the framebuffer here adds in linear space, which is far dimmer over a
// dark background. Emit the linear amount that raises a typical background of display value `bias` by `c`: srgb2lin(bias + c) - srgb2lin(bias).
float3 DW_OutAdd(float3 c, float bias) { return pow(max(c + bias, 0.0), 2.2) - pow(max(bias, 0.0), 2.2); }

float DW_H21(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
float DW_VN(float2 p)
{
    float2 i = floor(p), f = frac(p); f = f * f * (3.0 - 2.0 * f);
    return lerp(lerp(DW_H21(i), DW_H21(i + float2(1, 0)), f.x), lerp(DW_H21(i + float2(0, 1)), DW_H21(i + float2(1, 1)), f.x), f.y);
}
float DW_Fbm2(float2 p) { return 0.55 * DW_VN(p) + 0.28 * DW_VN(p * 2.03 + 7.1) + 0.17 * DW_VN(p * 4.1 + 3.7); }
float DW_Mod(float x, float y) { return x - y * floor(x / y); }
float3 DW_Mod3(float3 x, float3 y) { return x - y * floor(x / y); }

// pixel scale: the web values are in pixels of a ~720 px high canvas
float DW_PxScale() { return _ScreenParams.y / 720.0; }
// projected size (pixels) of 1 metre at view depth 1
float DW_ProjScale() { return _ScreenParams.y * 0.5 * abs(UNITY_MATRIX_P._m11); }

#endif
