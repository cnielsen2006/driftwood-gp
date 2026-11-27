// Gradient sky + sun disc (port of SKY_FS in src/track/scenery.js). Used as RenderSettings.skybox so URP draws it behind everything.
// Colours / sun are material properties set from the theme (SceneEnvironment). Sun direction is in UNITY world space (x already mirrored).
Shader "Driftwood/Sky"
{
    Properties
    {
        _Top ("Top", Vector) = (0.17,0.51,0.88,1)
        _Mid ("Mid", Vector) = (0.38,0.71,0.94,1)
        _Horizon ("Horizon", Vector) = (0.76,0.91,0.97,1)
        _Bottom ("Bottom", Vector) = (0.89,0.95,0.94,1)
        _SunDir ("Sun direction", Vector) = (0.5,0.62,0.42,0)
        _SunColor ("Sun colour", Vector) = (1,0.94,0.75,1)
        _SunSize ("Sun size (cos)", Float) = 0.9993
        _CloudColor ("Cloud colour", Vector) = (1,1,1,1)
        _CloudShade ("Cloud shade", Vector) = (0.8,0.85,0.92,1)
        _CloudAmount ("Cloud layer amount (0 = none)", Range(0,1)) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Background" "Queue"="Background" "PreviewType"="Skybox" "RenderPipeline"="UniversalPipeline" }
        Cull Off
        ZWrite Off
        Pass
        {
            Name "Sky"
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Top, _Mid, _Horizon, _Bottom, _SunDir, _SunColor;
                float4 _CloudColor, _CloudShade;
                float _SunSize, _CloudAmount;
            CBUFFER_END
            // high cloud layer (enhanced look): noise from the shared detail texture, drifting with the race clock
            TEXTURE2D(_DW_DetailTex); SAMPLER(sampler_DW_DetailTex);
            float _DW_WaterTime;

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 dir : TEXCOORD0; };

            Varyings vert(Attributes i)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(i.positionOS.xyz);
                o.dir = i.positionOS.xyz;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 d = normalize(i.dir);
                float h = d.y;
                float3 col = lerp(_Horizon.rgb, _Mid.rgb, smoothstep(0.0, 0.28, h));
                col = lerp(col, _Top.rgb, smoothstep(0.25, 0.85, h));
                col = lerp(col, _Bottom.rgb, smoothstep(0.0, -0.25, h));
                float sd = max(dot(d, normalize(_SunDir.xyz)), 0.0);
                float disc = smoothstep(_SunSize, _SunSize + 0.0006, sd);
                float glow = pow(sd, 48.0) * 0.45 + pow(sd, 6.0) * 0.12;
                float cover = 0.0;
                if (_CloudAmount > 0.001 && h > 0.0)
                {
                    // a flat layer far overhead: project the view ray onto it, three octaves sliding at different speeds
                    float2 uv = d.xz / (h + 0.16);
                    float t = _DW_WaterTime * 0.0035;
                    float n = SAMPLE_TEXTURE2D_LOD(_DW_DetailTex, sampler_DW_DetailTex, uv * 0.11 + float2(t, t * 0.4), 0).g * 0.58
                            + SAMPLE_TEXTURE2D_LOD(_DW_DetailTex, sampler_DW_DetailTex, uv * 0.27 - float2(t * 1.6, t * 0.3), 0).g * 0.30
                            + SAMPLE_TEXTURE2D_LOD(_DW_DetailTex, sampler_DW_DetailTex, uv * 0.9 + float2(t * 2.3, -t), 1).r * 0.12;
                    float edge = 0.60 - _CloudAmount * 0.22;
                    cover = smoothstep(edge, edge + 0.16, n) * smoothstep(0.015, 0.13, h);
                    float body = smoothstep(edge + 0.02, edge + 0.3, n);                 // thick middles are shaded, thin edges catch the light
                    float3 cc = lerp(_CloudColor.rgb, _CloudShade.rgb, body * 0.75);
                    cc += _SunColor.rgb * (pow(sd, 10.0) * 0.35 * (1.0 - body));         // silver lining near the sun
                    col = lerp(col, cc, cover * 0.82);
                }
                col += _SunColor.rgb * (glow + disc * 1.5) * (1.0 - cover * 0.7);
                return half4(col, 1.0);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
