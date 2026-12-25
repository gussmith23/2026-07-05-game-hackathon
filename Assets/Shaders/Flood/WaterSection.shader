// The flood seen in section: a clear sheet standing where the world is cut open, which we look
// through into the water behind it. It reads the depth of whatever lies behind and lays murk over
// it by how much water the eye is looking through, so the drowned road close by is clear and the
// fields fade into blue. Light wavers over what is near. Where the eye looks into the open room
// of the house the water stops at the wall line: the room is dry, with a bright edge around it.
Shader "Flood/WaterSection"
{
    Properties
    {
        _MurkColor ("Colour Of Deep Water", Color) = (0.25, 0.6, 0.85, 1)
        _MurkLight ("How Much Sky Light Reaches It", Range(0, 6)) = 2
        _MurkFloor ("Light It Keeps In The Dark", Range(0, 0.2)) = 0.01
        _Density ("Murkiness Per Metre", Range(0.01, 1)) = 0.14
        _Tint ("Tint Even Right At The Glass", Range(0, 0.5)) = 0.1
        _CausticAmount ("Wavering Light", Range(0, 2)) = 0.35
        _CausticScale ("Size Of The Wavering Light (smaller = bigger)", Range(0.2, 6)) = 1.6
        _SurfaceLine ("Brightness Of The Line At The Surface", Range(0, 4)) = 1.2
        _RoomRect ("Dry Room (min X, min Y, max X, max Y)", Vector) = (-11.4, -4.55, -8.6, -3.25)
        _RoomZ ("Dry Room Wall Line (world Z)", Float) = -0.77
        _RoomEdge ("Brightness Of The Edge Around The Room", Range(0, 4)) = 1
        _Curvature ("Curvature (along Z, along X)", Vector) = (0, 0, 0, 0)
        _CurveOrigin ("Unbent Point (world X, Z)", Vector) = (0, 0, 0, 0)
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" }

        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Back

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "../Intro/CurvedWorld.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _MurkColor;
                float4 _RoomRect;
                float4 _Curvature;
                float4 _CurveOrigin;
                float _MurkLight;
                float _MurkFloor;
                float _Density;
                float _Tint;
                float _CausticAmount;
                float _CausticScale;
                float _SurfaceLine;
                float _RoomZ;
                float _RoomEdge;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float2 uv : TEXCOORD1;
                float height : TEXCOORD2;
                float4 screenPos : TEXCOORD3;
            };

            Varyings Vert(Attributes IN)
            {
                Varyings OUT;
                float3 unbent = TransformObjectToWorld(IN.positionOS.xyz);
                OUT.positionWS = BendWorldPosition(unbent, _Curvature.xy, _CurveOrigin.xy);
                OUT.positionCS = TransformWorldToHClip(OUT.positionWS);
                OUT.uv = IN.uv;
                // Screen position worked out here rather than from the pixel coordinate, so it is right
                // whichever way up the target is.
                float4 ndc = OUT.positionCS * 0.5;
                OUT.screenPos = float4(ndc.x + ndc.w, ndc.y * _ProjectionParams.x + ndc.w, OUT.positionCS.zw);
                // World height of the sheet, so the surface line keeps its thickness as the water drains.
                OUT.height = length(float3(unity_ObjectToWorld[0].y, unity_ObjectToWorld[1].y, unity_ObjectToWorld[2].y));
                return OUT;
            }

            float Caustics(float2 p, float t)
            {
                float2 q = p;
                float sum = 0;
                for (int i = 0; i < 3; i++)
                {
                    q += float2(sin(q.y * 1.3 + t * 0.9 + i), cos(q.x * 1.1 - t * 0.7 + i * 2.0)) * 0.55;
                    sum += abs(sin(q.x * 1.7 + t * 0.5) * sin(q.y * 1.9 - t * 0.4));
                }
                return pow(saturate(1.0 - sum / 3.0), 5.0) * 6.0;
            }

            float4 Frag(Varyings IN) : SV_Target
            {
                float2 screenUV = IN.screenPos.xy / IN.screenPos.w;
                float sceneEye = LinearEyeDepth(SampleSceneDepth(screenUV), _ZBufferParams);

                float3 ray = IN.positionWS - _WorldSpaceCameraPos;
                float toSheet = length(ray);
                float3 rayDir = ray / toSheet;
                float3 cameraForward = -UNITY_MATRIX_V[2].xyz;
                float toScene = sceneEye / max(dot(rayDir, cameraForward), 1e-4);
                float3 behind = _WorldSpaceCameraPos + rayDir * toScene;
                float water = max(0.0, toScene - toSheet);

                // The dry room: where the eye crosses the wall line inside the opening, the water ends there.
                float roomEdge = 0;
                float wet = 1;
                float toWall = (_RoomZ - _WorldSpaceCameraPos.z) / max(rayDir.z, 1e-4);
                float3 atWall = _WorldSpaceCameraPos + rayDir * toWall;
                float2 inside = min(atWall.xy - _RoomRect.xy, _RoomRect.zw - atWall.xy);
                float margin = min(inside.x, inside.y);
                if (margin > 0.0)
                {
                    float waterToWall = max(0.0, toWall - toSheet);
                    if (water > waterToWall + 0.03)
                    {
                        // Looking past the wall line into the room (the wall is open).
                        roomEdge = (1.0 - smoothstep(0.0, 0.05, margin)) * _RoomEdge;
                        wet = 0;
                    }
                    water = min(water, waterToWall);
                }

                float murk = 1.0 - exp(-water * _Density);
                float alpha = saturate(_Tint + (1.0 - _Tint) * murk);

                // Lit by the sky: takes half its hue, and never brighter than daylight water.
                float3 ambient = unity_AmbientSky.rgb;
                float3 skyLight = min(lerp(ambient, dot(ambient, float3(0.3, 0.5, 0.2)).xxx, 0.5) * _MurkLight, 0.7) + _MurkFloor;
                // Darker toward the bottom.
                float3 murkColor = _MurkColor.rgb * skyLight * lerp(0.55, 1.0, IN.uv.y);

                float3 color = murkColor * alpha;
                float caustic = Caustics(behind.xz * _CausticScale + behind.y * 0.6, _Time.y) * _CausticAmount;
                color += murkColor * caustic * (1.0 - murk) * wet;

                float fromTop = (1.0 - IN.uv.y) * IN.height;
                float surfaceLine = 1.0 - smoothstep(0.0, 0.035, fromTop);
                color += (unity_FogColor.rgb + unity_AmbientSky.rgb) * surfaceLine * _SurfaceLine;
                color += (unity_AmbientSky.rgb * 2.0 + 0.03) * roomEdge;

                return float4(color, saturate(alpha + surfaceLine * 0.5));
            }
            ENDHLSL
        }
    }
}
