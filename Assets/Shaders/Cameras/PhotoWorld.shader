// How the rocket's camera sees the place. The main view draws the world as flat low-poly colour;
// this draws the very same objects, in the very same positions, as something closer to an aerial
// photograph: field parcels with crop rows, a gravel road with wheel tracks, a rusting sheet-metal
// roof, leafy trees, hard cool shadows and haze. It is never put on a material: the rocket
// camera's renderer (CamerasPhotoRenderer) swaps it in for every opaque object's shader, keeping
// each object's own colours, which is why its properties share names with Intro/CurvedLit.
Shader "Cameras/PhotoWorld"
{
    Properties
    {
        _BaseMap ("Texture", 2D) = "white" {}
        _BaseColor ("Tint", Color) = (1, 1, 1, 1)
        _VertexColorAmount ("Vertex Colour Amount", Range(0, 1)) = 0
        [HDR] _EmissionColor ("Emission", Color) = (0, 0, 0, 1)
        _Curvature ("Curvature", Vector) = (0, 0, 0, 0)
        _CurveOrigin ("Unbent Point", Vector) = (0, 0, 0, 0)
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        Pass
        {
            Name "Photo"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "../Intro/CurvedWorld.hlsl"

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                float4 _BaseColor;
                float4 _EmissionColor;
                float4 _Curvature;
                float4 _CurveOrigin;
                float _VertexColorAmount;
            CBUFFER_END

            // Where the road runs (it follows world X): its centre line and half width in world Z.
            static const float RoadCentreZ = -2.55;
            static const float RoadHalfWidth = 1.35;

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
                float3 flatWS : TEXCOORD3;      // where it is before the world is bent
                float fogFactor : TEXCOORD4;
            };

            float Hash2(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
            float Hash3(float3 p) { return frac(sin(dot(p, float3(127.1, 311.7, 74.7))) * 43758.5453); }

            float Noise2(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash2(i), Hash2(i + float2(1, 0)), f.x), lerp(Hash2(i + float2(0, 1)), Hash2(i + float2(1, 1)), f.x), f.y);
            }

            float Noise3(float3 p)
            {
                float3 i = floor(p), f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float a = lerp(lerp(Hash3(i), Hash3(i + float3(1, 0, 0)), f.x), lerp(Hash3(i + float3(0, 1, 0)), Hash3(i + float3(1, 1, 0)), f.x), f.y);
                float b = lerp(lerp(Hash3(i + float3(0, 0, 1)), Hash3(i + float3(1, 0, 1)), f.x), lerp(Hash3(i + float3(0, 1, 1)), Hash3(i + float3(1, 1, 1)), f.x), f.y);
                return lerp(a, b, f.z);
            }

            float Fbm2(float2 p)
            {
                return Noise2(p) * 0.5 + Noise2(p * 2.07 + 13.1) * 0.25 + Noise2(p * 4.3 + 5.7) * 0.15 + Noise2(p * 9.1 + 2.2) * 0.1;
            }

            Varyings Vert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                float3 flatWS = TransformObjectToWorld(IN.positionOS.xyz);
                // The photograph is of flat country: the main view's gentle bend is left out, so the land
                // meets the far ground cleanly all the way to the horizon.
                float3 positionWS = flatWS;
                OUT.flatWS = flatWS;
                OUT.positionWS = positionWS;
                OUT.positionCS = TransformWorldToHClip(positionWS);
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                float4 vertexColor = float4(SRGBToLinear(IN.color.rgb), IN.color.a);
                OUT.color = lerp(float4(1, 1, 1, 1), vertexColor, _VertexColorAmount);
                OUT.uv = TRANSFORM_TEX(IN.uv, _BaseMap);
                OUT.fogFactor = ComputeFogFactor(OUT.positionCS.z);
                return OUT;
            }

            // The land from above: parcels of pasture, hay and crop, each with its own colour and rows.
            float3 Farmland(float2 p, float3 flatColor)
            {
                float2 warped = p + (float2(Noise2(p * 0.045), Noise2(p * 0.045 + 31.0)) - 0.5) * 9.0;
                float2 parcel = warped / float2(21.0, 15.0);
                float2 cell = floor(parcel), inCell = frac(parcel);
                float kind = Hash2(cell + 3.0);
                float shade = Hash2(cell + 17.0);

                float3 pasture = lerp(float3(0.07, 0.125, 0.03), float3(0.17, 0.2, 0.05), shade);
                float3 hay = lerp(float3(0.3, 0.25, 0.1), float3(0.4, 0.33, 0.15), shade);
                float3 crop = lerp(float3(0.035, 0.085, 0.025), float3(0.075, 0.14, 0.035), shade);
                float3 color = kind < 0.45 ? pasture : (kind < 0.72 ? crop : hay);

                // rows: tractor lines in hay and crop, fainter mowing lines in pasture
                float2 along = Hash2(cell + 29.0) < 0.5 ? float2(1.0, 0.12) : float2(0.1, 1.0);
                float rows = sin(dot(warped, normalize(along)) * (kind < 0.45 ? 2.2 : 7.5));
                color *= 1.0 + rows * (kind < 0.45 ? 0.05 : 0.2);

                // the worn line where one parcel meets the next
                float2 toEdge = min(inCell, 1.0 - inCell) * float2(21.0, 15.0);
                float edge = 1.0 - smoothstep(0.15, 0.6, min(toEdge.x, toEdge.y) + (Noise2(p * 0.9) - 0.5) * 0.3);
                color = lerp(color, float3(0.035, 0.05, 0.02), edge * 0.8);

                // patchiness: thin dry places and lusher ones
                float patch = Fbm2(p * 0.11);
                color = lerp(color, color * float3(1.25, 1.15, 0.8), smoothstep(0.55, 0.8, patch));
                color *= 0.82 + 0.36 * Fbm2(p * 0.9);
                color *= 0.8 + 0.4 * Noise2(p * 14.0);
                color *= 0.85 + 0.3 * Hash2(floor(p * 28.0));     // blades and stubble

                // stay related to what the place looks like in the main view
                float grey = dot(flatColor, float3(0.3, 0.55, 0.15));
                return color * lerp(1.0, 0.75 + grey * 0.9, 0.2);
            }

            float3 Dirt(float2 p, float inRoad)
            {
                float3 color = lerp(float3(0.27, 0.215, 0.15), float3(0.36, 0.31, 0.24), Fbm2(p * 0.7));
                // two wheel tracks, paler and packed down, with a strip of weeds between
                float across = (p.y - RoadCentreZ);
                float track = exp(-pow((abs(across) - 0.55) / 0.2, 2.0));
                color = lerp(color, float3(0.43, 0.39, 0.32), track * 0.55 * inRoad);
                float weeds = exp(-pow(across / 0.22, 2.0)) * smoothstep(0.4, 0.62, Noise2(p * float2(0.6, 3.0)));
                color = lerp(color, float3(0.16, 0.19, 0.07), weeds * 0.7 * inRoad);
                color *= 0.85 + 0.3 * Noise2(p * 11.0);        // gravel
                return color;
            }

            float4 Frag(Varyings IN) : SV_Target
            {
                float3 flatColor = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv).rgb * _BaseColor.rgb * IN.color.rgb;
                float3 normalWS = normalize(IN.normalWS);
                float3 p = IN.flatWS;
                float up = smoothstep(0.86, 0.96, normalWS.y);

                float green = saturate((flatColor.g - max(flatColor.r, flatColor.b)) * 8.0);
                float brown = saturate((flatColor.r - flatColor.g) * 8.0) * saturate(1.0 - (flatColor.r - flatColor.g * 2.2) * 8.0);
                float red = saturate((flatColor.r - flatColor.g * 2.0) * 6.0);

                // everything else: the object's own colour, weathered and uneven
                float3 albedo = flatColor * (0.78 + 0.44 * Noise3(p * 3.1)) * (0.9 + 0.2 * Noise3(p * 17.0));
                float grey = dot(albedo, float3(0.3, 0.59, 0.11));
                albedo = lerp(grey.xxx, albedo, 0.72);

                // foliage: clumps of light and dark leaves
                float leaves = Noise3(p * 5.5) * 0.6 + Noise3(p * 13.0) * 0.4;
                float3 foliage = lerp(float3(0.03, 0.065, 0.025), float3(0.14, 0.2, 0.06), leaves * leaves * 1.4);
                albedo = lerp(albedo, foliage, green * (1.0 - up) * 0.85);

                // sheet-metal roof: ribs, faded paint, rust creeping in from the edges
                float ribs = sin(p.x * 38.0) * 0.5 + 0.5;
                float rust = smoothstep(0.45, 0.75, Fbm2(p.xz * 1.6 + 7.0) + Noise2(p.xz * float2(9.0, 0.8)) * 0.25);
                float3 roof = lerp(float3(0.3, 0.085, 0.07), float3(0.36, 0.13, 0.1), Noise2(p.xz * 2.0)) * (0.86 + 0.14 * ribs);
                roof = lerp(roof, float3(0.2, 0.1, 0.05), rust * 0.75);
                // ground level rises toward the far hills
                float onGround = step(p.y, -4.55 + max(0.0, abs(p.z) - 10.0) * 0.25);
                albedo = lerp(albedo, roof, saturate((red + brown) * 3.0) * up * (1.0 - onGround) * step(-3.6, p.y));

                // the ground
                float inRoad = (1.0 - smoothstep(RoadHalfWidth - 0.35, RoadHalfWidth + 0.25, abs(p.z - RoadCentreZ) + (Noise2(p.xz * 1.3) - 0.5) * 0.7)) * step(p.y, -4.55);
                float3 land = Farmland(p.xz, flatColor);
                float3 dirt = Dirt(p.xz, inRoad);
                float3 ground = lerp(land, dirt, max(inRoad, brown * 0.85));
                albedo = lerp(albedo, ground, up * max(onGround, saturate(green * 4.0) * step(p.y, -4.2)));

                // sun, and hard cool shadow
                Light light = GetMainLight(TransformWorldToShadowCoord(IN.positionWS));
                float ndl = saturate(dot(normalWS, light.direction));
                float3 skyLight = max(SampleSH(normalWS), 0.0);
                float3 lit = albedo * (light.color * ndl * light.shadowAttenuation * 1.6 + skyLight * float3(0.3, 0.37, 0.5));

                float3 viewDir = normalize(GetWorldSpaceViewDir(IN.positionWS));
                float gloss = pow(saturate(dot(normalWS, normalize(light.direction + viewDir))), 40.0) * light.shadowAttenuation;
                lit += light.color * gloss * 0.25 * red * up * (1.0 - rust);

                lit += _EmissionColor.rgb;

                // air between the camera and the ground
                float far = length(IN.positionWS - _WorldSpaceCameraPos);
                lit = lerp(lit, float3(0.55, 0.62, 0.7), 1.0 - exp(-far * 0.0042));
                lit = MixFog(lit, IN.fogFactor);
                return float4(lit, 1.0);
            }
            ENDHLSL
        }
    }
}
