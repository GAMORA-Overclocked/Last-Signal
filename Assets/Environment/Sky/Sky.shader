// Procedural island sky: gradient, sun and glow, drifting clouds, stars and a moon.
// Every value comes from globals that TimeOfDay sets, so the sky follows the story's clock.
Shader "LastSignal/Sky"
{
    Properties
    {
        _CloudScale ("Cloud Scale", Float) = 1.6
        _CloudSpeed ("Cloud Speed", Float) = 0.004
    }

    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" "RenderPipeline" = "UniversalPipeline" }
        Cull Off
        ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _CloudScale;
                float _CloudSpeed;
            CBUFFER_END

            // Set by TimeOfDay.
            float3 _LS_SunDir;
            float3 _LS_MoonDir;
            half3 _LS_Zenith;
            half3 _LS_Horizon;
            half3 _LS_Ground;
            half3 _LS_SunColor;
            half3 _LS_SunGlow;
            half3 _LS_CloudLit;
            half3 _LS_CloudShade;
            float _LS_CloudCover;
            float _LS_Stars;
            float _LS_Moon;

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 dir : TEXCOORD0; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.dir = v.positionOS.xyz;
                return o;
            }

            float hash21(float2 p)
            {
                p = frac(p * float2(233.34, 851.73));
                p += dot(p, p + 23.45);
                return frac(p.x * p.y);
            }

            float hash31(float3 p)
            {
                p = frac(p * 0.1031);
                p += dot(p, p.zyx + 31.32);
                return frac((p.x + p.y) * p.z);
            }

            float noise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(hash21(i), hash21(i + float2(1, 0)), u.x),
                            lerp(hash21(i + float2(0, 1)), hash21(i + float2(1, 1)), u.x), u.y);
            }

            float fbm(float2 p)
            {
                float v = 0.0;
                float a = 0.5;
                for (int k = 0; k < 5; k++)
                {
                    v += noise(p) * a;
                    p = p * 2.03 + float2(17.1, 9.2);
                    a *= 0.5;
                }
                return v;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 dir = normalize(i.dir);
                float up = dir.y;

                // Base gradient: a hazy horizon band under a deeper zenith, then the sea-coloured ground.
                float h = saturate(up);
                half3 sky = lerp(_LS_Horizon, _LS_Zenith, pow(h, 0.45));
                sky = lerp(sky, _LS_Ground, saturate(-up * 4.0));

                // Warm glow around the sun, strongest along the horizon at sunset.
                float sunDot = saturate(dot(dir, _LS_SunDir));
                float horizonBand = 1.0 - saturate(abs(up) * 2.2);
                sky += _LS_SunGlow * (pow(sunDot, 6.0) * (0.35 + 0.65 * horizonBand) + pow(sunDot, 48.0) * 0.8);

                // Stars and moon, only above the horizon.
                float above = smoothstep(-0.02, 0.08, up);
                if (_LS_Stars > 0.001)
                {
                    float3 cell = floor(dir * 260.0);
                    float star = hash31(cell);
                    float3 centre = (cell + 0.5) / 260.0;
                    float d = length(normalize(centre) - dir) * 260.0;
                    float twinkle = 0.65 + 0.35 * sin(_Time.y * (2.0 + star * 6.0) + star * 40.0);
                    float lit = step(0.9965, star) * saturate(1.0 - d * 1.6) * twinkle;
                    sky += lit * _LS_Stars * above * half3(0.9, 0.95, 1.0) * 2.2;
                    // A faint band of the Milky Way.
                    float band = exp(-pow(dot(dir, normalize(float3(0.35, 0.2, 1.0))) * 3.2, 2.0));
                    sky += band * fbm(dir.xz * 6.0 + dir.y * 3.0) * _LS_Stars * above * half3(0.10, 0.12, 0.18);
                }

                float moonDot = dot(dir, _LS_MoonDir);
                float moonDisc = smoothstep(0.99955, 0.99975, moonDot);
                float moonHalo = pow(saturate(moonDot), 300.0) * 0.35 + pow(saturate(moonDot), 20.0) * 0.06;
                sky += (moonDisc * 1.6 + moonHalo) * _LS_Moon * above * half3(0.85, 0.9, 1.0);

                // Sun disc (hidden behind clouds below).
                float sunDisc = smoothstep(0.9993, 0.9997, dot(dir, _LS_SunDir));

                // Clouds on a flat layer overhead, thinning toward the horizon.
                float2 uv = dir.xz / (up + 0.12) * _CloudScale;
                uv += _Time.y * _CloudSpeed * float2(1.0, 0.35);
                float n = fbm(uv);
                float detail = fbm(uv * 3.1 + 5.0);
                float cover = smoothstep(1.0 - _LS_CloudCover, 1.0 - _LS_CloudCover + 0.35, n * 0.8 + detail * 0.3);
                cover *= smoothstep(0.0, 0.18, up);
                // Lit on the side facing the sun, darker in their bellies.
                float towardSun = pow(saturate(dot(dir, _LS_SunDir) * 0.5 + 0.5), 3.0);
                half3 cloud = lerp(_LS_CloudShade, _LS_CloudLit, saturate(detail * 0.9 + towardSun * 0.6));
                cloud += _LS_SunGlow * pow(sunDot, 10.0) * 0.6;

                sky += _LS_SunColor * sunDisc * 6.0 * (1.0 - cover);
                sky = lerp(sky, cloud, cover * 0.92);

                return half4(sky, 1.0);
            }
            ENDHLSL
        }
    }

    FallBack Off
}
