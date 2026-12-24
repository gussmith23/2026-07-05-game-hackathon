// The rest of the storm, cheaply: a big soft sheet of murk behind the real clouds. It has no shape
// of its own, only slow drifting unevenness, and it lights up in broad soft patches when the
// storm's lights (see LightningFlicker) flash near it. That glow from further back, with the real
// clouds dark in front of it, is what says the storm goes on a long way.
Shader "Dream/StormHaze"
{
    Properties
    {
        _Color ("Murk Colour", Color) = (0.5, 0.55, 0.7, 1)
        _Opacity ("Opacity", Range(0, 1)) = 0.85
        _Scale ("Unevenness Scale", Float) = 3
        _Drift ("Drift Speed", Float) = 0.01
        _Glow ("Glow From Storm Lights", Range(0, 4)) = 0.6
        _Reach ("How Far A Light Spreads In It (x its radius)", Range(0.5, 6)) = 2.5
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-60" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off

        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Color;
                float _Opacity;
                float _Scale;
                float _Drift;
                float _Glow;
                float _Reach;
            CBUFFER_END

            #define STORM_LIGHTS 8
            float4 _StormLightPos[STORM_LIGHTS];
            float4 _StormLightColor[STORM_LIGHTS];

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float2 uv : TEXCOORD1; };

            float Hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
            float Noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), f.x), lerp(Hash(i + float2(0, 1)), Hash(i + float2(1, 1)), f.x), f.y);
            }

            Varyings Vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionWS = TransformObjectToWorld(IN.positionOS.xyz);
                OUT.positionCS = TransformWorldToHClip(OUT.positionWS);
                OUT.uv = IN.uv;
                return OUT;
            }

            float4 Frag(Varyings IN) : SV_Target
            {
                float2 p = IN.uv * _Scale + float2(_Time.y * _Drift, 0.0);
                float murk = Noise(p) * 0.55 + Noise(p * 2.3 + 7.0) * 0.3 + Noise(p * 5.1 + 3.0) * 0.15;

                // soft on every side, so the sheet never shows an edge
                float2 edge = smoothstep(0.0, 0.3, IN.uv) * smoothstep(0.0, 0.3, 1.0 - IN.uv);
                float alpha = edge.x * edge.y * _Opacity * (0.55 + 0.45 * murk);

                Light sun = GetMainLight();
                float3 color = _Color.rgb * (max(SampleSH(float3(0, 1, 0)), 0.0) + sun.color * 0.5) * (0.6 + 0.4 * murk);
                for (int i = 0; i < STORM_LIGHTS; i++)
                {
                    float2 away = (_StormLightPos[i].xy - IN.positionWS.xy) / max(_StormLightPos[i].w * _Reach, 0.001);
                    color += _StormLightColor[i].rgb * exp(-dot(away, away) * 1.5) * _Glow * (0.5 + 0.5 * murk);
                }
                return float4(color, alpha);
            }
            ENDHLSL
        }
    }
}
