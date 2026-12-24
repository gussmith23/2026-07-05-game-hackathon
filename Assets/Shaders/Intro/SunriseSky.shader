// Skybox: horizon-to-zenith gradient with a sun disc and a wide warm glow around it, plus
// optional stars for night. The gradient carries on below the horizon line, because the curved-world bend drops
// the ground's visible horizon a few degrees below eye level.
Shader "Intro/SunriseSky"
{
    Properties
    {
        _HorizonColor ("Horizon Colour", Color) = (1.0, 0.72, 0.48, 1)
        _MidColor ("Mid Sky Colour", Color) = (0.95, 0.62, 0.62, 1)
        _ZenithColor ("Zenith Colour", Color) = (0.25, 0.38, 0.68, 1)
        _MidHeight ("Mid Height", Range(0.01, 1)) = 0.18
        _HorizonOffset ("Horizon Offset", Range(-0.5, 0.5)) = -0.08
        _SunDirection ("Direction To Sun", Vector) = (0.4, 0.1, 0.9, 0)
        _SunColor ("Sun Colour", Color) = (1.0, 0.93, 0.75, 1)
        _SunSize ("Sun Size", Range(0.001, 0.2)) = 0.035
        _SunIntensity ("Sun Intensity", Range(0, 20)) = 6
        _GlowColor ("Glow Colour", Color) = (1.0, 0.55, 0.25, 1)
        _GlowPower ("Glow Tightness", Range(1, 64)) = 7
        _GlowAmount ("Glow Amount", Range(0, 3)) = 0.9
        _StarAmount ("Star Amount", Range(0, 4)) = 0
        _StarDensity ("Star Density", Range(20, 400)) = 140
    }

    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" "RenderPipeline" = "UniversalPipeline" }
        Cull Off
        ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _HorizonColor;
                float4 _MidColor;
                float4 _ZenithColor;
                float4 _SunDirection;
                float4 _SunColor;
                float4 _GlowColor;
                float _MidHeight;
                float _HorizonOffset;
                float _SunSize;
                float _SunIntensity;
                float _GlowPower;
                float _GlowAmount;
                float _StarAmount;
                float _StarDensity;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 dir : TEXCOORD0; };

            Varyings Vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.dir = IN.positionOS.xyz;
                return OUT;
            }

            float Hash31(float3 p)
            {
                p = frac(p * 0.1031);
                p += dot(p, p.yzx + 33.33);
                return frac((p.x + p.y) * p.z);
            }

            // One star per cell of a grid laid over the sky dome; most cells are empty.
            float Stars(float3 dir)
            {
                float3 p = dir * _StarDensity;
                float3 cell = floor(p);
                float seed = Hash31(cell);
                float3 offset = float3(Hash31(cell + 11.0), Hash31(cell + 23.0), Hash31(cell + 37.0)) - 0.5;
                float d = length(frac(p) - 0.5 - offset * 0.6);
                float star = smoothstep(0.09, 0.0, d) * step(0.93, seed);
                float twinkle = 0.75 + 0.25 * sin(_Time.y * (1.0 + seed * 3.0) + seed * 40.0);
                return star * twinkle * saturate(dir.y * 4.0 + 0.2);
            }

            float4 Frag(Varyings IN) : SV_Target
            {
                float3 dir = normalize(IN.dir);
                float h = saturate(dir.y - _HorizonOffset);
                float3 sky = lerp(_HorizonColor.rgb, _MidColor.rgb, smoothstep(0.0, _MidHeight, h));
                sky = lerp(sky, _ZenithColor.rgb, smoothstep(_MidHeight, 1.0, h));

                float3 sunDir = normalize(_SunDirection.xyz);
                float cosAngle = dot(dir, sunDir);
                float glow = pow(saturate(cosAngle * 0.5 + 0.5), _GlowPower) * _GlowAmount;
                sky += _GlowColor.rgb * glow;

                float disc = smoothstep(1.0 - _SunSize * _SunSize, 1.0 - _SunSize * _SunSize * 0.6, cosAngle);
                sky += _SunColor.rgb * disc * _SunIntensity;
                if (_StarAmount > 0.001) sky += Stars(dir) * _StarAmount;
                return float4(sky, 1);
            }
            ENDHLSL
        }
    }
}
