// Animated translucent water ribbon (port of rippleMaterial in src/track/kit.js): ripples + sparkle, soft edges. Phases are written in WEB world
// space (x mirrored), like the main water shader. uv.x across 0..1. Colours are raw (see DWFx.hlsl).
Shader "Driftwood/Ripple"
{
    Properties
    {
        _Color ("Colour (raw)", Vector) = (0.6,0.9,0.8,1)
        _Deep ("Deep (raw)", Vector) = (0.16,0.56,0.54,1)
        _Alpha ("Alpha", Float) = 0.5
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+1" "IgnoreProjector"="True" }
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
            #include "DWFx.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Color, _Deep; float _Alpha;
            CBUFFER_END
            struct Attributes { float3 pos : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float3 world : TEXCOORD1; };
            Varyings vert(Attributes i)
            {
                Varyings o; o.world = TransformObjectToWorld(i.pos);
                o.positionCS = TransformWorldToHClip(o.world); o.uv = i.uv; return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                float t = _DW_WaterTime;
                float2 p = float2(-i.world.x, i.world.z);
                float w = sin(p.x * 1.7 + t * 1.6) + sin(p.y * 1.3 - t * 1.2) + sin((p.x + p.y) * 2.3 + t * 2.1);
                float n = DW_Fbm2(p * 0.45 + float2(t * 0.12, -t * 0.09));
                float3 col = lerp(_Deep.rgb, _Color.rgb, 0.45 + 0.4 * n);
                float sp = smoothstep(0.94, 1.0, sin(p.x * 3.1 + t * 2.3) * sin(p.y * 2.7 - t * 1.9));
                col += float3(1, 1, 1) * sp * 0.5 + float3(0.9, 1.0, 1.0) * smoothstep(1.6, 2.7, w) * 0.22;
                float edge = smoothstep(0.0, 0.1, i.uv.x) * smoothstep(1.0, 0.9, i.uv.x);
                float alpha = _Alpha * (0.55 + 0.45 * edge) + sp * 0.2;
                col = lerp(col, _DW_FogColor.rgb, DW_FogFactor(DW_ViewDepth(i.world)));
                return half4(DW_Out(col), alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
