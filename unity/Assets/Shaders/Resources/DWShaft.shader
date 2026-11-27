// God-rays (port of shaftMaterial in src/track/themes/jungle_deco.js): additive crossed quads with a shimmering light-shaft profile.
// uv.x across, uv.y 0 at the foot -> 1 at the top. No fog (fades with distance by itself).
Shader "Driftwood/Shaft"
{
    Properties { _Bias ("Background display value", Float) = 0.3 }
    SubShader
    {
        Tags { "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+3" "IgnoreProjector"="True" }
        Pass
        {
            Name "Shaft"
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
            struct Attributes { float3 pos : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float depth : TEXCOORD1; };
            Varyings vert(Attributes i)
            {
                Varyings o; float3 wp = TransformObjectToWorld(i.pos);
                o.positionCS = TransformWorldToHClip(wp); o.uv = i.uv; o.depth = DW_ViewDepth(wp); return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                float t = _DW_WaterTime;
                float across = smoothstep(0.0, 0.5, i.uv.x) * smoothstep(1.0, 0.5, i.uv.x);
                float along = smoothstep(0.0, 0.22, i.uv.y) * (1.0 - smoothstep(0.55, 1.0, i.uv.y) * 0.65);
                float shimmer = 0.75 + 0.25 * DW_VN(float2(i.uv.x * 5.0 + t * 0.3, i.uv.y * 3.0 - t * 0.5));
                float nearF = smoothstep(2.0, 14.0, i.depth), farF = 1.0 - smoothstep(110.0, 260.0, i.depth);
                float a = across * across * along * shimmer * nearF * farF * 0.2;
                return half4(DW_OutAdd(float3(1.0, 0.93, 0.66) * a, _Bias), 1.0);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
