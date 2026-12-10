Shader "HowToVibeCoder/AviationBeacon"
{
    Properties { _Color ("Lens", Color) = (1, 0.1647, 0.102, 1) }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "DisableBatching"="True" }
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
            CBUFFER_END
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 lensOffset : TEXCOORD0;
                half pulse : TEXCOORD1;
            };
            Varyings Vert(float4 vertex : POSITION)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(vertex.xyz);
                float3 roof = TransformObjectToWorld(float3(0, 0, 0));
                float3 viewOS = TransformWorldToObjectDir(GetWorldSpaceNormalizeViewDir(roof));
                // Project the whole box onto one lens, so a corner view never produces two hot spots.
                float3 offset = vertex.xyz * 2.0;
                o.lensOffset = offset - viewOS * dot(offset, viewOS);

                float cycle = frac(_Time.y * 0.63 + dot(roof.xz, float2(0.016, 0.024)));
                float wave = 0.5 - 0.5 * cos(2.0 * PI * cycle);
                float shoulder = wave * wave;
                o.pulse = shoulder * lerp(0.18, 1.0, shoulder * shoulder);
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                float lens = exp2(-3.2 * dot(i.lensOffset, i.lensOffset));
                // A distant lens fits in one pixel: use its mean brightness instead of sampling a flickering hot spot.
                float pixelWidth = max(length(ddx(i.lensOffset)), length(ddy(i.lensOffset)));
                lens = lerp(lens, 0.33, smoothstep(0.55, 1.8, pixelWidth));
                float intensity = 0.09 + lens * 0.20 + i.pulse * (0.32 + 4.6 * lens);
                return half4(_Color.rgb * intensity, 1);
            }
            ENDHLSL
        }
    }
}
