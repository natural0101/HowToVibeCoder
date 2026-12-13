Shader "HowToVibeCoder/OpticalRibbon"
{
    Properties
    {
        [PerRendererData] _RibbonStart ("Start", Vector) = (0,0,0,0)
        [PerRendererData] _RibbonEnd ("End", Vector) = (0,0,0,0)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent+10" }
        Pass
        {
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _RibbonStart;
                float4 _RibbonEnd;
            CBUFFER_END

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 profile : TEXCOORD0;
                half3 tint : COLOR;
            };

            Varyings Vert(float3 positionOS : POSITION, float2 uv : TEXCOORD0, half4 color : COLOR)
            {
                // Stretch UVs run from socket to socket. The extra ribbon area is
                // only for scattered light; the original radius is profile.y = +/-1.
                const float skirt = 3.5;
                float3 axis = _RibbonEnd.xyz - _RibbonStart.xyz;
                float3 center = _RibbonStart.xyz + uv.x * axis;
                float3 vertex = TransformObjectToWorld(positionOS);
                Varyings o;
                o.positionCS = TransformWorldToHClip(center + (vertex - center) * skirt);
                o.profile = float2(uv.x, (uv.y * 2 - 1) * skirt);
                o.tint = color.rgb;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float radius = abs(i.profile.y);
                float aa = max(.04, .5 * fwidth(i.profile.y));
                float core = 1 - smoothstep(.72 - aa, 1 + aa, radius);
                float body = exp2(-3.3 * radius * radius);
                float scatter = .21 * exp2(-.61 * radius * radius);
                float tip = exp2(-110 * min(i.profile.x, 1 - i.profile.x));
                float filament = exp2(-16 * radius * radius) / (1 + aa * aa * 2);
                // Premultiplied centre keeps colour against bright walls. The
                // surrounding haze adds light without hiding the background.
                half3 beam = i.tint * (.57 * core + .55 * body + scatter * (1 + 2 * tip));
                beam += half3(1,.70,.46) * (.68 * filament + .24 * body * tip);
                return half4(beam, .90 * core);
            }
            ENDHLSL
        }
    }
}
