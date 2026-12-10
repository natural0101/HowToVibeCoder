Shader "HowToVibeCoder/WorldFontDepth" {
 Properties { _MainTex ("Font Atlas", 2D) = "white" {} }
 SubShader {
  Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
  Cull Off Lighting Off ZWrite Off ZTest LEqual Blend SrcAlpha OneMinusSrcAlpha
  // Pull coplanar lettering forward by one depth unit, without slope bias at grazing angles.
  Offset 0, -1
  Pass {
   CGPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #include "UnityCG.cginc"
   sampler2D _MainTex;
   struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; };
   struct v2f { float4 vertex : SV_POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; };
   v2f vert(appdata v) { v2f o; o.vertex = UnityObjectToClipPos(v.vertex); o.uv = v.uv; o.color = v.color; return o; }
   fixed4 frag(v2f i) : SV_Target {
    fixed4 c = i.color;
    c.a *= tex2D(_MainTex, i.uv).a;
    // Discard empty atlas texels but retain the first visible 8-bit coverage level.
    clip(c.a - 0.5 / 255.0);
    return c;
   }
   ENDCG
  }
 }
}
