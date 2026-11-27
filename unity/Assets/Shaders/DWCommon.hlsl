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
    float4 _DW_Gfx;          // x = surface detail amount (0 = flat colours), y = gloss / sky-reflection amount, z = 1 when the large-scale detail tap is on (desktop), w = sun in-scatter in the fog
CBUFFER_END

// Tileable detail texture made by ProcTextures.Detail(): R = fine grain, G = broad mottling, BA = slope (d/du, d/dv) of a bump field; all centred on 0.5.
TEXTURE2D(_DW_DetailTex); SAMPLER(sampler_DW_DetailTex);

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

// Fog with a warm glow toward the sun (in-scatter): viewDir = unit vector from the camera to the surface.
float3 DW_ApplyFogSun(float3 col, float viewDepth, float3 viewDir)
{
    float s = saturate(dot(viewDir, _DW_SunDir.xyz));
    float3 fc = _DW_FogColor.rgb + _DW_SunColor.rgb * (s * s * s * s * _DW_Gfx.w);
    return lerp(col, fc, DW_FogFactor(viewDepth));
}

// What a glossy surface reflects: the hemisphere gradient plus a broad sun lobe (there are no reflection probes in this game).
float3 DW_SkyEnv(float3 R)
{
    float3 c = lerp(_DW_HemiGround.rgb, _DW_HemiSky.rgb, saturate(R.y * 0.5 + 0.5)) * 3.14159;
    float s = saturate(dot(R, _DW_SunDir.xyz)); s *= s; s *= s; s *= s;
    return c + _DW_SunColor.rgb * (s * s * 1.6);
}

// Procedural surface detail without UVs: the texture is projected along the dominant axis of the normal (one tap, plus one large-scale tap on desktop).
// Modulates the albedo (grain + mottling) and tilts the normal (fine bumps). amount 0 leaves both untouched.
void DW_Detail(float3 p, float amount, inout float3 albedo, inout float3 n)
{
    float3 an = abs(n); float3 dpx = ddx(p), dpy = ddy(p);
    float2 uv, gx, gy; float3 ax, ay;
    if (an.y >= an.x && an.y >= an.z) { uv = p.xz; gx = dpx.xz; gy = dpy.xz; ax = float3(1, 0, 0); ay = float3(0, 0, 1); }
    else if (an.x >= an.z) { uv = p.zy; gx = dpx.zy; gy = dpy.zy; ax = float3(0, 0, 1); ay = float3(0, 1, 0); }
    else { uv = p.xy; gx = dpx.xy; gy = dpy.xy; ax = float3(1, 0, 0); ay = float3(0, 1, 0); }
    const float S = 0.29;
    float4 t = SAMPLE_TEXTURE2D_GRAD(_DW_DetailTex, sampler_DW_DetailTex, uv * S, gx * S, gy * S);
    float m = (t.r - 0.5) * 0.26;
    if (_DW_Gfx.z > 0.5)
    {
        const float S2 = 0.037;
        m += (SAMPLE_TEXTURE2D_GRAD(_DW_DetailTex, sampler_DW_DetailTex, uv * S2 + 0.37, gx * S2, gy * S2).g - 0.5) * 0.22;
    }
    albedo *= 1.0 + m * amount;
    n = normalize(n + (ax * (t.b - 0.5) + ay * (t.a - 0.5)) * (0.9 * amount));
}

// view-space depth (positive in front of the camera), from a world position
float DW_ViewDepth(float3 positionWS)
{
    return -mul(UNITY_MATRIX_V, float4(positionWS, 1.0)).z;
}

#endif
