Shader "HowToVibeCoder/Boss Fresnel Shield"
{
    Properties
    {
        _ShieldHealth ("Shield Health", Range(0, 1)) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Blend One One
            ColorMask RGB
            Cull Back
            ZWrite Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _ShieldHealth;
            CBUFFER_END

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float heightOS : TEXCOORD2;
            };
            Varyings Vert(float3 positionOS : POSITION, float3 normalOS : NORMAL)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(positionOS);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(normalOS);
                o.heightOS = positionOS.y;
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                float facing = saturate(dot(normalize(i.normalWS), GetWorldSpaceNormalizeViewDir(i.positionWS)));
                float rim = 1.0 - smoothstep(0.0, 0.56, facing);

                // Filter the moving stripe in unwrapped coordinates so the repeat seam stays quiet.
                float phase = i.heightOS * 1.5 - _Time.y * 0.30;
                float footprint = fwidth(phase);
                float edgeWidth = max(0.014, footprint * 0.5);
                float stripeDistance = abs(frac(phase) - 0.5);
                float stripe = 1.0 - smoothstep(0.13 - edgeWidth, 0.13 + edgeWidth, stripeDistance);
                stripe = lerp(stripe, 0.26, smoothstep(0.25, 0.5, footprint));

                // The controller supplies shield charge, independently of the boss's body HP.
                float damaged = 1.0 - smoothstep(0.63, 0.67, _ShieldHealth);
                float critical = 1.0 - smoothstep(0.31, 0.35, _ShieldHealth);
                half3 field = lerp(half3(0.04, 0.78, 1.55), half3(1.55, 0.56, 0.06), damaged);
                field = lerp(field, half3(1.65, 0.10, 0.22), critical);
                half3 crest = lerp(half3(0.22, 1.65, 1.10), half3(1.95, 1.15, 0.23), damaged);
                crest = lerp(crest, half3(1.95, 0.32, 0.64), critical);
                return half4(lerp(field, crest, stripe) * rim * rim * 1.7, 0);
            }
            ENDHLSL
        }
    }
}
