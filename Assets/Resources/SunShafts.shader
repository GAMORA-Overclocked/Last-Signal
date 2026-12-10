// Sun shafts: the bright sky around the sun is smeared out from the sun's place on screen,
// so light pours through gaps in the leaves and past the hills. Pass 0 builds the rays at
// half size; pass 1 adds them over the picture.
Shader "Hidden/LastSignal/SunShafts"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        ZWrite Off ZTest Always Cull Off

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

        float4 _SunPos;     // xy: the sun on screen (0-1), z: aspect
        float4 _SunTint;    // colour and strength of the rays
        float _SunRadius;   // how much sky round the sun shines
        ENDHLSL

        Pass
        {
            Name "Rays"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #define SAMPLES 40

            half Source(float2 uv)
            {
                float depth = SampleSceneDepth(uv);
                #if UNITY_REVERSED_Z
                    half sky = depth < 0.000001 ? 1 : 0;
                #else
                    half sky = depth > 0.999999 ? 1 : 0;
                #endif
                float2 d = (uv - _SunPos.xy) * float2(_SunPos.z, 1);
                half glow = saturate(1 - length(d) / _SunRadius);
                half3 c = SAMPLE_TEXTURE2D_LOD(_BlitTexture, sampler_LinearClamp, uv, 0).rgb;
                return sky * glow * glow * saturate(dot(c, half3(0.3, 0.5, 0.2)));
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 uv = input.texcoord;
                float2 step = (_SunPos.xy - uv) / SAMPLES * 0.9;
                // A little per-pixel jitter hides the banding of the steps.
                float jitter = frac(sin(dot(uv, float2(12.9898, 78.233))) * 43758.5453);
                float2 p = uv + step * jitter;
                half sum = 0;
                half weight = 1;
                [unroll]
                for (int i = 0; i < SAMPLES; i++)
                {
                    sum += Source(p) * weight;
                    weight *= 0.955;
                    p += step;
                }
                return half4(sum / SAMPLES * 4 * _SunTint.rgb, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "Composite"
            Blend One One
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            half4 Frag(Varyings input) : SV_Target
            {
                return half4(SAMPLE_TEXTURE2D_LOD(_BlitTexture, sampler_LinearClamp, input.texcoord, 0).rgb, 1);
            }
            ENDHLSL
        }
    }
}
