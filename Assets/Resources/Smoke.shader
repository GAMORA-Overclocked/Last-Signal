// Soft smoke puff: a round, alpha-blended blob with a little lumpiness, lit flatly by the
// ambient light so it darkens at night.
Shader "LastSignal/Smoke"
{
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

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
                half fog : TEXCOORD1;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.color = v.color;
                o.uv = v.uv;
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float2 d = i.uv - 0.5;
                float r = length(d) * 2;
                float lump = 0.85 + 0.15 * sin(atan2(d.y, d.x) * 5 + i.color.a * 20);
                half a = saturate(1 - r / lump);
                a *= a;
                half3 light = max(SampleSH(half3(0, 1, 0)), 0.05);
                half3 c = MixFog(i.color.rgb * light * 1.6, i.fog);
                return half4(c, a * i.color.a);
            }
            ENDHLSL
        }
    }
}
