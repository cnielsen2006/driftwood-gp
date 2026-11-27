// Waterfall sheet (port of waterfallMaterial in src/track/themes/jungle_deco.js): scrolling noise streaks, foam at the lip and the foot, soft edges.
// uv.x across (0..1), uv.y 1 at the lip -> 0 at the foot. Alpha blended, double sided, raw colours like the web ShaderMaterial.
Shader "Driftwood/Waterfall"
{
    SubShader
    {
        Tags { "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+1" "IgnoreProjector"="True" }
        Pass
        {
            Name "Waterfall"
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Off
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "DWFx.hlsl"
            struct Attributes { float3 pos : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float depth : TEXCOORD1; };
            Varyings vert(Attributes i)
            {
                Varyings o; float3 wp = TransformObjectToWorld(i.pos);
                o.positionCS = TransformWorldToHClip(wp); o.uv = i.uv; o.depth = DW_ViewDepth(wp); return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                float t = _DW_WaterTime;
                float sx = i.uv.x * 14.0;
                float a = DW_VN(float2(sx, i.uv.y * 2.2 + t * 1.7));
                float b = DW_VN(float2(sx * 2.3 + 4.0, i.uv.y * 5.5 + t * 3.1));
                float w = smoothstep(0.32, 0.85, a * 0.6 + b * 0.5);
                float3 col = lerp(float3(0.46, 0.82, 0.86), float3(1, 1, 1), w);
                float edge = smoothstep(0.0, 0.1, i.uv.x) * smoothstep(1.0, 0.9, i.uv.x);
                float foam = smoothstep(0.16, 0.0, i.uv.y) + smoothstep(0.93, 1.0, i.uv.y) * 0.5;
                col = lerp(col, float3(1, 1, 1), clamp(foam, 0.0, 1.0));
                float alpha = (0.62 + 0.38 * w) * (0.55 + 0.45 * edge);
                col = lerp(col, _DW_FogColor.rgb, DW_FogFactor(i.depth));
                return half4(DW_Out(col), alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
