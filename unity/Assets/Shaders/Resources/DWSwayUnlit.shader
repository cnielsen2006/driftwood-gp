// Unlit vertex-colour mesh that sways like a pendulum about a pivot height (lantern strings; port of swayMesh in src/track/glow.js).
// uv1 = (sway dir x, pivot y, sway dir z, phase) per vertex. Fogged like the rest of the scene.
Shader "Driftwood/SwayUnlit"
{
    Properties { _SwayAmp ("Sway amplitude (rad)", Float) = 0.05 }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
        Pass
        {
            Name "Unlit"
            Tags { "LightMode"="UniversalForward" }
            Cull Back
            ZWrite On
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "DWFx.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _SwayAmp;
            CBUFFER_END
            struct Attributes { float3 pos : POSITION; float4 color : COLOR; float4 sw : TEXCOORD1; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 color : TEXCOORD0; float depth : TEXCOORD1; };
            Varyings vert(Attributes i)
            {
                Varyings o;
                float3 p = i.pos;
                p.xz += i.sw.xz * (i.sw.y - p.y) * sin(_DW_WaterTime * 1.25 + i.sw.w) * _SwayAmp;
                float3 wp = TransformObjectToWorld(p);
                o.positionCS = TransformWorldToHClip(wp);
                o.color = i.color.rgb; o.depth = DW_ViewDepth(wp);
                return o;
            }
            half4 frag(Varyings i) : SV_Target { return half4(DW_ApplyFog(i.color, i.depth), 1.0); }
            ENDHLSL
        }
    }
    FallBack Off
}
