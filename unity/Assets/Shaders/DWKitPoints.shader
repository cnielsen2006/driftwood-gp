// GPU point clouds of the Tempest Cup themes (ports of ambientParticles / the crater bombs in volcano.js / glowPoints in src/track/glow.js).
// Every particle is a camera-facing quad (4 vertices) expanded in the vertex shader from per-vertex data; nothing is updated on the CPU except the
// camera position (_Center). The web draws gl_PointSize sprites in PIXELS (clamped); the quad is sized so it covers the same pixel diameter.
//   _Mode 0  ambient volume: embers / ash / snow / sparkle. A box of particles wrapping around the camera; uv1 = seed (4 random numbers)
//   _Mode 1  eruption bombs: ballistic glowing blobs from a crater centre (_Center); uv1 = seed
//   _Mode 2  glow sprites: soft additive halos at fixed world positions (lava, crater); position = object space, color.rgb = colour, uv1 = (size m, phase)
//   _Mode 3  flat points: constant pixel size uv1.x, colour = vertex colour (linear), alpha _Alpha (the ice theme's star dome)
// uv0 = quad corner [-1,1]. See DWKit.hlsl for the colour-space handling.
Shader "Driftwood/KitPoints"
{
    Properties
    {
        [Enum(UnityEngine.Rendering.BlendMode)] _SrcBlend ("Src blend", Float) = 5
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend ("Dst blend", Float) = 1
        [Enum(UnityEngine.Rendering.CompareFunction)] _ZTest ("ZTest", Float) = 4
        _Mode ("Mode", Float) = 0
        _Center ("Centre (camera / crater)", Vector) = (0,0,0,0)
        _Box ("Box", Vector) = (80,40,80,0)
        _Vel ("Velocity", Vector) = (0,-2,0,0)
        _Sway ("Sway", Float) = 0.6
        _Size ("Size m", Float) = 0.2
        _ColA ("A", Vector) = (1,1,1,1)
        _ColB ("B", Vector) = (1,1,1,1)
        _Alpha ("Alpha", Float) = 0.8
        _Near ("Fade near", Float) = 2.5
        _Twinkle ("Twinkle", Float) = 0.12
        _FogNear ("Glow fade near", Float) = 40
        _FogFar ("Glow fade far", Float) = 420
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+4" "IgnoreProjector"="True" }
        Pass
        {
            Name "Points"
            Tags { "LightMode"="UniversalForward" }
            Blend [_SrcBlend] [_DstBlend]
            ZWrite Off
            ZTest [_ZTest]
            Cull Off

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "DWKit.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _SrcBlend, _DstBlend, _ZTest;
                float _Mode;
                float4 _Center, _Box, _Vel, _ColA, _ColB;
                float _Sway, _Size, _Alpha, _Near, _Twinkle, _FogNear, _FogFar;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float4 color : COLOR; float2 corner : TEXCOORD0; float4 seed : TEXCOORD1; };
            struct Varyings { float4 positionCS : SV_POSITION; float4 color : COLOR; float2 corner : TEXCOORD0; float extra : TEXCOORD1; };

            float DWK_mod(float x, float y) { return x - y * floor(x / y); }
            float3 DWK_mod3(float3 x, float3 y) { return x - y * floor(x / y); }

            Varyings vert(Attributes i)
            {
                Varyings o;
                float t = _DW_WaterTime;
                float scale = DWK_Scale();
                float3 p; float px; float4 col; float extra = 1.0; float pxMin = 1.0, pxMax = 64.0;
                float4 seed = i.seed;
                if (_Mode < 0.5)
                {
                    float3 q = seed.xyz * _Box.xyz + _Vel.xyz * t * (0.7 + 0.6 * seed.w);
                    q.x += sin(t * (0.6 + seed.w) + seed.y * 20.0) * _Sway; q.z += cos(t * (0.5 + seed.x) + seed.z * 20.0) * _Sway;
                    float3 rel = DWK_mod3(q - _Center.xyz + 0.5 * _Box.xyz, _Box.xyz) - 0.5 * _Box.xyz;
                    p = _Center.xyz + rel;
                    float depth = -mul(UNITY_MATRIX_V, float4(p, 1.0)).z;
                    float edge = 1.0 - smoothstep(0.65, 1.0, max(max(abs(rel.x) / (0.5 * _Box.x), abs(rel.y) / (0.5 * _Box.y)), abs(rel.z) / (0.5 * _Box.z)));
                    extra = edge * smoothstep(0.3, _Near, depth);
                    px = _Size * (0.6 + 0.8 * seed.w) * scale / max(depth, 0.1);
                    col = float4(lerp(_ColA.rgb, _ColB.rgb, seed.x), 1.0);
                }
                else if (_Mode < 1.5)
                {
                    float T = 11.0;
                    float age = DWK_mod(t + 3.0, T) - seed.y * 1.2;
                    float life = 6.5;
                    float ang = seed.x * 6.2831; float hs = 9.0 + seed.w * 30.0; float vy = 50.0 + seed.z * 38.0;
                    p = _Center.xyz + float3(cos(ang) * hs * age, vy * age - 4.5 * age * age, sin(ang) * hs * age);
                    float u = saturate(age / life);
                    float alive = step(0.0, age) * step(age, life);
                    float depth = -mul(UNITY_MATRIX_V, float4(p, 1.0)).z;
                    px = alive > 0.5 ? (6.0 + seed.w * 7.0) * scale / max(depth, 1.0) : 0.0;
                    pxMin = 2.0; pxMax = 60.0;
                    col = float4(0, 0, 0, alive * (1.0 - smoothstep(0.55, 1.0, u)));
                    extra = 1.0 - u;
                }
                else if (_Mode < 2.5)
                {
                    p = TransformObjectToWorld(i.positionOS.xyz);           // glow sprites live in world space (the mesh transform is identity)
                    float phase = seed.y;
                    float depth = -mul(UNITY_MATRIX_V, float4(p, 1.0)).z;
                    float tw = 1.0 + _Twinkle * sin(t * (2.0 + phase * 3.0) + phase * 40.0);
                    px = seed.x * scale / max(depth, 0.1) * tw;
                    pxMin = 1.5; pxMax = 110.0;
                    col = float4(i.color.rgb * tw, 1.0 - smoothstep(_FogNear, _FogFar, max(depth, 0.1)));
                }
                else
                {
                    p = TransformObjectToWorld(i.positionOS.xyz);           // flat points (star dome): constant pixel size = seed.x, colour = vertex colour (linear)
                    px = seed.x; pxMin = 1.0; pxMax = 64.0;
                    col = float4(i.color.rgb, 1.0);
                }
                float4 vs = mul(UNITY_MATRIX_V, float4(p, 1.0));
                float depthV = max(-vs.z, 0.05);
                float pxc = px > 0.0 ? clamp(px, pxMin, pxMax) : 0.0;
                float worldSize = pxc * depthV / max(scale, 1e-3);      // pixel diameter -> metres at this depth
                vs.xy += i.corner * (worldSize * 0.5);
                o.positionCS = mul(UNITY_MATRIX_P, float4(vs.xyz, 1.0));
                o.color = col; o.corner = i.corner; o.extra = extra;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float d = length(i.corner);
                if (_Mode > 2.5) return half4(i.color.rgb, _Alpha);
                if (d > 1.0) discard;
                float3 raw; float a;
                if (_Mode < 0.5)
                {
                    raw = i.color.rgb; a = _Alpha * i.extra * smoothstep(1.0, 0.3, d);
                    return half4(DWK_SrgbToLinear(saturate(raw)), a);
                }
                else if (_Mode < 1.5)
                {
                    if (i.color.a < 0.01) discard;
                    float3 c = lerp(float3(0.9, 0.18, 0.04), float3(1.0, 0.78, 0.25), i.extra * i.extra);
                    raw = c * (pow(max(1.0 - d, 0.0), 1.3) + 0.5) * i.color.a;
                    return half4(DWK_SrgbToLinear(saturate(raw)), 1.0);
                }
                else
                {
                    float halo = pow(max(1.0 - d, 0.0), 2.2);
                    float core = smoothstep(0.32, 0.0, d);
                    raw = i.color.rgb * (halo * 0.85 + core * 0.9) * i.color.a;
                    return half4(DWK_SrgbToLinear(saturate(raw)), 1.0);
                }
            }
            ENDHLSL
        }
    }
    FallBack Off
}
