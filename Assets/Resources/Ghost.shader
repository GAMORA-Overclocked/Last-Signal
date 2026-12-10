// Sunil's echo: a pale, see-through figure that glows at its edges, with faint scan lines
// drifting up it and a flicker like a weak signal. Visible by day, brighter at night.
Shader "LastSignal/Ghost"
{
    Properties
    {
        [HDR] _Color ("Colour", Color) = (0.55, 0.85, 1.0, 1)
        _Fade ("Fade", Range(0, 1)) = 1
        _Body ("Body", Range(0, 1)) = 0.18
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        // Depth first, so the figure doesn't show its own insides.
        Pass
        {
            Tags { "LightMode" = "SRPDefaultUnlit" }
            ZWrite On
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; };
            Varyings vert(Attributes v) { Varyings o; o.positionCS = TransformObjectToHClip(v.positionOS.xyz); return o; }
            half4 frag(Varyings i) : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half _Fade;
                half _Body;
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
                float3 positionWS : TEXCOORD2;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.viewWS = GetWorldSpaceViewDir(o.positionWS);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                half fresnel = pow(1.0 - saturate(dot(normalize(i.normalWS), normalize(i.viewWS))), 2.2);
                half scan = 0.7 + 0.3 * sin(i.positionWS.y * 55.0 - _Time.y * 5.0);
                // A weak signal: the whole figure dips now and then.
                half t = _Time.y;
                half flicker = 0.82 + 0.18 * sin(t * 23.0) * sin(t * 7.3 + 1.7);
                half glow = (_Body + fresnel * 1.1) * scan * flicker * _Fade;
                half alpha = saturate((_Body * 0.8 + fresnel * 0.55) * _Fade);
                return half4(_Color.rgb * glow, alpha);
            }
            ENDHLSL
        }
    }
}
