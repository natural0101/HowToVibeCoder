Shader "HowToVibeCoder/VFX/HexEnergyShield"
{
    Properties
    {
        [Header(Noise Texture)]
        _NoiseMap ("Plasma Drift Noise (RGB)", 2D) = "gray" {}

        [Header(Shield Colors and Readability)]
        [HDR] _ShieldColor ("Primary Shield Cyan", Color) = (0.08, 0.68, 1.0, 1.0)
        [HDR] _RimColor ("Grazing Fresnel Edge Color", Color) = (0.07, 0.98, 0.72, 1.0)
        [HDR] _LowHealthColor ("Low Shield Warning Color", Color) = (1.0, 0.24, 0.36, 1.0)
        _ShieldHealth ("Shield Health Ratio (0-1)", Range(0.0, 1.0)) = 1.0
        _CenterAlpha ("Center Glass Opacity (Keep Low)", Range(0.0, 0.20)) = 0.012
        _FresnelPower ("Fresnel Rim Tightness", Range(1.2, 8.0)) = 3.7
        _FresnelIntensity ("Fresnel Rim HDR Intensity", Range(0.2, 6.0)) = 1.95

        [Header(Procedural Hex Honeycomb)]
        _HexScale ("Hex Density Scale", Range(1.0, 24.0)) = 13.5
        _HexLineWidth ("Hex Border Thickness", Range(0.01, 0.15)) = 0.052
        _HexBaseVisibility ("Hex Center Visibility", Range(0.0, 0.6)) = 0.07
        _HexRimVisibility ("Hex Rim Visibility", Range(0.1, 2.5)) = 1.20

        [Header(Animated Scanline Wave)]
        _ScanlineSpeed ("Scanline Speed", Range(-5.0, 5.0)) = 1.35
        _ScanlineFrequency ("Scanline Spatial Frequency", Range(0.5, 10.0)) = 2.2
        _ScanlineIntensity ("Scanline Intensity", Range(0.0, 2.5)) = 0.72

        [Header(Bullet Impact Ripple)]
        _HitPos ("Impact World Position (XYZ, W=Strength)", Vector) = (0, -100, 0, 1)
        _HitTime ("Impact Start Time (Time.time)", Float) = -99.0
        _HitDuration ("Impact Ripple Duration", Range(0.1, 2.5)) = 0.75
        _HitRippleSpeed ("Impact Ripple Expansion Speed", Range(0.5, 12.0)) = 4.2
        _HitRippleWidth ("Impact Ripple Ring Width", Range(0.05, 1.2)) = 0.28
        [HDR] _HitColor ("Impact Ripple HDR Color", Color) = (0.85, 0.97, 1.0, 1.0)
        _HitIntensity ("Impact Ripple Intensity", Range(0.0, 8.0)) = 3.4

        [Header(Floor and Geometry Intersection Rim)]
        _IntersectionDepth ("Intersection Rim Depth", Range(0.05, 2.0)) = 0.42
        _IntersectionIntensity ("Intersection Rim Intensity", Range(0.0, 5.0)) = 1.85
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent+10"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "HexEnergyShieldForward"
            Tags { "LightMode" = "UniversalForward" }

            Blend SrcAlpha One
            ZWrite Off
            ZTest LEqual
            Cull Back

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
                half4 _ShieldColor;
                half4 _RimColor;
                half4 _LowHealthColor;
                half _ShieldHealth;
                half _CenterAlpha;
                half _FresnelPower;
                half _FresnelIntensity;
                half _HexScale;
                half _HexLineWidth;
                half _HexBaseVisibility;
                half _HexRimVisibility;
                half _ScanlineSpeed;
                half _ScanlineFrequency;
                half _ScanlineIntensity;
                float4 _HitPos;
                float _HitTime;
                half _HitDuration;
                half _HitRippleSpeed;
                half _HitRippleWidth;
                half4 _HitColor;
                half _HitIntensity;
                half _IntersectionDepth;
                half _IntersectionIntensity;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 positionOS : TEXCOORD2;
                float3 normalOS : TEXCOORD3;
                float fogFactor : TEXCOORD4;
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
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.positionOS = v.positionOS.xyz;
                o.normalOS = normalize(v.normalOS);
                o.fogFactor = ComputeFogFactor(posInputs.positionCS.z);
                return o;
            }

            // Positive-modulo procedural hexagon SDF: returns float2(edgeDist, cellHash)
            float2 EvalHexPlane(float2 p)
            {
                const float2 r = float2(1.0, 1.7320508);
                const float2 h = r * 0.5;
                float2 a = p - r * floor(p / r) - h;
                float2 pB = p - h;
                float2 b = pB - r * floor(pB / r) - h;
                float2 gv = (dot(a, a) < dot(b, b)) ? a : b;
                float2 id = p - gv;
                float2 agv = abs(gv);
                float hexDist = max(dot(agv, float2(0.5, 0.8660254)), agv.x);
                float edgeDist = 0.5 - hexDist;
                float2 cellKey = floor(id * 2.0 + 0.5);
                float cellHash = frac(sin(dot(cellKey, float2(127.1, 311.7))) * 43758.5453);
                return float2(edgeDist, cellHash);
            }

            float HexBorderCoverage(float edgeDist, float footprint)
            {
                // Integrate both sides of the border so distant lines lose contrast, not gain width.
                float radius = max(footprint * 0.5, 0.001);
                float overlap = min(edgeDist + radius, _HexLineWidth) - max(edgeDist - radius, -_HexLineWidth);
                float coverage = saturate(overlap / (2.0 * radius));
                float innerScale = 1.0 - 2.0 * _HexLineWidth;
                float meanCoverage = 1.0 - innerScale * innerScale;
                return lerp(coverage, meanCoverage, smoothstep(0.25, 0.75, footprint));
            }

            // Seam-free triplanar hex projection in object space (tight blend reduces 45-deg ghosting)
            void SampleTriplanarHex(float3 posOS, float3 normalOS, float scale, out half hexLines, out half cellHash)
            {
                float3 blend = pow(max(abs(normalOS), 1e-4), 12.0);
                blend /= max(blend.x + blend.y + blend.z, 0.0001);

                float2 hX = EvalHexPlane(posOS.zy * scale);
                float2 hY = EvalHexPlane(posOS.xz * scale);
                float2 hZ = EvalHexPlane(posOS.xy * scale);

                float3 footprint = fwidth(posOS * scale);
                float lX = HexBorderCoverage(hX.x, max(footprint.z, footprint.y));
                float lY = HexBorderCoverage(hY.x, max(footprint.x, footprint.z));
                float lZ = HexBorderCoverage(hZ.x, max(footprint.x, footprint.y));

                hexLines = (half)saturate(lX * blend.x + lY * blend.y + lZ * blend.z);
                cellHash = (half)(hX.y * blend.x + hY.y * blend.y + hZ.y * blend.z);
            }

            half4 frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);

                float t = _Time.y;
                float3 normalWS = normalize(i.normalWS);
                float3 viewDirWS = GetWorldSpaceNormalizeViewDir(i.positionWS);

                // A blue inner shoulder gives way to a narrow green lip at grazing angles.
                half ndotv = (half)saturate(dot(normalWS, viewDirWS));
                half fresnel = pow(max(1.0h - ndotv, 1e-4h), _FresnelPower);
                half rimAA = min(fwidth(fresnel) * 0.5h, 0.18h);
                half rimLip = smoothstep(0.36h - rimAA, 0.49h + rimAA, fresnel);
                half rimShoulder = fresnel * (1.0h - rimLip);

                // Seam-free procedural hexagonal honeycomb
                half hexLines;
                half cellHash;
                SampleTriplanarHex(i.positionOS, normalize(i.normalOS), _HexScale, hexLines, cellHash);

                // Subtle plasma drift noise (pole-safe atan2)
                float2 driftUV = float2(atan2(i.normalOS.z, i.normalOS.x + 1e-5) * 0.31831, i.positionOS.y * 0.75 - t * 0.18);
                half3 noise = SAMPLE_TEXTURE2D(_NoiseMap, sampler_NoiseMap, driftUV).rgb;

                // A narrow moving front traces the cell borders, leaving tile interiors clear.
                float scanPhase = i.positionWS.y * _ScanlineFrequency * 0.25 - t * _ScanlineSpeed * 0.35;
                float scanDistance = abs(frac(scanPhase) - 0.5);
                float scanFootprint = fwidth(scanPhase);
                float scanAA = clamp(scanFootprint * 0.5, 0.001, 0.05);
                half scanBand = 1.0h - smoothstep(0.055 - scanAA, 0.075 + scanAA, scanDistance);
                scanBand = lerp(scanBand, 0.13h, smoothstep(0.15, 0.5, scanFootprint));
                half scanGlow = scanBand * _ScanlineIntensity * (0.10h + hexLines * lerp(0.95h, 1.35h, cellHash));

                // Expanding bullet impact ripple ring driven by _HitPos & _HitTime
                float hitAge = t - _HitTime;
                half hitWave = 0.0h;
                if (hitAge >= 0.0 && hitAge < _HitDuration)
                {
                    float distToHit = distance(i.positionWS, _HitPos.xyz);
                    float ringRadius = hitAge * _HitRippleSpeed;
                    float ringDist = (distToHit - ringRadius) / max(_HitRippleWidth, 0.04);
                    half ringMask = (half)exp(-(ringDist * ringDist));
                    half impactFlash = (half)(exp(-distToHit * 2.2) * saturate(1.0 - hitAge * 4.5));
                    half timeFade = pow(max(saturate(1.0h - (half)(hitAge / max(_HitDuration, 0.01))), 1e-4h), 1.5h);
                    half hitStrength = (half)saturate(_HitPos.w > 0.001 ? _HitPos.w : 1.0);
                    half hexHighlight = lerp(0.45h, 1.45h, saturate(hexLines + cellHash * 0.35h));
                    hitWave = (ringMask * hexHighlight + impactFlash * 1.2h) * timeFade * hitStrength;
                }

                // Soft depth-buffer floor / wall intersection rim
                float2 screenUV = GetNormalizedScreenSpaceUV(i.positionCS);
                float rawDepth = SampleSceneDepth(screenUV);
                float sceneZ = (unity_OrthoParams.w == 0.0)
                    ? LinearEyeDepth(rawDepth, _ZBufferParams)
                    : LinearDepthToEyeDepth(rawDepth);
                float thisZ = LinearEyeDepth(i.positionWS, GetWorldToViewMatrix());
                float depthDiff = sceneZ - thisZ;
                half intersectMask = (depthDiff > 0.0)
                    ? pow(max(1.0h - (half)saturate(depthDiff / max(_IntersectionDepth, 0.02)), 1e-4h), 2.2h)
                    : 0.0h;
                half intersectRim = intersectMask * _IntersectionIntensity * (0.65h + 0.55h * hexLines);

                // Low-shield health warning shift + slight instability flicker
                half lowHpT = 1.0h - smoothstep(0.08h, 0.40h, _ShieldHealth);
                half lowFlicker = lerp(1.0h, 0.78h + 0.22h * (half)sin(t * 28.0 + noise.b * 6.0), lowHpT);
                half3 baseCyan = lerp(_ShieldColor.rgb, _LowHealthColor.rgb, lowHpT * 0.72h);
                half3 edgeCyan = lerp(_RimColor.rgb, _LowHealthColor.rgb * 1.15h, lowHpT * 0.65h);

                // Compose layers while preserving clear view of Vanguard Boss through center
                half hexMask = hexLines * lerp(_HexBaseVisibility, _HexRimVisibility, saturate(fresnel * 1.35h + intersectMask + hitWave));
                half3 bodyCol = baseCyan * (_CenterAlpha + hexMask * (0.75h + 0.35h * noise.g));
                half3 rimCol = (baseCyan * rimShoulder + edgeCyan * rimLip)
                    * _FresnelIntensity * (0.85h + 0.30h * hexLines);
                half3 scanCol = edgeCyan * scanGlow;
                half3 intersectCol = edgeCyan * intersectRim;
                half3 impactCol = _HitColor.rgb * (hitWave * _HitIntensity);

                half3 finalRGB = (bodyCol + rimCol + scanCol + intersectCol + impactCol) * lowFlicker;
                half finalAlpha = saturate(_CenterAlpha + fresnel * 0.38h + rimLip * 0.38h + hexMask * 0.55h + scanGlow * 0.35h + intersectMask * 0.80h + hitWave * 0.85h);

                finalRGB = MixFog(finalRGB, i.fogFactor);
                return half4(finalRGB, finalAlpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
