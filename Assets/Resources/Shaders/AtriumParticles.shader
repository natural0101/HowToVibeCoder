Shader "NorthLift/Atmosphere"
{
    Properties
    {
        _Tint ("Tint", Color) = (1, 1, 1, 1)
        _Mode ("Profile", Float) = 0
        _Dst ("Destination blend", Float) = 10
    }

    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Blend SrcAlpha [_Dst]
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Tint;
                float _Mode;
                float _Dst;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                output.color = input.color * _Tint;
                return output;
            }

            float hash(float2 p)
            {
                return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.54);
            }

            float noise(float2 p)
            {
                float2 cell = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(hash(cell), hash(cell + float2(1, 0)), f.x),
                            lerp(hash(cell + float2(0, 1)), hash(cell + 1), f.x), f.y);
            }

            half4 frag(Varyings input) : SV_Target
            {
                float2 p = input.uv * 2.0 - 1.0;
                float r = length(p);
                half3 tint = input.color.rgb;
                float opacity;

                if (_Mode <= 0.5)
                {
                    float grain = noise(p * 4.0) * 0.65 + noise(p * 10.0) * 0.35;
                    float density = 1.0 - smoothstep(0.05, 1.0, r + (grain - 0.5) * 0.42);
                    opacity = density * (0.4 + 0.6 * grain) * (1.0 - smoothstep(0.84, 1.0, r));
                    // Thin dust catches amber light; dense smoke retains the authored tint.
                    tint *= lerp(half3(1.34, 1.08, 0.80), half3(1.0, 1.0, 1.0), density);
                }
                else if (_Mode <= 1.5)
                {
                    // The boss warning mesh samples the exact centre of this profile.
                    opacity = exp(-r * r * 7.0) * saturate(1.0 - r);
                }
                else if (_Mode <= 2.5)
                {
                    float along = saturate(input.uv.x);
                    float across = p.y / (0.36 + 0.60 * along);
                    float beam = exp(-3.0 * across * across);
                    opacity = 0.72 * beam * smoothstep(0.0, 0.18, along) *
                              (1.0 - smoothstep(0.12, 1.0, along)) *
                              (1.0 - smoothstep(0.80, 1.0, abs(p.y)));
                    // Preserve the cool flank and the red warning cue; enrich the warm spill only.
                    float warmSpill = saturate(tint.r - tint.b) * (1.0 - beam);
                    tint *= lerp(half3(1.0, 1.0, 1.0), half3(1.22, 1.04, 0.85), warmSpill);
                }
                else
                {
                    float grain = noise(p * 4.0) * 0.65 + noise(p * 10.0) * 0.35;
                    opacity = exp(-abs(r - 0.81) * 42.0) * (0.6 + 0.4 * grain);
                }

                return half4(tint, input.color.a * opacity);
            }
            ENDHLSL
        }
    }
}
