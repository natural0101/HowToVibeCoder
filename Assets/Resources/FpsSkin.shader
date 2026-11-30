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
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(baseColorTexture);
            SAMPLER(sampler_baseColorTexture);
            CBUFFER_START(UnityPerMaterial)
                float4 baseColorFactor;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 normalVS : TEXCOORD0; float2 uv : TEXCOORD1; };
            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.normalVS = TransformWorldToViewDir(TransformObjectToWorldNormal(v.normalOS));
                o.uv = v.uv;
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                half3 n = normalize(i.normalVS);
                half key = saturate(dot(n, normalize(float3(-.45,.7,.55))) * .6 + .4);
                half3 complexion = SAMPLE_TEXTURE2D(baseColorTexture,sampler_baseColorTexture,i.uv).rgb * baseColorFactor.rgb;
                return half4(complexion * lerp(half3(.33,.27,.25), half3(.95,.88,.82), key), 1);
            }
            ENDHLSL
        }
    }
}
