using UnityEngine;
using Within.Core;

namespace Within.Presentation
{
    // Procedural UI, no imported sprites or scene setup required.
    public sealed class Prototype : MonoBehaviour
    {
        private Game game;
        private int source = -1, hover = -1, flash = -1;
        private bool fromTray, over;
        private float flashTime;
        private Vector2 pointer;
        private long best;
        private const string SaveKey = "within.session.v1";
        private float moveTime = -10, trayTime = -10;
        private int moveTarget = -1;
        private Piece moving, completed, destinationBefore;
        private Vector2 moveStart;
        private long gain;
        private AudioSource audioSource;
        private AudioClip pickClip, mergeClip, clearClip;
        private bool sound = true, vibration = true;
        private bool learned;
        private readonly Texture2D[,] sprites = new Texture2D[3,4];
        private Texture2D panel;
        private GUIStyle heading, scoreStyle, caption, button;
        private static readonly Color[] Colors = {
            new Color32(91,221,174,255), new Color32(255,191,85,255),
            new Color32(187,139,255,255), new Color32(102,154,255,255)
        };
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (FindFirstObjectByType<Prototype>() == null)
                new GameObject("WITHIN Prototype").AddComponent<Prototype>();
        }
        private void Awake()
        {
            Screen.orientation = ScreenOrientation.Portrait;
            Application.targetFrameRate = 60;
            long.TryParse(PlayerPrefs.GetString("within.best","0"),out best);
            panel = MakePanel();
            for(int s=0;s<3;s++) for(int n=0;n<4;n++)
                sprites[s,n]=MakeShape((Shape)s,n);
            sound=PlayerPrefs.GetInt("within.sound",1)!=0;
            vibration=PlayerPrefs.GetInt("within.vibration",1)!=0;
            learned=PlayerPrefs.GetInt("within.learned",0)!=0;
            audioSource=gameObject.AddComponent<AudioSource>();
            audioSource.playOnAwake=false;
            pickClip=Tone("Pick",520,680,0.07f);
            mergeClip=Tone("Nest",440,880,0.13f);
            clearClip=Tone("Clear",660,1320,0.32f);
            if(Game.TryLoad(PlayerPrefs.GetString(SaveKey,""),out game))
            { over=game.IsOver; best=System.Math.Max(best,game.Score); }
            else Restart();
        }
        private void Persist()
        {
            if(game==null)return;
            PlayerPrefs.SetString(SaveKey,game.Save());
            PlayerPrefs.SetString("within.best",best.ToString());
            PlayerPrefs.Save();
        }
        private static AudioClip Tone(string name,float start,float end,float duration)
        {
            const int rate=44100;
            var samples=new float[Mathf.CeilToInt(rate*duration)];
            float phase=0;
            for(int i=0;i<samples.Length;i++)
            {
                float t=i/(float)samples.Length;
                phase+=2*Mathf.PI*Mathf.Lerp(start,end,t)/rate;
                float envelope=Mathf.Min(1,t*30)*Mathf.Pow(1-t,2);
                samples[i]=(Mathf.Sin(phase)+0.22f*Mathf.Sin(phase*2))*envelope*0.22f;
            }
            var clip=AudioClip.Create(name,samples.Length,1,rate,false);
            clip.SetData(samples,0);return clip;
        }
        private void Play(AudioClip clip)
        {if(sound&&audioSource!=null)audioSource.PlayOneShot(clip);}
        private void Restart()
        {
            game = new Game(unchecked((uint)System.Environment.TickCount));
            source = hover = flash = moveTarget = -1; over = game.IsOver;
            moveTime=-10;trayTime=Time.unscaledTime;moving=completed=destinationBefore=null;
            Persist();
        }
        private static Texture2D MakePanel()
        {
            const int n=64;
            var t=new Texture2D(n,n,TextureFormat.RGBA32,false);
            var pixels=new Color[n*n];
            for(int y=0;y<n;y++) for(int x=0;x<n;x++)
            {
                float dx=Mathf.Max(Mathf.Abs(x+0.5f-32)-23,0);
                float dy=Mathf.Max(Mathf.Abs(y+0.5f-32)-23,0);
                pixels[y*n+x]=new Color(1,1,1,Mathf.Clamp01(9-Mathf.Sqrt(dx*dx+dy*dy)));
            }
            t.SetPixels(pixels); t.Apply(); return t;
        }
        private static float Distance(Shape s,float x,float y)
        {
            if(s==Shape.Circle) return Mathf.Sqrt(x*x+y*y);
            if(s==Shape.Square) return Mathf.Max(Mathf.Abs(x),Mathf.Abs(y));
            // Equilateral triangle with common centroid for every layer.
            return Mathf.Max(-2*y,Mathf.Max(y+1.73205f*x,y-1.73205f*x));
        }
        private static Texture2D MakeShape(Shape s,int size)
        {
            const int n=192;
            var t=new Texture2D(n,n,TextureFormat.RGBA32,false);
            var pixels=new Color[n*n];
            float outer=0.25f+size*0.24f, inner=outer-0.18f;
            for(int y=0;y<n;y++) for(int x=0;x<n;x++)
            {
                float px=(x+0.5f-n/2f)/(n/2f), py=(y+0.5f-n/2f)/(n/2f);
                float d=Distance(s,px,py);
                float a=Mathf.Clamp01((outer-d)*85);
                if(size>0) a*=Mathf.Clamp01((d-inner)*85);
                Color c=Colors[size];
                float light=0.86f+0.19f*(py+1)*0.5f;
                c.r*=light; c.g*=light; c.b*=light; c.a=a;
                pixels[y*n+x]=c;
            }
            t.SetPixels(pixels);t.Apply();return t;
        }
        private static Rect BoardRect(int i)=>new Rect(24+i%3*106,164+i/3*106,100,100);
        private static Rect TrayRect(int i)=>new Rect(24+i*106,514,100,86);
        private static int Hit(Vector2 p,bool tray)
        {
            for(int i=0;i<(tray?3:9);i++)
                if((tray?TrayRect(i):BoardRect(i)).Contains(p)) return i;
            return -1;
        }
        private Piece Held()=>source<0?null:(fromTray?game.Tray(source):game.Board(source));
        private bool Legal(int i)
        {
            var p=Held();
            return p!=null && i>=0 && (fromTray||i!=source) &&
                (game.Board(i)==null||Piece.Join(p,game.Board(i))!=null);
        }
        private void Drop(int i)
        {
            if(!Legal(i))return;
            long old=game.Score;
            var held=Held();
            var before=game.Board(i);
            var result=before==null?held:Piece.Join(held,before);
            bool refill=fromTray;
            if(refill)for(int j=0;j<3;j++)if(j!=source&&game.Tray(j)!=null)refill=false;
            if(game.Move(fromTray,source,i))
            {
                over=game.IsOver;
                moveTarget=i;moveTime=Time.unscaledTime;moveStart=pointer;
                moving=held;destinationBefore=before;completed=result.Complete?result:null;
                gain=game.Score-old;
                if(refill)trayTime=Time.unscaledTime;
                Play(completed!=null?clearClip:before!=null?mergeClip:pickClip);
                if(completed!=null)
                {
                    flash=i;flashTime=moveTime;
                    learned=true;PlayerPrefs.SetInt("within.learned",1);
                    #if UNITY_ANDROID || UNITY_IOS
                    if(vibration)Handheld.Vibrate();
                    #endif
                }
                best=System.Math.Max(best,game.Score);
                Persist();
            }
        }
        private void Handle(Event e)
        {
            if(over)return;
            if(source<0 && Time.unscaledTime-moveTime<0.20f)return;
            pointer=e.mousePosition;
            if(e.type==EventType.MouseDown && e.button==0)
            {
                int t=Hit(pointer,true), b=Hit(pointer,false);
                if(t>=0 && game.Tray(t)!=null){source=t;fromTray=true;Play(pickClip);e.Use();}
                else if(b>=0 && game.Board(b)!=null){source=b;fromTray=false;Play(pickClip);e.Use();}
            }
            else if(e.type==EventType.MouseDrag && source>=0)
            {hover=Hit(pointer,false);e.Use();}
            else if(e.type==EventType.MouseUp && source>=0)
            {Drop(Hit(pointer,false));source=hover=-1;e.Use();}
        }
        private void Fill(Rect r,Color color,Texture texture)
        {var old=GUI.color;GUI.color=color;GUI.DrawTexture(r,texture);GUI.color=old;}
        private void DrawPiece(Piece p,Rect r,float alpha=1)
        {
            if(p==null)return;
            float side=Mathf.Min(r.width,r.height)*0.92f;
            var rect=new Rect(r.center.x-side/2,r.center.y-side/2,side,side);
            for(int n=p.Outer;n>=p.Inner;n--)
                Fill(rect,new Color(1,1,1,alpha),sprites[(int)p.Shape,n]);
        }
        private static Rect Around(Vector2 center,float size)
        {return new Rect(center.x-size/2,center.y-size/2,size,size);}
        private void DrawMotion(Rect r)
        {
            float age=Time.unscaledTime-moveTime;
            if(age<0.20f)
            {
                float t=Mathf.Clamp01(age/0.20f);
                t=1-Mathf.Pow(1-t,3);
                DrawPiece(destinationBefore,r);
                DrawPiece(moving,Around(Vector2.Lerp(moveStart,r.center,t),100));
            }
            else if(completed!=null && age<0.85f)
            {
                float t=age-0.20f;
                if(t<0.20f)DrawPiece(completed,Around(r.center,100*(1-t/0.20f)));
                float p=Mathf.Clamp01((t-0.12f)/0.53f);
                if(t>=0.12f)
                {
                    for(int j=0;j<24;j++)
                    {
                        float angle=j*2.399963f;
                        float distance=(25+j%5*7)*p;
                        Vector2 pos=r.center+new Vector2(Mathf.Cos(angle),Mathf.Sin(angle))*distance;
                        Color col=Colors[j%4];col.a=1-p;
                        Fill(Around(pos,6*(1-p)+1),col,panel);
                    }
                }
                var old=GUI.color;GUI.color=new Color(1,1,1,1-p);
                GUI.Label(new Rect(r.x-12,r.y+28-35*p,r.width+24,40),"+"+gain,heading);
                GUI.color=old;
            }
        }
        private GUIStyle TextStyle(int size,Color color,bool bold=false)
        {
            var s=new GUIStyle(GUI.skin.label){fontSize=size,alignment=TextAnchor.MiddleCenter,fontStyle=bold?FontStyle.Bold:FontStyle.Normal};
            s.normal.textColor=color;return s;
        }
        private void OnGUI()
        {
            if(heading==null)
            {
                heading=TextStyle(20,Color.white,true);
                scoreStyle=TextStyle(42,Color.white,true);
                caption=TextStyle(13,new Color32(164,181,209,255));
                button=new GUIStyle(GUI.skin.button){fontSize=15};
            }
            Rect safe=Screen.safeArea;
            float scale=Mathf.Min(safe.width/360f,safe.height/660f);
            if(scale<=0)return;
            var previous=GUI.matrix;
            Fill(new Rect(0,0,Screen.width,Screen.height),new Color32(15,22,36,255),Texture2D.whiteTexture);
            GUI.matrix=Matrix4x4.TRS(new Vector3(safe.x+(safe.width-360*scale)/2,Screen.height-safe.yMax+(safe.height-660*scale)/2,0),Quaternion.identity,new Vector3(scale,scale,1));
            Handle(Event.current);
            GUI.Label(new Rect(0,12,360,32),"W I T H I N",heading);
            GUI.Label(new Rect(0,45,360,25),"BEST  "+best,caption);
            GUI.Label(new Rect(0,69,360,58),game.Score.ToString(),scoreStyle);
            GUI.Label(new Rect(0,130,360,24),game.Combo>0?"COMBO x"+game.Combo:"NEST • COMPLETE • CLEAR",caption);
            for(int i=0;i<9;i++)
            {
                Rect r=BoardRect(i);
                Fill(r,new Color32(32,44,65,255),panel);
                if(Legal(i))Fill(r,new Color32(45,99,91,255),panel);
                if(hover==i && Legal(i))Fill(r,new Color32(63,142,120,255),panel);
                var p=game.Board(i);
                if(p==null)Fill(new Rect(r.center.x-2,r.center.y-2,4,4),new Color32(87,105,135,255),panel);
                else if(i!=moveTarget||Time.unscaledTime-moveTime>=0.20f) DrawPiece(p,r,!fromTray&&source==i?0.25f:1f);
                if(hover==i && Legal(i)&&p!=null)DrawPiece(Piece.Join(Held(),p),r,0.65f);
                if(flash==i)
                {
                    float f=1-(Time.unscaledTime-flashTime)/0.5f;
                    if(f>0)Fill(r,new Color(0.5f,1,0.8f,f*0.55f),panel);
                }
            }
            if(moveTarget>=0)DrawMotion(BoardRect(moveTarget));
            GUI.Label(new Rect(0,485,360,24),over?"NO MOVES LEFT":"NEXT PIECES",caption);
            for(int i=0;i<3;i++)
            {
                Rect r=TrayRect(i);Fill(r,new Color32(25,35,53,255),panel);
                float appear=Mathf.Clamp01((Time.unscaledTime-trayTime-i*0.045f)/0.24f);
                DrawPiece(game.Tray(i),Around(r.center,86*(0.6f+0.4f*appear)),(fromTray&&source==i?0.25f:1f)*appear);
            }
            GUI.Label(new Rect(0,601,360,24),learned?"Drag matching shapes together":"Match shape + adjacent size. Fill all 4 layers.",caption);
            if(GUI.Button(new Rect(24,630,100,25),sound?"Sound ON":"Sound OFF",button))
            {sound=!sound;PlayerPrefs.SetInt("within.sound",sound?1:0);PlayerPrefs.Save();}
            if(GUI.Button(new Rect(130,630,100,25),"Restart",button))Restart();
            if(GUI.Button(new Rect(236,630,100,25),vibration?"Vibe ON":"Vibe OFF",button))
            {vibration=!vibration;PlayerPrefs.SetInt("within.vibration",vibration?1:0);PlayerPrefs.Save();}
            if(Held()!=null)DrawPiece(Held(),new Rect(pointer.x-50,pointer.y-50,100,100),0.9f);
            GUI.matrix=previous;
        }
        private void OnDestroy()
        {
            if(panel!=null)Destroy(panel);
            foreach(var t in sprites)if(t!=null)Destroy(t);
            foreach(var clip in new[]{pickClip,mergeClip,clearClip})if(clip!=null)Destroy(clip);
        }
        private void OnApplicationFocus(bool focus){if(!focus){source=hover=-1;Persist();}}
        private void OnApplicationPause(bool paused){if(paused){source=hover=-1;Persist();}}
    }
}
