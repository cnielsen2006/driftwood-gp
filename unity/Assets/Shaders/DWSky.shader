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
                float _SunSize;
            CBUFFER_END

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
                col += _SunColor.rgb * (glow + disc * 1.5);
                return half4(col, 1.0);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
