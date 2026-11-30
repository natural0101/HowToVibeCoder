Shader "HowToVibeCoder/SunsetGodray"
{
    Properties
    {
        _Color ("Scattered light", Color) = (1, .741, .494, .084)
        [Toggle(_DUST_MOTE)] _DustMote ("Dust billboard", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent+5" }
        Pass
        {
            ZWrite Off
            Blend SrcAlpha One
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma shader_feature_local _DUST_MOTE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half _DustMote;
            CBUFFER_END
            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
                half4 color : COLOR;
                float3 positionOS : TEXCOORD3;
            };
            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionOS = v.positionOS.xyz;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.uv = v.uv;
                o.color = v.color;
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                #if defined(_DUST_MOTE)
                    float2 r = 2 * i.uv - 1;
                    half glow = saturate(1 - dot(r,r));
                    half lensFade = smoothstep(.65, 1.9, distance(i.positionWS, GetCameraPositionWS()));
                    return half4(_Color.rgb * i.color.rgb, _Color.a * i.color.a * glow * glow * lensFade);
                #else
                    half facing = abs(dot(normalize(i.normalWS), GetWorldSpaceNormalizeViewDir(i.positionWS)));
                    // Chord thickness in the unscaled sphere feathers the whole shaft,
                    // not only the last pixels of a stretched, near-flat silhouette.
                    float3 viewOS = normalize(TransformWorldToObject(GetCameraPositionWS()) - i.positionOS);
                    half thickness = pow(saturate(abs(dot(normalize(i.positionOS), viewOS))), 2.2);
                    half vertical = smoothstep(0, .75, i.uv.y) * (1 - smoothstep(.87, 1, i.uv.y));
                    float phase = dot(i.positionWS, float3(.91,.64,.37));
                    half shimmer = .94 + .04 * sin(phase + .17 * _Time.y) + .02 * sin(1.7 * phase - .12 * _Time.y);
                    return half4(_Color.rgb, _Color.a * pow(facing, 1.6) * thickness * vertical * shimmer);
                #endif
            }
            ENDHLSL
        }
    }
}
