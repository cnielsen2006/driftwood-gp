// PREVIEW ONLY. A minimal hand-written URP vertex-colour lit shader used by KartMaterials.CreatePreview() and the
// editor preview harness. The game supplies its own shaders (Assets/Shaders/); delete this whole Preview folder when
// they take over.
//
// Lighting model (kept deliberately simple, tuned to look like the web viewer's MeshStandardMaterial setup):
//   direct sun (direction + shadows from URP's main light, colour/intensity from _SunColor) +
//   hemisphere ambient (_SkyColor/_GroundColor) + Blinn-Phong highlight + analytic sky/sand "environment" reflection for metal.
//   _Unlit = 1 outputs the vertex colour (headlights); _Alpha < 1 with Blend SrcAlpha OneMinusSrcAlpha = glass.
// (The light colours are Vector properties on purpose: Color properties would be sRGB->linear converted in a Linear project.)
// Vertex colours are authored LINEAR for a Linear project and gamma-encoded for a Gamma project (see Parts.BuildMesh);
// this shader detects UNITY_COLORSPACE_GAMMA and does its lighting in linear either way, so the preview looks the same.
Shader "Hidden/DriftwoodGP/KartPreview"
{
    Properties
    {
        _SpecStrength ("Specular strength", Range(0, 2)) = 0.3
        _SpecPower ("Specular power", Range(1, 256)) = 40
        _Metallic ("Metallic", Range(0, 1)) = 0
        _EnvStrength ("Env reflection strength", Range(0, 2)) = 0
        _Unlit ("Unlit (1 = vertex colour only)", Range(0, 1)) = 0
        _Alpha ("Alpha", Range(0, 1)) = 1
        _SunColor ("Sun colour (linear, incl. intensity)", Vector) = (0.828, 0.728, 0.557, 1)
        _SkyColor ("Sky ambient (linear)", Vector) = (0.228, 0.298, 0.366, 1)
        _GroundColor ("Ground ambient (linear)", Vector) = (0.281, 0.214, 0.093, 1)
        [HideInInspector] _SrcBlend ("Src", Float) = 1
        [HideInInspector] _DstBlend ("Dst", Float) = 0
        [HideInInspector] _ZWrite ("ZWrite", Float) = 1
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Blend [_SrcBlend] [_DstBlend]
            ZWrite [_ZWrite]
            Cull Back

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma shader_feature_local _RECEIVE_SHADOWS_OFF
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fragment _ _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _SpecStrength;
                float _SpecPower;
                float _Metallic;
                float _EnvStrength;
                float _Unlit;
                float _Alpha;
                float4 _SunColor;
                float4 _SkyColor;
                float4 _GroundColor;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float4 color : COLOR;
            };

            Varyings vert(Attributes input)
            {
                Varyings o;
                VertexPositionInputs vp = GetVertexPositionInputs(input.positionOS.xyz);
                o.positionCS = vp.positionCS;
                o.positionWS = vp.positionWS;
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.color = input.color;
                return o;
            }

            // sky / sand gradient the web viewer uses as the chrome environment map (values were sRGB there)
            float3 EnvColor(float3 r, float3 sunDir)
            {
                float v = asin(clamp(r.y, -1.0, 1.0)) / PI + 0.5;
                float3 c;
                if (v > 0.5) { float t = (v - 0.5) * 2.0; c = float3(0.86 - 0.5 * t, 0.93 - 0.3 * t, 1.0 - 0.1 * t); }
                else { float t = (0.5 - v) * 2.0; c = float3(0.9 - 0.35 * t, 0.8 - 0.4 * t, 0.6 - 0.35 * t); }
                c += pow(saturate(dot(r, sunDir)), 24.0) * float3(1.0, 0.95, 0.8);
                return pow(max(c, 0.0), 2.2);
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 albedo = i.color.rgb;
                #if defined(UNITY_COLORSPACE_GAMMA)
                    albedo = pow(max(albedo, 0.0), 2.2);
                #endif
                float3 col;
                if (_Unlit > 0.5)
                {
                    col = albedo;
                }
                else
                {
                    float3 N = normalize(i.normalWS);
                    float3 V = normalize(GetWorldSpaceViewDir(i.positionWS));
                    float4 shadowCoord = TransformWorldToShadowCoord(i.positionWS);
                    Light light = GetMainLight(shadowCoord);
                    float ndl = saturate(dot(N, light.direction));
                    float shadow = light.shadowAttenuation;
                    float3 hemi = lerp(_GroundColor.rgb, _SkyColor.rgb, N.y * 0.5 + 0.5);
                    float3 diffuse = albedo * (1.0 - _Metallic) * (_SunColor.rgb * ndl * shadow + hemi);
                    float3 H = normalize(light.direction + V);
                    float spec = pow(saturate(dot(N, H)), _SpecPower) * _SpecStrength * ndl * shadow;
                    float3 specCol = lerp(float3(1, 1, 1), albedo, _Metallic);
                    float3 R = reflect(-V, N);
                    float fres = lerp(0.04, 1.0, pow(1.0 - saturate(dot(N, V)), 4.0));
                    float3 env = EnvColor(R, light.direction) * _EnvStrength * lerp(fres * 0.5, 1.0, _Metallic) * specCol;
                    col = diffuse + spec * _SunColor.rgb * specCol * 2.0 + env;
                }
                #if defined(UNITY_COLORSPACE_GAMMA)
                    col = pow(max(col, 0.0), 1.0 / 2.2);
                #endif
                return half4(col, _Alpha);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull Back

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings { float4 positionCS : SV_POSITION; };

            Varyings ShadowVert(Attributes input)
            {
                Varyings o;
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                    float3 lightDir = normalize(_LightPosition - positionWS);
                #else
                    float3 lightDir = _LightDirection;
                #endif
                o.positionCS = ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDir)));
                return o;
            }

            half4 ShadowFrag(Varyings i) : SV_TARGET { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R
            Cull Back

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex DepthVert
            #pragma fragment DepthFrag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; };
            Varyings DepthVert(Attributes input) { Varyings o; o.positionCS = TransformObjectToHClip(input.positionOS.xyz); return o; }
            half DepthFrag(Varyings i) : SV_TARGET { return i.positionCS.z; }
            ENDHLSL
        }
    }
}
