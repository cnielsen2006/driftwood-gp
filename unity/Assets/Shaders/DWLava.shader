// Molten lava (port of lavaMaterial in src/track/kit.js): scrolling crust over a hot glow, darker crusted banks (ribbon uv.x), optional world-space
// pattern (crater lake). Unlit, fogged, double sided. Colours are the web's linear-valued uniforms (see DWKit.hlsl).
Shader "Driftwood/Lava"
{
    Properties
    {
        _Hot ("Hot", Vector) = (1,0.745,0.162,1)
        _Mid ("Mid", Vector) = (1,0.102,0.007,1)
        _Crust ("Crust", Vector) = (0.023,0.0037,0.0024,1)
        _Scale ("Noise scale", Float) = 3
        _Flow ("Flow speed (uv.y / s)", Float) = 0.35
        _Glow ("Glow", Float) = 1
        _World ("World-space pattern (0/1)", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry+1" }
        Pass
        {
            Name "Lava"
            Tags { "LightMode"="UniversalForward" }
            Cull Off
            ZWrite On
            Offset -1, -1

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "DWKit.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Hot, _Mid, _Crust;
                float _Scale, _Flow, _Glow, _World;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float3 world : TEXCOORD1; float depth : TEXCOORD2; };

            Varyings vert(Attributes i)
            {
                Varyings o;
                float3 wp = TransformObjectToWorld(i.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(wp);
                o.uv = i.uv; o.world = wp; o.depth = DW_ViewDepth(wp);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float t = _DW_WaterTime;
                float2 p = (_World > 0.5 ? i.world.xz * 0.06 : i.uv) * _Scale;
                p.y -= t * _Flow;
                float n = DWK_fbm2(p + 1.6 * DWK_fbm2(p * 0.8 + float2(0.0, t * 0.08)));
                float crack = smoothstep(0.50, 0.66, n);
                float3 col = lerp(_Hot.rgb, _Mid.rgb, smoothstep(0.15, 0.5, n));
                col = lerp(col, _Crust.rgb, crack * 0.88);
                float edge = smoothstep(0.0, 0.18, i.uv.x) * smoothstep(1.0, 0.82, i.uv.x);   // darker crusted banks
                col = lerp(_Crust.rgb * 1.6, col, _World > 0.5 ? 1.0 : lerp(0.35, 1.0, edge));
                col *= _Glow * (0.92 + 0.08 * sin(t * 2.0 + n * 9.0));
                return half4(DWK_Out(col, i.depth, 1.0), 1.0);
            }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On
            ColorMask R
            Cull Off
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex DepthVert
            #pragma fragment DepthFrag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; };
            Varyings DepthVert(Attributes i) { Varyings o; o.positionCS = TransformObjectToHClip(i.positionOS.xyz); return o; }
            half DepthFrag(Varyings i) : SV_Target { return 0; }
            ENDHLSL
        }
    }
    FallBack Off
}
