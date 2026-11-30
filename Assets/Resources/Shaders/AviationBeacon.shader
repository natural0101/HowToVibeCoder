Shader "HowToVibeCoder/AviationBeacon"
{
    Properties { _Color ("Lens", Color) = (1, 0.1647, 0.102, 1) }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
            CBUFFER_END
            struct Varyings { float4 positionCS : SV_POSITION; half intensity : TEXCOORD0; };
            Varyings Vert(float4 vertex : POSITION)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(vertex.xyz);
                float3 roof = TransformObjectToWorld(float3(0, 0, 0));
                float cycle = frac(_Time.y * 0.63 + dot(roof.xz, float2(0.016, 0.024)));
                o.intensity = 0.24 + 4.8 * (1.0 - smoothstep(0.025, 0.19, abs(cycle - 0.5)));
                return o;
            }
            half4 Frag(Varyings i) : SV_Target { return half4(_Color.rgb * i.intensity, 1); }
            ENDHLSL
        }
    }
}
