// Simple flat-colour lit shader (vertex colour * tint * optional texture) with the curved-world
// vertex bend, main-light shadows and fog. Used by everything in the driving intro so the whole
// world bends together. Curvature lives on the material: the intro's materials are variants of
// one parent material, so changing it there changes it everywhere.
Shader "Intro/CurvedLit"
{
    Properties
    {
        _BaseMap ("Texture", 2D) = "white" {}
        _BaseColor ("Tint", Color) = (1, 1, 1, 1)
        _VertexColorAmount ("Vertex Colour Amount", Range(0, 1)) = 1
        _ShadowColor ("Shadow Tint", Color) = (0.42, 0.40, 0.62, 1)
        _RimColor ("Sun Rim Colour", Color) = (1.0, 0.62, 0.32, 1)
        _RimAmount ("Sun Rim Amount", Range(0, 2)) = 0.35
        [HDR] _EmissionColor ("Emission", Color) = (0, 0, 0, 1)
        _Curvature ("Curvature (X: along world Z, Y: along world X)", Vector) = (0.0005, 0.0002, 0, 0)
        _CurveOrigin ("Unbent Point (world X, Z)", Vector) = (0, 0, 0, 0)
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
        #include "CurvedWorld.hlsl"

        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            float4 _BaseColor;
            float4 _ShadowColor;
            float4 _RimColor;
            float4 _EmissionColor;
            float4 _Curvature;
            float4 _CurveOrigin;
            float _VertexColorAmount;
            float _RimAmount;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 color : COLOR;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float4 color : COLOR;
                float2 uv : TEXCOORD2;
                float fogFactor : TEXCOORD3;
            };

            Varyings Vert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                float3 positionWS = BendWorldPosition(TransformObjectToWorld(IN.positionOS.xyz), _Curvature.xy, _CurveOrigin.xy);
                OUT.positionWS = positionWS;
                OUT.positionCS = TransformWorldToHClip(positionWS);
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                // Vertex colours are authored in sRGB (Blender / the ground generator).
                float4 vertexColor = float4(SRGBToLinear(IN.color.rgb), IN.color.a);
                OUT.color = lerp(float4(1, 1, 1, 1), vertexColor, _VertexColorAmount);
                OUT.uv = TRANSFORM_TEX(IN.uv, _BaseMap);
                OUT.fogFactor = ComputeFogFactor(OUT.positionCS.z);
                return OUT;
            }

            float4 Frag(Varyings IN) : SV_Target
            {
                SectionClip(IN.positionWS);
                float3 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv).rgb * _BaseColor.rgb * IN.color.rgb;
                float3 normalWS = normalize(IN.normalWS);

                Light light = GetMainLight(TransformWorldToShadowCoord(IN.positionWS));
                float ndl = saturate(dot(normalWS, light.direction));
                float lit = ndl * light.shadowAttenuation;

                // Shadowed side keeps a cool tint rather than going black: reads as dawn skylight.
                // The tint and the rim follow how much light there is, so a scene with almost no
                // sun or moon really is dark (and they come back for an instant in a lightning flash).
                float lightLevel = saturate(dot(light.color, float3(0.5, 0.5, 0.5)));
                float3 ambient = SampleSH(normalWS) + _ShadowColor.rgb * 0.35 * lightLevel;
                float3 color = albedo * (ambient + light.color * lit);

                // Lamps, a fuse, a rocket's flame.
                #if defined(_ADDITIONAL_LIGHTS)
                uint lampCount = GetAdditionalLightsCount();
                for (uint lampIndex = 0u; lampIndex < lampCount; lampIndex++)
                {
                    Light lamp = GetAdditionalLight(lampIndex, IN.positionWS);
                    color += albedo * lamp.color * lamp.distanceAttenuation * saturate(dot(normalWS, lamp.direction) * 0.8 + 0.2);
                }
                #endif

                // Warm rim on silhouettes facing the low sun.
                float3 viewDirWS = normalize(GetWorldSpaceViewDir(IN.positionWS));
                float rim = pow(1.0 - saturate(dot(viewDirWS, normalWS)), 3.0) * saturate(dot(-viewDirWS, light.direction) * 0.5 + 0.5);
                color += _RimColor.rgb * rim * _RimAmount * light.shadowAttenuation * lightLevel;

                color += _EmissionColor.rgb;
                color = MixFog(color, IN.fogFactor);
                return float4(color, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0

            HLSLPROGRAM
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct ShadowVaryings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
            };

            ShadowVaryings ShadowVert(Attributes IN)
            {
                UNITY_SETUP_INSTANCE_ID(IN);
                float3 positionWS = BendWorldPosition(TransformObjectToWorld(IN.positionOS.xyz), _Curvature.xy, _CurveOrigin.xy);
                float3 normalWS = TransformObjectToWorldNormal(IN.normalOS);
                float4 positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, _LightDirection));
                #if UNITY_REVERSED_Z
                    positionCS.z = min(positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #else
                    positionCS.z = max(positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                ShadowVaryings OUT;
                OUT.positionCS = positionCS;
                OUT.positionWS = positionWS;
                return OUT;
            }

            float4 ShadowFrag(ShadowVaryings IN) : SV_Target
            {
                SectionClip(IN.positionWS);
                return 0;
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
            #pragma multi_compile_instancing

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct DepthVaryings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
            };

            DepthVaryings DepthVert(Attributes IN)
            {
                UNITY_SETUP_INSTANCE_ID(IN);
                DepthVaryings OUT;
                OUT.positionWS = BendWorldPosition(TransformObjectToWorld(IN.positionOS.xyz), _Curvature.xy, _CurveOrigin.xy);
                OUT.positionCS = TransformWorldToHClip(OUT.positionWS);
                return OUT;
            }

            float4 DepthFrag(DepthVaryings IN) : SV_Target
            {
                SectionClip(IN.positionWS);
                return 0;
            }
            ENDHLSL
        }
    }
}
