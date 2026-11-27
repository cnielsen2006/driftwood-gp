// Vertex-colour lit shader: main light (+ URP shadow receive / cast), hemisphere ambient, fog, optional emission and a metallic-ish
// specular / fake sky reflection for chrome. Flat or smooth shading depends on the mesh normals (Mesher smooths them below a crease angle).
// On top of the web look (globals _DW_Gfx; all zero = the old flat-colour look): procedural surface detail (_Detail scales it per material),
// a soft sun highlight and a fresnel sky reflection on every surface, and screen-space ambient occlusion when the renderer provides it.
// _Cull = 2 (back, default) or 0 (double sided; back faces get a flipped normal).
// Transparent variant (kart glass): _SrcBlend = SrcAlpha, _DstBlend = OneMinusSrcAlpha, _ZWrite = 0, queue 3000; opacity is _Color.a (DWMaterials.LitGlass).
Shader "Driftwood/VertexLit"
{
    Properties
    {
        _Color ("Tint", Vector) = (1,1,1,1)
        _Emission ("Emission (linear)", Vector) = (0,0,0,0)
        _Metal ("Chrome reflection", Range(0,1)) = 0
        _Spec ("Specular strength", Range(0,2)) = 0
        _Gloss ("Specular power", Range(2,256)) = 48
        _Detail ("Surface detail", Range(0,2)) = 1
        [Enum(Back,2,Off,0)] _Cull ("Cull", Float) = 2
        _Receive ("Receive shadows", Float) = 1
        _OffsetFactor ("Depth offset factor", Float) = 0
        _OffsetUnits ("Depth offset units", Float) = 0
        [Enum(UnityEngine.Rendering.BlendMode)] _SrcBlend ("Src blend", Float) = 1
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend ("Dst blend", Float) = 0
        [Enum(Off,0,On,1)] _ZWrite ("Z write", Float) = 1
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            Cull [_Cull]
            Blend [_SrcBlend] [_DstBlend]
            ZWrite [_ZWrite]
            Offset [_OffsetFactor], [_OffsetUnits]

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #include "DWCommon.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/AmbientOcclusion.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Color;
                float4 _Emission;
                float _Metal;
                float _Spec;
                float _Gloss;
                float _Detail;
                float _Cull;
                float _Receive;
                float _OffsetFactor, _OffsetUnits;
                float _SrcBlend, _DstBlend, _ZWrite;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float4 color      : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS   : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float4 color      : COLOR;
            };

            Varyings vert(Attributes i)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(i.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(i.normalOS);
                o.color = i.color;
                return o;
            }

            half4 frag(Varyings i, bool isFront : SV_IsFrontFace) : SV_Target
            {
                float3 n = normalize(i.normalWS);
                if (_Cull < 0.5 && !isFront) n = -n;
                float3 albedo = i.color.rgb * _Color.rgb;
                float detail = _Detail * _DW_Gfx.x;
                if (detail > 0.001) DW_Detail(i.positionWS, detail, albedo, n);
                float4 sc = TransformWorldToShadowCoord(i.positionWS);
                float shadow = lerp(1.0, MainLightRealtimeShadow(sc), _Receive);
                float aoDirect = 1.0, aoAmbient = 1.0;
            #if defined(_SCREEN_SPACE_OCCLUSION)
                if (_ZWrite > 0.5)
                {
                    AmbientOcclusionFactor ao = GetScreenSpaceAmbientOcclusion(GetNormalizedScreenSpaceUV(i.positionCS));
                    aoDirect = ao.directAmbientOcclusion; aoAmbient = ao.indirectAmbientOcclusion;
                }
            #endif
                float3 L = normalize(_DW_SunDir.xyz);
                float nl = saturate(dot(n, L));
                float direct = nl * shadow * aoDirect;
                float3 col = albedo * (_DW_SunColor.rgb * direct + (DW_Hemi(n) + DW_PointLight(i.positionWS, n)) * aoAmbient);
                float3 V = normalize(_WorldSpaceCameraPos - i.positionWS);
                float gloss = _DW_Gfx.y;
                if (_Spec > 0.001 || _Metal > 0.001 || gloss > 0.001)
                {
                    float3 H = normalize(L + V);
                    float nh = saturate(dot(n, H));
                    float3 R = reflect(-V, n);
                    float fres = 1.0 - saturate(dot(n, V)); fres *= fres; fres *= fres;
                    if (_Spec > 0.001 || _Metal > 0.001)
                    {
                        float spec = pow(nh, _Gloss) * direct;
                        float3 env = lerp(_DW_HemiGround.rgb, _DW_HemiSky.rgb, saturate(R.y * 0.5 + 0.5)) * 3.14159;
                        col = lerp(col, albedo * env * (1.1 * aoAmbient), _Metal) + _DW_SunColor.rgb * 3.14159 * spec * _Spec;
                        // clear-coat: the sky (and a soft sun) mirrored at grazing angles
                        col += DW_SkyEnv(R) * ((0.04 + 0.96 * fres) * saturate(_Spec) * 0.22 * gloss * aoAmbient);
                    }
                    else
                    {
                        // every other surface: a broad, weak sun highlight and a hint of sky at grazing angles (sand, planks, leaves stop looking like flat paint)
                        float spec = pow(nh, 22.0) * direct;
                        col += _DW_SunColor.rgb * (spec * 0.16 * gloss) + DW_SkyEnv(R) * (fres * 0.07 * gloss * aoAmbient);
                    }
                }
                col += _Emission.rgb;
                col = DW_ApplyFogSun(col, DW_ViewDepth(i.positionWS), -V);
                return half4(col, _Color.a);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull [_Cull]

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

            Varyings ShadowVert(Attributes i)
            {
                Varyings o;
                float3 positionWS = TransformObjectToWorld(i.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(i.normalOS);
            #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 lightDirectionWS = normalize(_LightPosition - positionWS);
            #else
                float3 lightDirectionWS = _LightDirection;
            #endif
                o.positionCS = ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDirectionWS)));
                return o;
            }
            half4 ShadowFrag(Varyings i) : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On
            ColorMask R
            Cull [_Cull]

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
