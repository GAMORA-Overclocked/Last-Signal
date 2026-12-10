// Realistic URP ocean.
// - Gerstner swell from OceanWaves (shared with the game code), calmed over the shallows.
// - Fine wind ripples made of many small directional waves, faded with distance.
// - Light absorbed by depth, colour channel by colour channel: clear turquoise over sand,
//   deep blue offshore. The floor is seen through the water, bent by the ripples.
// - Fresnel reflection of the island and sky (planar reflection texture, or the sky
//   colours when reflections are off), a sharp sun glint and light through wave crests.
// - Lacy shore foam that washes in and out, and the plankton glow at night.
// - From below: Snell's window onto the sky, mirror-dark water further out.
// Needs the Depth Texture and Opaque Texture on the URP asset.
Shader "Last Signal/Ocean"
{
    Properties
    {
        [Header(Water)]
        _Absorption ("Absorption per metre (RGB)", Vector) = (0.42, 0.075, 0.04, 0)
        _ScatterColor ("Scatter Colour (deep water)", Color) = (0.01, 0.15, 0.27, 1)
        _ScatterDensity ("Scatter Density", Float) = 0.12
        _ShallowColor ("Shallow Tint", Color) = (0.55, 0.95, 0.9, 1)
        _DeepColor ("Night Glow Base", Color) = (0.01, 0.07, 0.14, 1)
        _Refraction ("Refraction Strength", Range(0, 0.1)) = 0.035

        [Header(Surface)]
        _HorizonColor ("Sky Colour (no reflections)", Color) = (0.62, 0.80, 0.92, 1)
        _ReflectionStrength ("Reflection Strength", Range(0, 1)) = 1
        _RippleStrength ("Ripple Strength", Range(0, 2)) = 1
        _Smoothness ("Smoothness", Range(0, 1)) = 0.95
        _SpecularColor ("Sun Glint Colour", Color) = (1, 0.97, 0.9, 1)
        _CrestColor ("Light Through Crests", Color) = (0.1, 0.65, 0.55, 1)

        [Header(Foam)]
        _FoamColor ("Foam Colour", Color) = (1, 1, 1, 1)
        _FoamDistance ("Shore Foam Depth", Float) = 1.1
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent-100"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "Ocean"
            Tags { "LightMode" = "UniversalForward" }

            // The shader composites the floor itself and always writes opaque pixels.
            Blend One Zero
            ZWrite On
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Absorption;
                half4 _ScatterColor;
                float _ScatterDensity;
                half4 _ShallowColor;
                half4 _DeepColor;
                float _Refraction;
                half4 _HorizonColor;
                float _ReflectionStrength;
                float _RippleStrength;
                float _Smoothness;
                half4 _SpecularColor;
                half4 _CrestColor;
                half4 _FoamColor;
                float _FoamDistance;
            CBUFFER_END

            // From OceanWaves.
            float4 _LS_Waves[4];
            float _LS_WaveSteep;
            float _LS_WaveTime;
            float _LS_SeaLevel;
            TEXTURE2D(_LS_GroundHeight);
            SAMPLER(sampler_LS_GroundHeight);
            float4 _LS_GroundRect;
            float4 _LS_GroundScale;

            // From OceanReflection.
            TEXTURE2D(_LS_PlanarTex);
            SAMPLER(sampler_LS_PlanarTex);
            float _LS_PlanarOn;

            // From TimeOfDay.
            float _LS_Glow;
            half4 _LS_Zenith;
            half4 _LS_Horizon;

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float4 screenPos  : TEXCOORD1;
                float  fogFactor  : TEXCOORD2;
                float3 rest       : TEXCOORD3; // undisplaced x, z, and the swell's calm factor
                float  crest      : TEXCOORD4; // wave height above the mean, in metres
            };

            // ---------- noise ----------

            float2 hash22(float2 p)
            {
                float3 p3 = frac(float3(p.xyx) * float3(0.1031, 0.1030, 0.0973));
                p3 += dot(p3, p3.yzx + 33.33);
                return frac((p3.xx + p3.yz) * p3.zy);
            }

            float valueNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                float a = hash22(i).x;
                float b = hash22(i + float2(1, 0)).x;
                float c = hash22(i + float2(0, 1)).x;
                float d = hash22(i + float2(1, 1)).x;
                return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
            }

            // Soft, streaky foam texture: a few octaves of drifting noise, stretched along the shore.
            float foamNoise(float2 p, float t)
            {
                float n = 0.0;
                n += valueNoise(p * 1.0 + float2(t * 0.15, t * 0.05)) * 0.5;
                n += valueNoise(p * 2.7 - float2(t * 0.1, -t * 0.2)) * 0.3;
                n += valueNoise(p * 7.3 + float2(-t * 0.3, t * 0.25)) * 0.2;
                return n;
            }

            // Distance to the nearest cell edge of a moving Voronoi pattern: the lace of foam.
            float foamCells(float2 p, float t)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                float d1 = 8.0, d2 = 8.0;
                for (int y = -1; y <= 1; y++)
                for (int x = -1; x <= 1; x++)
                {
                    float2 g = float2(x, y);
                    float2 o = hash22(i + g);
                    o = 0.5 + 0.45 * sin(t * 0.8 + 6.2831 * o);
                    float d = length(g + o - f);
                    if (d < d1) { d2 = d1; d1 = d; }
                    else if (d < d2) { d2 = d; }
                }
                return d2 - d1;
            }

            // ---------- waves ----------

            float GroundCalm(float2 xz)
            {
                if (_LS_GroundScale.y <= 0.0)
                    return 1.0;
                float2 uv = (xz - _LS_GroundRect.xy) / _LS_GroundRect.zw;
                if (any(uv < 0.0) || any(uv > 1.0))
                    return 1.0;
                float h = SAMPLE_TEXTURE2D_LOD(_LS_GroundHeight, sampler_LS_GroundHeight, uv, 0).r;
                float floorY = _LS_GroundScale.x + h * _LS_GroundScale.y;
                return lerp(0.12, 1.0, saturate((_LS_SeaLevel - floorY) / 5.0));
            }

            // Gerstner swell: displacement of a surface point and the slope there.
            void Swell(float2 xz, float calm, float fade, out float3 offset, out float3 normal)
            {
                offset = 0;
                float3 n = float3(0, 1, 0);
                for (int i = 0; i < 4; i++)
                {
                    float4 w = _LS_Waves[i];
                    if (w.w < 0.01)
                        continue;
                    float k = 6.2831853 / w.w;
                    float speed = sqrt(9.81 * k);
                    float amp = w.z * calm * fade;
                    float q = _LS_WaveSteep / (k * max(w.z, 0.001) * 4.0);
                    float phase = k * dot(w.xy, xz) - speed * _LS_WaveTime;
                    float s, c;
                    sincos(phase, s, c);
                    offset.xz += q * amp * w.xy * c;
                    offset.y += amp * s;
                    float wa = k * amp;
                    n.xz -= w.xy * wa * c;
                    n.y -= q * wa * s;
                }
                normal = normalize(n);
            }

            // Fine wind ripples: twelve small waves in scattered directions. Each fades out
            // before it gets smaller than a pixel, so the far sea doesn't shimmer.
            float2 RippleSlope(float2 xz, float viewDist)
            {
                float2 slope = 0;
                float t = _LS_WaveTime;
                float wavelength = 0.28;
                [unroll]
                for (int i = 0; i < 12; i++)
                {
                    float angle = i * 2.39996 + 0.6;
                    float2 d = float2(cos(angle), sin(angle));
                    // Lean the ripples toward the wind (along the main swell).
                    d = normalize(d + float2(0.8, 0.6) * 0.7);
                    float k = 6.2831853 / wavelength;
                    float speed = sqrt(9.81 * k);
                    float amp = wavelength * 0.018;
                    float fade = saturate(1.0 - viewDist / (wavelength * 55.0));
                    float phase = k * dot(d, xz) - speed * t + i * 1.7;
                    slope += d * (amp * k * cos(phase) * fade);
                    wavelength *= 1.33;
                }
                return slope * _RippleStrength;
            }

            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 world = TransformObjectToWorld(v.positionOS.xyz);
                float3 cam = GetCameraPositionWS();
                float dist = distance(world.xz, cam.xz);
                // The mesh is fine near the camera and coarse far away: keep far swell flat.
                float fade = saturate(1.0 - (dist - 120.0) / 380.0);
                float calm = GroundCalm(world.xz);

                float3 offset, normal;
                Swell(world.xz, calm, fade, offset, normal);
                o.rest = float3(world.xz, calm * fade);
                o.crest = offset.y;
                world += offset;

                o.positionWS = world;
                o.positionCS = TransformWorldToHClip(world);
                o.screenPos = ComputeScreenPos(o.positionCS);
                o.fogFactor = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half3 SkyColour(float3 dir)
            {
                half3 horizon = _HorizonColor.rgb;
                half3 zenith = _HorizonColor.rgb * half3(0.55, 0.7, 0.95);
                if (dot(_LS_Zenith.rgb, half3(1, 1, 1)) > 0.001)
                {
                    horizon = lerp(_LS_Horizon.rgb, _HorizonColor.rgb, 0.3);
                    zenith = _LS_Zenith.rgb;
                }
                return lerp(horizon, zenith, pow(saturate(dir.y), 0.45));
            }

            float3 SurfaceNormal(Varyings i, float viewDist)
            {
                float3 swellOffset, swellNormal;
                Swell(i.rest.xy, i.rest.z, 1.0, swellOffset, swellNormal);
                float2 ripple = RippleSlope(i.rest.xy, viewDist);
                return normalize(swellNormal + float3(-ripple.x, 0, -ripple.y));
            }

            // ---------- from below ----------

            half4 Underside(Varyings i)
            {
                float3 cam = GetCameraPositionWS();
                float viewDist = distance(cam, i.positionWS);
                float3 up = normalize(i.positionWS - cam);
                float3 N = SurfaceNormal(i, viewDist);
                Light sun = GetMainLight();

                // Snell's window: light from the sky only gets in within about 49 degrees of
                // straight up. Further out the surface mirrors the water below.
                float cosI = saturate(dot(up, N));
                float window = smoothstep(0.6, 0.7, cosI);
                float3 through = refract(up, -N, 1.33);
                half3 sky = SkyColour(through) * 1.1;
                float sunSpot = pow(saturate(dot(through, sun.direction)), 400.0) * 6.0;
                sky += sun.color * sunSpot;

                // The water's own colour, so the far surface meets the fogged sea floor without a seam.
                half3 below = unity_FogColor.rgb;
                half3 col = lerp(below, sky, window * 0.9);
                col = MixFog(col, i.fogFactor);
                return half4(col, 1);
            }

            // ---------- from above ----------

            half4 frag(Varyings i) : SV_Target
            {
                float3 cam = GetCameraPositionWS();
                if (cam.y < i.positionWS.y)
                    return Underside(i);

                float viewDist = distance(cam, i.positionWS);
                float3 V = normalize(cam - i.positionWS);
                float3 N = SurfaceNormal(i, viewDist);
                Light sun = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                float shadow = lerp(0.55, 1.0, sun.shadowAttenuation);

                // --- the floor through the water ---
                float2 screenUV = i.screenPos.xy / i.screenPos.w;
                float surfaceEye = i.screenPos.w;
                float bend = _Refraction * saturate(viewDist / 3.0) * saturate(1.0 - viewDist / 300.0);
                float2 refrUV = screenUV + N.xz * bend;
                float rawDepth = SampleSceneDepth(refrUV);
                float sceneEye = LinearEyeDepth(rawDepth, _ZBufferParams);
                if (sceneEye < surfaceEye)
                {
                    // That sample lies in front of the water (a swimmer, a boat): don't bend.
                    refrUV = screenUV;
                    rawDepth = SampleSceneDepth(refrUV);
                    sceneEye = LinearEyeDepth(rawDepth, _ZBufferParams);
                }
                half3 floorColour = SampleSceneColor(refrUV);

                // Path length of the light through the water, and the depth straight down.
                float path = max(0.0, sceneEye - surfaceEye) * viewDist / max(surfaceEye, 0.001);
                #if UNITY_REVERSED_Z
                    bool sky = rawDepth <= 0.000001;
                #else
                    bool sky = rawDepth >= 0.999999;
                #endif
                if (sky)
                    path = 500.0;
                path = min(path, 500.0);
                float depthDown = path * saturate(V.y + 0.05);

                // Daylight reaching into the water, for the colour scattered back out.
                half3 ambient = SampleSH(float3(0, 1, 0));
                half3 light = ambient + sun.color * saturate(sun.direction.y) * shadow;

                float3 transmit = exp(-_Absorption.rgb * path);
                float scatter = 1.0 - exp(-path * _ScatterDensity);
                half3 water = floorColour * transmit * lerp(half3(1, 1, 1), _ShallowColor.rgb, saturate(path * 0.25));
                water += _ScatterColor.rgb * light * scatter;

                // Sunlight through the thin crests of the swell, seen against the light.
                float crest = saturate(i.crest * 2.5 + 0.25);
                float backlit = pow(saturate(dot(-V, sun.direction) * 0.5 + 0.5), 4.0) * saturate(1.0 - V.y * 1.6);
                water += _CrestColor.rgb * sun.color * crest * backlit * 0.35 * shadow;

                // --- reflection ---
                // A calmer normal for the Fresnel term, so far waves don't flash pale.
                float3 fresnelN = normalize(lerp(float3(0, 1, 0), N, 0.6));
                float fresnel = 0.02 + 0.98 * pow(1.0 - saturate(dot(fresnelN, V)), 5.0);
                fresnel *= _ReflectionStrength;

                float3 R = reflect(-V, N);
                R.y = abs(R.y);
                half3 reflection = SkyColour(R);
                if (_LS_PlanarOn > 0.5)
                {
                    float2 ruv = screenUV + N.xz * 0.045 * saturate(1.0 - viewDist / 400.0);
                    reflection = SAMPLE_TEXTURE2D(_LS_PlanarTex, sampler_LS_PlanarTex, ruv).rgb;
                }
                half3 col = lerp(water, reflection, saturate(fresnel));

                // --- sun glint ---
                float3 H = normalize(sun.direction + V);
                float nh = saturate(dot(N, H));
                float sharp = pow(nh, exp2(_Smoothness * 11.0 + 1.0)) * 6.0;
                float broad = pow(nh, 90.0) * 0.18;
                col += _SpecularColor.rgb * sun.color * (sharp + broad) * shadow * saturate(sun.direction.y * 4.0);

                // --- shore foam: a lace that washes up the sand and slides back ---
                float t = _LS_WaveTime;
                float shore = 1.0 - saturate(depthDown / _FoamDistance);
                float wash = 0.5 + 0.5 * sin(t * 0.9 - depthDown * 5.0 + sin(i.rest.x * 0.05) * 3.0);
                float lace = foamNoise(i.rest.xy * 1.3, t);
                float lace2 = foamNoise(i.rest.xy * 3.1 - float2(t * 0.1, 0), t * 1.3);
                // Foam appears where the noise beats a threshold that falls as the water shallows,
                // so it thickens toward the sand and breaks into wisps further out.
                float edge = 1.0 - shore * (0.55 + 0.45 * wash);
                float foam = smoothstep(edge, edge + 0.12, lace) * shore;
                foam += smoothstep(0.85, 1.0, shore) * 0.45;
                // A few whitecaps on the highest crests of the swell.
                foam += smoothstep(0.32, 0.45, i.crest) * smoothstep(0.55, 0.7, lace2) * 0.5;
                foam = saturate(foam) * _FoamColor.a;
                half3 foamLit = _FoamColor.rgb * (ambient + sun.color * saturate(dot(N, sun.direction)) * shadow);
                col = lerp(col, foamLit, foam);

                // --- plankton glow at night ---
                if (_LS_Glow > 0.001)
                {
                    float patches = foamCells(i.rest.xy * 0.08 + t * 0.01, t * 0.2);
                    float sparkle = smoothstep(0.6, 0.75, foamNoise(i.rest.xy * 2.5, t * 1.5));
                    float pulse = 0.55 + 0.45 * sin(t * 1.4 + patches * 12.0);
                    float band = 1.0 - saturate(depthDown / (_FoamDistance * 3.0));
                    float glow = (foam * 1.2 + band * band * sparkle * 0.7) * pulse * _LS_Glow;
                    col = lerp(col, _DeepColor.rgb * 0.3, foam * _LS_Glow * 0.8);
                    col += half3(0.04, 0.55, 1.0) * glow * 1.6;
                }

                col = MixFog(col, i.fogFactor);
                return half4(col, 1);
            }
            ENDHLSL
        }
    }

    FallBack Off
}
