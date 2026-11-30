Shader "HowToVibeCoder/VFX/HologramBubble"
{
    Properties
    {
        [Header(Optional Text Overlay)]
        _BaseMap ("Optional Text/Glyph Overlay (RGBA)", 2D) = "black" {}
        _UseBaseMap ("Blend Text Overlay (0=Frame Only, 1=Text)", Range(0.0, 1.0)) = 0.0

        [Header(Holographic Cyan Glass and Rim)]
        _GlassColor ("Translucent Dark-Cyan Glass", Color) = (0.03, 0.16, 0.24, 0.56)
        [HDR] _BorderColor ("Glowing Cyan Rim Color (#38D4FF)", Color) = (0.22, 0.83, 1.0, 1.0)
        [HDR] _TextColor ("Crisp Backlit Text Color", Color) = (0.95, 0.99, 1.0, 1.0)
        _BorderIntensity ("Border HDR Glow Intensity", Range(0.5, 6.0)) = 2.65
        _TextIntensity ("Text HDR Backlight Intensity", Range(0.5, 4.0)) = 1.55

        [Header(Speech Bubble Geometry SDF)]
        _Aspect ("Bubble Width/Height Aspect", Range(0.5, 6.0)) = 2.25
        _CornerRadius ("Corner Radius", Range(0.02, 0.45)) = 0.18
        _BorderWidth ("Primary Neon Border Width", Range(0.005, 0.08)) = 0.022
        _InnerRimOffset ("Double-Rim Inner Offset", Range(0.0, 0.08)) = 0.032
        _OuterGlowWidth ("Outer Halo Spread", Range(0.01, 0.20)) = 0.075
        _TailHeight ("Pointer Tail Bottom Space", Range(0.0, 0.35)) = 0.18
        _TailX ("Pointer Tail Horizontal Offset (-0.4..0.4)", Range(-0.4, 0.4)) = -0.18

        [Header(Hologram Scanlines and Flicker)]
        _ScanlineDensity ("Scanline Density", Range(5.0, 120.0)) = 38.0
        _ScanlineSpeed ("Scanline Scroll Speed", Range(-8.0, 8.0)) = 2.2
        _ScanlineStrength ("Scanline Contrast", Range(0.0, 0.5)) = 0.16
        _FlickerAmount ("Hologram Micro-Flicker", Range(0.0, 0.25)) = 0.04
        _GlobalAlpha ("Master Fade Alpha", Range(0.0, 1.0)) = 1.0
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent+18"
            "IgnoreProjector" = "True"
            "PreviewType" = "Plane"
        }

        Pass
        {
            Name "HologramBubbleForward"
            Tags { "LightMode" = "UniversalForward" }

            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half _UseBaseMap;
                half4 _GlassColor;
                half4 _BorderColor;
                half4 _TextColor;
                half _BorderIntensity;
                half _TextIntensity;
                half _Aspect;
                half _CornerRadius;
                half _BorderWidth;
                half _InnerRimOffset;
                half _OuterGlowWidth;
                half _TailHeight;
                half _TailX;
                half _ScanlineDensity;
                half _ScanlineSpeed;
                half _ScanlineStrength;
                half _FlickerAmount;
                half _GlobalAlpha;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

                VertexPositionInputs posInputs = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = posInputs.positionCS;
                o.uv = v.uv;
                o.color = v.color;
                return o;
            }

            float SdRoundedBox(float2 p, float2 halfSize, float radius)
            {
                float r = min(radius, min(halfSize.x, halfSize.y) - 0.002);
                float2 q = abs(p) - halfSize + r;
                return length(max(q, 0.0)) + min(max(q.x, q.y), 0.0) - r;
            }

            // Exact signed distance to a 2D triangle (used for speech-bubble pointer tail)
            float SdTriangle(float2 p, float2 p0, float2 p1, float2 p2)
            {
                float2 e0 = p1 - p0, e1 = p2 - p1, e2 = p0 - p2;
                float2 v0 = p - p0, v1 = p - p1, v2 = p - p2;
                float2 pq0 = v0 - e0 * saturate(dot(v0, e0) / max(dot(e0, e0), 1e-6));
                float2 pq1 = v1 - e1 * saturate(dot(v1, e1) / max(dot(e1, e1), 1e-6));
                float2 pq2 = v2 - e2 * saturate(dot(v2, e2) / max(dot(e2, e2), 1e-6));
                float s = sign(e0.x * e2.y - e0.y * e2.x);
                float2 d = min(min(
                    float2(dot(pq0, pq0), s * (v0.x * e0.y - v0.y * e0.x)),
                    float2(dot(pq1, pq1), s * (v1.x * e1.y - v1.y * e1.x))),
                    float2(dot(pq2, pq2), s * (v2.x * e2.y - v2.y * e2.x)));
                return -sqrt(max(d.x, 1e-8)) * sign(d.y);
            }

            half4 frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);

                float aspect = max((float)_Aspect, 0.5);
                // Aspect-corrected coordinates: X in [-aspect*0.5, +aspect*0.5], Y in [-0.5, +0.5]
                float2 p = float2((i.uv.x - 0.5) * aspect, i.uv.y - 0.5);

                // Leave clean outer padding for the soft neon bloom halo + bottom space for pointer tail
                float pad = 0.075;
                float tailH = (float)_TailHeight;
                float boxBottom = -0.5 + pad + tailH;
                float boxTop = 0.5 - pad;
                float boxCenterY = 0.5 * (boxBottom + boxTop);
                float2 boxHalf = float2(aspect * 0.5 - pad, max(0.5 * (boxTop - boxBottom), 0.08));

                float dBox = SdRoundedBox(p - float2(0.0, boxCenterY), boxHalf, (float)_CornerRadius);

                // Union with crisp angled pointer tail at bottom
                float dBubble = dBox;
                if (tailH > 0.01)
                {
                    float tx = (float)_TailX * aspect;
                    float2 tA = float2(tx - 0.06, boxBottom + 0.045);
                    float2 tB = float2(tx + 0.14, boxBottom + 0.045);
                    float2 tTip = float2(tx + 0.09, -0.5 + pad * 0.7);
                    float dTail = SdTriangle(p, tA, tB, tTip);
                    dBubble = min(dBox, dTail);
                }

                float aa = max(fwidth(dBubble), 0.0025);

                // Interior translucent dark-cyan glass fill
                half insideMask = (half)(1.0 - smoothstep(-aa, aa, dBubble));

                // Crisp glowing primary border + subtle secondary inner tech rim
                float borderDist = abs(dBubble);
                half primaryBorder = (half)(1.0 - smoothstep((float)_BorderWidth * 0.5, (float)_BorderWidth * 0.5 + aa * 1.4, borderDist));

                float innerDist = abs(dBubble + (float)_InnerRimOffset);
                half innerRim = (half)(1.0 - smoothstep((float)_BorderWidth * 0.25, (float)_BorderWidth * 0.25 + aa * 1.4, innerDist)) * insideMask * 0.35h;

                // Soft outer holographic cyan halo glow
                half outerHalo = (half)exp(-pow(max(max(dBubble, 0.0) / max((float)_OuterGlowWidth, 0.01), 1e-4), 1.45)) * 0.52h;
                // Subtle inner edge gradient glow
                half innerEdgeGlow = (half)exp(-max(-dBubble, 0.0) * 14.0) * insideMask * 0.38h;

                // Animated holographic scanlines + gentle shimmer
                float t = _Time.y;
                half scan = (half)(0.5 + 0.5 * sin(i.uv.y * _ScanlineDensity * PI * 2.0 - t * _ScanlineSpeed * 4.0));
                half scanMod = lerp(1.0h - _ScanlineStrength, 1.0h + _ScanlineStrength * 0.5h, scan);
                half flicker = 1.0h + (half)(sin(t * 23.0) * 0.6 + sin(t * 41.0) * 0.4) * _FlickerAmount;

                // Optional crisp backlit Cyrillic text texture mapped cleanly inside box rect
                half textAlpha = 0.0h;
                half3 textRGB = half3(0.0h, 0.0h, 0.0h);
                if (_UseBaseMap > 0.001h)
                {
                    float2 boxMinUV = float2(pad / aspect, boxBottom + 0.5);
                    float2 boxMaxUV = float2(1.0 - pad / aspect, boxTop + 0.5);
                    float2 textUV = (i.uv - boxMinUV) / max(boxMaxUV - boxMinUV, float2(0.001, 0.001));
                    if (textUV.x >= 0.0 && textUV.x <= 1.0 && textUV.y >= 0.0 && textUV.y <= 1.0)
                    {
                        half4 texSample = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, TRANSFORM_TEX(textUV, _BaseMap));
                        textAlpha = texSample.a * _UseBaseMap * insideMask;
                        textRGB = texSample.rgb * _TextColor.rgb * _TextIntensity;
                    }
                }

                // Compose translucent dark glass + glowing HDR cyan border + crisp backlit text
                half3 glassCol = _GlassColor.rgb * scanMod + _BorderColor.rgb * (innerEdgeGlow * 0.85h);
                half3 rimCol = _BorderColor.rgb * (_BorderIntensity * (primaryBorder + innerRim + outerHalo * 0.65h));

                half glassAlpha = insideMask * _GlassColor.a;
                half rimAlpha = saturate(primaryBorder + innerRim + outerHalo * 0.55h);
                half baseAlpha = saturate(max(glassAlpha, rimAlpha));

                half3 combinedRGB = lerp(glassCol, rimCol, saturate(primaryBorder + outerHalo * (1.0h - insideMask)));
                combinedRGB += _BorderColor.rgb * (innerRim * _BorderIntensity * 0.6h);
                combinedRGB = lerp(combinedRGB, textRGB, textAlpha);

                half finalAlpha = saturate(max(baseAlpha, textAlpha)) * _GlobalAlpha * i.color.a;
                clip(finalAlpha - 0.003h);

                return half4(combinedRGB * i.color.rgb * flicker, finalAlpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
