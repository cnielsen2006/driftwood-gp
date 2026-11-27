// Additive glow sprites (port of glowPoints in src/track/glow.js): lamps, bulbs, halos, stars, moon halo, lantern glow. One mesh, 4 vertices per
// sprite (static); everything animates on the GPU: pendulum sway about a pivot height, twinkle, flicker, size attenuation, distance fade.
// Vertex data: position = sprite centre (object space), color = linear rgb, uv0 = (corner x, corner y, size, phase), uv1 = (sway dir x, pivot y, sway dir z, sway phase).
// _Atten 1: size in metres (projected, clamped like the web's point size); 0: size in px at 720p. _Sky 1: pushed to the far plane (stars, moon halo).
Shader "Driftwood/Glow"
{
    Properties
    {
        _Atten ("Size in metres (1) or pixels (0)", Float) = 1
        _Twinkle ("Twinkle", Float) = 0.15
        _SwayAmp ("Sway amplitude (rad)", Float) = 0.06
        _FogNear ("Fade start", Float) = 60
        _FogFar ("Fade end", Float) = 420
        _Flicker ("Flicker", Float) = 0
        _Sky ("Sky layer (far plane)", Float) = 0
        _Gain ("Gain", Float) = 1
        _Bias ("Background display value", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+2" "IgnoreProjector"="True" }
        Pass
        {
            Name "Glow"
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
                float _Atten, _Twinkle, _SwayAmp, _FogNear, _FogFar, _Flicker, _Sky, _Gain, _Bias;
            CBUFFER_END

            struct Attributes { float3 pos : POSITION; float4 color : COLOR; float4 a : TEXCOORD0; float4 sw : TEXCOORD1; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 color : TEXCOORD0; float2 corner : TEXCOORD1; float fade : TEXCOORD2; };

            Varyings vert(Attributes i)
            {
                Varyings o;
                float t = _DW_WaterTime, phase = i.a.w;
                float3 p = i.pos;
                float ang = sin(t * 1.25 + i.sw.w) * _SwayAmp;
                p.xz += i.sw.xz * (i.sw.y - p.y) * ang;
                float3 wp = TransformObjectToWorld(p);
                float4 clip = TransformWorldToHClip(wp);
                float depth = max(clip.w, 0.1);
                float tw = 1.0 + _Twinkle * sin(t * (2.0 + phase * 3.0) + phase * 40.0);
                tw *= 1.0 + _Flicker * (sin(t * 17.0 + phase * 90.0) * 0.5 + sin(t * 9.3 + phase * 33.0) * 0.5);
                float px = DW_PxScale();
                float s = _Atten > 0.5 ? clamp(i.a.z * DW_ProjScale() / depth * tw, 1.5 * px, 110.0 * px) : clamp(i.a.z * px * tw, 1.5 * px, 300.0 * px);
                clip.xy += i.a.xy * (s / _ScreenParams.xy) * clip.w;
                if (_Sky > 0.5) clip.z = clip.w * UNITY_RAW_FAR_CLIP_VALUE;
                o.positionCS = clip;
                o.color = i.color.rgb * tw * _Gain;
                o.corner = i.a.xy;
                o.fade = 1.0 - smoothstep(_FogNear, _FogFar, depth);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float d = length(i.corner);
                if (d > 1.0) discard;
                float halo = pow(max(1.0 - d, 0.0), 2.2), core = smoothstep(0.32, 0.0, d);
                float3 c = i.color * (halo * 0.85 + core * 0.9) * i.fade;
                return half4(DW_OutAdd(c, _Bias), 1.0);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
