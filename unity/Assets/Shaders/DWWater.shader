// Animated water (port of the WATER_FS shader in src/track/scenery.js). Shaded from a baked depth texture (R8, water level - terrain height,
// remapped by _DepthMin/_DepthRange) covering the terrain bounds _Bounds = (minX, minZ, sizeX, sizeZ) in UNITY world space.
// Shallow -> deep colour by depth, fresnel sky tint, sun glint, sparkles, animated shore foam, depth-dependent alpha. Fog like the rest.
Shader "Driftwood/Water"
{
    Properties
    {
        _Shallow ("Shallow", Vector) = (0.31,0.89,0.83,1)
        _Deep ("Deep", Vector) = (0.04,0.47,0.76,1)
        _Foam ("Foam", Vector) = (1,1,1,1)
        _Sky ("Sky tint", Vector) = (0.76,0.91,0.97,1)
        _SkyTop ("Sky higher up (reflection)", Vector) = (0.38,0.71,0.94,1)
        _DepthTex ("Depth texture", 2D) = "white" {}
        _Bounds ("Bounds minX,minZ,sx,sz", Vector) = (0,0,1,1)
        _DepthMin ("Depth min", Float) = -3
        _DepthRange ("Depth range", Float) = 15
        _HasDepth ("Has depth tex", Float) = 1
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" }
        Pass
        {
            Name "Water"
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Off

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "DWCommon.hlsl"

            TEXTURE2D(_DepthTex); SAMPLER(sampler_DepthTex);
            float _DW_WaterTime;      // global: advanced by the race view while the race runs
            float _DW_Lite;           // global: 1 on the mobile quality tier (fewer wave terms, no sparkle)
            CBUFFER_START(UnityPerMaterial)
                float4 _Shallow, _Deep, _Foam, _Sky, _SkyTop;
                float4 _Bounds;
                float _DepthMin, _DepthRange, _HasDepth;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 world : TEXCOORD0; };

            Varyings vert(Attributes i)
            {
                Varyings o;
                o.world = TransformObjectToWorld(i.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.world);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float2 uv = (i.world.xz - _Bounds.xy) / _Bounds.zw;
                float depth = 30.0;
                if (_HasDepth > 0.5 && uv.x >= 0.0 && uv.x <= 1.0 && uv.y >= 0.0 && uv.y <= 1.0)
                    depth = SAMPLE_TEXTURE2D_LOD(_DepthTex, sampler_DepthTex, uv, 0).r * _DepthRange + _DepthMin;
                if (depth < -0.02) discard;
                float2 p = i.world.xz; float t = _DW_WaterTime;
                // the web shader's wave phases are written in WEB world space (x east = driver's left): mirror x so the pattern drifts the same way
                p.x = -p.x;
                float3 N;
                if (_DW_Lite > 0.5)
                    N = normalize(float3(0.10 * (sin(p.x * 0.35 + t * 1.1) + 0.6 * sin(p.x * 0.9 - p.y * 0.5 + t * 1.7)), 1.0, 0.10 * (cos(p.y * 0.31 + t * 0.9) + 0.6 * sin(p.y * 0.8 + p.x * 0.4 - t * 1.4))));
                else
                    N = normalize(float3(
                    0.10 * (sin(p.x * 0.35 + t * 1.1) + 0.6 * sin(p.x * 0.9 - p.y * 0.5 + t * 1.7) + 0.3 * sin((p.x + p.y) * 1.7 + t * 2.3)),
                    1.0,
                    0.10 * (cos(p.y * 0.31 + t * 0.9) + 0.6 * sin(p.y * 0.8 + p.x * 0.4 - t * 1.4) + 0.3 * cos((p.x - p.y) * 1.5 + t * 2.0))));
                N.x = -N.x;     // back to Unity world space
                float3 V = normalize(_WorldSpaceCameraPos - i.world);
                float3 base = lerp(_Shallow.rgb, _Deep.rgb, smoothstep(0.2, 7.0, depth));
                float3 col;
                if (_DW_Gfx.x > 0.001)
                {
                    // enhanced look: two layers of fine ripples (slopes from the detail texture) crossing each other, a real fresnel reflection of the
                    // sky gradient, and a sharp sun glint that the ripples break into sparkles
                    float2 q = i.world.xz;
                    float2 s1 = SAMPLE_TEXTURE2D(_DW_DetailTex, sampler_DW_DetailTex, q * 0.052 + t * float2(0.012, 0.007)).ba - 0.5;
                    float2 s2 = SAMPLE_TEXTURE2D(_DW_DetailTex, sampler_DW_DetailTex, q * 0.131 + t * float2(-0.015, 0.019)).ba - 0.5;
                    float2 s = s1 + s2 * 0.7;
                    N = normalize(N + float3(s.x, 0.0, s.y) * 1.3);
                    float nv = max(dot(N, V), 0.0);
                    float f = 1.0 - nv; float f2 = f * f;
                    float fres = saturate(0.03 + 0.97 * f2 * f2 * f) * 0.8;
                    float3 R = reflect(-V, N); R.y = abs(R.y);
                    float3 sky = lerp(_Sky.rgb, _SkyTop.rgb, saturate(R.y * 1.6));
                    col = lerp(base, sky, fres);
                    float rs = max(dot(R, normalize(_DW_SunDir.xyz)), 0.0);
                    col += _DW_SunColor.rgb * 3.14159 * (pow(rs, 420.0) * 2.2 + pow(rs, 40.0) * 0.10);
                }
                else
                {
                    float fres = pow(1.0 - max(dot(N, V), 0.0), 3.0);
                    col = lerp(base, _Sky.rgb, fres * 0.5);
                    float3 R = reflect(-V, N);
                    float spec = pow(max(dot(R, normalize(_DW_SunDir.xyz)), 0.0), 120.0);
                    col += float3(1.0, 0.95, 0.8) * spec * 0.9;
                }
                if (_DW_Lite < 0.5)
                {
                    float sp = sin(p.x * 1.3 + t * 1.9) * sin(p.y * 1.1 - t * 1.5);
                    col += float3(0.5, 0.5, 0.5) * smoothstep(0.82, 1.0, sp) * 0.18;
                }
                float wave = sin(depth * 3.4 - t * 1.2 + 0.9 * sin(p.x * 0.21 + p.y * 0.17));
                float foam = (1.0 - smoothstep(0.1, 1.6, depth)) * (0.25 + 0.75 * smoothstep(0.35, 0.95, wave * 0.5 + 0.5));
                foam += 1.0 - smoothstep(0.0, 0.3, depth);
                foam = clamp(foam, 0.0, 1.0);
                col = lerp(col, _Foam.rgb, foam);
                float alpha = lerp(0.38, 0.93, smoothstep(0.0, 2.8, depth));
                alpha = max(alpha, foam * 0.92);
                col = DW_ApplyFog(col, DW_ViewDepth(i.world));
                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
