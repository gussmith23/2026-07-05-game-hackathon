// A thunderhead: a defined shape that looks solid until light gets inside it.
//
// By moonlight it is shaded like a matte solid (dark flat base, paler crowns, dark creases).
// Light from the storm's sources (see LightningFlicker) is treated as coming from inside or
// behind the cloud, so it does not care which way the surface faces: it glows through the cloud
// around the source, strongest in the creases and at the rims where the cloud is thinnest, and
// leaves the fat lobes as darker shapes against it.
//
// Vertex colour R, baked into the model: 0 = deep crease, 0.5 = flat, 1 = crown of a lobe.
Shader "Dream/Thunderhead"
{
    Properties
    {
        _ShadeColor ("Base / Shadow Colour", Color) = (0.03, 0.035, 0.06, 1)
        _LitColor ("Moonlit Crown Colour", Color) = (0.3, 0.33, 0.45, 1)
        _BaseY ("World Height Of Cloud Bases", Float) = 5
        _TopY ("World Height Of Cloud Tops", Float) = 100
        _Crevice ("Crease Darkness", Range(0, 1)) = 0.7
        _EdgeSoft ("Edge Softness", Range(0.001, 0.6)) = 0.12

        [Header(Light from inside)]
        _Glow ("Glow Through The Cloud", Range(0, 4)) = 1
        _ThinBoost ("Extra Glow In Creases", Range(0, 2)) = 0.8
        _RimAmount ("Extra Glow At Rims", Range(0, 4)) = 1.2
        _RimPower ("Rim Tightness", Range(0.5, 8)) = 2.5
        _Absorb ("Light Lost Per Unit Of Cloud In Front Of It", Range(0, 0.3)) = 0.03

        [Header(Slow billowing)]
        _BillowAmount ("Amount (model units)", Float) = 0.15
        _BillowScale ("Scale", Float) = 0.12
        _BillowSpeed ("Speed", Float) = 0.25
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-20" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite On
        Cull Back

        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _ShadeColor;
                float4 _LitColor;
                float _BaseY;
                float _TopY;
                float _Crevice;
                float _EdgeSoft;
                float _Glow;
                float _ThinBoost;
                float _RimAmount;
                float _RimPower;
                float _Absorb;
                float _BillowAmount;
                float _BillowScale;
                float _BillowSpeed;
            CBUFFER_END

            #define STORM_LIGHTS 8
            float4 _StormLightPos[STORM_LIGHTS];     // xyz = world position, w = radius
            float4 _StormLightColor[STORM_LIGHTS];   // rgb = colour * current brightness

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float4 color : COLOR; };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float crown : TEXCOORD2;
                float fogFactor : TEXCOORD3;
            };

            Varyings Vert(Attributes IN)
            {
                Varyings OUT;
                float3 p = IN.positionOS.xyz;
                float t = _Time.y * _BillowSpeed;
                float swell = sin(p.x * _BillowScale + t) * sin(p.y * _BillowScale * 1.3 + t * 0.7) * sin(p.z * _BillowScale * 0.9 - t * 1.1);
                p += IN.normalOS * swell * _BillowAmount * saturate(p.y * 0.5);    // the flat base stays put
                OUT.positionWS = TransformObjectToWorld(p);
                OUT.positionCS = TransformWorldToHClip(OUT.positionWS);
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.crown = IN.color.r;
                OUT.fogFactor = ComputeFogFactor(OUT.positionCS.z);
                return OUT;
            }

            float4 Frag(Varyings IN) : SV_Target
            {
                float3 normalWS = normalize(IN.normalWS);
                float3 toCamera = normalize(_WorldSpaceCameraPos - IN.positionWS);
                float facingCamera = saturate(dot(normalWS, toCamera));
                float open = smoothstep(0.1, 0.6, IN.crown);            // 0 in creases, 1 on open surface
                float thin = 1.0 - smoothstep(0.25, 0.8, IN.crown);     // 1 in creases, 0 on fat crowns

                // By moonlight: a matte solid.
                float height = saturate((IN.positionWS.y - _BaseY) / max(_TopY - _BaseY, 0.001));
                float skyward = saturate(normalWS.y * 0.6 + 0.4);
                float3 color = lerp(_ShadeColor.rgb, _LitColor.rgb, skyward * lerp(0.25, 1.0, height));
                color *= lerp(1.0 - _Crevice, 1.0, open);

                // Lit from inside: glows through, whatever way the surface faces.
                float rim = pow(1.0 - facingCamera, _RimPower) * _RimAmount;
                for (int i = 0; i < STORM_LIGHTS; i++)
                {
                    float3 toLight = _StormLightPos[i].xyz - IN.positionWS;
                    float d = length(toLight) / max(_StormLightPos[i].w, 0.001);
                    float falloff = exp(-1.5 * d * d);      // a pool of light around the source, not the whole cloud
                    float inFront = max(0.0, _StormLightPos[i].z - IN.positionWS.z);
                    float through = exp(-inFront * _Absorb);
                    color += _StormLightColor[i].rgb * falloff * through * _Glow * (0.3 + thin * _ThinBoost + rim);
                }

                color = MixFog(color, IN.fogFactor);
                return float4(color, smoothstep(0.0, _EdgeSoft, facingCamera));
            }
            ENDHLSL
        }
    }
}
