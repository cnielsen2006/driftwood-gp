// Camera-following ambient particle volume (port of ambientParticles in src/track/kit.js): fireflies / pollen. A box of seeded points that wraps
// around the camera; positions are computed on the GPU from the clock. uv0 = seed (4 randoms per particle), uv1 = quad corner.
Shader "Driftwood/Ambient"
{
    Properties
    {
        _Center ("Camera", Vector) = (0,0,0,0)
        _Box ("Box", Vector) = (80,16,80,0)
        _Vel ("Velocity", Vector) = (0,0,0,0)
        _Sway ("Sway", Float) = 1
        _Size ("Size (m)", Float) = 0.25
        _ColA ("Colour A (raw)", Vector) = (1,1,1,1)
        _ColB ("Colour B (raw)", Vector) = (1,1,1,1)
        _Alpha ("Alpha", Float) = 0.8
        _NearFade ("Near fade", Float) = 2.5
        _Bias ("Background display value", Float) = 0.3
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+4" "IgnoreProjector"="True" }
        Pass
        {
            Name "Ambient"
            Tags { "LightMode"="UniversalForward" }
            Blend One One
            ZWrite Off
            ZTest LEqual
            Cull Off
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "DWFx.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Center, _Box, _Vel, _ColA, _ColB; float _Sway, _Size, _Alpha, _NearFade, _Bias;
            CBUFFER_END
            struct Attributes { float3 pos : POSITION; float4 seed : TEXCOORD0; float2 corner : TEXCOORD1; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 col : TEXCOORD0; float fade : TEXCOORD1; float2 corner : TEXCOORD2; };
            Varyings vert(Attributes i)
            {
                Varyings o;
                float t = _DW_WaterTime; float4 sd = i.seed;
                float3 q = sd.xyz * _Box.xyz + _Vel.xyz * t * (0.7 + 0.6 * sd.w);
                q.x += sin(t * (0.6 + sd.w) + sd.y * 20.0) * _Sway; q.z += cos(t * (0.5 + sd.x) + sd.z * 20.0) * _Sway;
                float3 rel = DW_Mod3(q - _Center.xyz + 0.5 * _Box.xyz, _Box.xyz) - 0.5 * _Box.xyz;
                float3 p = _Center.xyz + rel;
                float4 clip = TransformWorldToHClip(p);
                float depth = max(clip.w, 0.1);
                float edge = 1.0 - smoothstep(0.65, 1.0, max(max(abs(rel.x) / (0.5 * _Box.x), abs(rel.y) / (0.5 * _Box.y)), abs(rel.z) / (0.5 * _Box.z)));
                o.fade = edge * smoothstep(0.3, _NearFade, clip.w);
                float px = DW_PxScale();
                float s = clamp(_Size * (0.6 + 0.8 * sd.w) * DW_ProjScale() / depth, 1.0 * px, 64.0 * px);
                clip.xy += i.corner * (s / _ScreenParams.xy) * clip.w;
                o.positionCS = clip; o.corner = i.corner;
                o.col = lerp(_ColA.rgb, _ColB.rgb, sd.x);
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                float d = length(i.corner);
                if (d > 1.0) discard;
                return half4(DW_OutAdd(i.col * (_Alpha * i.fade * smoothstep(1.0, 0.3, d)), _Bias), 1.0);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
