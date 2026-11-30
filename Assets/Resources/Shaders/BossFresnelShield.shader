Shader "HowToVibeCoder/Boss Fresnel Shield"
{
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

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
            };
            Varyings Vert(float3 positionOS : POSITION, float3 normalOS : NORMAL)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(positionOS);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(normalOS);
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                float facing = saturate(dot(normalize(i.normalWS), GetWorldSpaceNormalizeViewDir(i.positionWS)));
                float rim = 1.0 - smoothstep(0.0, 0.56, facing);
                float scan = 0.82 + 0.18 * sin(i.positionWS.y * 50.0 - _Time.y * 5.0);
                half3 color = lerp(half3(0.03, 0.72, 1.25), half3(1.55, 3.1, 3.6), rim * rim);
                return half4(color * rim * rim * scan, 0);
            }
            ENDHLSL
        }
    }
}
