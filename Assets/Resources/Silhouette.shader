// The Listener: a shape blacker than the night, with only a faint cold rim where the moon
// catches its edge. It fades in and out by dithering (so it still sorts against the trees),
// and when it glitches, horizontal bands of it slip sideways like a bad signal.
Shader "LastSignal/Silhouette"
{
    Properties
    {
        _Fade ("Fade", Range(0, 1)) = 1
        _Glitch ("Glitch", Range(0, 1)) = 0
        _RimColor ("Rim Colour", Color) = (0.09, 0.12, 0.16, 1)
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "AlphaTest" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Cull Back
            ZWrite On

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half _Fade;
                half _Glitch;
                half4 _RimColor;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS : TEXCOORD0;
                float3 viewWS : TEXCOORD1;
                half fog : TEXCOORD2;
            };

            float Hash(float n) { return frac(sin(n) * 43758.5453); }

            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 p = v.positionOS.xyz;
                // Bands of the body slip sideways, a few times a second.
                float band = floor(p.y * 14.0);
                float tick = floor(_Time.y * 18.0);
                float slip = Hash(band * 7.13 + tick) - 0.5;
                slip *= step(0.55, Hash(band * 3.7 + tick * 1.3));
                p.x += slip * 0.35 * _Glitch;
                float3 positionWS = TransformObjectToWorld(p);
                o.positionCS = TransformWorldToHClip(positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.viewWS = GetWorldSpaceViewDir(positionWS);
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                // Screen-door fade: an ordered dither, so a half-faded Listener is half there.
                float2 pixel = floor(i.positionCS.xy);
                float dither = frac(dot(pixel, float2(0.7548776662, 0.56984029)) + frac(_Time.y * 7.0) * _Glitch);
                clip(_Fade - dither - 0.001);

                half rim = pow(1.0 - saturate(dot(normalize(i.normalWS), normalize(i.viewWS))), 3.0);
                half3 c = _RimColor.rgb * rim;
                // Only partly swallowed by the fog: a darker shape against the haze.
                c = lerp(c, MixFog(c, i.fog), 0.6);
                return half4(c, 1);
            }
            ENDHLSL
        }
    }
}
