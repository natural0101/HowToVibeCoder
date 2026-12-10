Shader "HowToVibeCoder/VFX/ElectricArc"
{
    Properties
    {
        [Header(Noise Texture)]
        _NoiseMap ("Lightning Noise (R:Bend G:Crackle B:Shimmer)", 2D) = "gray" {}

        [Header(Plasma Filament Colors)]
        [HDR] _CoreColor ("Pure White Filament Core", Color) = (0.98, 0.995, 1.0, 1.0)
        [HDR] _CoronaColor ("Electric Cyan-Blue Corona", Color) = (0.14, 0.68, 1.0, 1.0)
        _CoreIntensity ("Core HDR Intensity", Range(0.5, 10.0)) = 4.6
        _CoronaIntensity ("Corona HDR Intensity", Range(0.2, 6.0)) = 2.1
        _CoreWidth ("Razor Core Width", Range(0.02, 0.35)) = 0.085
        _CoronaWidth ("Corona Width", Range(0.10, 0.85)) = 0.36
        _EndpointFlare ("Endpoint Contact Flare Boost", Range(0.0, 2.0)) = 0.55

        [Header(Arc Motion and Crackle)]
        _NoiseScale ("Noise Tiling Along Bolt", Range(0.5, 12.0)) = 3.2
        _DisplacementAmount ("UV Bolt Displacement", Range(0.0, 0.75)) = 0.24
        _ScrollSpeed ("Plasma Scroll Speed", Range(-20.0, 20.0)) = 7.5
        _FlickerRate ("High-Voltage Snap Rate (Hz)", Range(1.0, 45.0)) = 26.0
        _EndTaper ("Endpoint Smooth Taper", Range(0.02, 0.45)) = 0.14
        _CrackleStrength ("Crackle Filament Modulation", Range(0.0, 1.0)) = 0.55

        [Header(Soft Depth Fade)]
        _SoftParticleFade ("Soft Depth Fade Distance", Range(0.01, 2.0)) = 0.14
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent+8"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "ElectricArcForward"
            Tags { "LightMode" = "UniversalForward" }

            Blend SrcAlpha One
            ZWrite Off
            ZTest LEqual
            Cull Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            TEXTURE2D(_NoiseMap);
            SAMPLER(sampler_NoiseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _NoiseMap_ST;
                half4 _CoreColor;
                half4 _CoronaColor;
                half _CoreIntensity;
                half _CoronaIntensity;
                half _CoreWidth;
                half _CoronaWidth;
                half _EndpointFlare;
                half _NoiseScale;
                half _DisplacementAmount;
                half _ScrollSpeed;
                half _FlickerRate;
                half _EndTaper;
                half _CrackleStrength;
                half _SoftParticleFade;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float2 uv : TEXCOORD1;
                half4 color : COLOR;
                float fogFactor : TEXCOORD2;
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
                o.uv = v.uv;
                o.color = v.color;
                o.fogFactor = ComputeFogFactor(posInputs.positionCS.z);
                return o;
            }

            // A view-facing LineRenderer has no curved mesh normals. Approximate a
            // cylindrical Fresnel rim with |x/r|^4, averaged across the pixel.
            float FilamentRim(float across, float radius, float halfPixel)
            {
                float2 edges = clamp((across + float2(-halfPixel, halfPixel)) / radius, -1.0, 1.0);
                float2 squared = edges * edges;
                float2 integral = edges * squared * squared;
                return saturate((integral.y - integral.x) * radius / (10.0 * halfPixel));
            }

            half4 frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);

                float t = _Time.y;
                float snapTime = floor(t * _FlickerRate) / max(_FlickerRate, 1.0);

                // Smooth endpoint taper so the bolt pins cleanly to emitter & hit point
                half endTaper = smoothstep(0.0h, _EndTaper, (half)i.uv.x)
                              * smoothstep(0.0h, _EndTaper, (half)(1.0 - i.uv.x));

                // Dual-frequency plasma noise sampling along bolt length (uv.x)
                float2 nUV1 = float2(i.uv.x * _NoiseScale - t * _ScrollSpeed * 0.22, snapTime * 1.73 + 0.17);
                float2 nUV2 = float2(i.uv.x * (_NoiseScale * 2.35) + t * _ScrollSpeed * 0.35, i.uv.y * 0.65 - snapTime * 2.41);

                half3 n1 = SAMPLE_TEXTURE2D(_NoiseMap, sampler_NoiseMap, nUV1).rgb;
                half3 n2 = SAMPLE_TEXTURE2D(_NoiseMap, sampler_NoiseMap, nUV2).rgb;

                // Combine texture displacement with subtle high-freq harmonic jitter so arcs stay jagged even on default noise
                half procJitter = (half)(sin(i.uv.x * 29.0 + snapTime * 47.0) * 0.55 + sin(i.uv.x * 63.0 - snapTime * 71.0) * 0.45);
                half texBend = (n1.r - 0.5h) * 2.0h;
                half displacement = (texBend * 0.8h + procJitter * 0.2h) * _DisplacementAmount * endTaper;

                float rawAcross = (i.uv.y - 0.5) * 2.0;
                float across = rawAcross + displacement;
                float distCenter = abs(across);
                float halfPixel = max(0.5 * fwidth(across), 0.0001);
                half ribbonEdgeFade = 1.0h - smoothstep(0.72h, 1.0h, abs(rawAcross));

                // Filter the actual width, rather than snapping distant forks to a whole pixel.
                float coreRadius = max(_CoreWidth * lerp(0.55h, 1.0h, endTaper), 0.015h);
                float coreAA = max(halfPixel, 0.12 * coreRadius);
                float covered = min(across + coreAA, coreRadius) - max(across - coreAA, -coreRadius);
                half coreMask = (half)saturate(covered / (2.0 * coreAA));

                // Controlled electric cyan-blue corona + crackle micro-veins
                half coronaSigma = max(_CoronaWidth * lerp(0.60h, 1.0h, endTaper), 0.04h);
                half crackleMod = lerp(1.0h, saturate(0.45h + n2.g * 1.15h), _CrackleStrength);
                half coronaMask = exp(-pow(max(distCenter / coronaSigma, 1e-4h), 1.65h)) * crackleMod;

                // A narrow packet runs along the corona without breaking the white conductor.
                float phase = i.uv.x * _NoiseScale * 1.5 - t * _ScrollSpeed * 0.3;
                float phaseAA = max(0.5 * fwidth(phase), 0.02);
                float2 phaseEdges = frac(phase) + float2(-phaseAA, phaseAA);
                float2 pulseIntegral = floor(phaseEdges) * 0.18 + min(frac(phaseEdges), 0.18);
                half pulse = (half)saturate((pulseIntegral.y - pulseIntegral.x) / (2.0 * phaseAA));
                half rim = (half)FilamentRim(across, coronaSigma, halfPixel);
                half side = (half)saturate(0.5 + 0.5 * across / coronaSigma);
                half3 rimTint = lerp(half3(0.86h, 1.16h, 0.96h), half3(1.10h, 0.78h, 1.12h), side);

                // Subtle high-voltage micro-shimmer (no blinding flash wash)
                half voltagePulse = lerp(0.82h, 1.18h, n2.b);

                // Soft depth intersection fade
                float2 screenUV = GetNormalizedScreenSpaceUV(i.positionCS);
                float rawDepth = SampleSceneDepth(screenUV);
                float sceneZ = (unity_OrthoParams.w == 0.0)
                    ? LinearEyeDepth(rawDepth, _ZBufferParams)
                    : LinearDepthToEyeDepth(rawDepth);
                float thisZ = LinearEyeDepth(i.positionWS, GetWorldToViewMatrix());
                half softFade = (half)saturate((sceneZ - thisZ) / max(_SoftParticleFade, 0.001));

                // Subtle bright contact hotspot near emitter & impact endpoints (matches cyan beam benchmark)
                half nearEndA = exp(-pow(max((half)i.uv.x / 0.11h, 1e-4h), 1.6h));
                half nearEndB = exp(-pow(max((half)(1.0 - i.uv.x) / 0.11h, 1e-4h), 1.6h));
                half endHotspot = 1.0h + (nearEndA + nearEndB) * _EndpointFlare;

                // Assemble HDR electric bolt (pure white core + #38B6FF electric cyan corona, zero yellow wash)
                half3 coreRGB = _CoreColor.rgb * (_CoreIntensity * coreMask * endHotspot);
                half packet = pulse * _CrackleStrength;
                half3 coronaProfile = coronaMask * (1.0h + 0.65h * packet) + rimTint * rim * (0.55h + packet);
                half3 coronaRGB = _CoronaColor.rgb * coronaProfile * _CoronaIntensity * lerp(1.0h, endHotspot, 0.65h);
                half3 boltRGB = (coreRGB + coronaRGB) * i.color.rgb * voltagePulse;

                half alpha = saturate((coreMask + coronaMask * 0.75h + rim * 0.25h) * endTaper * ribbonEdgeFade * i.color.a * softFade);
                boltRGB = MixFogColor(boltRGB, half3(0.0h, 0.0h, 0.0h), i.fogFactor);

                return half4(boltRGB, alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
