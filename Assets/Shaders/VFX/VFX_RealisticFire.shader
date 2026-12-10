Shader "HowToVibeCoder/VFX/RealisticFire"
{
    Properties
    {
        [Header(Textures)]
        _BaseMap ("Fire Tongues Atlas (R:Temp G:Striation B:Erode A:Alpha)", 2D) = "white" {}
        _NoiseMap ("Seamless Turbulence Noise (RGB)", 2D) = "gray" {}
        _FlipbookGrid ("Atlas Columns & Rows (X,Y)", Vector) = (4, 4, 0, 0)

        [Header(Physical Fire Gradient)]
        [HDR] _CoreColor ("Hot Base Gold-White Color", Color) = (1.0, 0.90, 0.68, 1.0)
        [HDR] _MidColor ("Vivid Fire Orange Color", Color) = (1.0, 0.34, 0.05, 1.0)
        [HDR] _TipColor ("Deep Crimson Tips Color", Color) = (0.65, 0.07, 0.02, 1.0)
        _EmissionStrength ("Fire HDR Emission", Range(0.0, 8.0)) = 2.5
        _CoreHeight ("Hot Core Base Weight", Range(0.0, 1.5)) = 0.65

        [Header(Dual Scrolling UV Turbulence)]
        _DistortStrength ("UV Turbulence Distortion", Range(0.0, 0.25)) = 0.055
        _ScrollSpeedA ("Scroll Speed Layer A (XY)", Vector) = (0.14, -1.65, 0, 0)
        _ScrollSpeedB ("Scroll Speed Layer B (XY)", Vector) = (-0.21, -2.35, 0, 0)
        _NoiseTiling ("Turbulence Tiling", Range(0.25, 6.0)) = 1.75
        _FlickerSpeed ("Flame Flicker Speed", Range(0.0, 20.0)) = 8.5
        _FlickerAmount ("Flame Flicker Amount", Range(0.0, 0.4)) = 0.12

        [Header(Erosion Blend and Soft Depth)]
        _ErosionStrength ("Rising Tip Erosion", Range(0.0, 1.5)) = 0.68
        _ErosionSoftness ("Erosion Edge Softness", Range(0.02, 0.5)) = 0.18
        _AlphaContrast ("Dual-Blend Darkening Weight", Range(0.0, 1.0)) = 0.52
        _SoftParticleFade ("Soft Depth Fade Distance", Range(0.01, 4.0)) = 0.45
        _CameraFadeNear ("Camera Fade Near", Range(0.0, 2.0)) = 0.25
        _CameraFadeFar ("Camera Fade Far", Range(0.1, 4.0)) = 1.0

        [Toggle(_FLIPBOOKBLENDING_ON)] _FlipbookBlending ("Enable Flipbook Blending (UV2 + AnimBlend)", Float) = 0
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent+4"
            "IgnoreProjector" = "True"
            "PreviewType" = "Plane"
        }

        Pass
        {
            Name "RealisticFireForward"
            Tags { "LightMode" = "UniversalForward" }

            // RGB carries covered emission; alpha controls how much of the background it absorbs.
            Blend One OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma shader_feature_local _FLIPBOOKBLENDING_ON

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            TEXTURE2D(_NoiseMap);
            SAMPLER(sampler_NoiseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                float4 _NoiseMap_ST;
                float4 _FlipbookGrid;
                half4 _CoreColor;
                half4 _MidColor;
                half4 _TipColor;
                half _EmissionStrength;
                half _CoreHeight;
                half _DistortStrength;
                float4 _ScrollSpeedA;
                float4 _ScrollSpeedB;
                half _NoiseTiling;
                half _FlickerSpeed;
                half _FlickerAmount;
                half _ErosionStrength;
                half _ErosionSoftness;
                half _AlphaContrast;
                half _SoftParticleFade;
                half _CameraFadeNear;
                half _CameraFadeFar;
                half _FlipbookBlending;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                half4 color : COLOR;
                #if defined(_FLIPBOOKBLENDING_ON)
                    float4 uv : TEXCOORD0;
                    float animBlend : TEXCOORD1;
                #else
                    float2 uv : TEXCOORD0;
                #endif
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float2 uv : TEXCOORD1;
                half4 color : COLOR;
                float fogFactor : TEXCOORD2;
                #if defined(_FLIPBOOKBLENDING_ON)
                    float3 uv2Blend : TEXCOORD3;
                #endif
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

                VertexPositionInputs posInputs = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = posInputs.positionCS;
                o.positionWS = posInputs.positionWS;
                o.color = v.color;
                o.fogFactor = ComputeFogFactor(posInputs.positionCS.z);

                #if defined(_FLIPBOOKBLENDING_ON)
                    o.uv = TRANSFORM_TEX(v.uv.xy, _BaseMap);
                    o.uv2Blend = float3(TRANSFORM_TEX(v.uv.zw, _BaseMap), v.animBlend);
                #else
                    o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                #endif

                return o;
            }

            float2 DistortTileSafeUV(float2 atlasUV, float2 distortOffset, out float2 localUV)
            {
                float2 grid = max(_FlipbookGrid.xy, float2(1.0, 1.0));
                float2 tileSize = 1.0 / grid;
                float2 scaled = atlasUV * grid;
                float2 tileIndex = floor(scaled);
                localUV = frac(scaled);

                // Anchor distortion lightly at flame base, whip organically toward upper licking tips
                float heightWeight = smoothstep(0.05, 0.85, localUV.y);
                float edgeDamp = sin(saturate(localUV.x) * PI);
                float2 offsetAtlas = distortOffset * tileSize * (heightWeight * (0.35 + 0.65 * edgeDamp));

                float2 pad = tileSize * 0.012;
                float2 tileMin = tileIndex * tileSize + pad;
                float2 tileMax = (tileIndex + 1.0) * tileSize - pad;
                return clamp(atlasUV + offsetAtlas, tileMin, tileMax);
            }

            half4 frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);

                float t = _Time.y;
                float2 grid = max(_FlipbookGrid.xy, float2(1.0, 1.0));
                float2 baseLocalUV = frac(i.uv * grid);

                // Dual-scrolling UV turbulence (world-phase offset prevents synced twins across fire pillars)
                float phase = dot(i.positionWS.xz, float2(0.37, 0.53));
                float2 noiseUV1 = baseLocalUV * _NoiseTiling + _ScrollSpeedA.xy * t + float2(phase, phase * 0.7);
                float2 noiseUV2 = baseLocalUV * (_NoiseTiling * 1.65) + _ScrollSpeedB.xy * t - float2(phase * 0.5, 0.0);

                half3 nA = SAMPLE_TEXTURE2D(_NoiseMap, sampler_NoiseMap, noiseUV1).rgb;
                half3 nB = SAMPLE_TEXTURE2D(_NoiseMap, sampler_NoiseMap, noiseUV2).rgb;

                // Combine texture turbulence with lightweight procedural curl so flames stay lively even on default gray
                float2 procCurl = float2(
                    sin(baseLocalUV.y * 9.0 - t * 6.5 + phase * 3.1) * 0.35,
                    cos(baseLocalUV.x * 7.5 - t * 5.2 + phase * 2.3) * 0.25
                );
                float2 texTurb = ((nA.rg + nB.rg) - 1.0) * 1.45;
                float2 distortOffset = (texTurb + procCurl) * _DistortStrength;

                float2 localUV;
                float2 warpedUV = DistortTileSafeUV(i.uv, distortOffset, localUV);
                half4 fireSample = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, warpedUV);

                #if defined(_FLIPBOOKBLENDING_ON)
                    float2 localUV2;
                    float2 warpedUV2 = DistortTileSafeUV(i.uv2Blend.xy, distortOffset, localUV2);
                    half4 fireSampleNext = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, warpedUV2);
                    fireSample = lerp(fireSample, fireSampleNext, (half)i.uv2Blend.z);
                #endif

                // Soft-particle depth fade + camera near fade
                float2 screenUV = GetNormalizedScreenSpaceUV(i.positionCS);
                float rawDepth = SampleSceneDepth(screenUV);
                float sceneZ = (unity_OrthoParams.w == 0.0)
                    ? LinearEyeDepth(rawDepth, _ZBufferParams)
                    : LinearDepthToEyeDepth(rawDepth);
                float thisZ = LinearEyeDepth(i.positionWS, GetWorldToViewMatrix());
                half softFade = (half)saturate((sceneZ - thisZ) / max(_SoftParticleFade, 0.001));
                half camFade = (half)saturate((thisZ - _CameraFadeNear) / max(_CameraFadeFar - _CameraFadeNear, 0.001));

                // Organic rising flame erosion
                half flameIntensity = fireSample.r;
                half striations = fireSample.g;
                half erodeMask = fireSample.b;
                half baseAlpha = fireSample.a;

                half turbMod = lerp(0.75h, 1.25h, saturate((nA.b + nB.g) * 0.5h));
                half lifeAlpha = saturate(i.color.a);
                half risingErode = (1.0h - lifeAlpha) * _ErosionStrength + pow(max(saturate((half)localUV.y), 1e-4h), 1.6h) * 0.22h;
                half erodeField = (erodeMask * 0.65h + flameIntensity * 0.35h) * baseAlpha * turbMod;
                half edgeWidth = max(_ErosionSoftness, fwidth(erodeField));
                half erosion = smoothstep(risingErode, risingErode + max(edgeWidth, 0.02h), erodeField);
                half coverage = baseAlpha * erosion * lifeAlpha * softFade * camFade;
                clip(coverage - 0.0001h);

                // Thin tongues stay crimson even where the atlas carries heat outside the dense body.
                half density = smoothstep(0.08h, 0.88h, baseAlpha);
                half heat = (flameIntensity * 0.76h + striations * 0.24h) * lerp(0.55h, 1.0h, density);
                heat *= lerp(0.94h, 1.06h, nB.r);
                half body = smoothstep(0.18h, 0.73h, heat);
                half baseHeat = 1.0h - smoothstep(0.0h, max(_CoreHeight, 0.001h), (half)localUV.y);
                half core = baseHeat * density * smoothstep(0.64h, 0.91h, heat);

                half flicker = 1.0h + (half)(sin(t * _FlickerSpeed + phase * 6.28) * 0.6 + sin(t * (_FlickerSpeed * 1.73) - phase * 4.1) * 0.4) * _FlickerAmount;

                half3 flameRGB = lerp(_TipColor.rgb, _MidColor.rgb, body);
                flameRGB = lerp(flameRGB, _CoreColor.rgb, core);
                half radiance = lerp(0.30h, 0.84h, body) + 0.76h * core;
                half3 emission = flameRGB * i.color.rgb * (_EmissionStrength * flicker * radiance);

                // At full fog add back only the fog obscured by the particle, not a whole fog-colored quad.
                half absorption = _AlphaContrast * lerp(1.0h, 0.45h, core);
                half3 fogged = MixFogColor(emission, half3(unity_FogColor.rgb) * absorption, (half)i.fogFactor);
                return half4(fogged * coverage, absorption * coverage);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
