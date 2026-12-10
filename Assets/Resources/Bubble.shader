// Additive particle bubble: a thin bright ring with a highlight, drawn from the quad's UVs.
Shader "LastSignal/Bubble"
{
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend One One
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.color = v.color;
                o.uv = v.uv;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float2 d = i.uv * 2.0 - 1.0;
                float r = length(d);
                float ring = smoothstep(1.0, 0.82, r) * smoothstep(0.45, 0.85, r);
                float spot = smoothstep(0.32, 0.0, length(d - float2(-0.35, 0.35)));
                float a = (ring * 0.7 + spot) * i.color.a;
                return half4(i.color.rgb * a, 1);
            }
            ENDHLSL
        }
    }

    FallBack Off
}
