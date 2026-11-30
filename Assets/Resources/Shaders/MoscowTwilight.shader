Shader "Skybox/Moscow City Twilight"
{
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct Varyings { float4 pos : SV_POSITION; float3 ray : TEXCOORD0; };
            Varyings vert(float4 vertex : POSITION) {
                Varyings o; o.pos=UnityObjectToClipPos(vertex); o.ray=vertex.xyz; return o;
            }
            float hash(float2 p) { return frac(sin(dot(p,float2(127.1,311.7)))*43758.5453); }
            float noise(float2 p) {
                float2 i=floor(p),u=frac(p); u=u*u*(3-2*u);
                return lerp(lerp(hash(i),hash(i+float2(1,0)),u.x),lerp(hash(i+float2(0,1)),hash(i+1),u.x),u.y);
            }
            half4 frag(Varyings i) : SV_Target {
                float3 r=normalize(i.ray);
                float h=max(r.y,0), s=saturate(dot(r,normalize(float3(-.76825,.21412,-.60323))));
                // Crisp photographic Moscow-City golden-hour twilight (warm amber horizon -> deep cobalt-navy sky, zero muddy mauve)
                float3 horizon=lerp(float3(.34,.24,.23),float3(1.52,.64,.20),pow(s,4.2));
                float3 sky=lerp(horizon,float3(.065,.125,.29),smoothstep(.022,.38,h));
                float2 p=r.xz/max(.06,r.y+.11)*float2(1.25,5.1)+float2(.4,2);
                float cloud=.55*noise(p)+.3*noise(p*2.13)+.15*noise(p*4.61);
                float cirrus=smoothstep(.46,.72,cloud)*smoothstep(.015,.11,h)*(1-smoothstep(.29,.60,h));
                sky=lerp(sky,float3(.48,.30,.24)+float3(.62,.28,.06)*pow(s,9),cirrus*.44);
                sky=lerp(sky,float3(.024,.052,.155),smoothstep(.26,.85,h));
                // Subtle warm urban horizon glow at base of towers
                float cityGlow = exp(-abs(r.y) * 18.0) * 0.16;
                sky += float3(0.95, 0.56, 0.28) * cityGlow;
                return half4(sky+float3(1.55,.68,.22)*pow(s,38)+float3(3.6,2.4,1.35)*smoothstep(.99955,.99990,s),1);
            }
            ENDHLSL
        }
    }
}