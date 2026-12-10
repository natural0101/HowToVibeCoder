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
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalVS : TEXCOORD0;
                float2 uv : TEXCOORD1;
                float3 positionVS : TEXCOORD2;
            };
            Varyings vert(Attributes v)
            {
                Varyings o;
                VertexPositionInputs position = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = position.positionCS;
                o.positionVS = position.positionVS;
                o.normalVS = TransformWorldToViewDir(TransformObjectToWorldNormal(v.normalOS));
                o.uv = v.uv;
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                half3 n = normalize(i.normalVS);
                half nDotKey = dot(n, normalize(half3(-0.45, 0.7, 0.55)));
                half wrappedKey = saturate(nDotKey * 0.6 + 0.4);
                half3 lighting = lerp(half3(0.33, 0.27, 0.25), half3(0.95, 0.88, 0.82), wrappedKey);

                // Red light travels farther into shadow at the diffuse terminator.
                half scatter = wrappedKey - saturate(nDotKey);
                lighting += half3(0.30, 0.08, 0.025) * scatter;

                half3 viewDir = normalize(-i.positionVS);
                half grazing = 1.0 - saturate(dot(n, viewDir));
                half backLight = saturate(dot(n, normalize(half3(0.75, 0.35, -0.55))));
                lighting += half3(0.26, 0.10, 0.045) * (grazing * grazing * backLight);

                half3 complexion = SAMPLE_TEXTURE2D(baseColorTexture, sampler_baseColorTexture, i.uv).rgb * baseColorFactor.rgb;
                return half4(complexion * lighting, 1);
            }
            ENDHLSL
        }
    }
}
