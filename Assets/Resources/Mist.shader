// Ground mist: big soft puffs that melt into the ground where they touch it (soft particles,
// from the depth texture) and thin out right in front of the camera, lit by the ambient light.
Shader "LastSignal/Mist"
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
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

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
                float4 screen : TEXCOORD1;
                float3 world : TEXCOORD2;
                float eye : TEXCOORD3;
                half fog : TEXCOORD4;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.world = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.world);
                o.screen = ComputeScreenPos(o.positionCS);
                o.eye = -TransformWorldToView(o.world).z;
                o.color = v.color;
                o.uv = v.uv;
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float r = length(i.uv - 0.5) * 2;
                half a = saturate(1 - r);
                a = a * a * (3 - 2 * a);
                // Slow lumps drifting through the puff, so the bank never looks like a flat sheet.
                float t = _Time.y;
                a *= 0.7 + 0.3 * sin(i.world.x * 0.31 + t * 0.21) * sin(i.world.z * 0.27 - t * 0.17 + i.world.y);

                float scene = LinearEyeDepth(SampleSceneDepth(i.screen.xy / i.screen.w), _ZBufferParams);
                a *= saturate((scene - i.eye) / 2.5);   // Melt into the ground and trees.
                a *= saturate((i.eye - 1.5) / 5.0);     // Thin out in your face.

                half3 light = max(SampleSH(half3(0, 1, 0)), 0.16);
                half3 c = MixFog(i.color.rgb * light * 1.5, i.fog);
                return half4(c, a * i.color.a);
            }
            ENDHLSL
        }
    }
}
