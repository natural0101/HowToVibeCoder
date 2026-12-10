Shader "HowToVibeCoder/SunsetGodray"
{
    Properties
    {
        _Color ("Scattered light", Color) = (1, .741, .494, .084)
        [Toggle(_DUST_MOTE)] _DustMote ("Dust billboard", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent+5" "DisableBatching"="True" }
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
                    float3 viewWS = GetWorldSpaceNormalizeViewDir(i.positionWS);
                    float3 viewOS = TransformWorldToObjectDir(viewWS);
                    float chord = saturate(abs(dot(normalize(i.positionOS), viewOS)));
                    float facing = saturate(abs(dot(normalize(i.normalWS), viewWS)));
                    float feather = chord * chord * smoothstep(0.0, 0.72, facing);

                    // The stretched sphere points from the landing (+0) to the window (+1).
                    float alongBeam = saturate(i.positionOS.y + 0.5);
                    float envelope = smoothstep(0.0, 0.58, alongBeam) * (1.0 - smoothstep(0.84, 1.0, alongBeam));
                    float3 lightTravelWS = TransformObjectToWorldDir(float3(0, -1, 0));
                    float forwardScatter = smoothstep(-0.65, 0.95, dot(viewWS, lightTravelWS));
                    half3 warmth = lerp(half3(1.08, 0.79, 0.61), half3(1.10, 1.00, 0.90), alongBeam);
                    float phase = dot(i.positionWS, float3(.91,.64,.37));
                    half shimmer = .94 + .04 * sin(phase + .17 * _Time.y) + .02 * sin(1.7 * phase - .12 * _Time.y);
                    float density = feather * envelope * lerp(0.72, 1.24, forwardScatter);
                    return half4(_Color.rgb * warmth, _Color.a * density * shimmer);
                #endif
            }
            ENDHLSL
        }
    }
}
