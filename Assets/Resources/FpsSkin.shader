Shader "Floor1/FPS Skin"
{
    Properties
    {
        baseColorTexture("Complexion", 2D) = "white" {}
        baseColorFactor("Skin tint", Vector) = (1,1,1,1)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _LIGHT_LAYERS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(baseColorTexture);
            SAMPLER(sampler_baseColorTexture);
            CBUFFER_START(UnityPerMaterial)
                float4 baseColorFactor;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS : TEXCOORD0;
                float2 uv : TEXCOORD1;
                float3 positionWS : TEXCOORD2;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                VertexPositionInputs position = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = position.positionCS;
                o.positionWS = position.positionWS;
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.uv = v.uv;
                return o;
            }

            // Wrap the red channel a little further around the fingers than
            // the blue. Keep reflections broad, not a sharp enamel highlight.
            void SkinLight(Light lamp, half3 n, half3 eye, inout half3 diffuse, inout half3 sheen)
            {
                #if defined(_LIGHT_LAYERS)
                if (!IsMatchingLightLayer(lamp.layerMask, GetMeshRenderingLayer())) return;
                #endif
                half3 flux = lamp.color * min(lamp.distanceAttenuation, 5.0);
                half cosine = dot(n, lamp.direction);
                half facing = saturate(cosine);
                half wrap = saturate(cosine * .71h + .29h);
                diffuse += flux * (facing + (wrap - facing) * half3(.88h,.51h,.33h));
                half3 h = SafeNormalize(eye + lamp.direction);
                half grain = pow(saturate(dot(n, h)), 24.0h);
                half rim = 1.0h - saturate(dot(n, eye));
                sheen += flux * (grain * .058h * facing + .019h * rim * rim * wrap);
            }

            half4 frag(Varyings i) : SV_Target
            {
                half3 n = NormalizeNormalPerPixel(i.normalWS);
                half3 eye = GetWorldSpaceNormalizeViewDir(i.positionWS);
                half3 albedo = SAMPLE_TEXTURE2D(baseColorTexture, sampler_baseColorTexture, i.uv).rgb * baseColorFactor.rgb;
                half3 diffuse = 0;
                half3 sheen = 0;
                SkinLight(GetMainLight(), n, eye, diffuse, sheen);
                #if defined(_ADDITIONAL_LIGHTS) || defined(_ADDITIONAL_LIGHTS_VERTEX)
                InputData inputData = (InputData)0;
                inputData.positionWS = i.positionWS;
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                #if USE_CLUSTER_LIGHT_LOOP
                [loop] for (uint j = 0; j < min(URP_FP_DIRECTIONAL_LIGHTS_COUNT, MAX_VISIBLE_LIGHTS); ++j)
                {
                    SkinLight(GetAdditionalLight(j, i.positionWS), n, eye, diffuse, sheen);
                }
                #endif
                uint count = GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(count)
                    SkinLight(GetAdditionalLight(lightIndex, i.positionWS), n, eye, diffuse, sheen);
                LIGHT_LOOP_END
                #endif
                // The overlay camera has its own depth. Room irradiance, not
                // screen-space occlusion from a distant wall, belongs on the hand.
                half3 indirect = max(SampleSH(n), .028h);
                half3 energy = indirect * 1.05h + diffuse * .66h;
                half maximum = max(energy.r, max(energy.g, energy.b));
                half shoulder = rcp(1.0h + .58h * max(0.0h, maximum - .68h));
                return half4((albedo * energy + sheen) * shoulder, 1);
            }
            ENDHLSL
        }
    }
}
