// Shallow-water sheet laid over a road section (port of rippleMaterial in src/track/kit.js): animated ripples + sparkle, alpha blended,
// double sided, depth-offset towards the camera. Unlit, fogged. Colours are the web's linear-valued uniforms (see DWKit.hlsl).
Shader "Driftwood/Ripple"
{
    Properties
    {
        _Color ("Colour", Vector) = (0.17,0.87,0.79,1)
        _Deep ("Deep colour", Vector) = (0.01,0.38,0.58,1)
        _Alpha ("Alpha", Float) = 0.5
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+2" }
        Pass
        {
            Name "Ripple"
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Off
            Offset -2, -2

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "DWKit.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Color, _Deep;
                float _Alpha;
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
                // the web pattern runs in web x; Unity's world x is mirrored (the ripples are noise, so only the sign of x matters for the look)
                float2 p = float2(-i.world.x, i.world.z);
                float w = sin(p.x * 1.7 + t * 1.6) + sin(p.y * 1.3 - t * 1.2) + sin((p.x + p.y) * 2.3 + t * 2.1);
                float n = DWK_fbm2(p * 0.45 + float2(t * 0.12, -t * 0.09));
                float3 col = lerp(_Deep.rgb, _Color.rgb, 0.45 + 0.4 * n);
                float sp = smoothstep(0.94, 1.0, sin(p.x * 3.1 + t * 2.3) * sin(p.y * 2.7 - t * 1.9));
                col += float3(1.0, 1.0, 1.0) * sp * 0.5 + float3(0.9, 1.0, 1.0) * smoothstep(1.6, 2.7, w) * 0.22;
                float edge = smoothstep(0.0, 0.1, i.uv.x) * smoothstep(1.0, 0.9, i.uv.x);
                float a = _Alpha * (0.55 + 0.45 * edge) + sp * 0.2;
                return half4(DWK_Out(col, i.depth, 1.0), saturate(a));
            }
            ENDHLSL
        }
    }
    FallBack Off
}
