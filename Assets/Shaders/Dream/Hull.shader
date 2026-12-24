// The thing in the clouds: plates of black glass, like obsidian. Almost no colour of its own; it
// is read by the cold light it catches along edges turned away from the viewer and by a tight
// glint from the moon. Rust is only an accent: streaks and a few patches where the model asks
// for it (vertex colour G), broken up by noise. It stays a black silhouette against lightning.
Shader "Dream/Hull"
{
    Properties
    {
        _MetalColor ("Black Glass", Color) = (0.012, 0.013, 0.018, 1)
        _RustColor ("Rust", Color) = (0.32, 0.12, 0.05, 1)
        _RustAmount ("Rust Amount", Range(0, 2)) = 0.5
        _RustScale ("Rust Patch Scale", Range(0.01, 2)) = 0.22
        _SheenAmount ("Light Caught On Edges", Range(0, 4)) = 1
        _SheenPower ("Edge Light Tightness", Range(0.5, 8)) = 4
        [HDR] _EdgeColor ("Edge Light Colour", Color) = (0.55, 0.68, 1, 1)
        _Glint ("Glint From The Moon", Range(0, 4)) = 1.2
        _SelfLight ("Own Faint Light", Range(0, 2)) = 0.5
        [HDR] _SkyGlow ("Light Caught From The Clouds", Color) = (0.25, 0.1, 0.35, 1)
        _Presence ("Presence (0 = only a black shape, 1 = fully seen)", Range(0, 1)) = 1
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

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _MetalColor;
                float4 _RustColor;
                float4 _SkyGlow;
                float _RustAmount;
                float _RustScale;
                float _SheenAmount;
                float _SheenPower;
                float4 _EdgeColor;
                float _Glint;
                float _SelfLight;
                float _Presence;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float4 color : COLOR; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 positionOS : TEXCOORD2;
                float4 color : COLOR;
                float fogFactor : TEXCOORD3;
            };

            float Hash(float3 p)
            {
                p = frac(p * 0.3183099 + 0.1);
                p *= 17.0;
                return frac(p.x * p.y * p.z * (p.x + p.y + p.z));
            }

            float Noise(float3 x)
            {
                float3 i = floor(x);
                float3 f = frac(x);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(lerp(Hash(i), Hash(i + float3(1, 0, 0)), f.x), lerp(Hash(i + float3(0, 1, 0)), Hash(i + float3(1, 1, 0)), f.x), f.y),
                            lerp(lerp(Hash(i + float3(0, 0, 1)), Hash(i + float3(1, 0, 1)), f.x), lerp(Hash(i + float3(0, 1, 1)), Hash(i + float3(1, 1, 1)), f.x), f.y), f.z);
            }

            Varyings Vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionWS = TransformObjectToWorld(IN.positionOS.xyz);
                OUT.positionOS = IN.positionOS.xyz;
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.positionCS = TransformWorldToHClip(OUT.positionWS);
                OUT.color = IN.color;
                OUT.fogFactor = ComputeFogFactor(OUT.positionCS.z);
                return OUT;
            }

            float4 Frag(Varyings IN) : SV_Target
            {
                float3 normalWS = normalize(IN.normalWS);
                float3 viewDir = normalize(GetWorldSpaceViewDir(IN.positionWS));

                // Rust: streaky (stretched down the hull) and patchy, heavier where the model says so.
                float3 p = IN.positionOS * _RustScale;
                float streaks = Noise(float3(p.x * 3.0, p.y * 0.35, p.z * 3.0));
                float patches = Noise(p * 0.6) * 0.6 + Noise(p * 2.3) * 0.4;
                float rust = saturate((patches * 0.75 + streaks * 0.45 + IN.color.g * 0.25 - 1.02) * 5.0 * _RustAmount);    // sparse: only where patch and streak coincide

                float tone = 0.6 + 0.8 * IN.color.r;        // plates differ slightly in blackness
                float3 albedo = lerp(_MetalColor.rgb * tone, _RustColor.rgb * (0.6 + 0.5 * streaks), rust);

                Light light = GetMainLight();
                float ndl = saturate(dot(normalWS, light.direction));
                float3 color = albedo * (SampleSH(normalWS) + light.color * ndl + _SelfLight) * _Presence;

                // What the glowing clouds throw onto it, from above and the sides.
                color += albedo * _SkyGlow.rgb * (0.4 + 0.6 * saturate(normalWS.y + 0.6)) * 4.0 * _Presence;

                // Glass, not rust, is glossy: cold light along surfaces seen edge-on, and a tight glint.
                float gloss = (1.0 - rust) * _Presence;
                float fresnel = 1.0 - saturate(dot(normalWS, viewDir));
                // The seam down the middle is a square bar seen side-on, so it would catch far more of
                // this than the flat plates; hold it back to match them.
                float offSeam = lerp(0.12, 1.0, smoothstep(1.3, 1.7, abs(IN.positionOS.x)));
                color += _EdgeColor.rgb * pow(fresnel, _SheenPower) * _SheenAmount * (0.5 + 0.5 * tone) * gloss * offSeam;
                float3 halfway = normalize(light.direction + viewDir);
                color += light.color * pow(saturate(dot(normalWS, halfway)), 90.0) * _Glint * gloss;

                color = MixFog(color, IN.fogFactor);
                return float4(color, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma vertex DepthVert
            #pragma fragment DepthFrag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float4 DepthVert(float4 positionOS : POSITION) : SV_POSITION { return TransformObjectToHClip(positionOS.xyz); }
            float DepthFrag() : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
