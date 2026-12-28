using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using System.Collections.Generic;
using NestPop.Core;

namespace NestPop.Presentation
{
    public sealed partial class Prototype
    {
        private static Texture2D MakeMenuGradient()
        {
            var t=new Texture2D(8,256,TextureFormat.RGBA32,false);
            t.wrapMode=TextureWrapMode.Clamp;t.filterMode=FilterMode.Bilinear;
            var pixels=new Color[8*256];
            for(int y=0;y<256;y++)
            {
                Color col=Color.Lerp(new Color32(48,34,65,255),new Color32(92,78,115,255),Mathf.SmoothStep(0,1,y/255f));
                for(int x=0;x<8;x++)pixels[y*8+x]=col;
            }
            t.SetPixels(pixels);t.Apply(false,!keepBakePixels);return t;
        }
        // Small reusable procedural textures; no external assets or per-frame allocations.
        private static Texture2D MakeAtmosphereGrain()
        {
            const int n=128;
            var t=new Texture2D(n,n,TextureFormat.RGBA32,false);
            t.wrapMode=TextureWrapMode.Repeat;t.filterMode=FilterMode.Bilinear;
            var pixels=new Color32[n*n];
            uint seed=0x9E3779B9u;
            for(int i=0;i<pixels.Length;i++)
            {
                seed^=seed<<13;seed^=seed>>17;seed^=seed<<5;
                byte shade=(byte)((seed&1u)==0?0:255);
                pixels[i]=new Color32(shade,shade,shade,(byte)(70+(seed>>8)%150));
            }
            t.SetPixels32(pixels);t.Apply(false,!keepBakePixels);return t;
        }
        private System.Collections.IEnumerator BuildAtmospherePattern()
        {
            atmospherePattern=Resources.Load<Texture2D>(BakedFolder+"pattern");
            if(atmospherePattern!=null)borrowedTextures.Add(atmospherePattern);
            else yield return StartCoroutine(GenerateAtmospherePattern(t=>atmospherePattern=t));
            patternLayer.texture=atmospherePattern;
        }
        private static System.Collections.IEnumerator GenerateAtmospherePattern(System.Action<Texture2D> complete)
        {
            const int n=512;
            var t=new Texture2D(n,n,TextureFormat.RGBA32,true);
            t.wrapMode=TextureWrapMode.Repeat;t.filterMode=FilterMode.Trilinear;
            var pixels=new Color32[n*n];
            var centers=new[]{new Vector2(105,115),new Vector2(365,95),new Vector2(250,300),new Vector2(485,405),new Vector2(25,395),new Vector2(140,480)};
            for(int k=0;k<centers.Length;k++)
            {
                var polygon=ShapePolygon((Shape)k);
                Vector2[] edges=null;float[] inverse=null;
                if(polygon!=null)
                {
                    edges=new Vector2[polygon.Length];inverse=new float[polygon.Length];
                    for(int i=0,j=polygon.Length-1;i<polygon.Length;j=i++)
                    {edges[i]=polygon[i]-polygon[j];inverse[i]=1f/edges[i].sqrMagnitude;}
                }
                float radius=k%2==0?48f:38f;
                int extent=Mathf.CeilToInt(radius+3);
                for(int y=-extent;y<=extent;y++)
                {
                for(int x=-extent;x<=extent;x++)
                {
                    var p=new Vector2(x+.5f,y+.5f)/radius;
                    float d=100f;
                    for(int ring=0;ring<3;ring++)
                    {
                        float r=1f-ring*.29f;
                        var q=p/r;
                        float sd=polygon==null?q.magnitude-1f:PolygonSdf(q,polygon,edges,inverse);
                        d=Mathf.Min(d,Mathf.Abs(sd)*r*radius);
                    }
                    byte alpha=(byte)Mathf.RoundToInt(255*Mathf.Clamp01(1.7f-d));
                    int px=((int)centers[k].x+x+n)%n,py=((int)centers[k].y+y+n)%n;
                    int index=py*n+px;
                    if(alpha>pixels[index].a)pixels[index]=new Color32(255,255,255,alpha);
                }
                if((y+extent)%12==11)yield return null;
                }
            }
            t.SetPixels32(pixels);t.Apply(true,!keepBakePixels);
            complete(t);
        }
        private static RawImage AtmosphereLayer(Transform parent,string name,Texture texture,bool stretch)
        {
            var obj=new GameObject(name,typeof(RectTransform),typeof(RawImage));
            obj.transform.SetParent(parent,false);
            var rect=(RectTransform)obj.transform;
            rect.anchorMin=stretch?Vector2.zero:new Vector2(.5f,.5f);
            rect.anchorMax=stretch?Vector2.one:new Vector2(.5f,.5f);
            rect.offsetMin=rect.offsetMax=Vector2.zero;
            var image=obj.GetComponent<RawImage>();image.texture=texture;image.raycastTarget=false;
            return image;
        }
        private void UpdateAtmosphere(float now)
        {
            if(grainLayer==null)return;
            bool play=page==Page.Play;
            bool visible=page!=Page.Studio&&page!=Page.Splash;
            if(!visible){grainLayer.enabled=patternLayer.enabled=lightWarm.enabled=lightCool.enabled=false;return;}
            grainLayer.enabled=true;lightWarm.enabled=lightCool.enabled=true;
            float strength=play ? .65f:1f;
            float w=Mathf.Max(1,Screen.width),h=Mathf.Max(1,Screen.height);
            float unit=Mathf.Min(w/360f,h/660f);
            float tile=Mathf.Max(1,340f*unit);
            var grainUV=new Rect(0,0,w/128f,h/128f);
            var patternUV=new Rect(.08f,.12f,w/tile,h/tile);
            if(grainLayer.uvRect!=grainUV)grainLayer.uvRect=grainUV;
            if(patternLayer.uvRect!=patternUV)patternLayer.uvRect=patternUV;
            var grainColor=new Color(1,1,1,.008f*strength);if(grainLayer.color!=grainColor)grainLayer.color=grainColor;
            // Keep the playfield free of decorative shapes; retain grain and ambient lighting.
            patternLayer.enabled=visible&&!play;
            var patternColor=new Color(1,1,1,.020f*strength);if(patternLayer.color!=patternColor)patternLayer.color=patternColor;
            float t=reducedEffects?0f:now;
            Color warm=play?Color.Lerp(themeCurrent.accent,Color.white,.20f):new Color(.72f,.67f,1f);
            Color cool=play?Color.Lerp(themeCurrent.background,Color.white,.36f):new Color(.53f,.43f,.78f);
            warm.a=(play?.20f:.15f)*strength;cool.a=(play?.13f:.10f)*strength;
            if(lightWarm.color!=warm)lightWarm.color=warm;if(lightCool.color!=cool)lightCool.color=cool;
            float diameter=Mathf.Max(w,h)*1.12f;
            var lightSize=new Vector2(diameter,diameter);
            if(lightWarm.rectTransform.sizeDelta!=lightSize)lightWarm.rectTransform.sizeDelta=lightSize;
            if(lightCool.rectTransform.sizeDelta!=lightSize)lightCool.rectTransform.sizeDelta=lightSize;
            var warmPosition=new Vector2(w*(-.27f+.08f*Mathf.Sin(t*.19f)),h*(.31f+.065f*Mathf.Cos(t*.16f)));
            if(lightWarm.rectTransform.anchoredPosition!=warmPosition)lightWarm.rectTransform.anchoredPosition=warmPosition;
            var coolPosition=new Vector2(w*(.32f+.07f*Mathf.Cos(t*.14f)),h*(-.34f+.06f*Mathf.Sin(t*.18f)));
            if(lightCool.rectTransform.anchoredPosition!=coolPosition)lightCool.rectTransform.anchoredPosition=coolPosition;
        }
        private sealed class IconRegion
        {
            public Texture2D texture;
            public Rect uv;
        }
        private Texture2D iconAtlas;
        private static readonly string[] IconNames={"settings","volume_on","volume_off","notification_on","notifications_off","cup","stopwatch","hint","leaderboards","star","achievements","target","play","home","refresh","gift","share","close"};
        private IconRegion LoadIcon(string name)
        {
            if(name=="music_on"||name=="music_off")
            {
                var texture=Resources.Load<Texture2D>("UI/Icons/"+name);
                if(texture==null){Debug.LogError("Nest Pop missing music icon: "+name);return null;}
                return new IconRegion{texture=texture,uv=new Rect(0,0,1,1)};
            }
            if(iconAtlas==null)iconAtlas=Resources.Load<Texture2D>("UI/IconsAtlas");
            int i=System.Array.IndexOf(IconNames,name);
            if(iconAtlas==null||i<0){Debug.LogError("Nest Pop missing UI atlas icon: "+name);return null;}
            // Half-texel inset prevents sampling a neighbouring cell.
            return new IconRegion{texture=iconAtlas,uv=new Rect((i%6*128+.5f)/768f,((2-i/6)*128+.5f)/384f,127f/768f,127f/384f)};
        }
        private void AccentIcon(Rect rect,IconRegion texture,float alpha=1)
        {
            if(texture==null)return;
            Color color=texture==boltIcon?new Color32(113,235,174,255):
                texture==puzzleIcon?new Color32(199,164,255,255):new Color32(255,209,75,255);
            color.a=alpha;DrawRaisedIcon(rect,color,texture);
        }
        private void DrawRaisedIcon(Rect rect,Color color,IconRegion texture)
        {
            if(texture==null)return;
            if(!drawingSettings&&texture!=closeIcon&&texture!=soundOnIcon&&texture!=soundOffIcon&&texture!=vibrationOnIcon&&texture!=vibrationOffIcon)
            {
                float depth=Mathf.Clamp(Mathf.Min(rect.width,rect.height)*.085f,1f,3.5f);
                for(int i=3;i>=1;i--)
                {
                    float offset=depth*i/3f;
                    var side=rect;side.y+=offset;
                    Color shade=Color.Lerp(color*.68f,color*.88f,1-i/3f);shade.a=color.a;
                    Fill(side,shade,texture);
                }
            }
            Fill(rect,color,texture);
        }
        private static Texture2D MakePanel(int relief=0)
        {
            const int n=256;
            var t=new Texture2D(n,n,TextureFormat.RGBA32,false);
            t.wrapMode=TextureWrapMode.Clamp;
            t.filterMode=FilterMode.Bilinear;
            var pixels=new Color[n*n];
            for(int y=0;y<n;y++) for(int x=0;x<n;x++)
            {
                float dx=Mathf.Max(Mathf.Abs((x+0.5f)*64f/n-32)-23,0);
                float dy=Mathf.Max(Mathf.Abs((y+0.5f)*64f/n-32)-23,0);
                float distance=9-Mathf.Sqrt(dx*dx+dy*dy);
                float alpha=Mathf.Clamp01(distance*n/64f);
                float value=1f;
                if(relief!=0)
                {
                    // Inset bevel is entirely inside the same rounded alpha mask.
                    float px=(x+.5f)*64f/n-32,py=(y+.5f)*64f/n-32;
                    float light;
                    if(dx>0||dy>0)
                        light=Vector2.Dot(new Vector2(dx*Mathf.Sign(px),dy*Mathf.Sign(py)).normalized,new Vector2(-.35f,.94f));
                    else light=0;
                    // Broad directional inner shadow, not a narrow metallic outline.
                    float edge=Mathf.Exp(-Mathf.Max(0,distance)/3.2f);
                    if(relief<0)
                        value=.94f-edge*(.07f+.22f*Mathf.Max(0,light))+
                            edge*.10f*Mathf.Max(0,-light)-.10f*Mathf.Exp(-Mathf.Max(0,32-py)/8f)+.04f*(1-(py+32)/64f);
                    else
                        value=.96f+edge*(.035f*light-.015f);
                }
                pixels[y*n+x]=new Color(value,value,value,alpha);
            }
            t.SetPixels(pixels); t.Apply(false,!keepBakePixels); return t;
        }
        private static Texture2D MakeGameplayGradient()
        {
            const int w=96,h=160;
            var tex=new Texture2D(w,h,TextureFormat.RGBA32,false);
            tex.wrapMode=TextureWrapMode.Clamp;tex.filterMode=FilterMode.Bilinear;
            var pixels=new Color[w*h];
            for(int y=0;y<h;y++)for(int x=0;x<w;x++)
            {
                float dx=(x/(float)(w-1)-.5f)*1.65f;
                float dy=(y/(float)(h-1)-.61f)*1.45f;
                float light=Mathf.Exp(-2.2f*(dx*dx+dy*dy));
                float v=.76f+.24f*light;
                pixels[y*w+x]=new Color(v,v,v,1f);
            }
            tex.SetPixels(pixels);tex.Apply(false,true);return tex;
        }
        private static Texture2D MakeGlow()
        {
            const int n=96;
            var t=new Texture2D(n,n,TextureFormat.RGBA32,false);
            t.wrapMode=TextureWrapMode.Clamp;
            t.filterMode=FilterMode.Bilinear;
            var p=new Color[n*n];
            for(int y=0;y<n;y++)for(int x=0;x<n;x++)
            {
                float u=(x+.5f)/n*2-1,v=(y+.5f)/n*2-1;
                float a=Mathf.Pow(Mathf.Max(0,1-u*u-v*v),3);
                p[y*n+x]=new Color(1,1,1,a);
            }
            t.SetPixels(p);t.Apply(false,!keepBakePixels);return t;
        }
        private static Vector2[] ShapePolygon(Shape shape)
        {
            if(shape==Shape.Square)return new[]{new Vector2(-1,-1),new Vector2(1,-1),new Vector2(1,1),new Vector2(-1,1)};
            if(shape==Shape.Diamond)return new[]{new Vector2(0,1),new Vector2(1,0),new Vector2(0,-1),new Vector2(-1,0)};
            if(shape==Shape.Triangle)return new[]{new Vector2(0,1),new Vector2(.8660254f,-.5f),new Vector2(-.8660254f,-.5f)};
            if(shape==Shape.Cross)return new[]{new Vector2(-.5f,1),new Vector2(.5f,1),new Vector2(.5f,.5f),new Vector2(1,.5f),new Vector2(1,-.5f),new Vector2(.5f,-.5f),new Vector2(.5f,-1),new Vector2(-.5f,-1),new Vector2(-.5f,-.5f),new Vector2(-1,-.5f),new Vector2(-1,.5f),new Vector2(-.5f,.5f)};
            if(shape==Shape.Star)
            {
                var points=new Vector2[10];
                for(int i=0;i<10;i++){float angle=i*Mathf.PI/5;float radius=i%2==0?1:.52f;points[i]=new Vector2(Mathf.Sin(angle),Mathf.Cos(angle))*radius;}
                return points;
            }
            return null;
        }
        // True Euclidean distance to polygon segments gives round joins and consistent stroke width.
        private static float PolygonSdf(Vector2 p,Vector2[] points,Vector2[] edges,float[] invLength)
        {
            float best=100;bool inside=false;
            for(int i=0,j=points.Length-1;i<points.Length;j=i++)
            {
                Vector2 a=points[j],b=points[i],e=edges[i],v=p-a;
                float t=Mathf.Clamp01(Vector2.Dot(v,e)*invLength[i]);
                Vector2 delta=v-e*t;best=Mathf.Min(best,delta.sqrMagnitude);
                if((a.y>p.y)!=(b.y>p.y)&&p.x<(b.x-a.x)*(p.y-a.y)/(b.y-a.y)+a.x)inside=!inside;
            }
            return Mathf.Sqrt(best)*(inside?-1:1);
        }
        private static Texture2D MakeShape(Shape shape,int size)
        {
            const int n=512;
            var t=new Texture2D(n,n,TextureFormat.RGBA32,true);
            t.wrapMode=TextureWrapMode.Clamp;t.filterMode=FilterMode.Trilinear;
            var pixels=new Color32[n*n];
            float radius=.25f+size*.24f;
            float half=shape==Shape.Circle||shape==Shape.Square?.090f:shape==Shape.Cross?.083f:shape==Shape.Diamond?.067f:.051f;
            float centerRadius=size==0?radius*.82f:radius-half;
            var points=ShapePolygon(shape);
            Vector2[] edges=null;float[] inverse=null;
            if(points!=null)
            {
                edges=new Vector2[points.Length];inverse=new float[points.Length];
                for(int i=0;i<points.Length;i++)points[i]*=centerRadius;
                for(int i=0,j=points.Length-1;i<points.Length;j=i++)
                {edges[i]=points[i]-points[j];inverse[i]=1f/edges[i].sqrMagnitude;}
            }
            float rounding=size==0?.035f:half;
            // First evaluate the rounded band once; use neighboring samples for bevel normals.
            var field=new float[n*n];
            for(int y=0;y<n;y++)for(int x=0;x<n;x++)
            {
                var p=new Vector2((x+.5f-n*.5f)/(n*.5f),(y+.5f-n*.5f)/(n*.5f));
                float sd=points==null?p.magnitude-centerRadius:PolygonSdf(p,points,edges,inverse);
                if(shape==Shape.Cross)
                {
                    // Homothetic plus silhouettes: every smaller layer fits the opening
                    // of the next larger layer, including the reentrant corners.
                    float ax=Mathf.Abs(p.x),ay=Mathf.Abs(p.y);
                    float gauge=Mathf.Max(Mathf.Max(ax,ay),2*Mathf.Min(ax,ay));
                    float inner=radius-.195f;
                    field[y*n+x]=size==0?(radius-gauge)*.5f:
                        Mathf.Min(radius-gauge,gauge-inner)*.5f;
                }
                else field[y*n+x]=size==0?-sd+rounding:half-Mathf.Abs(sd);
            }
            Color baseColor=Colors[size];
            for(int y=0;y<n;y++)for(int x=0;x<n;x++)
            {
                int i=y*n+x;float d=field[i];float alpha=Mathf.Clamp01(.5f+d*n*.5f);
                if(alpha<=0){Color bleed=baseColor;bleed.a=0;pixels[i]=bleed;continue;}
                float dx=field[y*n+Mathf.Min(n-1,x+1)]-field[y*n+Mathf.Max(0,x-1)];
                float dy=field[Mathf.Min(n-1,y+1)*n+x]-field[Mathf.Max(0,y-1)*n+x];
                var normal=new Vector2(-dx,-dy).normalized;
                float light=Vector2.Dot(normal,new Vector2(-.55f,.83f));
                float edge=Mathf.Exp(-Mathf.Max(0,d)/.034f);
                float bevel=Mathf.Clamp01(d/Mathf.Max(.035f,half*.8f));
                float gloss=Mathf.Exp(-Mathf.Pow((d-.014f)/.009f,2))*Mathf.Clamp01(.35f+.65f*light);
                float vertical=Mathf.Clamp01((y/(float)n-.5f)/radius+.5f);
                Color col=baseColor*(.76f+.21f*bevel+.18f*vertical);
                col=Color.Lerp(col,new Color(.10f,.13f,.26f),edge*Mathf.Max(0,-light)*.42f);
                float sheen=Mathf.Exp(-Mathf.Pow((vertical-.77f)/.22f,2))*.17f*bevel;
                col=Color.Lerp(col,Color.white,Mathf.Clamp01(sheen+gloss*.22f+edge*Mathf.Max(0,light)*.30f));
                col.a=alpha;pixels[i]=col;
            }
            t.SetPixels32(pixels);t.Apply(true,!keepBakePixels);return t;
        }
        private const float BoardCell=77, BoardPitch=81;
    }
}
