// A plain light source: unlit, bright enough to bloom, optionally blinking. Used for warning
// beacons (vertex colour R staggers their blink) and anything else that simply glows. Light
// sources cut through haze, so fog only partly applies.
Shader "Intro/Glow"
{
    Properties
    {
        [HDR] _Color ("Colour", Color) = (4, 0.3, 0.2, 1)
        _Intensity ("Intensity", Range(0, 20)) = 1
        _BlinkRate ("Blinks Per Second (0 = steady)", Range(0, 4)) = 0
        _BlinkDuty ("Blink On Fraction", Range(0.02, 1)) = 0.25
        _FogAmount ("Fog Amount", Range(0, 1)) = 0.5
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Color;
                float _Intensity;
                float _BlinkRate;
                float _BlinkDuty;
                float _FogAmount;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float4 color : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float phase : TEXCOORD0; float fogFactor : TEXCOORD1; };

            Varyings Vert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.phase = IN.color.r;
                OUT.fogFactor = ComputeFogFactor(OUT.positionCS.z);
                return OUT;
            }

            float4 Frag(Varyings IN) : SV_Target
            {
                float on = 1.0;
                if (_BlinkRate > 0.001)
                {
                    float cycle = frac(_Time.y * _BlinkRate + IN.phase);
                    on = smoothstep(0.0, 0.04, cycle) * (1.0 - smoothstep(_BlinkDuty, _BlinkDuty + 0.08, cycle));
                    on = 0.04 + 0.96 * on;
                }
                float3 color = _Color.rgb * _Intensity * on;
                color = lerp(color, MixFog(color, IN.fogFactor), _FogAmount);
                return float4(color, 1);
            }
            ENDHLSL
        }
    }
}
