Shader "HowToVibeCoder/VFX/BlackbodyExplosion"
{
    Properties
    {
        [Header(Textures)]
        _BaseMap ("Explosion Atlas (R:Temp G:Shade B:Erode A:Alpha)", 2D) = "white" {}

        [Header(Blackbody Temperature Ramp)]
        [HDR] _FireCoreColor ("Incandescent Core Color", Color) = (1.0, 0.78, 0.48, 1.0)
        [HDR] _FireMidColor ("Burnt Orange Fire Color", Color) = (1.0, 0.31, 0.04, 1.0)
        [HDR] _FireDeepColor ("Deep Crimson Fire Color", Color) = (0.68, 0.08, 0.015, 1.0)
        _HeatIntensity ("Heat Intensity", Range(0.0, 3.0)) = 1.05
        _FireThreshold ("Fire Cutoff Threshold", Range(0.0, 0.8)) = 0.22
        _EmissionStrength ("Fire HDR Emission", Range(0.0, 8.0)) = 2.35
        _CorePower ("Core Tightness Power", Range(1.0, 5.0)) = 3.2

        [Header(Volumetric Charcoal Smoke)]
        _SmokeLitColor ("Smoke Lit Crest Color", Color) = (0.52, 0.54, 0.58, 1.0)
        _SmokeShadowColor ("Smoke Deep Charcoal Color", Color) = (0.15, 0.15, 0.18, 1.0)
        _RimLightColor ("Cool Slate-Cyan Rim Light", Color) = (0.28, 0.48, 0.64, 1.0)
        _RimLightStrength ("Cool Rim Light Strength", Range(0.0, 2.0)) = 0.38
        _InternalGlowColor ("Internal Ember Backlight", Color) = (0.92, 0.28, 0.05, 1.0)
        _InternalGlow ("Internal Backlight Strength", Range(0.0, 3.0)) = 1.55
        _SmokeOpacity ("Smoke Density Opacity", Range(0.0, 2.0)) = 0.78

        [Header(Erosion and Soft Particles)]
        _ErosionStrength ("Alpha Erosion Strength", Range(0.0, 1.5)) = 0.88
        _ErosionSoftness ("Erosion Edge Softness", Range(0.02, 0.8)) = 0.42
        _SoftParticleFade ("Soft Depth Fade Distance", Range(0.01, 4.0)) = 0.75
        _CameraFadeNear ("Camera Fade Near", Range(0.0, 2.0)) = 0.30
        _CameraFadeFar ("Camera Fade Far", Range(0.1, 4.0)) = 1.15

        [Toggle(_FLIPBOOKBLENDING_ON)] _FlipbookBlending ("Enable Flipbook Blending (UV2 + AnimBlend)", Float) = 0
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent+2"
            "IgnoreProjector" = "True"
            "PreviewType" = "Plane"
        }

        Pass
        {
            Name "BlackbodyExplosionForward"
            Tags { "LightMode" = "UniversalForward" }

            Blend SrcAlpha OneMinusSrcAlpha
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

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _FireCoreColor;
                half4 _FireMidColor;
                half4 _FireDeepColor;
                half _HeatIntensity;
                half _FireThreshold;
                half _EmissionStrength;
                half _CorePower;
                half4 _SmokeLitColor;
                half4 _SmokeShadowColor;
                half4 _RimLightColor;
                half _RimLightStrength;
                half4 _InternalGlowColor;
                half _InternalGlow;
                half _SmokeOpacity;
                half _ErosionStrength;
                half _ErosionSoftness;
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

            // ACES-tuned physical blackbody ramp: dark soot -> crimson -> burnt orange -> crisp warm-white core.
            // Deliberately avoids high-green acid yellow tones that blow out under ACES + warm Bloom.
            half3 EvaluateBlackbody(half t)
            {
                half deepT = saturate(t * 2.3h);
                half midT = smoothstep(0.28h, 0.74h, t);
                half coreT = pow(max(smoothstep(0.68h, 1.0h, t), 1e-4h), _CorePower);

                half3 col = lerp(half3(0.0h, 0.0h, 0.0h), _FireDeepColor.rgb, deepT);
                col = lerp(col, _FireMidColor.rgb, midT);
                col = lerp(col, _FireCoreColor.rgb, coreT);
                return col;
            }

            half4 frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);

                half4 packed = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv);
                #if defined(_FLIPBOOKBLENDING_ON)
                    half4 packedNext = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv2Blend.xy);
                    packed = lerp(packed, packedNext, (half)i.uv2Blend.z);
                #endif

                half tempMask = packed.r;
                half smokeShade = packed.g;
                half erodeNoise = packed.b;
                half baseAlpha = packed.a;

                // Soft-particle depth intersection fade + near-lens fade
                float2 screenUV = GetNormalizedScreenSpaceUV(i.positionCS);
                float rawDepth = SampleSceneDepth(screenUV);
                float sceneZ = (unity_OrthoParams.w == 0.0)
                    ? LinearEyeDepth(rawDepth, _ZBufferParams)
                    : LinearDepthToEyeDepth(rawDepth);
                float thisZ = LinearEyeDepth(i.positionWS, GetWorldToViewMatrix());
                half softFade = (half)saturate((sceneZ - thisZ) / max(_SoftParticleFade, 0.001));
                half camFade = (half)saturate((thisZ - _CameraFadeNear) / max(_CameraFadeFar - _CameraFadeNear, 0.001));

                // Soft feathered volumetric cloud alpha: preserve texture feathering (never hard sticker cutout!)
                half lifeAlpha = saturate(i.color.a);
                half softCloud = pow(max(baseAlpha, 1e-4h), 1.35h);
                half erodeThreshold = (1.0h - lifeAlpha) * _ErosionStrength;
                half erodeField = erodeNoise * 0.68h + baseAlpha * 0.48h;
                half erodeMask = smoothstep(erodeThreshold, erodeThreshold + max(_ErosionSoftness, 0.08h), erodeField);
                half erodedAlpha = softCloud * lerp(1.0h, erodeMask, smoothstep(0.96h, 0.18h, lifeAlpha));
                half finalAlpha = saturate(erodedAlpha * smoothstep(0.0h, 0.12h, lifeAlpha) * _SmokeOpacity) * softFade * camFade;

                clip(finalAlpha - 0.004h);

                // Particle vertex color luminance cools fire -> lush volumetric smoke over lifetime
                // Curl-noise breakup prevents circular "fried-egg" bullseyes inside puffs
                half vertexHeat = max(i.color.r, max(i.color.g, i.color.b));
                half heatDriver = vertexHeat * saturate(lifeAlpha * 1.35h - 0.08h);
                half turbulentTemp = tempMask * lerp(0.76h, 1.18h, erodeNoise);
                half temperature = saturate(turbulentTemp * _HeatIntensity * heatDriver);

                // Volumetric 3D shaded smoke (lush cool-slate crests + deep charcoal crevices, never blooms)
                half3 smokeColor = lerp(_SmokeShadowColor.rgb, _SmokeLitColor.rgb, saturate(smokeShade));

                // Subtle cool cyan-slate rim light on billowing upper/outer smoke crests (matches benchmark contrast)
                half coolRim = smoothstep(0.42h, 0.95h, smokeShade) * (1.0h - smoothstep(0.10h, 0.55h, temperature));
                smokeColor += _RimLightColor.rgb * (coolRim * _RimLightStrength);

                // Warm orange-amber under-glow illuminating the smoke belly around the incandescent ignition heart
                half internalScatter = smoothstep(0.04h, 0.60h, temperature) * (1.0h - smokeShade * 0.52h);
                smokeColor += _InternalGlowColor.rgb * (internalScatter * _InternalGlow);

                // Smooth blackbody incandescent fire heart (wide ramp -> organic fiery transition, no hard ring)
                half fireMask = smoothstep(_FireThreshold, saturate(_FireThreshold + 0.50h), temperature);
                half3 fireEmission = EvaluateBlackbody(temperature) * (_EmissionStrength * fireMask);

                // Tint fire gently by vertex hue while keeping smoke natural volumetric grey
                half3 fireTint = lerp(half3(1.0h, 1.0h, 1.0h), saturate(i.color.rgb / max(vertexHeat, 0.001h)), 0.55h);
                half3 finalRGB = lerp(smokeColor, smokeColor * 0.52h + fireEmission * fireTint, saturate(fireMask * 1.08h));

                finalRGB = MixFog(finalRGB, i.fogFactor);
                return half4(finalRGB, finalAlpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
