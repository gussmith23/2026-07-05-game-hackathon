// A thunderhead shaded by the scene's real light, so the same cloud works by day and by night.
//
// The dark between the lobes is not painted on. It comes from two things: each lobe turning away
// from the sun or moon, and how much open sky a point can see (baked into the model), which dims
// the places that are buried between lobes.
// Light from the storm's sources (see LightningFlicker) is treated as coming from inside or behind
// the cloud: it glows through around the source, strongest where the cloud is thinnest.
//
// Vertex colour, baked into the model:
//   R: 0 = deep crease, 0.5 = flat, 1 = crown of a lobe (used only for the glow from inside)
//   G: how much open sky the point sees, 0 = buried, 1 = out in the open
Shader "Dream/ThunderheadLit"
{
    Properties
    {
        _Albedo ("Cloud Colour", Color) = (0.95, 0.96, 1, 1)
        _Wrap ("Softness Of The Light's Edge", Range(0, 1)) = 0.45
        _Occlusion ("Shade Between Lobes", Range(0, 1)) = 0.5
        _BaseDark ("Darkness Of The Flat Base", Range(0, 1)) = 0.45
        _BaseY ("World Height Of Cloud Bases", Float) = 5
        _TopY ("World Height Of Cloud Tops", Float) = 100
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
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Albedo;
                float _Wrap;
                float _Occlusion;
                float _BaseDark;
                float _BaseY;
                float _TopY;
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
                float2 baked : TEXCOORD2;       // x = crown, y = open sky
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
                OUT.baked = IN.color.rg;
                OUT.fogFactor = ComputeFogFactor(OUT.positionCS.z);
                return OUT;
            }

            float4 Frag(Varyings IN) : SV_Target
            {
                float3 normalWS = normalize(IN.normalWS);
                float3 toCamera = normalize(_WorldSpaceCameraPos - IN.positionWS);
                float facingCamera = saturate(dot(normalWS, toCamera));
                float thin = 1.0 - smoothstep(0.25, 0.8, IN.baked.x);     // 1 in creases, 0 on fat crowns
                float openSky = lerp(1.0, IN.baked.y, _Occlusion);

                // Sun or moon: each lobe has a lit side and a shaded side, with a soft edge between.
                Light sun = GetMainLight();
                float towardLight = dot(normalWS, sun.direction);
                float lit = saturate((towardLight + _Wrap) / (1.0 + _Wrap));
                lit *= lit;
                float3 direct = sun.color * lit * lerp(1.0, openSky, 0.6);
                float3 ambient = max(SampleSH(normalWS), 0.0) * openSky;

                float height = saturate((IN.positionWS.y - _BaseY) / max(_TopY - _BaseY, 0.001));
                float baseShade = lerp(1.0 - _BaseDark, 1.0, smoothstep(0.0, 0.45, height));
                float3 color = _Albedo.rgb * (direct + ambient) * baseShade;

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
