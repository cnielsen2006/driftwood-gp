// Aurora curtain (port of auroraMaterial in src/track/kit.js): additive vertical ribbon with drifting bands. uv.y = height 0..1, uv.x = along.
// No fog, double sided, no depth write. Colours are the web's linear-valued uniforms (see DWKit.hlsl).
Shader "Driftwood/Aurora"
{
    Properties
    {
        _ColA ("A", Vector) = (0.04,1,0.35,1)
        _ColB ("B", Vector) = (0.04,0.58,1,1)
        _ColC ("C", Vector) = (0.44,0.1,1,1)
        _Seed ("Seed", Float) = 0
        _Int ("Intensity", Float) = 0.9
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" }
        Pass
        {
            Name "Aurora"
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha One
            ZWrite Off
            ZTest LEqual
            Cull Off

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "DWKit.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _ColA, _ColB, _ColC;
                float _Seed, _Int;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };

            Varyings vert(Attributes i)
            {
                Varyings o;
                o.positionCS = TransformWorldToHClip(TransformObjectToWorld(i.positionOS.xyz));
                o.uv = i.uv;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float t = _DW_WaterTime;
                float x = i.uv.x * 9.0 + _Seed * 13.0;
                float rays = 0.55 + 0.45 * DWK_vn(float2(x * 1.7 + t * 0.25, t * 0.12 + _Seed));
                float sway = DWK_vn(float2(x * 0.6 - t * 0.18, _Seed * 3.0));
                float y = i.uv.y;
                float bottom = smoothstep(0.0, 0.12, y);
                float top = pow(max(1.0 - y, 0.0), 1.6);
                float a = bottom * top * rays * (0.6 + 0.8 * sway) * smoothstep(0.0, 0.12, i.uv.x) * smoothstep(1.0, 0.88, i.uv.x);
                float3 col = lerp(_ColA.rgb, _ColB.rgb, smoothstep(0.1, 0.7, y));
                col = lerp(col, _ColC.rgb, smoothstep(0.65, 1.0, y) * 0.8);
                // web: gl_FragColor = vec4(col * a * uInt, 1.0) with additive blending (src alpha = 1)
                return half4(DWK_SrgbToLinear(saturate(col * a * _Int)), 1.0);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
