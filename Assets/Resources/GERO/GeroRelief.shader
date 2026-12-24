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
                // Broad matte modelling, plus a narrow rounded bevel inside the silhouette.
                float2 d=_MainTex_TexelSize.xy;
                float2 direction=float2(-.65,.76);
                float nearLight=saturate(c.a-tex2D(_MainTex,i.uv+direction*d*4).a);
                float nearDark=saturate(c.a-tex2D(_MainTex,i.uv-direction*d*4).a);
                float broadDark=saturate(c.a-tex2D(_MainTex,i.uv-direction*d*13).a);
                float broadLight=saturate(c.a-tex2D(_MainTex,i.uv+direction*d*13).a);
                float luminance=dot(c.rgb,float3(.299,.587,.114));
                float light=1.0+(luminance-.70)*.85;
                light+=.10*broadLight+.12*nearLight-.24*broadDark-.16*nearDark;
                light+=.24*(i.uv.y-.5)-.12*(i.uv.x-.5);
                c.rgb=saturate(c.rgb*clamp(light,.52,1.15));
                return c*i.color;
            }
            ENDCG
        }
    }
}
