using UnityEngine;
using Within.Core;

namespace Within.Presentation
{
    // Procedural UI, no imported sprites or scene setup required.
    public sealed class Prototype : MonoBehaviour
    {
        private Game game;
        private PlayerStatistics stats;
        
        private float checkpoint;
        
        private int activeFinger=-1;
        private Vector2 touchOffset;
        
        private Piece logo;
        private Piece decorHex,decorDiamond,decorCircle,decorPentagon;
        private Page statsReturn=Page.Home;
        private int source = -1, hover = -1, flash = -1;
        private bool fromTray, over;
        private float flashTime;
        private Vector2 pointer;
        private long best;
        private const string SaveKey = "innest.session.v3";
        private float moveTime = -10, trayTime = -10;
        private int moveTarget = -1;
        private Piece moving, completed, destinationBefore;
        private Vector2 moveStart;
        private long gain;
        private AudioSource audioSource;
        private AudioClip pickClip, mergeClip, clearClip;
        private bool sound = true, vibration = true;
        private bool learned;
        private enum Page { Home, Play, Pause, Settings, ConfirmNew, End, Statistics }
        private Page page=Page.Home, returnPage=Page.Home, confirmReturn=Page.Home;
        private bool russian, hasSession;
        private bool tutorialDone;
        private int lesson=-1;
        private Game regularGame;
        private bool regularOver, regularSession;
        private Page lessonReturn;
        private float lessonTime;
        private bool InLesson => lesson>=0;
        
        private GUIStyle menuTitle, menuButton, primaryButton;
        private string T(string en,string ru)=>russian?ru:en;
        private readonly Texture2D[,] sprites = new Texture2D[6,4];
        private Texture2D panel, backdrop, tile, glow;
        private GUIStyle smallCaps, comboStyle;
        private GUIStyle heading, scoreStyle, caption, wordmark, metric;
        private static readonly Color Ink=new Color32(239,227,211,255), Muted=new Color32(185,188,196,255), Surface=new Color32(58,70,88,255), Edge=new Color32(87,101,117,255), Accent=new Color32(116,203,177,255);
        private static readonly Color[] Colors = {
            new Color32(119,208,174,255), new Color32(243,182,100,255),
            new Color32(229,135,150,255), new Color32(137,169,231,255)
        };
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (FindFirstObjectByType<Prototype>() == null)
                new GameObject("INNEST Prototype").AddComponent<Prototype>();
        }
        private void Awake()
        {
            Screen.orientation = ScreenOrientation.Portrait;
            Application.targetFrameRate = 60;
            long.TryParse(PlayerPrefs.GetString("innest.best","0"),out best);
            stats=PlayerStatistics.Load();
            logo=new Piece(Shape.Square,3,1);
            decorHex=new Piece(Shape.Star,3,3);decorDiamond=new Piece(Shape.Diamond,2,2);
            decorCircle=new Piece(Shape.Circle,3,2);decorPentagon=new Piece(Shape.Cross,3,3);
            panel = MakePanel();
            backdrop=MakeBackdrop(); tile=MakeTile(); glow=MakeGlow();
            for(int s=0;s<6;s++) for(int n=0;n<4;n++)
                sprites[s,n]=MakeShape((Shape)s,n);
            sound=PlayerPrefs.GetInt("innest.sound",1)!=0;
            vibration=PlayerPrefs.GetInt("innest.vibration",1)!=0;
            learned=PlayerPrefs.GetInt("innest.learned",0)!=0;
            russian=PlayerPrefs.GetInt("innest.ru",0)!=0;
            tutorialDone=PlayerPrefs.GetInt("innest.tutorial.v1",0)!=0;
            audioSource=gameObject.AddComponent<AudioSource>();
            audioSource.playOnAwake=false;
            pickClip=Tone("Pick",520,680,0.07f);
            mergeClip=Tone("Nest",440,880,0.13f);
            clearClip=Tone("Clear",660,1320,0.32f);
            if(Game.TryLoad(PlayerPrefs.GetString(SaveKey,""),out game))
            { over=game.IsOver; best=System.Math.Max(best,game.Score); hasSession=!over; }
            else { game=null; hasSession=false; }
            if(hasSession && !stats.active){stats.Start();stats.current.score=game.Score;}
            if(!hasSession && stats.active){if(game!=null)stats.Finish(game.Score,!over);else stats.active=false;}
            stats.Save();PlayerPrefs.Save();
            Navigate(Page.Home);
        }
        private void Update()
        {
            HandleMobileTouch();
            if(page==Page.Play && !InLesson && !over && stats!=null)
            {
                stats.Tick(Time.unscaledDeltaTime);
                checkpoint+=Time.unscaledDeltaTime;
                if(checkpoint>=15f){checkpoint=0;Persist();}
            }
        }
        private void Persist()
        {
            if(game==null||InLesson)return;
            PlayerPrefs.SetString(SaveKey,game.Save());
            PlayerPrefs.SetString("innest.best",best.ToString());
            stats.Save();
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
            if(stats.active && game!=null)stats.Finish(game.Score,true);
            stats.Start();checkpoint=0;
            game = new Game(unchecked((uint)System.Environment.TickCount));
            source = hover = flash = moveTarget = -1; over = game.IsOver;
            moveTime=-10;trayTime=Time.unscaledTime;moving=completed=destinationBefore=null;
            hasSession=true; Persist(); Navigate(Page.Play);
        }
        // Fixed scenarios use the same validated snapshot and move rules as normal play.
        private static readonly string[] LessonBoards={
            "-,-,-,-,-,-,-,-,-",
            "-,-,-,-,0:1:1,-,-,-,-",
            "1:3:2,-,-,-,1:1:0,-,-,-,-",
            "-,-,-,-,2:3:1,-,-,-,-",
            "0:3:1,1:2:2,2:3:2,1:0:0,2:1:1,0:2:2,2:0:0,1:3:3,0:1:1"
        };
        private static readonly string[] LessonTrays={
            "0:3:3,1:2:2,2:1:1",
            "0:0:0,1:3:3,2:2:2",
            "0:1:1,2:2:2,0:0:0",
            "2:0:0,1:1:1,0:2:2",
            "0:0:0,1:1:1,2:2:2"
        };
        private static int LessonTarget(int step)=>step==4?0:5;
        private void BeginTutorial()
        {
            regularGame=game;regularOver=over;regularSession=hasSession;lessonReturn=page;
            LoadLesson(0);
        }
        private void LoadLesson(int step)
        {
            string board=LessonBoards[step];
            if(step==4)board="0:3:1,1:2:2,2:3:2,3:1:1,1:0:0,2:1:1,0:2:2,4:2:2,2:0:0,1:3:3,0:1:1,5:1:1,4:2:2,5:3:3,3:0:0,4:0:0";
            string snapshot=step==4?"3;7;0;0;"+board+";"+LessonTrays[step]+",-":"1;7;0;0;"+board+";"+LessonTrays[step];
            if(!Game.TryLoad(snapshot,out var demo)){EndTutorial(false);return;}
            lesson=step;game=demo;over=false;source=hover=flash=moveTarget=-1;
            moving=completed=destinationBefore=null;moveTime=-10;
            trayTime=lessonTime=Time.unscaledTime;Navigate(Page.Play);
        }
        private void EndTutorial(bool finished)
        {
            game=regularGame;over=regularOver;hasSession=regularSession;lesson=-1;
            regularGame=null;source=hover=flash=moveTarget=-1;moveTime=-10;
            moving=completed=destinationBefore=null;
            if(finished){tutorialDone=true;PlayerPrefs.SetInt("innest.tutorial.v1",1);PlayerPrefs.Save();}
            Navigate(lessonReturn);
        }
        private string LessonHint()
        {
            switch(lesson)
            {
                case 0:return T("Drag the blue ring to the center","Перетащи синее кольцо в центр");
                case 1:return T("Put the small core inside the ring","Вложи ядро внутрь кольца");
                case 2:return T("Merge the two stacks","Объедини две конструкции");
                case 3:return T("Complete all four layers","Собери четыре слоя");
                default:return T("Free space on the full board","Освободи место на полном поле");
            }
        }
        private bool LessonSource(bool tray,int i)=>!InLesson||(lesson==2?!tray&&i==0:tray&&i==0);
        private void LessonGuide()
        {
            if(!InLesson)return;
            var a=lesson==2?BoardRect(0):TrayRect(0);
            var b=BoardRect(LessonTarget(lesson));
            float pulse=.35f+.25f*Mathf.Sin(Time.unscaledTime*5);
            if(lesson==2)Fill(a,new Color(.4f,.7f,1,pulse),panel);
            else Fill(Around(a.center,76),new Color(.4f,.7f,1,pulse),glow);
            Fill(b,new Color(.35f,1,.75f,pulse),panel);
            if(source<0)
            {
                float t=Mathf.PingPong((Time.unscaledTime-lessonTime)*.75f,1);
                var p=Vector2.Lerp(a.center,b.center,t);
                Fill(Around(p,24),new Color(1,1,1,.7f),glow);
                Fill(Around(p,8),Color.white,panel);
            }
        }
        private static Texture2D MakePanel()
        {
            const int n=64;
            var t=new Texture2D(n,n,TextureFormat.RGBA32,false);
            t.wrapMode=TextureWrapMode.Clamp;
            t.filterMode=FilterMode.Bilinear;
            var pixels=new Color[n*n];
            for(int y=0;y<n;y++) for(int x=0;x<n;x++)
            {
                float dx=Mathf.Max(Mathf.Abs(x+0.5f-32)-23,0);
                float dy=Mathf.Max(Mathf.Abs(y+0.5f-32)-23,0);
                pixels[y*n+x]=new Color(1,1,1,Mathf.Clamp01(9-Mathf.Sqrt(dx*dx+dy*dy)));
            }
            t.SetPixels(pixels); t.Apply(); return t;
        }
        private static Texture2D MakeBackdrop()
        {
            const int w=256,h=480;
            var t=new Texture2D(w,h,TextureFormat.RGBA32,false);
            t.wrapMode=TextureWrapMode.Clamp;
            t.filterMode=FilterMode.Bilinear;
            var pixels=new Color[w*h];
            for(int y=0;y<h;y++)for(int x=0;x<w;x++)
            {
                float u=x/(float)(w-1),v=y/(float)(h-1);
                
                
                Color baseColor=Color.Lerp(new Color32(49,62,81,255),new Color32(56,83,91,255),v);
                float spot=Mathf.Exp(-((u-.9f)*(u-.9f)+(v-.8f)*(v-.8f))*8);
                Color wash=Color.Lerp(baseColor,new Color32(105,83,115,255),spot*.75f);
                float grain=((x*73+y*151)%17-8)*.00055f;
                pixels[y*w+x]=new Color(wash.r+grain,wash.g+grain,wash.b+grain,1);
            }
            t.SetPixels(pixels);t.Apply(false,true);return t;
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
            t.SetPixels(p);t.Apply(false,true);return t;
        }
        private static Texture2D MakeTile()
        {
            const int n=128;
            var t=new Texture2D(n,n,TextureFormat.RGBA32,false);
            t.wrapMode=TextureWrapMode.Clamp;
            t.filterMode=FilterMode.Bilinear;
            var p=new Color[n*n];
            for(int y=0;y<n;y++)for(int x=0;x<n;x++)
            {
                float dx=Mathf.Max(Mathf.Abs(x+.5f-n/2f)-46,0);
                float dy=Mathf.Max(Mathf.Abs(y+.5f-n/2f)-46,0);
                float d=18-Mathf.Sqrt(dx*dx+dy*dy);
                float a=Mathf.Clamp01(d);
                float edge=Mathf.Exp(-Mathf.Max(0,d)*.45f);
                float top=y/(float)n;
                float v=.97f+.02f*top-edge*.12f;
                p[y*n+x]=new Color(v,v,v,a);
            }
            t.SetPixels(p);t.Apply(false,true);return t;
        }
        private static float Distance(Shape s,float x,float y)
        {
            if(s==Shape.Circle) return Mathf.Sqrt(x*x+y*y);
            if(s==Shape.Diamond)return Mathf.Abs(x)+Mathf.Abs(y);
            if(s==Shape.Cross)
            {
                float a=Mathf.Abs(x),b=Mathf.Abs(y);
                return Mathf.Min(Mathf.Max(a,b/.38f),Mathf.Max(a/.38f,b));
            }
            if(s==Shape.Star)
            {
                // Radial intersection with one edge of a regular five-point star.
                float angle=Mathf.Repeat(Mathf.Atan2(x,y),2*Mathf.PI/5);
                float half=Mathf.PI/5;
                float theta=angle<=half?angle:2*half-angle;
                const float inner=.58f;
                float radius=inner*Mathf.Sin(half)/
                    (inner*Mathf.Sin(half-theta)+Mathf.Sin(theta));
                return Mathf.Sqrt(x*x+y*y)/radius;
            }
            if(s==Shape.Square) { float a=Mathf.Abs(x),b=Mathf.Abs(y); return Mathf.Max(a,b)+.12f*Mathf.Max(0,Mathf.Min(a,b)-.85f*Mathf.Max(a,b)); }
            // Equilateral triangle with common centroid for every layer.
            return Mathf.Max(-2*y,Mathf.Max(y+1.73205f*x,y-1.73205f*x));
        }
        private static Texture2D MakeShape(Shape s,int size)
        {
            const int n=256;
            var t=new Texture2D(n,n,TextureFormat.RGBA32,false);
            t.wrapMode=TextureWrapMode.Clamp;
            t.filterMode=FilterMode.Bilinear;
            var pixels=new Color[n*n];
            float outer=0.25f+size*0.24f, inner=outer-0.18f;
            for(int y=0;y<n;y++) for(int x=0;x<n;x++)
            {
                float px=(x+0.5f-n/2f)/(n/2f), py=(y+0.5f-n/2f)/(n/2f);
                float d=Distance(s,px,py);
                float a=Mathf.Clamp01((outer-d)*85);
                if(size>0) a*=Mathf.Clamp01((d-inner)*85);
                Color c=Colors[size];
                float edge=Mathf.Min(outer-d,size>0?d-inner:outer-d);
                float bevel=Mathf.Clamp01(edge/.045f);
                float nx=Distance(s,px+.003f,py)-Distance(s,px-.003f,py);
                float ny=Distance(s,px,py+.003f)-Distance(s,px,py-.003f);
                Vector2 normal=new Vector2(nx,ny).normalized;
                if(size>0 && d<(outer+inner)*.5f)normal=-normal;
                float directional=Vector2.Dot(normal,new Vector2(-.6f,.8f));
                float light=.89f+.08f*(py+1)*.5f+(1-bevel)*directional*.15f;
                c=new Color(c.r*light,c.g*light,c.b*light,a);
                float spec=Mathf.Pow(Mathf.Max(0,1-Mathf.Abs(py-.35f)*1.8f-Mathf.Abs(px+.25f)*.65f),5)*.10f;
                c=Color.Lerp(c,new Color(1,1,1,a),spec+Mathf.Max(0,directional)*(1-bevel)*.06f);
                pixels[y*n+x]=c;
            }
            t.SetPixels(pixels);t.Apply(false,true);return t;
        }
        private static Rect BoardRect(int i)=>new Rect(20+i%4*81,174+i/4*81,77,77);
        private static Rect TrayRect(int i)=>new Rect(20+i*81,530,77,85);
        private static int Hit(Vector2 p,bool tray)
        {
            for(int i=0;i<(tray?Game.TraySize:Game.BoardSize);i++)
                if((tray?TrayRect(i):BoardRect(i)).Contains(p)) return i;
            return -1;
        }
        private Piece Held()=>source<0?null:(fromTray?game.Tray(source):game.Board(source));
        private bool Legal(int i)
        {
            var p=Held();
            return p!=null && i>=0 && (!InLesson||i==LessonTarget(lesson)) && (fromTray||i!=source) &&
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
            if(refill)for(int j=0;j<Game.TraySize;j++)if(j!=source&&game.Tray(j)!=null)refill=false;
            if(game.Move(fromTray,source,i))
            {
                over=game.IsOver;if(!InLesson)hasSession=!over;
                moveTarget=i;moveTime=Time.unscaledTime;moveStart=pointer;
                moving=held;destinationBefore=before;completed=result.Complete?result:null;
                gain=game.Score-old;
                if(refill)trayTime=Time.unscaledTime;
                Play(completed!=null?clearClip:before!=null?mergeClip:pickClip);
                if(completed!=null)
                {
                    flash=i;flashTime=moveTime;
                    if(!InLesson){learned=true;PlayerPrefs.SetInt("innest.learned",1);}
                    #if UNITY_ANDROID || UNITY_IOS
                    if(vibration)ShortHaptic();
                    #endif
                }
                if(!InLesson){stats.Move(game.Score,game.Combo,completed!=null);if(over)stats.Finish(game.Score,false);best=System.Math.Max(best,game.Score);Persist();}
            }
        }
        private static void ShortHaptic()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using(var unity=new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using(var activity=unity.GetStatic<AndroidJavaObject>("currentActivity"))
                using(var vibrator=activity.Call<AndroidJavaObject>("getSystemService","vibrator"))
                using(var effects=new AndroidJavaClass("android.os.VibrationEffect"))
                using(var effect=effects.CallStatic<AndroidJavaObject>("createOneShot",18L,45))
                    if(vibrator!=null && vibrator.Call<bool>("hasVibrator"))vibrator.Call("vibrate",effect);
            }
            catch(System.Exception){}
#endif
        }
        private void HandleMobileTouch()
        {
#if (UNITY_ANDROID || UNITY_IOS) && ENABLE_INPUT_SYSTEM
            var screen=UnityEngine.InputSystem.Touchscreen.current;
            if(screen==null)return;
            var touch=screen.primaryTouch;
            bool pressed=touch.press.isPressed;
            if(!pressed)
            {
                if(activeFinger>=0)
                {
                    if(page==Page.Play && source>=0)Drop(Hit(pointer,false));
                    source=hover=activeFinger=-1;
                }
                return;
            }
            if(page!=Page.Play || over || (InLesson&&moveTarget>=0))return;
            Rect safe=Screen.safeArea;
            float scale=Mathf.Min(safe.width/360f,safe.height/660f);
            if(scale<=0)return;
            Vector2 raw=touch.position.ReadValue();
            Vector2 pos=new Vector2((raw.x-safe.x-(safe.width-360*scale)/2)/scale,
                (Screen.height-raw.y-(Screen.height-safe.yMax)-(safe.height-660*scale)/2)/scale);
            if(touch.press.wasPressedThisFrame)
            {
                int t=Hit(pos,true),b=Hit(pos,false);
                if(t>=0&&LessonSource(true,t)&&game.Tray(t)!=null)
                {source=t;fromTray=true;}
                else if(b>=0&&LessonSource(false,b)&&game.Board(b)!=null)
                {source=b;fromTray=false;}
                else return;
                activeFinger=touch.touchId.ReadValue();
                touchOffset=new Vector2(0,-38);
                Play(pickClip);
            }
            if(activeFinger>=0 && source>=0)
            {
                pointer=pos+touchOffset;
                hover=Hit(pointer,false);
            }
#endif
        }
        private void Handle(Event e)
        {
            if(over||(InLesson&&moveTarget>=0))return;
#if (UNITY_ANDROID || UNITY_IOS) && ENABLE_INPUT_SYSTEM
            if(UnityEngine.InputSystem.Touchscreen.current!=null)return;
#endif
            if(source<0 && Time.unscaledTime-moveTime<0.20f)return;
            pointer=e.mousePosition;
            if(e.type==EventType.MouseDown && e.button==0)
            {
                int t=Hit(pointer,true), b=Hit(pointer,false);
                if(t>=0 && LessonSource(true,t) && game.Tray(t)!=null){source=t;fromTray=true;Play(pickClip);e.Use();}
                else if(b>=0 && LessonSource(false,b) && game.Board(b)!=null){source=b;fromTray=false;Play(pickClip);e.Use();}
            }
            else if(e.type==EventType.MouseDrag && source>=0)
            {hover=Hit(pointer,false);e.Use();}
            else if(e.type==EventType.MouseUp && source>=0)
            {Drop(Hit(pointer,false));source=hover=-1;e.Use();}
        }
        private void Fill(Rect r,Color color,Texture texture)
        {if(Event.current.type!=EventType.Repaint)return;var old=GUI.color;GUI.color=color;GUI.DrawTexture(r,texture);GUI.color=old;}
        private void DrawPiece(Piece p,Rect r,float alpha=1)
        {
            if(p==null)return;
            float side=Mathf.Min(r.width,r.height)*0.92f;
            // Center the visible outer silhouette, not the transparent texture.
            // Offset the entire stack together so all nested layers retain their common origin.
            float outer=.25f+p.Outer*.24f;
            float offset=p.Shape==Shape.Triangle?outer*.25f:
                p.Shape==Shape.Star?outer*(1f-Mathf.Cos(Mathf.PI/5f))*.5f:0f;
            var rect=new Rect(r.center.x-side/2,r.center.y-side/2+offset*side/2f,side,side);
            Color tint=Colors[p.Outer];tint.a=.045f*alpha;
            Fill(Around(rect.center,side*1.12f),tint,glow);
            for(int n=p.Outer;n>=p.Inner;n--)
            {
                var shadow=rect;shadow.y+=1f;
                Fill(shadow,new Color(0,0,0,.25f*alpha),sprites[(int)p.Shape,n]);
            }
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
                DrawPiece(moving,Around(Vector2.Lerp(moveStart,r.center,t),77));
            }
            else if(completed!=null && age<0.85f)
            {
                float t=age-0.20f;
                if(t<0.20f)DrawPiece(completed,Around(r.center,77*(1-t/0.20f)));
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
            var s=new GUIStyle(GUIStyle.none){fontSize=size,alignment=TextAnchor.MiddleCenter,fontStyle=bold?FontStyle.Bold:FontStyle.Normal,font=GUI.skin.label.font};
            foreach(var state in new[]{s.normal,s.hover,s.active,s.focused,s.onNormal,s.onHover,s.onActive,s.onFocused})
            {state.textColor=color;state.background=null;state.scaledBackgrounds=new Texture2D[0];}
            return s;
        }
        private void Navigate(Page next)
        {
            source=hover=-1; activeFinger=-1; page=next;
        }
        // Draw rounded buttons in one pass, without texture slicing.
        private void Rounded(Rect r,Color color)
        {
            if(Event.current.type!=EventType.Repaint || r.width<=0 || r.height<=0)return;
            // A single draw with a native rounded rectangle eliminates slice seams.
            float radius=Mathf.Min(14f,Mathf.Min(r.width,r.height)*0.5f);
            var old=GUI.color;
            GUI.color=Color.white;
            GUI.DrawTexture(r,Texture2D.whiteTexture,ScaleMode.StretchToFill,true,0f,color,0f,radius);
            GUI.color=old;
        }
        private bool Action(Rect r,string label,bool primary=false)
        {
            var shadow=r;shadow.y+=3;
            Rounded(shadow,new Color32(30,40,54,170));
            Rounded(r,primary?Accent:Edge);
            var inside=new Rect(r.x+1,r.y+1,r.width-2,r.height-2);
            Rounded(inside,primary?Accent:Surface);
            return GUI.Button(r,label,primary?primaryButton:menuButton);
        }
        private void NewRequest()
        {
            if(hasSession){confirmReturn=page;Navigate(Page.ConfirmNew);}else Restart();
        }
        private void Settings()
        {returnPage=page;Navigate(Page.Settings);}
        private void Card(Rect r,Color color)
        {
            var shadow=r;shadow.y+=4;
            Rounded(shadow,new Color32(31,40,55,120));
            Rounded(r,Edge);
            Rounded(new Rect(r.x+1,r.y+1,r.width-2,r.height-2),color);
        }
        private void DrawDecorations()
        {
            // Quiet floating motifs stay behind interactive content.
            float t=Time.unscaledTime;
            DrawPiece(decorHex,Around(new Vector2(18,115+6*Mathf.Sin(t)),64),.19f);
            DrawPiece(decorDiamond,Around(new Vector2(342,210+5*Mathf.Cos(t)),76),.20f);
            DrawPiece(decorCircle,Around(new Vector2(19,565+5*Mathf.Cos(t)),82),.16f);
            DrawPiece(decorPentagon,Around(new Vector2(340,625+5*Mathf.Sin(t)),70),.18f);
        }
        private void DrawMenu()
        {
            DrawDecorations();
            GUI.Label(new Rect(0,25,360,50),"innest",wordmark);
            if(page==Page.Home)
            {
                float pulse=1+.025f*Mathf.Sin(Time.unscaledTime*2);
                Card(new Rect(98,89,164,164),new Color32(64,85,101,255));
                DrawPiece(logo,Around(new Vector2(180,171),145*pulse));
                GUI.Label(new Rect(0,260,360,42),T("MAKE ROOM FOR MORE","ОСВОБОЖДАЙ ПРОСТРАНСТВО"),caption);
                Card(new Rect(40,305,280,103),Surface);
                GUI.Label(new Rect(0,310,360,30),T("PERSONAL BEST","ЛИЧНЫЙ РЕКОРД"),smallCaps);
                GUI.Label(new Rect(0,340,360,62),best.ToString("N0"),scoreStyle);
                if(Action(new Rect(40,428,280,56),hasSession?T("Continue","Продолжить"):T("Play","Играть"),true))
                {if(hasSession)Navigate(Page.Play);else if(!tutorialDone)BeginTutorial();else Restart();}
                if(hasSession&&Action(new Rect(40,494,280,48),T("New game","Новая игра")))NewRequest();
                if(Action(new Rect(40,hasSession?552:500,135,62),T("Settings","Настройки")))Settings();
                if(Action(new Rect(185,hasSession?552:500,135,62),T("Statistics","Статистика"))){statsReturn=Page.Home;Navigate(Page.Statistics);}
                GUI.Label(new Rect(0,625,360,24),"G3R-STUDIO  /  ALPHA",smallCaps);
            }
            else if(page==Page.Settings)
            {
                Card(new Rect(24,125,312,464),new Color32(54,68,85,255));
                GUI.Label(new Rect(0,145,360,55),T("Settings","Настройки"),menuTitle);
                if(Action(new Rect(45,245,270,54),T("Sound: ","Звук: ")+(sound?T("ON","ВКЛ"):T("OFF","ВЫКЛ"))))
                {sound=!sound;PlayerPrefs.SetInt("innest.sound",sound?1:0);PlayerPrefs.Save();}
                if(Action(new Rect(45,309,270,54),T("Vibration: ","Вибрация: ")+(vibration?T("ON","ВКЛ"):T("OFF","ВЫКЛ"))))
                {vibration=!vibration;PlayerPrefs.SetInt("innest.vibration",vibration?1:0);PlayerPrefs.Save();}
                if(Action(new Rect(45,373,270,54),T("Language: English","Язык: Русский")))
                {russian=!russian;PlayerPrefs.SetInt("innest.ru",russian?1:0);PlayerPrefs.Save();}
                if(Action(new Rect(45,437,270,54),T("Tutorial","Обучение")))BeginTutorial();
                if(Action(new Rect(45,505,270,54),T("Back","Назад"),true))Navigate(returnPage);
            }
            else if(page==Page.Pause)
            {
                Card(new Rect(24,125,312,420),new Color32(54,68,85,255));
                GUI.Label(new Rect(0,150,360,60),T("Paused","Пауза"),menuTitle);
                if(Action(new Rect(45,260,270,54),T("Resume","Продолжить"),true))Navigate(Page.Play);
                if(Action(new Rect(45,324,270,54),T("Restart","Начать заново")))NewRequest();
                if(Action(new Rect(45,388,270,54),T("Settings","Настройки")))Settings();
                if(Action(new Rect(45,452,270,54),T("Main menu","Главное меню"))){Persist();Navigate(Page.Home);}
            }
            else if(page==Page.ConfirmNew)
            {
                Card(new Rect(24,145,312,340),new Color32(54,68,85,255));
                GUI.Label(new Rect(0,180,360,55),T("Start over?","Начать заново?"),menuTitle);
                GUI.Label(new Rect(0,245,360,36),T("Current game will be replaced.","Текущая партия будет потеряна."),caption);
                if(Action(new Rect(45,325,270,54),T("New game","Новая игра"),true))Restart();
                if(Action(new Rect(45,389,270,54),T("Cancel","Отмена")))Navigate(confirmReturn);
            }
            else if(page==Page.Statistics)
            {
                GUI.Label(new Rect(0,82,360,45),T("Statistics","Статистика"),menuTitle);
                int matches=stats.completed+stats.abandoned;
                string[] labels={T("Finished / restarted","Завершено / сброшено"),T("Average score","Средний счёт"),T("Max combo","Макс. комбо"),T("Cleared stacks","Уничтожено фигур"),T("Play time (min)","Время игры (мин)")};
                string[] values={stats.completed+" / "+stats.abandoned,matches==0?"—":(stats.totalScore/matches).ToString("N0"),System.Math.Max(stats.maxCombo,stats.active?stats.current.combo:0).ToString(),(stats.totalClears+(stats.active?stats.current.clears:0)).ToString(),((stats.totalSeconds+(stats.active?stats.current.seconds:0))/60).ToString("N1")};
                Card(new Rect(24,135,312,112),Surface);
                GUI.Label(new Rect(24,143,312,25),T("PERSONAL BEST","ЛИЧНЫЙ РЕКОРД"),smallCaps);
                GUI.Label(new Rect(24,169,312,65),best.ToString("N0"),scoreStyle);
                for(int i=0;i<labels.Length;i++)
                {
                    int x=24+i%2*160,y=260+i/2*105;
                    int width=i==4?312:152;
                    Card(new Rect(x,y,width,94),Surface);
                    GUI.Label(new Rect(x+3,y+10,width-6,25),labels[i],smallCaps);
                    GUI.Label(new Rect(x+3,y+38,width-6,44),values[i],metric);
                }
                if(Action(new Rect(45,610,270,40),T("Back","Назад"),true))Navigate(statsReturn);
            }
            else if(page==Page.End)
            {
                Card(new Rect(24,125,312,440),new Color32(54,68,85,255));
                GUI.Label(new Rect(0,145,360,55),T("Game over","Игра окончена"),menuTitle);
                GUI.Label(new Rect(0,225,360,30),T("FINAL SCORE","ИТОГОВЫЙ СЧЁТ"),smallCaps);
                GUI.Label(new Rect(0,255,360,65),game.Score.ToString("N0"),scoreStyle);
                GUI.Label(new Rect(0,330,360,38),T("BEST  ","РЕКОРД  ")+best.ToString("N0"),caption);
                if(Action(new Rect(45,420,270,54),T("Play again","Играть снова"),true))Restart();
                if(Action(new Rect(45,484,270,54),T("Main menu","Главное меню")))Navigate(Page.Home);
            }
        }
        private void OnGUI()
        {
            if(heading==null)
            {
                heading=TextStyle(22,Ink,true);
                wordmark=TextStyle(38,Ink,true);
                metric=TextStyle(26,Accent,true);
                scoreStyle=TextStyle(44,Ink,true);
                smallCaps=TextStyle(11,Muted,true);
                comboStyle=TextStyle(14,new Color32(243,182,100,255),true);
                caption=TextStyle(13,Muted);
                menuTitle=TextStyle(30,Ink,true);
                menuButton=new GUIStyle(GUIStyle.none){fontSize=17,alignment=TextAnchor.MiddleCenter,fontStyle=FontStyle.Bold};
                menuButton.normal.textColor=menuButton.hover.textColor=menuButton.active.textColor=menuButton.focused.textColor=Ink;
                primaryButton=new GUIStyle(menuButton);
                primaryButton.normal.textColor=primaryButton.hover.textColor=primaryButton.active.textColor=primaryButton.focused.textColor=new Color32(35,67,65,255);
            }
            Rect safe=Screen.safeArea;
            float scale=Mathf.Min(safe.width/360f,safe.height/660f);
            if(scale<=0)return;
            var previous=GUI.matrix;
            Fill(new Rect(0,0,Screen.width,Screen.height),Color.white,backdrop);
            GUI.matrix=Matrix4x4.TRS(new Vector3(safe.x+(safe.width-360*scale)/2,Screen.height-safe.yMax+(safe.height-660*scale)/2,0),Quaternion.identity,new Vector3(scale,scale,1));
            if(page==Page.Play && InLesson && moveTarget>=0 && Time.unscaledTime-moveTime>=.95f)
            {if(lesson==4)EndTutorial(true);else LoadLesson(lesson+1);}
            if(page==Page.Play && !InLesson && over && Time.unscaledTime-moveTime>=.85f)Navigate(Page.End);
            if(page!=Page.Play)
            {
                DrawMenu();GUI.matrix=previous;return;
            }
            Handle(Event.current);
            if(Action(new Rect(296,12,44,32),InLesson?"X":"II")){if(InLesson)EndTutorial(false);else Navigate(Page.Pause);GUI.matrix=previous;return;}
            GUI.Label(new Rect(18,9,125,36),"innest",heading);
            Card(new Rect(20,54,320,99),Surface);
            GUI.Label(new Rect(29,60,162,20),T("SCORE","СЧЁТ"),smallCaps);
            GUI.Label(new Rect(28,78,164,62),game.Score.ToString("N0"),scoreStyle);
            Rounded(new Rect(199,66,1,74),Edge);
            GUI.Label(new Rect(204,64,126,22),InLesson?T("LESSON","УРОК"):T("BEST","РЕКОРД"),smallCaps);
            GUI.Label(new Rect(204,86,126,37),InLesson?(lesson+1)+"/5":best.ToString("N0"),metric);
            if(game.Combo>0)GUI.Label(new Rect(204,122,126,23),"×"+game.Combo,comboStyle);
            Card(new Rect(12,166,336,336),new Color32(44,57,73,255));
            for(int i=0;i<Game.BoardSize;i++)
            {
                Rect r=BoardRect(i);
                Fill(r,new Color32(81,98,115,255),tile);
                
                if(hover==i && Legal(i)){Rounded(r,Accent);Rounded(new Rect(r.x+2,r.y+2,r.width-4,r.height-4),new Color32(64,110,109,255));}
                var p=game.Board(i);
                if(p==null)Fill(new Rect(r.center.x-2,r.center.y-2,4,4),new Color32(123,143,155,255),panel);
                else if((fromTray||source!=i)&&(i!=moveTarget||Time.unscaledTime-moveTime>=0.20f)) DrawPiece(p,r);
                if(hover==i && Legal(i)&&p!=null)DrawPiece(Piece.Join(Held(),p),r,0.65f);
                if(flash==i)
                {
                    float f=1-(Time.unscaledTime-flashTime)/0.5f;
                    if(f>0)Fill(r,new Color(.47f,.80f,.69f,f*.32f),panel);
                }
            }
            if(moveTarget>=0)DrawMotion(BoardRect(moveTarget));
            if(over)GUI.Label(new Rect(0,503,360,24),T("NO MOVES LEFT","НЕТ ХОДОВ"),comboStyle);
            for(int i=0;i<Game.TraySize;i++)
            {
                Rect r=TrayRect(i);
                float appear=Mathf.Clamp01((Time.unscaledTime-trayTime-i*0.045f)/0.24f);
                if(!fromTray||source!=i)DrawPiece(game.Tray(i),Around(r.center,77*(0.6f+0.4f*appear)),appear);
            }
            if(InLesson)GUI.Label(new Rect(0,620,360,26),LessonHint(),caption);
            LessonGuide();
            if(Held()!=null)DrawPiece(Held(),Around(pointer,77));
            
            GUI.matrix=previous;
        }
        private void OnDestroy()
        {
            if(panel!=null)Destroy(panel);
            if(backdrop!=null)Destroy(backdrop);
            if(tile!=null)Destroy(tile);
            if(glow!=null)Destroy(glow);
            foreach(var t in sprites)if(t!=null)Destroy(t);
            foreach(var clip in new[]{pickClip,mergeClip,clearClip})if(clip!=null)Destroy(clip);
        }
        private void OnApplicationFocus(bool focus){if(!focus){source=hover=activeFinger=-1;Persist();}}
        private void OnApplicationPause(bool paused){if(paused){source=hover=-1;Persist();if(page==Page.Play&&!over&&!InLesson)Navigate(Page.Pause);}}
    }
}
