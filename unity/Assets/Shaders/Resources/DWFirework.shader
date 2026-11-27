// Analytic GPU fireworks (port of fireworks() in src/track/glow.js): every spark is a billboard whose position follows a closed-form
// drag + gravity trajectory from its burst origin; bursts replay every `period` seconds. Additive, no depth writes, no fog.
// Vertex data: position = burst origin, normal = spark direction, uv0 = (corner x, corner y, size, 0), uv1 = (t0, period, life, speed),
// uv2 = (r, g, b, trail offset) (linear colour).
Shader "Driftwood/Firework"
{
    Properties { _Bias ("Background display value", Float) = 0.08 }
    SubShader
    {
        Tags { "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+2" "IgnoreProjector"="True" }
        Pass
        {
            Name "Firework"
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
                float _Bias;
            CBUFFER_END
            struct Attributes { float3 origin : POSITION; float3 dir : NORMAL; float4 a : TEXCOORD0; float4 tm : TEXCOORD1; float4 col : TEXCOORD2; };
            struct Varyings { float4 positionCS : SV_POSITION; float4 col : TEXCOORD0; float2 corner : TEXCOORD1; };

            Varyings vert(Attributes i)
            {
                Varyings o;
                float age = DW_Mod(_DW_WaterTime - i.tm.x, i.tm.y) - i.col.w;
                float life = i.tm.z;
                const float k = 2.6;
                float travel = (1.0 - exp(-k * max(age, 0.0))) / k * i.tm.w;
                float3 p = i.origin + i.dir * travel;
                p.y -= 9.0 * max(age, 0.0) * max(age, 0.0) * 0.5;
                float u = clamp(age / life, 0.0, 1.0);
                float alive = step(0.0, age) * step(age, life);
                float flash = 1.0 + 2.2 * exp(-age * 7.0);
                float fade = pow(1.0 - u, 1.6) * (0.6 + 0.4 * sin(age * 38.0 + i.a.z * 50.0 + 3.0 * u * 6.0));
                float4 clip = TransformWorldToHClip(TransformObjectToWorld(p));
                float depth = max(clip.w, 1.0);
                float px = DW_PxScale();
                float s = alive > 0.5 ? clamp(i.a.z * DW_ProjScale() / depth * (0.55 + 0.45 * (1.0 - u)) * (1.0 + 0.5 * flash), 2.0 * px, 48.0 * px) : 0.0;
                clip.xy += i.a.xy * (s / _ScreenParams.xy) * clip.w;
                o.positionCS = clip;
                o.col = float4(i.col.rgb * flash * (1.0 - i.col.w * 4.0) * 2.4, fade * alive);
                o.corner = i.a.xy;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float d = length(i.corner);
                if (d > 1.0 || i.col.a <= 0.001) discard;
                float a = pow(max(1.0 - d, 0.0), 1.8) + smoothstep(0.3, 0.0, d);
                return half4(DW_OutAdd(i.col.rgb * a * i.col.a, _Bias), 1.0);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
