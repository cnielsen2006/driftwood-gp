// Lighthouse beam (port of the inline ShaderMaterial in src/track/themes/night_deco.js): additive open cone, brightest where the surface faces
// the viewer, fading along its length. uv.y 0 at the lamp -> 1 at the far end. No fog.
Shader "Driftwood/Beam"
{
    Properties { _Bias ("Background display value", Float) = 0.14 }
    SubShader
    {
        Tags { "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+3" "IgnoreProjector"="True" }
        Pass
        {
            Name "Beam"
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
            struct Attributes { float3 pos : POSITION; float3 nrm : NORMAL; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float3 n : TEXCOORD1; float3 v : TEXCOORD2; };
            Varyings vert(Attributes i)
            {
                Varyings o; float3 wp = TransformObjectToWorld(i.pos);
                o.positionCS = TransformWorldToHClip(wp); o.uv = i.uv;
                o.n = TransformObjectToWorldNormal(i.nrm); o.v = _WorldSpaceCameraPos - wp; return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                float f = pow(abs(dot(normalize(i.n), normalize(i.v))), 1.6);
                float a = f * pow(max(1.0 - i.uv.y, 0.0), 1.3) * smoothstep(0.0, 0.04, i.uv.y);
                return half4(DW_OutAdd(float3(1.0, 0.95, 0.72) * a * 0.16, _Bias), 1.0);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
