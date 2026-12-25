// Something on the station that lights up: mast collars, beacons, lamp faces, windows, and the soft
// burst over the lamp rail. Unlit: a dull base colour plus a glow that a script turns up and down
// (StationFiring drives _Glow and _GlowColor per object). Bends with the curved world so it stays
// seated on the masts, which are drawn with Intro/CurvedLit.
Shader "Station/Glow"
{
    Properties
    {
        _BaseColor ("Unlit Colour", Color) = (0.08, 0.08, 0.09, 1)
        [HDR] _GlowColor ("Glow Colour", Color) = (1, 1, 1, 1)
        _Glow ("Glow Amount", Float) = 0
        [Toggle] _Soft ("Soft Disc (for the burst quad)", Float) = 0
        [Enum(UnityEngine.Rendering.BlendMode)] _SrcBlend ("Source Blend", Float) = 1
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend ("Destination Blend", Float) = 0
        [Toggle] _ZWrite ("Write Depth", Float) = 1
        _Curvature ("Curvature (along Z, along X)", Vector) = (0, 0, 0, 0)
        _CurveOrigin ("Unbent Point (world X, Z)", Vector) = (0, 0, 0, 0)
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            Blend [_SrcBlend] [_DstBlend]
            ZWrite [_ZWrite]
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "../Intro/CurvedWorld.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseColor;
                float4 _GlowColor;
                float _Glow;
                float _Soft;
                float _SrcBlend;
                float _DstBlend;
                float _ZWrite;
                float4 _Curvature;
                float4 _CurveOrigin;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float fogFactor : TEXCOORD1; };

            Varyings Vert(Attributes IN)
            {
                Varyings OUT;
                float3 positionWS = BendWorldPosition(TransformObjectToWorld(IN.positionOS.xyz), _Curvature.xy, _CurveOrigin.xy);
                OUT.positionCS = TransformWorldToHClip(positionWS);
                OUT.uv = IN.uv;
                OUT.fogFactor = ComputeFogFactor(OUT.positionCS.z);
                return OUT;
            }

            half4 Frag(Varyings IN) : SV_Target
            {
                // The burst is a disc that falls off to nothing at its rim; everything else is solid.
                float disc = saturate(1.0 - length(IN.uv - 0.5) * 2.0);
                float shape = lerp(1.0, disc * disc, _Soft);
                float3 base = MixFog(_BaseColor.rgb, IN.fogFactor) * (1.0 - _Soft);
                // Light sources cut through haze, so the glow is not fogged.
                return half4(base + _GlowColor.rgb * max(_Glow, 0.0) * shape, 1.0);
            }
            ENDHLSL
        }
    }
}
