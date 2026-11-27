#ifndef DW_COMMON_INCLUDED
#define DW_COMMON_INCLUDED

// Shared helpers for the hand-written Driftwood GP URP shaders.
//  - Lighting is evaluated by the shader itself from the globals below (set every frame by SceneEnvironment.cs), so the look matches the
//    web (three.js r18x MeshLambertMaterial + HemisphereLight + one DirectionalLight, no tone mapping): albedo * (sun*N.L*shadow + hemi) / PI.
//  - Shadows come from URP's main light shadow map (MainLightRealtimeShadow).
//  - Fog is three.js linear fog: smoothstep(near, far, view depth).
//  - Vertex colours are authored LINEAR (Mesher converts sRGB hex -> linear), exactly like three's Color.set(hex).
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

CBUFFER_START(DWGlobals)
    float4 _DW_SunDir;       // xyz = unit vector TOWARD the sun (world space)
    float4 _DW_SunColor;     // rgb = sun colour * intensity / PI (linear)
    float4 _DW_HemiSky;      // rgb = hemisphere sky colour * intensity / PI (linear)
    float4 _DW_HemiGround;   // rgb = hemisphere ground colour * intensity / PI (linear)
    float4 _DW_FogColor;     // rgb linear
    float4 _DW_FogParams;    // x = near, y = far (metres of view depth); x >= y disables fog
    float4 _DW_PtPos;        // optional point light (night theme follow-light): xyz = world position, w = cutoff distance
    float4 _DW_PtColor;      // rgb = colour * intensity / PI (linear); zero = off
CBUFFER_END

float DW_FogFactor(float viewDepth)
{
    return smoothstep(_DW_FogParams.x, _DW_FogParams.y, viewDepth);
}

float3 DW_ApplyFog(float3 col, float viewDepth)
{
    return lerp(col, _DW_FogColor.rgb, DW_FogFactor(viewDepth));
}

float3 DW_Hemi(float3 n)
{
    return lerp(_DW_HemiGround.rgb, _DW_HemiSky.rgb, 0.5 + 0.5 * n.y);
}

// three.js PointLight with decay 2 and a cutoff distance, Lambert term (add to the hemisphere / sun sum, multiply by albedo)
float3 DW_PointLight(float3 positionWS, float3 n)
{
    float3 d = _DW_PtPos.xyz - positionWS;
    float d2 = dot(d, d), dist = sqrt(d2);
    float k = saturate(1.0 - pow(dist / max(_DW_PtPos.w, 0.001), 4.0));
    return _DW_PtColor.rgb * (k * k / max(d2, 0.01) * saturate(dot(n, d / max(dist, 1e-4))));
}

// view-space depth (positive in front of the camera), from a world position
float DW_ViewDepth(float3 positionWS)
{
    return -mul(UNITY_MATRIX_V, float4(positionWS, 1.0)).z;
}

#endif
