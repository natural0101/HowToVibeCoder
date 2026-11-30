Shader "NorthLift/Atmosphere"
{
 Properties { _Tint("Tint",Color)=(1,1,1,1) _Mode("Profile",Float)=0 _Dst("Destination blend",Float)=10 }
 SubShader { Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
 Pass { Blend SrcAlpha [_Dst] ZWrite Off Cull Off
 HLSLPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 float4 _Tint; float _Mode;
 struct A {float4 pos:POSITION; float2 uv:TEXCOORD0; half4 color:COLOR;};
 struct V {float4 pos:SV_POSITION; float2 uv:TEXCOORD0; half4 color:COLOR;};
 V vert(A i){V o;o.pos=TransformObjectToHClip(i.pos.xyz);o.uv=i.uv;o.color=i.color*_Tint;return o;}
 float hash(float2 p){return frac(sin(dot(p,float2(127.1,311.7)))*43758.54);}
 float noise(float2 p){float2 f=frac(p); f=f*f*(3-2*f);float2 a=floor(p);return lerp(lerp(hash(a),hash(a+float2(1,0)),f.x),lerp(hash(a+float2(0,1)),hash(a+1),f.x),f.y);}
 half4 frag(V i):SV_Target{
 float2 p=i.uv*2-1;float r=length(p);
 float n=noise(p*4)*.65+noise(p*10)*.35;
 float a=smoothstep(1,.05,r+(n-.5)*.42)*(.4+.6*n);
 if(_Mode>0.5) a=exp(-r*r*7)*saturate(1-r);
 if(_Mode>1.5) a=exp(-pow(abs(p.y)/(0.36+.60*i.uv.x),2)*3)*sin(PI*i.uv.x)*(1-i.uv.x);
 if(_Mode>2.5) a=exp(-abs(r-.81)*42)*(.6+.4*n);
 return half4(i.color.rgb,i.color.a*a);
 }
 ENDHLSL
 } }
}
