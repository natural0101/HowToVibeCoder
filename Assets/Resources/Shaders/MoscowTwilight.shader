Shader "Skybox/Moscow City Twilight"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Random.hlsl"

            struct Varyings { float4 positionCS : SV_POSITION; float3 ray : TEXCOORD0; };
            Varyings vert(float4 vertex : POSITION)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(vertex.xyz);
                o.ray = vertex.xyz;
                return o;
            }
            float hash(float2 p) { return frac(sin(dot(p,float2(127.1,311.7)))*43758.5453); }
            float noise(float2 p) {
                float2 i=floor(p),u=frac(p); u=u*u*(3-2*u);
                return lerp(lerp(hash(i),hash(i+float2(1,0)),u.x),lerp(hash(i+float2(0,1)),hash(i+1),u.x),u.y);
            }
            float4 frag(Varyings i) : SV_Target
            {
                float3 ray = normalize(i.ray);
                float height = ray.y;
                float sun = saturate(dot(ray, normalize(float3(-.76825, .21412, -.60323))));
                float west = pow(sun, 4.2);

                // Signed elevation lets the apricot haze continue below the skyline and into reflections.
                float3 horizon = lerp(float3(.40, .245, .205), float3(1.48, .63, .22), west);
                float3 afterglow = lerp(float3(.18, .20, .305), float3(.62, .335, .245), west);
                float3 sky = lerp(float3(.090, .085, .115), horizon, smoothstep(-.50, -.04, height));
                sky = lerp(sky, afterglow, smoothstep(-.075, .20, height));
                sky = lerp(sky, float3(.065, .125, .29), smoothstep(.055, .48, height));
                sky = lerp(sky, float3(.024, .052, .155), smoothstep(.30, .90, height));

                float2 p = ray.xz / max(.06, height + .11) * float2(1.25, 5.1) + float2(.4, 2);
                float cloud = .55 * noise(p) + .30 * noise(p * 2.13) + .15 * noise(p * 4.61);
                float cirrus = smoothstep(.46, .74, cloud) * smoothstep(.025, .14, height)
                             * (1.0 - smoothstep(.26, .57, height));
                float3 cloudLight = lerp(float3(.29, .265, .32), float3(.98, .51, .255), west);
                sky = lerp(sky, cloudLight, cirrus * .34);
                sky += float3(1.55, .68, .22) * pow(sun, 38)
                     + float3(3.6, 2.4, 1.35) * smoothstep(.99955, .99990, sun);

                // About one display code from trough to peak; a fixed pattern avoids temporal sparkle.
                float dither = (InterleavedGradientNoise(floor(i.positionCS.xy), 0) - .5) / 255.0;
                #if defined(UNITY_COLORSPACE_GAMMA)
                    sky += dither;
                #else
                    sky += dither * (2.0 * sqrt(sky));
                #endif
                return float4(sky, 1);
            }
            ENDHLSL
        }
    }
}
