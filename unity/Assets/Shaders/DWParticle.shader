// Soft round particle sprites (camera-facing quads expanded in the vertex shader). The CPU writes 4 vertices per particle carrying the
// particle centre (position), colour + alpha (color), the quad corner in [-1,1] (uv0) and the diameter in metres (uv1.x).
// Material blend: additive glow (_SrcBlend = SrcAlpha, _DstBlend = One) or normal alpha (SrcAlpha, OneMinusSrcAlpha). Also used for glow sprites
// (lamps, stars) by the theme code.
Shader "Driftwood/Particle"
{
    Properties
    {
        [Enum(UnityEngine.Rendering.BlendMode)] _SrcBlend ("Src blend", Float) = 5
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend ("Dst blend", Float) = 10
        _Fog ("Fog (0/1)", Float) = 0
        _Intensity ("Colour intensity", Float) = 1
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+1" "IgnoreProjector"="True" }
        Pass
        {
            Name "Particle"
            Tags { "LightMode"="UniversalForward" }
            Blend [_SrcBlend] [_DstBlend]
            ZWrite Off
            ZTest LEqual
            Cull Off

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "DWCommon.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _SrcBlend, _DstBlend;
                float _Fog;
                float _Intensity;
            CBUFFER_END

            struct Attributes { float3 positionOS : POSITION; float4 color : COLOR; float2 corner : TEXCOORD0; float2 size : TEXCOORD1; };
            struct Varyings { float4 positionCS : SV_POSITION; float4 color : COLOR; float2 corner : TEXCOORD0; float depth : TEXCOORD1; };

            Varyings vert(Attributes i)
            {
                Varyings o;
                float3 wp = TransformObjectToWorld(i.positionOS);
                float3 vs = mul(UNITY_MATRIX_V, float4(wp, 1.0)).xyz;
                vs.xy += i.corner * (i.size.x * 0.5);
                o.positionCS = mul(UNITY_MATRIX_P, float4(vs, 1.0));
                o.color = i.color;
                o.corner = i.corner;
                o.depth = -vs.z;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float d = length(i.corner);
                if (d > 1.0) discard;
                float a = i.color.a * smoothstep(1.0, 0.35, d);
                float3 c = i.color.rgb * _Intensity;
                if (_Fog > 0.5) c = DW_ApplyFog(c, i.depth);
                return half4(c, a);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
