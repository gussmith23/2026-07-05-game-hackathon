// A cloud made of vapour, not a surface. Drawn on a box; each pixel's ray is marched through a
// density field inside it, and light is absorbed and scattered along the way. Where the vapour is
// thick it blocks the light and reads as solid; where it is thin (edges, wisps) light gets through.
//
// The density field is the cloud's overall shape (a 3D texture: 0.5 = its surface, rising to 1
// _Band model units inside it) pushed in and out by drifting noise, so the edge billows and bits
// of it thin out and trail away.
//
// Put it on a unit cube whose scale is _ModelSize times the cloud's overall scale. The camera must
// be outside the box.
Shader "Dream/CloudVolume"
{
    Properties
    {
        [NoScaleOffset] _ShapeTex ("Shape (3D)", 3D) = "black" {}
        [NoScaleOffset] _NoiseTex ("Noise (3D)", 3D) = "gray" {}
        [HideInInspector] _ModelSize ("Size Of The Volume (model units)", Vector) = (70, 42, 41, 0)
        [HideInInspector] _Band ("Shape Texture Range (model units)", Float) = 6

        [Header(Vapour)]
        _Density ("Thickness Of The Vapour", Range(0.02, 3)) = 0.7
        _EdgeSoft ("Softness Of The Edge", Range(0.05, 8)) = 1.2
        _Billow ("Big Billows Push The Edge In And Out", Range(0, 6)) = 2.5
        _BillowScale ("Size Of The Billows (smaller = bigger)", Range(0.005, 0.2)) = 0.025
        _Wisp ("Wisps Eat Into The Edge", Range(0, 8)) = 2
        _WispScale ("Size Of The Wisps (smaller = bigger)", Range(0.02, 0.6)) = 0.075
        _Drift ("Roil Speed", Range(0, 4)) = 1
        _RoilTravel ("How Far A Billow Rises Before It Fades", Range(0, 1.5)) = 0.4

        [Header(Sun or moon)]
        _Albedo ("Cloud Colour", Color) = (1, 1, 1, 1)
        _Shadow ("How Much The Cloud Shades Itself", Range(0, 3)) = 1
        _Scatter ("Light Bleeding Through The Shade", Range(0, 1)) = 0.35
        _Forward ("Bright Rim Toward The Light", Range(0, 1)) = 0.25
        _Ambient ("Sky Light", Range(0, 3)) = 1
        _DepthHaze ("Parts Further In Sink Into Haze", Range(0, 0.08)) = 0
        _HazeColor ("Haze Colour", Color) = (0.01, 0.012, 0.025, 1)

        [Header(Light from inside)]
        _Glow ("Storm Light", Range(0, 6)) = 1.5
        _GlowAbsorb ("How Much The Cloud Blocks It", Range(0, 3)) = 0.6

        [Header(Quality)]
        _Steps ("Steps Through The Cloud", Range(16, 96)) = 56
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-20" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Blend One OneMinusSrcAlpha
        ZWrite Off
        Cull Back

        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma target 3.5

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            TEXTURE3D(_ShapeTex); SAMPLER(sampler_linear_clamp);
            TEXTURE3D(_NoiseTex); SAMPLER(sampler_linear_repeat);

            CBUFFER_START(UnityPerMaterial)
                float4 _ModelSize;
                float _Band;
                float _Density;
                float _EdgeSoft;
                float _Billow;
                float _BillowScale;
                float _Wisp;
                float _WispScale;
                float _Drift;
                float _RoilTravel;
                float4 _Albedo;
                float _Shadow;
                float _Scatter;
                float _Forward;
                float _Ambient;
                float _DepthHaze;
                float4 _HazeColor;
                float _Glow;
                float _GlowAbsorb;
                float _Steps;
            CBUFFER_END

            #define STORM_LIGHTS 8
            #define MAX_STEPS 96
            float4 _StormLightPos[STORM_LIGHTS];     // xyz = world position, w = radius
            float4 _StormLightColor[STORM_LIGHTS];   // rgb = colour * current brightness

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; };

            Varyings Vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionWS = TransformObjectToWorld(IN.positionOS.xyz);
                OUT.positionCS = TransformWorldToHClip(OUT.positionWS);
                return OUT;
            }

            // How far inside the cloud's overall shape a point is, in model units (negative = outside).
            float Shape(float3 uvw)
            {
                return (SAMPLE_TEXTURE3D_LOD(_ShapeTex, sampler_linear_clamp, uvw, 0).r - 0.5) * 2.0 * _Band;
            }

            // Vapour at a point, 0..1 (before _Density). detail = also apply the noise.
            float Vapour(float3 uvw, bool detail)
            {
                float inside = Shape(uvw);
                if (inside + _Billow <= 0.0) return 0.0;
                if (detail)
                {
                    float3 pm = uvw * _ModelSize.xyz;
                    // Roiling in place. The billows rise through the cloud's fixed overall shape in two
                    // overlapping waves: each wave drifts up for one cycle, fades out and starts again
                    // somewhere new, so the surface keeps turning over but the cloud never travels.
                    float cycle = _Time.y * _Drift * 0.08;
                    float phase0 = frac(cycle), phase1 = frac(cycle + 0.5);
                    float3 rise = float3(0.15, 1.0, 0.1) * _RoilTravel;
                    float3 q = pm * _BillowScale;
                    float big0 = SAMPLE_TEXTURE3D_LOD(_NoiseTex, sampler_linear_repeat, q - rise * phase0 + floor(cycle) * float3(0.37, 0.13, 0.71), 0).r;
                    float big1 = SAMPLE_TEXTURE3D_LOD(_NoiseTex, sampler_linear_repeat, q - rise * phase1 + floor(cycle + 0.5) * float3(0.61, 0.29, 0.43) + 0.5, 0).r;
                    float w0 = 1.0 - abs(1.0 - 2.0 * phase0);
                    float big = 0.5 + (lerp(big1, big0, w0) - 0.5) / sqrt(w0 * w0 + (1.0 - w0) * (1.0 - w0));   // keep the contrast while blending
                    // The wisps slide faster, and are dragged about by the billows.
                    float t = _Time.y * _Drift;
                    float fine = SAMPLE_TEXTURE3D_LOD(_NoiseTex, sampler_linear_repeat, pm * _WispScale + float3(0.37 + t * 0.011, 0.11 - t * 0.022, 0.73 + t * 0.007) + (big - 0.5) * 0.2, 0).r;
                    inside += (big - 0.5) * 2.0 * _Billow;
                    inside += (fine - 0.62) * 2.0 * _Wisp;      // mostly eats in, a little pushes out
                    inside = min(inside, pm.y - 1.4 + (fine - 0.5) * 1.5);      // the base stays flat, only slightly ragged
                }
                return smoothstep(0.0, _EdgeSoft, inside);
            }

            float4 Frag(Varyings IN) : SV_Target
            {
                float3 roWS = _WorldSpaceCameraPos;
                float3 rdWS = normalize(IN.positionWS - roWS);
                // the box is a unit cube in object space; t stays in world units
                float3 ro = mul(unity_WorldToObject, float4(roWS, 1.0)).xyz;
                float3 rd = mul((float3x3)unity_WorldToObject, rdWS);
                float3 inv = 1.0 / (abs(rd) < 1e-6 ? 1e-6 : rd);
                float3 a = (-0.5 - ro) * inv, b = (0.5 - ro) * inv;
                float3 tmin = min(a, b), tmax = max(a, b);
                float t0 = max(max(tmin.x, tmin.y), max(tmin.z, 0.0));
                float t1 = min(tmax.x, min(tmax.y, tmax.z));
                // Stop at whatever solid thing is inside the cloud (the hull, the rocket). Needs the
                // render pipeline's Depth Texture to be on.
                float2 screenUV = IN.positionCS.xy / _ScaledScreenParams.xy;
                float sceneEye = LinearEyeDepth(SampleSceneDepth(screenUV), _ZBufferParams);
                float3 cameraForward = -UNITY_MATRIX_V[2].xyz;
                t1 = min(t1, sceneEye / max(dot(rdWS, cameraForward), 1e-4));
                if (t1 <= t0) return 0;

                float worldPerModel = length(unity_ObjectToWorld._m00_m10_m20) / _ModelSize.x;
                int steps = (int)clamp(_Steps, 8.0, (float)MAX_STEPS);
                // One fixed step length for the whole cloud (its diagonal split into the step count), so the
                // sampling does not change as the camera moves and the box is crossed at a different slant.
                float3 boxWorld = float3(length(unity_ObjectToWorld._m00_m10_m20), length(unity_ObjectToWorld._m01_m11_m21), length(unity_ObjectToWorld._m02_m12_m22));
                float stepWS = length(boxWorld) / steps;
                float stepModel = stepWS / worldPerModel;
                float jitter = InterleavedGradientNoise(IN.positionCS.xy, 0);

                Light sun = GetMainLight();
                float3 sunUvw = mul((float3x3)unity_WorldToObject, sun.direction) * worldPerModel;   // uvw moved per model unit toward the sun
                float cosSun = dot(rdWS, sun.direction);
                const float g = 0.6;
                float forward = (1.0 - g * g) / pow(max(1.0 + g * g - 2.0 * g * cosSun, 1e-4), 1.5);
                float phase = lerp(1.0, forward, _Forward);
                float3 skyLight = max(SampleSH(float3(0, 1, 0)), 0.0) * _Ambient;
                float3 groundLight = max(SampleSH(float3(0, -1, 0)), 0.0) * _Ambient;

                float3 color = 0;
                float through = 1.0;        // how much of what lies behind is still visible
                float t = t0 + jitter * stepWS;
                bool inClear = true;
                for (int i = 0; i < MAX_STEPS; i++)
                {
                    if (t >= t1 || through < 0.015) break;
                    float3 uvw = ro + rd * t + 0.5;
                    float vapour = Vapour(uvw, true);
                    if (vapour <= 0.001) { inClear = true; t += stepWS; continue; }
                    if (inClear)
                    {
                        // Coming out of clear air into vapour: find where the edge really is, not where
                        // this step happened to land. Without this the cloud's surface depends on where
                        // the camera is and seems to slide as the camera moves.
                        float lo = t - stepWS, hi = t;
                        for (int k = 0; k < 4; k++)
                        {
                            float mid = 0.5 * (lo + hi);
                            if (Vapour(ro + rd * mid + 0.5, true) > 0.001) hi = mid; else lo = mid;
                        }
                        t = max(hi, t0);
                        uvw = ro + rd * t + 0.5;
                        vapour = Vapour(uvw, true);
                        inClear = false;
                    }

                    // toward the sun: how much cloud is in the way
                    float inWay = 0.0, reach = 0.0;
                    for (int k = 1; k <= 5; k++)
                    {
                        float len = k * 1.3;
                        inWay += Vapour(uvw + sunUvw * (reach + len * 0.5), false) * len;
                        reach += len;
                    }
                    float x = inWay * _Density * _Shadow;
                    float sunReach = lerp(exp(-x), exp(-x * 0.18), _Scatter);
                    float deep = saturate(Shape(uvw) / _Band);
                    float3 light = sun.color * sunReach * phase
                                 + lerp(groundLight, skyLight, saturate(uvw.y * 1.3)) * exp(-deep * 1.2);
                    float3 lit = _Albedo.rgb * light;

                    // storm light from inside or behind: dimmed by the cloud between it and here
                    float3 posWS = roWS + rdWS * t;
                    for (int s = 0; s < STORM_LIGHTS; s++)
                    {
                        float3 c = _StormLightColor[s].rgb;
                        if (c.r + c.g + c.b < 0.003) continue;
                        float3 toLight = _StormLightPos[s].xyz - posWS;
                        float dist = length(toLight);
                        float d = dist / max(_StormLightPos[s].w, 0.001);
                        float falloff = exp(-1.5 * d * d);
                        if (falloff < 0.01) continue;
                        float3 dirUvw = mul((float3x3)unity_WorldToObject, toLight / max(dist, 0.001)) * worldPerModel;
                        float distModel = min(dist / worldPerModel, 24.0);
                        float blocked = (Vapour(uvw + dirUvw * distModel * 0.2, false) + Vapour(uvw + dirUvw * distModel * 0.5, false) + Vapour(uvw + dirUvw * distModel * 0.85, false)) / 3.0 * distModel;
                        lit += c * falloff * _Glow * exp(-blocked * _Density * _GlowAbsorb * 0.25);
                    }

                    // depth: the further into the storm a surface is, the more it is lost in haze
                    lit = lerp(_HazeColor.rgb * (skyLight + sun.color), lit, exp(-(t - t0) * _DepthHaze));

                    float kept = exp(-vapour * _Density * stepModel);
                    color += through * (1.0 - kept) * lit;
                    through *= kept;
                    t += stepWS;
                }

                // The march stops once almost nothing shows through; treat that remainder as nothing, so a
                // bright point behind a thick cloud (a star) cannot leak through it.
                through = saturate((through - 0.015) / 0.985);
                float alpha = 1.0 - through;
                float fog = ComputeFogFactor(TransformWorldToHClip(roWS + rdWS * (t0 + t1) * 0.5).z);
                color = lerp(unity_FogColor.rgb * alpha, color, ComputeFogIntensity(fog));
                return float4(color, alpha);
            }
            ENDHLSL
        }
    }
}
