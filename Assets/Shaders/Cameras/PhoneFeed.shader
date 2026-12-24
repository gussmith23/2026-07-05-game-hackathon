// The picture on her phone: a still from the rocket's camera, treated like something a small
// cheap camera sent over a bad link. Blink, static, dropout and haze are driven by CameraSequence.
Shader "Cameras/PhoneFeed"
{
    Properties
    {
        _MainTex ("Picture", 2D) = "black" {}
        _Brightness ("Screen Brightness", Range(0, 3)) = 1.1
        _Vignette ("Lens Darkening At Corners", Range(0, 1)) = 0.45
        _Blocks ("Compression Blockiness", Range(0, 1)) = 0.35
        _Grain ("Sensor Grain", Range(0, 0.3)) = 0.05
        _HazeColor ("Cloud Colour", Color) = (0.86, 0.88, 0.9, 1)
        [Header(Driven by the sequence)]
        _Blink ("White Blink", Range(0, 1)) = 0
        _Static ("Static", Range(0, 1)) = 0
        _Dropout ("Dropout", Range(0, 1)) = 0
        _Haze ("In Cloud", Range(0, 1)) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                float4 _MainTex_TexelSize;
                float4 _HazeColor;
                float _Brightness, _Vignette, _Blocks, _Grain;
            CBUFFER_END

            UNITY_INSTANCING_BUFFER_START(Props)
                UNITY_DEFINE_INSTANCED_PROP(float, _Blink)
                UNITY_DEFINE_INSTANCED_PROP(float, _Static)
                UNITY_DEFINE_INSTANCED_PROP(float, _Dropout)
                UNITY_DEFINE_INSTANCED_PROP(float, _Haze)
            UNITY_INSTANCING_BUFFER_END(Props)

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };

            float Hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }

            Varyings Vert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.uv = IN.uv;
                return OUT;
            }

            float4 Frag(Varyings IN) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);
                float blink = UNITY_ACCESS_INSTANCED_PROP(Props, _Blink);
                float noise = UNITY_ACCESS_INSTANCED_PROP(Props, _Static);
                float dropout = UNITY_ACCESS_INSTANCED_PROP(Props, _Dropout);
                float haze = UNITY_ACCESS_INSTANCED_PROP(Props, _Haze);

                float2 uv = IN.uv;
                float tick = floor(_Time.y * 24.0);

                // a bad link tears the picture sideways in bands
                float band = floor(uv.y * 18.0);
                uv.x += (Hash(float2(band, tick)) - 0.5) * 0.5 * step(0.55, Hash(float2(tick, band))) * noise * noise;

                // blocky, like a heavily compressed picture
                float2 blockCount = _MainTex_TexelSize.zw / 8.0;
                float2 blockUv = (floor(uv * blockCount) + 0.5) / blockCount;
                float3 sharp = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv).rgb;
                float3 coarse = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, blockUv).rgb;
                float3 color = lerp(sharp, coarse, _Blocks * 0.6);
                color = floor(color * 40.0 + 0.5) / 40.0;

                // inside cloud there is only grey-white
                color = lerp(color, _HazeColor.rgb, smoothstep(0.0, 1.0, haze));

                // small lens: dark corners
                float2 fromCentre = IN.uv - 0.5;
                color *= 1.0 - _Vignette * smoothstep(0.25, 0.75, length(fromCentre) * 1.25);

                float grain = Hash(IN.uv * 431.0 + tick);
                color += (grain - 0.5) * _Grain;

                float snow = Hash(floor(IN.uv * float2(140.0, 250.0)) + tick * 1.7);
                color = lerp(color, snow.xxx * 0.8, saturate(noise));
                color = lerp(color, float3(0.015, 0.015, 0.02), dropout);
                color = lerp(color, 1.0, blink);
                return float4(max(color, 0.0) * _Brightness, 1.0);
            }
            ENDHLSL
        }
    }
}
