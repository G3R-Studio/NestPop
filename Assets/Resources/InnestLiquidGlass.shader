Shader "INNEST/UI/LiquidGlass"
{
    Properties
    {
        [PerRendererData] _MainTex ("Actual background", 2D) = "white" {}
        _BackgroundRect ("Background UV rect", Vector) = (0,0,1,1)
        _PanelSize ("Panel size and pixel density", Vector) = (100,50,1,0)
        _Optics ("Radius, frost, tint, refraction", Vector) = (12,3,0.2,7)
        _GlassTint ("Glass tint", Color) = (0.25,0.58,0.85,1)
        _ThemeTint ("Background tint", Color) = (1,1,1,1)
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "CanUseSpriteAtlas"="False" }
        Cull Off ZWrite Off ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float4 _BackgroundRect, _PanelSize, _Optics;
            float4 _GlassTint, _ThemeTint;
            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; };
            v2f vert(appdata v)
            {
                v2f o; o.pos=UnityObjectToClipPos(v.vertex); o.uv=v.uv; o.color=v.color; return o;
            }
            float sdBox(float2 p, float2 h, float r)
            {
                float2 q=abs(p)-h+r;
                return length(max(q,0.0))+min(max(q.x,q.y),0.0)-r;
            }
            fixed4 frag(v2f i) : SV_Target
            {
                float2 size=max(_PanelSize.xy,1.0);
                float2 h=size*0.5;
                float r=min(_Optics.x,min(h.x,h.y)-0.25);
                float2 p=(i.uv-0.5)*size;
                float d=sdBox(p,h-0.65,r);
                float mask=saturate(0.5-d*max(1.0,_PanelSize.z));
                // No rectangular backing or shadow: rounded coverage comes from the same SDF.
                float2 q=abs(p)-h+0.65+r;
                float2 outside=max(q,0.0);
                float2 normal=outside/max(length(outside),0.001);
                if(max(q.x,q.y)<=0.0) normal=q.x>q.y?float2(1,0):float2(0,1);
                normal*=sign(p);
                float depth=max(0.0,-d);
                float lens=exp(-depth/5.5);
                float2 uvPerUnit=_BackgroundRect.zw/size;
                float2 uv=_BackgroundRect.xy+i.uv*_BackgroundRect.zw;
                // Bend actual background UVs along the curved glass edge.
                uv-=normal*lens*_Optics.w*uvPerUnit;
                float2 blur=uvPerUnit*_Optics.y;
                float3 bg=tex2D(_MainTex,uv).rgb*0.28;
                bg+=tex2D(_MainTex,uv+float2(blur.x,0)).rgb*0.12;
                bg+=tex2D(_MainTex,uv-float2(blur.x,0)).rgb*0.12;
                bg+=tex2D(_MainTex,uv+float2(0,blur.y)).rgb*0.12;
                bg+=tex2D(_MainTex,uv-float2(0,blur.y)).rgb*0.12;
                bg+=tex2D(_MainTex,uv+blur*0.707).rgb*0.06;
                bg+=tex2D(_MainTex,uv-blur*0.707).rgb*0.06;
                bg+=tex2D(_MainTex,uv+float2(blur.x,-blur.y)*0.707).rgb*0.06;
                bg+=tex2D(_MainTex,uv+float2(-blur.x,blur.y)*0.707).rgb*0.06;
                bg*=_ThemeTint.rgb;
                float3 col=lerp(bg,_GlassTint.rgb,_Optics.z);
                // Directional Fresnel-like rim, broad specular lobe, and lower-edge depth.
                float lighting=dot(normal,float2(-0.45,0.89));
                float rim=exp(-abs(depth-0.75)*1.5);
                float bevel=exp(-depth/3.5);
                float top=exp(-pow((i.uv.y-0.88)/0.23,2.0));
                float glint=exp(-pow((i.uv.x-0.17)/0.32,2.0))*top;
                col*=1.0-0.14*bevel*saturate(-lighting);
                col=lerp(col,float3(0.90,0.98,1.0),saturate(rim*(0.26+0.35*saturate(lighting))+bevel*0.15+glint*0.15));
                return fixed4(saturate(col),mask*i.color.a);
            }
            ENDCG
        }
    }
    Fallback Off
}
