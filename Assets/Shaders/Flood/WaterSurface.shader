// The top of the flood, seen from above: a sheet that mirrors the sky (taken from the fog and
// ambient colours, so it follows the time of day), glitters under the sun, carries the streaked
// reflections of a few lamps (positions and colours handed over by FloodWater) and is pocked by
// rain rings while it rains. Bends with the curved world so it lies level on the bent land.
Shader "Flood/WaterSurface"
{
    Properties
    {
        _DeepColor ("Water Colour Looking Down", Color) = (0.02, 0.06, 0.1, 1)
        _SkyBoost ("Brightness Of The Mirrored Sky", Range(0, 3)) = 1.1
        _Mirror ("How Much It Mirrors Head-On", Range(0, 1)) = 0.25
        _RippleScale ("Ripple Size (smaller = bigger)", Range(0.05, 4)) = 0.9
        _RippleAmount ("Ripple Height", Range(0, 0.4)) = 0.06
        _RippleSpeed ("Ripple Speed", Range(0, 3)) = 0.6
        _RingAmount ("Rain Ring Strength", Range(0, 1.5)) = 0.5
        _GlintPower ("Tightness Of Lamp Reflections", Range(4, 400)) = 90
        _SunPower ("Tightness Of Sun Glitter", Range(4, 800)) = 240
        _SunAmount ("Sun Glitter Amount", Range(0, 12)) = 4
        [Toggle] _Round ("A Puddle: Soft Round Edge (needs a quad's UVs)", Float) = 0
        _Curvature ("Curvature (along Z, along X)", Vector) = (0, 0, 0, 0)
        _CurveOrigin ("Unbent Point (world X, Z)", Vector) = (0, 0, 0, 0)
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent-10" }

        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite On
            Cull Back

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "../Intro/CurvedWorld.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _DeepColor;
                float4 _Curvature;
                float4 _CurveOrigin;
                float _SkyBoost;
                float _Mirror;
                float _RippleScale;
                float _RippleAmount;
                float _RippleSpeed;
                float _RingAmount;
                float _GlintPower;
                float _SunPower;
                float _SunAmount;
                float _Round;
            CBUFFER_END

            // Set by FloodWater.
            float _FloodRain;
            float4 _FloodGlintPos[4];
            float4 _FloodGlintCol[4];

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float fogFactor : TEXCOORD1;
                float2 uv : TEXCOORD2;
            };

            Varyings Vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionWS = BendWorldPosition(TransformObjectToWorld(IN.positionOS.xyz), _Curvature.xy, _CurveOrigin.xy);
                OUT.positionCS = TransformWorldToHClip(OUT.positionWS);
                OUT.fogFactor = ComputeFogFactor(OUT.positionCS.z);
                OUT.uv = IN.uv;
                return OUT;
            }

            float Hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }

            // Slope of a few crossing swells.
            float2 Ripple(float2 p, float t)
            {
                float2 g = 0;
                g += float2(0.8, 0.6) * cos(dot(p, float2(0.8, 0.6)) * 1.0 + t * 1.1);
                g += float2(-0.5, 0.87) * cos(dot(p, float2(-0.5, 0.87)) * 1.9 - t * 1.6) * 0.7;
                g += float2(0.26, -0.97) * cos(dot(p, float2(0.26, -0.97)) * 3.7 + t * 2.3) * 0.45;
                g += float2(-0.94, -0.34) * cos(dot(p, float2(-0.94, -0.34)) * 7.1 - t * 3.1) * 0.25;
                return g;
            }

            // Expanding rings where drops land: one drop per grid cell, each on its own clock.
            float2 Rings(float2 p, float t, out float crest)
            {
                float2 slope = 0; crest = 0;
                for (int layer = 0; layer < 2; layer++)
                {
                    float2 q = p * (layer == 0 ? 1.6 : 2.7) + layer * 17.3;
                    float2 cell = floor(q);
                    float2 local = frac(q) - 0.5;
                    float rnd = Hash(cell + layer * 3.1);
                    float2 centre = (float2(Hash(cell + 1.7), Hash(cell + 9.2)) - 0.5) * 0.5;
                    float age = frac(t * (0.7 + rnd * 0.5) + rnd * 7.0);
                    float2 d = local - centre;
                    float dist = length(d);
                    float radius = age * 0.42;
                    float ring = exp(-pow((dist - radius) * 22.0, 2.0)) * (1.0 - age) * (1.0 - age);
                    slope += normalize(d + 1e-4) * ring * sign(dist - radius);
                    crest += ring;
                }
                return slope;
            }

            float4 Frag(Varyings IN) : SV_Target
            {
                SectionClip(IN.positionWS);

                float3 toCamera = _WorldSpaceCameraPos - IN.positionWS;
                float distance01 = saturate(length(toCamera) / 70.0);
                float3 viewDir = normalize(toCamera);

                float2 slope = Ripple(IN.positionWS.xz * _RippleScale, _Time.y * _RippleSpeed) * _RippleAmount;
                float crest;
                float2 rings = Rings(IN.positionWS.xz, _Time.y, crest) * _RingAmount * _FloodRain * (1.0 - distance01);
                slope += rings;
                // Far off the ripples fall below a pixel: calm them so the horizon does not sparkle.
                slope *= lerp(1.0, 0.35, distance01);
                float3 normal = normalize(float3(-slope.x, 1.0, -slope.y));

                float facing = saturate(dot(viewDir, normal));
                float fresnel = _Mirror + (1.0 - _Mirror) * pow(1.0 - facing, 4.0);
                float3 mirrored = reflect(-viewDir, normal);
                float3 sky = lerp(unity_FogColor.rgb, unity_AmbientSky.rgb, saturate(mirrored.y * 2.5)) * _SkyBoost;
                float3 deep = _DeepColor.rgb * (unity_AmbientSky.rgb * 3.0 + 0.05);
                float3 color = lerp(deep, sky, fresnel);

                Light sun = GetMainLight();
                color += sun.color * pow(saturate(dot(mirrored, sun.direction)), _SunPower) * _SunAmount;

                for (int i = 0; i < 4; i++)
                {
                    float3 toLamp = _FloodGlintPos[i].xyz - IN.positionWS;
                    float lampDistance = length(toLamp);
                    float reach = _FloodGlintPos[i].w;
                    float falloff = saturate(1.0 - lampDistance / max(reach, 0.01));
                    color += _FloodGlintCol[i].rgb * pow(saturate(dot(mirrored, toLamp / lampDistance)), _GlintPower) * falloff;
                }

                color += sky * crest * 0.35 * _FloodRain * (1.0 - distance01);
                color = MixFog(color, IN.fogFactor);
                float alpha = lerp(0.82, 1.0, fresnel);
                if (_Round > 0.5) alpha *= 1.0 - smoothstep(0.3, 0.5, length(IN.uv - 0.5));
                return float4(color, alpha);
            }
            ENDHLSL
        }
    }
}
