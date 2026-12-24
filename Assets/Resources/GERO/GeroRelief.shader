Shader "NestPop/GeroRelief"
{
    Properties { [PerRendererData] _MainTex ("Texture", 2D) = "white" {} _Color ("Tint", Color) = (1,1,1,1) }
    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "CanUseSpriteAtlas"="True" }
        Cull Off Lighting Off ZWrite Off ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct appdata { float4 vertex:POSITION; float2 uv:TEXCOORD0; fixed4 color:COLOR; };
            struct v2f { float4 vertex:SV_POSITION; float2 uv:TEXCOORD0; fixed4 color:COLOR; };
            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            fixed4 _Color;
            v2f vert(appdata v) { v2f o; o.vertex=UnityObjectToClipPos(v.vertex); o.uv=v.uv; o.color=v.color*_Color; return o; }
            fixed4 frag(v2f i):SV_Target
            {
                fixed4 c=tex2D(_MainTex,i.uv);
                float2 d=_MainTex_TexelSize.xy*6.0;
                float lightEdge=saturate(c.a-tex2D(_MainTex,i.uv+float2(-d.x,d.y)).a);
                float darkEdge=saturate(c.a-tex2D(_MainTex,i.uv+float2(d.x,-d.y)).a);
                float luminance=dot(c.rgb,float3(.299,.587,.114));
                float lowerRim=saturate(c.a-tex2D(_MainTex,i.uv+float2(d.x,-d.y)*1.8).a);
                float relief=1.0+(luminance-.72)*.65+lightEdge*.18-darkEdge*.30-lowerRim*.15;
                relief=clamp(relief,.58,1.12);
                c.rgb=saturate(c.rgb*relief);
                return c*i.color;
            }
            ENDCG
        }
    }
}
