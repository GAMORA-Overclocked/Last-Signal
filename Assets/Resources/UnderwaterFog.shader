// The water between the eyes and everything they see while diving: light is absorbed with
// distance (red first, then green, so far things turn blue) and scattered back as the colour
// of the water, so the reef fades into blue murk a few metres out. It also dims with depth.
// Only pixels with depth are fogged: the surface seen from below, the light shafts and the
// bubbles draw after the depth copy and keep their own look.
Shader "Hidden/LastSignal/UnderwaterFog"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        ZWrite Off ZTest Always Cull Off

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

        float4 _WaterColor;   // rgb: the colour of the water in front of you
        float4 _Absorb;       // rgb: light lost per metre; w: scattering density per metre
        float _Dim;           // daylight left at this depth, 0-1
        ENDHLSL

        Pass
        {
            Name "Fog"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            half4 Frag(Varyings input) : SV_Target
            {
                float2 uv = input.texcoord;
                half3 scene = SAMPLE_TEXTURE2D_LOD(_BlitTexture, sampler_LinearClamp, uv, 0).rgb;
                float raw = SampleSceneDepth(uv);
                #if UNITY_REVERSED_Z
                    bool empty = raw <= 0.000001;
                #else
                    bool empty = raw >= 0.999999;
                #endif
                if (empty)
                    return half4(scene, 1);

                float dist = LinearEyeDepth(raw, _ZBufferParams);
                float3 transmit = exp(-_Absorb.rgb * dist);
                float scatter = 1.0 - exp(-_Absorb.w * dist);
                half3 col = scene * transmit * _Dim;
                col = lerp(col, _WaterColor.rgb, scatter);
                return half4(col, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "Copy"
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
