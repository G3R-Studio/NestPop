using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using System.Collections.Generic;
using Within.Core;

namespace Within.Presentation
{
    // Procedural UI, no imported sprites or scene setup required.
    public sealed class Prototype : MonoBehaviour
    {
        private Game game;
        private Game classicGame;
        private bool classicOver,classicSession;
        private enum Mode { Classic, Daily, Sprint }
        private Mode mode;
        private string dailyDate;
        private int sprintMoves;
        private bool sprintSession;
        private long dailyBest,sprintBest;
        private int dailyWins,sprintWins,theme;
        private RawImage backgroundImage;
        private const int SprintLimit=40;
        private string Today=>System.DateTime.UtcNow.ToString("yyyy-MM-dd",System.Globalization.CultureInfo.InvariantCulture);
        private PlayerStatistics stats;
        
        private float checkpoint;
        private float saveDue=-1;
        private float bootProgress;
        private int bootStage;
        private bool bootReady;
        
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
        private float grabTime=-10,returnTime=-10,scoreTime=-10;
        private Piece returning;
        private int returnSlot=-1;
        private bool returnTray;
        private Vector2 returnStart;
        private long scoreFrom,scoreTo;
        private const float MoveDuration=.23f, ReturnDuration=.24f, ClearDuration=.85f;
        private AudioSource audioSource;
        private AudioClip pickClip, placeClip, clearClip, returnClip, buttonClip, musicClip;
        private readonly AudioClip[] mergeClips=new AudioClip[6];
        private AudioSource musicSource;
        private bool music=true;
        private bool appPaused;
        private bool sound = true, vibration = true;
        private bool learned;
        private enum Page { Home, Play, Pause, Settings, ConfirmNew, End, Statistics, Modes, Achievements, Themes, Splash }
        private Page page=Page.Home, returnPage=Page.Home, confirmReturn=Page.Home;
        private bool russian, hasSession;
        private bool tutorialDone;
        private int lesson=-1;
        private Game regularGame;
        private bool regularOver, regularSession;
        private Page lessonReturn;
        private float lessonTime;
        private bool InLesson => lesson>=0;
        
        private Canvas canvas;
        private Canvas dragCanvas;
        private RectTransform dragRoot;
        private readonly RawImage[] dragImages=new RawImage[9];
        private Piece dragVisual;
        private float canvasScale=1;
        private RectTransform root;
        private CanvasGroup pageGroup;
        private Font uiFont;
        private Texture2D roundedTexture;
        private Sprite roundedSprite;
        private readonly List<RawImage> images=new List<RawImage>();
        private readonly List<Image> panels=new List<Image>();
        private readonly List<Text> texts=new List<Text>();
        private int imageCursor,panelCursor,textCursor,buttonCursor,drawOrder;
        private readonly List<Button> uiButtons=new List<Button>();
        private int clickedButton=-1;
        private Page clickedPage;
        private int pageRevision,clickedRevision;
        private float pageEntered=-10;
        private bool redraw=true, wasAnimating;
        private Rect lastSafe;
        private int lastWidth,lastHeight;
        private float nextMenuFrame;

        private string T(string en,string ru)=>russian?ru:en;
        private System.Globalization.CultureInfo UiCulture=>System.Globalization.CultureInfo.GetCultureInfo(russian?"ru-RU":"en-US");
        private string Number(long value)=>value.ToString("N0",UiCulture);
        private string Number(double value,int digits)=>value.ToString(digits==0?"N0":"N1",UiCulture);
        private string DailyLabel=>System.DateTime.UtcNow.ToString("d MMM yyyy",UiCulture)+" UTC";
        private float extraHeight;
        private static bool BackPressed()
        {
#if ENABLE_INPUT_SYSTEM
            var keyboard=UnityEngine.InputSystem.Keyboard.current;
            return keyboard!=null&&keyboard.escapeKey.wasPressedThisFrame;
#else
            return Input.GetKeyDown(KeyCode.Escape);
#endif
        }
        private void HandleBack()
        {
            switch(page)
            {
                case Page.Play: if(InLesson)EndTutorial(false);else{Persist();Navigate(Page.Pause);}break;
                case Page.Pause:Navigate(Page.Play);break;
                case Page.Settings:Navigate(returnPage);break;
                case Page.ConfirmNew:Navigate(confirmReturn);break;
                case Page.Statistics:Navigate(statsReturn);break;
                case Page.End:ExitToHome();break;
                case Page.Modes:case Page.Achievements:case Page.Themes:Navigate(Page.Home);break;
            }
        }
        private readonly Texture2D[,] sprites = new Texture2D[6,4];
        private Texture2D panel, backdrop, glow, brandMark, trayPlate, sparkle;
        private Shader liquidGlassShader;
        private readonly List<RawImage> glassImages=new List<RawImage>();
        private readonly List<Material> glassMaterials=new List<Material>();
        private int glassCursor;
        private enum GlassKind { Card, Primary, Tile, Board, Button, Combo, Legal }
        private TypeStyle smallCaps, comboStyle;
        private struct TypeStyle { public int size; public Color color; public bool bold; }
        private TypeStyle heading, scoreStyle, caption, wordmark, metric, menuTitle;
        private static readonly Color Ink=new Color32(250,254,255,255), Muted=new Color32(224,241,255,255), Surface=new Color32(47,103,159,224), Edge=new Color32(209,247,255,210), Accent=new Color32(113,255,211,255);
        private static readonly Color[] Colors = {
            new Color32(34,220,169,255), new Color32(255,185,20,255),
            new Color32(255,78,129,255), new Color32(82,137,255,255)
        };
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (FindAnyObjectByType<Prototype>() == null)
                new GameObject("INNEST Prototype").AddComponent<Prototype>();
        }
        private void Awake()
        {
            Screen.orientation = ScreenOrientation.Portrait;
            Application.targetFrameRate = 60;
            russian=PlayerPrefs.GetInt("innest.ru",Application.systemLanguage==SystemLanguage.Russian?1:0)!=0;
            panel=MakePanel();backdrop=MakeBackdrop();glow=MakeGlow();
            liquidGlassShader=Resources.Load<Shader>("InnestLiquidGlass");
            if(liquidGlassShader==null||!liquidGlassShader.isSupported)Debug.LogWarning("INNEST glass shader unavailable; using flat fallback.");
            trayPlate=MakeTrayPlate();sparkle=MakeSparkle();
            for(int n=0;n<4;n++)sprites[(int)Shape.Square,n]=MakeShape(Shape.Square,n);
            BuildCanvas();Navigate(Page.Splash);
            StartCoroutine(InitializeGame());
        }
        private System.Collections.IEnumerator InitializeGame()
        {
            // Present the lightweight loader before generating the remaining resources.
            yield return null;
            bootStage=0;
            brandMark=MakeBrandMark();yield return null;
            int loaded=4;
            for(int s=0;s<6;s++)for(int n=0;n<4;n++)
            {
                if(s==(int)Shape.Square)continue;
                sprites[s,n]=MakeShape((Shape)s,n);
                loaded++;bootProgress=.70f*loaded/24f;
                yield return null;
            }
            bootStage=1;yield return null;
            sound=PlayerPrefs.GetInt("innest.sound",1)!=0;
            music=PlayerPrefs.GetInt("innest.music",1)!=0;
            vibration=PlayerPrefs.GetInt("innest.vibration",1)!=0;
            BuildAudio();bootProgress=.85f;bootStage=2;yield return null;
            long.TryParse(PlayerPrefs.GetString("innest.best","0"),out best);
            stats=PlayerStatistics.Load();
            logo=new Piece(Shape.Square,3,1);
            decorHex=new Piece(Shape.Star,3,3);decorDiamond=new Piece(Shape.Diamond,2,2);
            decorCircle=new Piece(Shape.Circle,3,2);decorPentagon=new Piece(Shape.Cross,3,3);
            learned=PlayerPrefs.GetInt("innest.learned",0)!=0;
            tutorialDone=PlayerPrefs.GetInt("innest.tutorial.v1",0)!=0;
            if(Game.TryLoad(PlayerPrefs.GetString(SaveKey,""),out game))
            {over=game.IsOver;best=System.Math.Max(best,game.Score);hasSession=!over;}
            else{game=null;hasSession=false;}
            if(hasSession&&!stats.active){stats.Start();stats.current.score=game.Score;}
            if(!hasSession&&stats.active){if(game!=null)stats.Finish(game.Score,!over);else stats.active=false;}
            stats.Save();PlayerPrefs.Save();
            dailyWins=PlayerPrefs.GetInt("innest.daily.wins",0);sprintWins=PlayerPrefs.GetInt("innest.sprint.wins",0);
            long.TryParse(PlayerPrefs.GetString("innest.sprint.best","0"),out sprintBest);
            sprintSession=PlayerPrefs.GetInt("innest.sprint.active",0)==1;
            theme=Mathf.Clamp(PlayerPrefs.GetInt("innest.theme",0),0,2);if(!ThemeUnlocked(theme))theme=0;
            bootProgress=1;bootReady=true;
            yield return null;
            while(Time.unscaledTime-pageEntered<1.15f||appPaused)yield return null;
            ApplyTheme();Navigate(Page.Home);
        }
        private void Update()
        {
            if(saveDue>=0&&Time.unscaledTime>=saveDue)FlushSave();
            if(page==Page.Splash)return;
            if(BackPressed()){HandleBack();return;}
            HandleCanvasInput();
            if(page==Page.Play && mode==Mode.Classic && !InLesson && !over && stats!=null)
            {
                stats.Tick(Time.unscaledDeltaTime);
                checkpoint+=Time.unscaledDeltaTime;
                if(checkpoint>=15f){checkpoint=0;Persist();}
            }
        }
        private void FlushSave(){PlayerPrefs.Save();saveDue=-1;}
        private void QueueSave(){if(saveDue<0)saveDue=Time.unscaledTime+1f;}
        private void Persist(bool immediate=true)
        {
            if(!bootReady||game==null||InLesson)return;
            if(mode!=Mode.Classic){SaveChallenge(immediate);return;}
            PlayerPrefs.SetString(SaveKey,game.Save());
            PlayerPrefs.SetString("innest.best",best.ToString());
            stats.Save();
            if(immediate)FlushSave();else QueueSave();
        }
        // Original procedural audio: no downloaded samples or external dependencies.
        private const int AudioRate=24000;
        private static readonly int[] NestNotes={60,62,64,67,69,72};
        private static double Hz(int midi)=>440.0*System.Math.Pow(2,(midi-69)/12.0);
        private static void Voice(float[] buffer,int offset,float duration,int midi,float volume,bool pad=false)
        {
            int length=Mathf.Min(Mathf.RoundToInt(duration*AudioRate),buffer.Length-offset);
            double f=Hz(midi);
            for(int i=0;i<length;i++)
            {
                double t=i/(double)AudioRate,u=i/(double)length;
                double env=pad?System.Math.Pow(System.Math.Sin(System.Math.PI*u),1.5):
                    System.Math.Min(1,t/.008)*System.Math.Exp(-5*u)*System.Math.Min(1,(1-u)*12);
                double phase=2*System.Math.PI*f*t;
                double wave=System.Math.Sin(phase)+.16*System.Math.Sin(phase*2)+.055*System.Math.Sin(phase*3.01);
                buffer[offset+i]+=(float)(wave*env*volume);
            }
        }
        private static AudioClip Sequence(string name,float duration,int[] notes,float spacing,float volume)
        {
            var samples=new float[Mathf.CeilToInt(AudioRate*duration)];
            for(int i=0;i<notes.Length;i++)
                Voice(samples,Mathf.RoundToInt(i*spacing*AudioRate),Mathf.Min(.38f,duration-i*spacing),notes[i],volume);
            return Clip(name,samples);
        }
        private static AudioClip Clip(string name,float[] samples)
        {
            var clip=AudioClip.Create(name,samples.Length,1,AudioRate,false);clip.SetData(samples,0);return clip;
        }
        private static AudioClip MakeMusic()
        {
            // Eight slow bars, C major / A minor / F major / G suspended. Loop edges fade to zero.
            const float beat=.80f,bar=beat*4;
            int[][] chords={new[]{48,55,60,64,67},new[]{45,52,57,60,64},new[]{41,48,53,57,60},new[]{43,50,55,60,62},
                new[]{48,55,60,64,67},new[]{45,52,57,60,64},new[]{41,48,53,57,60},new[]{43,50,55,59,62}};
            var samples=new float[Mathf.RoundToInt(chords.Length*bar*AudioRate)];
            for(int i=0;i<chords.Length;i++)
            {
                int start=Mathf.RoundToInt(i*bar*AudioRate);
                for(int j=0;j<chords[i].Length;j++)Voice(samples,start,bar,chords[i][j],j==0?.045f:.026f,true);
                for(int j=0;j<4;j++)Voice(samples,start+Mathf.RoundToInt(j*beat*AudioRate),.72f,chords[i][2+(j%3)]+12,.028f);
            }
            return Clip("Lagoon - original ambient loop",samples);
        }
        private void BuildAudio()
        {
            audioSource=gameObject.AddComponent<AudioSource>();audioSource.playOnAwake=false;audioSource.spatialBlend=0;
            musicSource=gameObject.AddComponent<AudioSource>();musicSource.playOnAwake=false;musicSource.spatialBlend=0;
            musicSource.loop=true;musicSource.volume=.42f;
            pickClip=Sequence("Lift",.12f,new[]{72},0,.13f);
            placeClip=Sequence("Set",.17f,new[]{55,67},.035f,.11f);
            returnClip=Sequence("Return",.20f,new[]{65,60},.055f,.07f);
            buttonClip=Sequence("UI tap",.11f,new[]{79},0,.065f);
            clearClip=Sequence("Complete",.72f,new[]{60,64,67,72,76},.085f,.12f);
            for(int i=0;i<mergeClips.Length;i++)
                mergeClips[i]=Sequence("Nest "+i,.34f,new[]{NestNotes[i],NestNotes[i]+7},.055f,.12f);
            musicClip=MakeMusic();musicSource.clip=musicClip;
            ApplyMusic();
        }
        private void ApplyMusic()
        {
            if(musicSource==null)return;
            if(music&&!appPaused){if(!musicSource.isPlaying){musicSource.UnPause();if(!musicSource.isPlaying)musicSource.Play();}}
            else if(musicSource.isPlaying)musicSource.Pause();
        }
        private void Play(AudioClip clip)
        {if(sound&&!appPaused&&audioSource!=null&&clip!=null)audioSource.PlayOneShot(clip);}
        private void Restart()
        {
            if(mode!=Mode.Classic){StartChallenge(mode,true);return;}
            if(stats.active && game!=null)stats.Finish(game.Score,true);
            stats.Start();checkpoint=0;
            game = new Game(unchecked((uint)System.Environment.TickCount));
            source = hover = flash = moveTarget = -1; over = game.IsOver;
            moveTime=-10;trayTime=Time.unscaledTime;moving=completed=destinationBefore=null;
            hasSession=true; Persist(); Navigate(Page.Play);
        }
        private static uint DailySeed(string day)
        {
            uint hash=2166136261u;
            foreach(char ch in day)hash=unchecked((hash^ch)*16777619u);
            return hash==0?1u:hash;
        }
        private void SaveChallenge(bool immediate=true)
        {
            if(mode==Mode.Daily)
            {
                PlayerPrefs.SetString("innest.daily.date",dailyDate);
                PlayerPrefs.SetString("innest.daily.save",game.Save());
                PlayerPrefs.SetString("innest.daily.best",dailyBest.ToString());
                PlayerPrefs.SetInt("innest.daily.done",over?1:0);
                PlayerPrefs.SetInt("innest.daily.wins",dailyWins);
            }
            else if(mode==Mode.Sprint)
            {
                PlayerPrefs.SetString("innest.sprint.best",sprintBest.ToString());
                PlayerPrefs.SetInt("innest.sprint.wins",sprintWins);
                sprintSession=!over;
                PlayerPrefs.SetInt("innest.sprint.active",sprintSession?1:0);
                PlayerPrefs.SetInt("innest.sprint.moves",sprintMoves);
                PlayerPrefs.SetString("innest.sprint.save",game.Save());
            }
            if(immediate)FlushSave();else QueueSave();
        }
        private void StartChallenge(Mode next,bool restart=false)
        {
            if(mode==Mode.Classic){Persist();classicGame=game;classicOver=over;classicSession=hasSession;}
            mode=next;
            if(next==Mode.Daily)
            {
                dailyDate=Today;dailyBest=0;
                bool same=PlayerPrefs.GetString("innest.daily.date","")==dailyDate;
                if(same)long.TryParse(PlayerPrefs.GetString("innest.daily.best","0"),out dailyBest);
                if(!same||restart||!Game.TryLoad(PlayerPrefs.GetString("innest.daily.save",""),out game))
                    game=new Game(DailySeed(dailyDate));
                over=game.IsOver;
            }
            else
            {
                sprintMoves=PlayerPrefs.GetInt("innest.sprint.moves",0);
                if(restart||!sprintSession||sprintMoves<0||sprintMoves>=SprintLimit||
                    !Game.TryLoad(PlayerPrefs.GetString("innest.sprint.save",""),out game)||game.IsOver)
                {game=new Game(unchecked((uint)System.Environment.TickCount));sprintMoves=0;}
                over=false;
            }
            hasSession=!over;source=hover=flash=moveTarget=-1;moveTime=-10;
            moving=completed=destinationBefore=null;trayTime=Time.unscaledTime;
            SaveChallenge();Navigate(over?Page.End:Page.Play);
        }
        private void ExitToHome()
        {
            Persist();
            if(mode!=Mode.Classic)
            {
                game=classicGame;over=classicOver;hasSession=classicSession;classicGame=null;mode=Mode.Classic;
                moveTarget=flash=-1;moveTime=-10;
            }
            Navigate(Page.Home);
        }
        private int Clears=>stats.totalClears+(stats.active?stats.current.clears:0);
        private bool ThemeUnlocked(int index)=>index==0||index==1&&Clears>=10||index==2&&best>=1200;
        private void ApplyTheme()
        {
            if(backgroundImage!=null)backgroundImage.color=theme==1?new Color(1,.79f,.72f):theme==2?new Color(.77f,.81f,1):Color.white;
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
            Persist();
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
            if(finished&&lessonReturn==Page.Home&&!hasSession){Restart();return;}
            Navigate(lessonReturn);
        }
        private string LessonHint()
        {
            switch(lesson)
            {
                case 0:return T("Drag the blue ring to the highlighted cell","Перетащи синее кольцо в выделенную клетку");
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
        private static Texture2D MakeBrandMark()
        {
            const int n=256;
            var t=new Texture2D(n,n,TextureFormat.RGBA32,false);
            t.wrapMode=TextureWrapMode.Clamp;t.filterMode=FilterMode.Bilinear;
            var pixels=new Color[n*n];
            float[] radii={.82f,.57f,.32f};
            for(int y=0;y<n;y++)for(int x=0;x<n;x++)
            {
                float u=(x+.5f)/n*2-1,v=(y+.5f)/n*2-1;
                float d=Mathf.Max(Mathf.Abs(u),Mathf.Abs(v));
                Color col=Color.clear;
                for(int j=0;j<3;j++)
                {
                    float edge=Mathf.Min(radii[j]-d,d-(radii[j]-.15f));
                    float alpha=Mathf.Clamp01(edge*n/2);
                    if(alpha>0){col=Colors[3-j];col.a=alpha;}
                }
                float core=Mathf.Clamp01((.12f-d)*n/2);
                if(core>0){col=Colors[0];col.a=core;}
                pixels[y*n+x]=col;
            }
            t.SetPixels(pixels);t.Apply(false,true);return t;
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
                
                
                Color wash=Color.Lerp(new Color32(109,131,231,255),new Color32(70,151,226,255),v);
                float aqua=LightPatch(u,v,.10f,.92f,.40f,.38f);
                float cyan=LightPatch(u,v,.78f,.36f,.42f,.38f);
                float violet=LightPatch(u,v,.94f,.99f,.45f,.40f);
                float rose=LightPatch(u,v,-.09f,.23f,.30f,.24f);
                float lilac=LightPatch(u,v,.28f,.08f,.42f,.21f);
                wash=Color.Lerp(wash,new Color32(29,205,216,255),aqua*.92f);
                wash=Color.Lerp(wash,new Color32(38,208,225,255),cyan*.90f);
                wash=Color.Lerp(wash,new Color32(182,140,246,255),violet*.95f);
                wash=Color.Lerp(wash,new Color32(255,157,200,255),rose*.85f);
                wash=Color.Lerp(wash,new Color32(184,155,250,255),lilac*.76f);
                float white=LightPatch(u,v,.47f,.62f,.35f,.26f);
                wash=Color.Lerp(wash,new Color32(196,248,255,255),white*.18f);
                // Soft curved light ribbons at the edges, behind all controls.
                float ribbon=Mathf.Exp(-Mathf.Pow((u+.20f-.27f*Mathf.Sin(v*5.2f))/.06f,2));
                wash=Color.Lerp(wash,new Color32(255,215,230,255),ribbon*.27f);
                // These motifs are part of the same background texture sampled by the glass.
                // Consequently their outlines bend at the HUD edge instead of floating above it.
                float gx=(u-.025f)*.54f,gy=v-.92f;
                float diamond=Mathf.Abs(Mathf.Abs(gx)+Mathf.Abs(gy)-.125f);
                float circle=Mathf.Abs(Mathf.Sqrt((u*.54f-.02f)*(u*.54f-.02f)+(v-.19f)*(v-.19f))-.105f);
                float gx2=(u-.97f)*.54f,gy2=v-.42f;
                float diamond2=Mathf.Abs(Mathf.Abs(gx2)+Mathf.Abs(gy2)-.075f);
                float motif=Mathf.Max(Mathf.Exp(-diamond*diamond/0.000018f),Mathf.Max(Mathf.Exp(-circle*circle/0.000018f),Mathf.Exp(-diamond2*diamond2/0.000012f)));
                wash=Color.Lerp(wash,new Color32(209,247,255,255),motif*.35f);
                pixels[y*w+x]=wash;
            }
            t.SetPixels(pixels);t.Apply(false,true);return t;
        }
        private static float LightPatch(float u,float v,float x,float y,float sx,float sy)
        {
            float dx=(u-x)/sx,dy=(v-y)/sy;return Mathf.Exp(-(dx*dx+dy*dy));
        }
        private static Texture2D MakeTrayPlate()
        {
            const int w=384,h=96;
            var t=new Texture2D(w,h,TextureFormat.RGBA32,false);
            t.wrapMode=TextureWrapMode.Clamp;t.filterMode=FilterMode.Bilinear;
            var pixels=new Color32[w*h];
            for(int y=0;y<h;y++)for(int x=0;x<w;x++)
            {
                float u=(x+.5f-w*.5f)/(w*.5f),v=(y+.5f-h*.5f)/(h*.5f);
                float d=Mathf.Sqrt(u*u+v*v);
                float rim=Mathf.Exp(-Mathf.Pow((d-.85f)/.035f,2));
                float glow=Mathf.Exp(-Mathf.Pow(d/.72f,2));
                Color col=Color.Lerp(new Color(.37f,.94f,1),new Color(.83f,.77f,1),Mathf.Clamp01(.5f-u*.5f));
                col=Color.Lerp(col,Color.white,rim*.80f);
                col.a=Mathf.Clamp01(glow*.36f+rim*.43f)*Mathf.Clamp01((1-d)*12);
                pixels[y*w+x]=col;
            }
            t.SetPixels32(pixels);t.Apply(false,true);return t;
        }
        private static Texture2D MakeSparkle()
        {
            const int n=64;
            var t=new Texture2D(n,n,TextureFormat.RGBA32,false);
            t.wrapMode=TextureWrapMode.Clamp;t.filterMode=FilterMode.Bilinear;
            var pixels=new Color32[n*n];
            for(int y=0;y<n;y++)for(int x=0;x<n;x++)
            {
                float u=Mathf.Abs((x+.5f-n*.5f)/(n*.5f)),v=Mathf.Abs((y+.5f-n*.5f)/(n*.5f));
                float d=1-Mathf.Sqrt(u)-Mathf.Sqrt(v);
                Color col=Color.Lerp(new Color(1,.70f,.12f),new Color(1,.99f,.75f),y/(float)n);
                col.a=Mathf.Clamp01(d*35);pixels[y*n+x]=col;
            }
            t.SetPixels32(pixels);t.Apply(false,true);return t;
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
        private static float Distance(Shape s,float x,float y)
        {
            if(s==Shape.Circle) return Mathf.Sqrt(x*x+y*y);
            if(s==Shape.Diamond)return Mathf.Abs(x)+Mathf.Abs(y);
            if(s==Shape.Cross)
            {
                float a=Mathf.Abs(x),b=Mathf.Abs(y);
                return Mathf.Max(Mathf.Max(a,b),Mathf.Min(a,b)/.50f);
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
            const int n=256;
            var t=new Texture2D(n,n,TextureFormat.RGBA32,false);
            t.wrapMode=TextureWrapMode.Clamp;t.filterMode=FilterMode.Bilinear;
            var pixels=new Color32[n*n];
            float radius=.25f+size*.24f;
            float half=shape==Shape.Circle||shape==Shape.Square?.090f:shape==Shape.Diamond?.067f:.051f;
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
                field[y*n+x]=size==0?-sd+rounding:half-Mathf.Abs(sd);
            }
            Color baseColor=Colors[size];
            for(int y=0;y<n;y++)for(int x=0;x<n;x++)
            {
                int i=y*n+x;float d=field[i];float alpha=Mathf.Clamp01(.5f+d*n*.5f);
                if(alpha<=0)continue;
                float dx=field[y*n+Mathf.Min(n-1,x+1)]-field[y*n+Mathf.Max(0,x-1)];
                float dy=field[Mathf.Min(n-1,y+1)*n+x]-field[Mathf.Max(0,y-1)*n+x];
                var normal=new Vector2(-dx,-dy).normalized;
                float light=Vector2.Dot(normal,new Vector2(-.55f,.83f));
                float edge=Mathf.Exp(-Mathf.Max(0,d)/.025f);
                float bevel=Mathf.Clamp01(d/Mathf.Max(.035f,half*.8f));
                float gloss=Mathf.Exp(-Mathf.Pow((d-.014f)/.009f,2))*Mathf.Clamp01(.35f+.65f*light);
                Color col=baseColor*(.79f+.23f*bevel+.13f*y/n);
                col=Color.Lerp(col,new Color(.12f,.20f,.38f),edge*Mathf.Max(0,-light)*.25f);
                col=Color.Lerp(col,Color.white,Mathf.Clamp01(gloss*.52f+edge*Mathf.Max(0,light)*.28f));
                col.a=alpha;pixels[i]=col;
            }
            t.SetPixels32(pixels);t.Apply(false,true);return t;
        }
        private static Rect BoardRect(int i)=>new Rect(20+i%4*81,174+i/4*81,77,77);
        private Rect TrayRect(int i)
        {
            var safe=Screen.safeArea;
            float scale=Mathf.Max(.001f,Mathf.Min(safe.width/360f,safe.height/660f));
            return new Rect(20+i*81,530+Mathf.Max(0,safe.height/scale-660)*.30f,77,85);
        }
        private int Hit(Vector2 p,bool tray)
        {
            for(int i=0;i<(tray?Game.TraySize:Game.BoardSize);i++)
                if((tray?TrayRect(i):BoardRect(i)).Contains(p)) return i;
            return -1;
        }
        private Piece Held()=>source<0?null:(fromTray?game.Tray(source):game.Board(source));
        private bool Legal(int i)
        {
            var p=Held();
            return p!=null && i>=0 && i<Game.BoardSize && (!InLesson||i==LessonTarget(lesson)) && (fromTray||i!=source) &&
                (game.Board(i)==null||Piece.CanJoin(p,game.Board(i)));
        }
        private void Drop(int i)
        {
            if(!Legal(i))return;
            long old=game.Score;
            long visibleScore=DisplayedScore();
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
                if(gain>0){scoreFrom=visibleScore;scoreTo=game.Score;scoreTime=moveTime;}
                if(refill)trayTime=Time.unscaledTime;
                Play(completed!=null?clearClip:before!=null?mergeClips[(int)result.Shape]:placeClip);
                if(completed!=null)
                {
                    flash=i;flashTime=moveTime;
                    if(!InLesson&&mode==Mode.Classic){learned=true;PlayerPrefs.SetInt("innest.learned",1);}
                    #if UNITY_ANDROID || UNITY_IOS
                    if(vibration)ShortHaptic();
                    #endif
                }
                if(!InLesson)
                {
                    if(mode==Mode.Classic){stats.Move(game.Score,game.Combo,completed!=null);if(over)stats.Finish(game.Score,false);best=System.Math.Max(best,game.Score);}
                    else if(mode==Mode.Daily)
                    {
                        dailyBest=System.Math.Max(dailyBest,game.Score);
                        if(over && game.Score>=500 && PlayerPrefs.GetString("innest.daily.win.date","")!=dailyDate)
                        {dailyWins++;PlayerPrefs.SetString("innest.daily.win.date",dailyDate);}
                    }
                    else
                    {
                        if(fromTray)sprintMoves++;
                        over=over||sprintMoves>=SprintLimit;hasSession=!over;
                        sprintBest=System.Math.Max(sprintBest,game.Score);
                        if(over&&game.Score>=500)sprintWins++;
                    }
                    Persist(over);
                }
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
        private void BuildCanvas()
        {
            var obj=new GameObject("INNEST Canvas",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler),typeof(GraphicRaycaster));
            obj.transform.SetParent(transform,false);
            canvas=obj.GetComponent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceOverlay;canvas.sortingOrder=100;
            var scaler=obj.GetComponent<CanvasScaler>();scaler.uiScaleMode=CanvasScaler.ScaleMode.ConstantPixelSize;
            uiFont=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            roundedTexture=MakePanel();
            roundedSprite=Sprite.Create(roundedTexture,new Rect(0,0,64,64),new Vector2(.5f,.5f),100,0,SpriteMeshType.FullRect,new Vector4(12,12,12,12));
            var bg=new GameObject("Lagoon background",typeof(RectTransform),typeof(RawImage));
            bg.transform.SetParent(obj.transform,false);
            var br=(RectTransform)bg.transform;br.anchorMin=Vector2.zero;br.anchorMax=Vector2.one;br.offsetMin=br.offsetMax=Vector2.zero;
            var bi=bg.GetComponent<RawImage>();bi.texture=backdrop;bi.raycastTarget=false;backgroundImage=bi;
            var pageObject=new GameObject("Safe area content",typeof(RectTransform),typeof(CanvasGroup));
            root=(RectTransform)pageObject.transform;root.SetParent(obj.transform,false);
            root.anchorMin=root.anchorMax=new Vector2(0,1);root.pivot=new Vector2(0,1);root.sizeDelta=new Vector2(360,660);
            pageGroup=pageObject.GetComponent<CanvasGroup>();
            var dragObject=new GameObject("INNEST Drag Overlay",typeof(RectTransform),typeof(Canvas));
            dragRoot=(RectTransform)dragObject.transform;dragRoot.SetParent(obj.transform,false);
            dragRoot.anchorMin=dragRoot.anchorMax=new Vector2(0,1);dragRoot.pivot=new Vector2(.5f,.5f);
            dragRoot.sizeDelta=new Vector2(77,77);
            dragCanvas=dragObject.GetComponent<Canvas>();dragCanvas.overrideSorting=true;dragCanvas.sortingOrder=101;
            for(int i=0;i<dragImages.Length;i++)
            {
                var layer=new GameObject("Drag layer "+i,typeof(RectTransform),typeof(RawImage));
                layer.transform.SetParent(dragRoot,false);
                dragImages[i]=layer.GetComponent<RawImage>();dragImages[i].raycastTarget=false;
                layer.SetActive(false);
            }
            dragObject.SetActive(false);
            heading=TextStyle(22,Ink,true);wordmark=TextStyle(40,Ink,true);metric=TextStyle(26,Accent,true);
            scoreStyle=TextStyle(44,Ink,true);smallCaps=TextStyle(11,Muted,true);
            comboStyle=TextStyle(14,new Color32(255,215,100,255),true);caption=TextStyle(13,Muted);menuTitle=TextStyle(30,Ink,true);
            if(EventSystem.current==null && FindAnyObjectByType<EventSystem>()==null)
            {
                var es=new GameObject("INNEST EventSystem",typeof(EventSystem));es.transform.SetParent(transform,false);
#if ENABLE_INPUT_SYSTEM
                var input=es.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();input.AssignDefaultActions();
#else
                es.AddComponent<StandaloneInputModule>();
#endif
            }
        }
        private bool ReadPointer(out Vector2 screen,out bool down,out bool held,out bool up,out bool touch)
        {
            screen=Vector2.zero;down=held=up=touch=false;
#if ENABLE_INPUT_SYSTEM
            var ts=UnityEngine.InputSystem.Touchscreen.current;
            if(ts!=null && (activeFinger>=0 || ts.primaryTouch.press.isPressed || ts.primaryTouch.press.wasReleasedThisFrame))
            {
                var p=ts.primaryTouch;screen=p.position.ReadValue();down=p.press.wasPressedThisFrame;held=p.press.isPressed;up=p.press.wasReleasedThisFrame&&p.phase.ReadValue()!=UnityEngine.InputSystem.TouchPhase.Canceled;touch=true;return true;
            }
            var m=UnityEngine.InputSystem.Mouse.current;
            if(m==null)return false;
            screen=m.position.ReadValue();down=m.leftButton.wasPressedThisFrame;held=m.leftButton.isPressed;up=m.leftButton.wasReleasedThisFrame;return true;
#else
            if(Input.touchCount>0)
            {
                var p=Input.GetTouch(0);screen=p.position;down=p.phase==TouchPhase.Began;up=p.phase==TouchPhase.Ended;held=!up&&p.phase!=TouchPhase.Canceled;touch=true;return true;
            }
            screen=Input.mousePosition;down=Input.GetMouseButtonDown(0);held=Input.GetMouseButton(0);up=Input.GetMouseButtonUp(0);return true;
#endif
        }
        private Vector2 Logical(Vector2 screen)
        {
            var safe=Screen.safeArea;float scale=Mathf.Max(.001f,Mathf.Min(safe.width/360f,safe.height/660f));
            return new Vector2((screen.x-safe.x-(safe.width-360*scale)/2)/scale,
                (safe.yMax-screen.y)/scale-Mathf.Max(0,safe.height/scale-660)*.20f);
        }
        private void HandleCanvasInput()
        {
            if(page!=Page.Play||game==null||over||(InLesson&&moveTarget>=0))return;
            if(!ReadPointer(out var screen,out bool down,out bool held,out bool up,out bool touch))
            {if(source>=0){BeginReturn();source=hover=activeFinger=-1;redraw=true;}return;}
            var pos=Logical(screen);
            if(down && source<0)
            {
                int t=Hit(pos,true),b=Hit(pos,false);
                if(t>=0&&LessonSource(true,t)&&game.Tray(t)!=null){source=t;fromTray=true;}
                else if(b>=0&&LessonSource(false,b)&&game.Board(b)!=null){source=b;fromTray=false;}
                else return;
                // Finish only an animation that conflicts with the newly grabbed piece.
                if(!fromTray && source==moveTarget && completed==null)moveTime=-10;
                if(ReturningAt(fromTray,source))returning=null;
                activeFinger=touch?0:-1;touchOffset=touch?new Vector2(0,-38):Vector2.zero;grabTime=Time.unscaledTime;Play(pickClip);
            }
            if(source<0)return;
            int previousHover=hover;
            pointer=pos+touchOffset;hover=Hit(pointer,false);
            if(previousHover!=hover||dragVisual!=Held()||up||!held)redraw=true;
            if(up){if(Legal(hover))Drop(hover);else BeginReturn();source=hover=activeFinger=-1;}
            else if(!held){BeginReturn();source=hover=activeFinger=-1;}
        }
        private void UpdateDragOverlay()
        {
            var p=page==Page.Play?Held():null;
            if(p==null)
            {
                if(dragRoot.gameObject.activeSelf)dragRoot.gameObject.SetActive(false);
                dragVisual=null;return;
            }
            if(!dragRoot.gameObject.activeSelf)dragRoot.gameObject.SetActive(true);
            // Sample the latest pointer for rendering only; release/validation stays in Update.
            Vector2 visual=pointer;
            if(ReadPointer(out var screen,out bool down,out bool held,out bool up,out bool touch)&&held)
                visual=Logical(screen)+touchOffset;
            dragRoot.anchoredPosition=root.anchoredPosition+new Vector2(visual.x,-VisualY(visual.y))*canvasScale;
            float lift=1+.09f*Bounce((Time.unscaledTime-grabTime)/.16f);
            dragRoot.localScale=Vector3.one*(canvasScale*lift);
            if(dragVisual==p)return;
            dragVisual=p;
            float side=77*.98f,outer=.25f+p.Outer*.24f;
            float offset=p.Shape==Shape.Triangle?outer*.25f:p.Shape==Shape.Star?outer*(1-Mathf.Cos(Mathf.PI/5))*.5f:0;
            Vector2 center=new Vector2(0,-offset*side/2);
            int k=0;
            SetDragLayer(k++,glow,center,side*1.12f,new Color(Colors[p.Outer].r,Colors[p.Outer].g,Colors[p.Outer].b,.22f));
            for(int n=p.Outer;n>=p.Inner;n--)SetDragLayer(k++,sprites[(int)p.Shape,n],center+Vector2.down*2,side,new Color(.12f,.18f,.40f,.25f));
            for(int n=p.Outer;n>=p.Inner;n--)SetDragLayer(k++,sprites[(int)p.Shape,n],center,side,Color.white);
            for(;k<dragImages.Length;k++)dragImages[k].gameObject.SetActive(false);
        }
        private void SetDragLayer(int i,Texture texture,Vector2 center,float size,Color color)
        {
            var g=dragImages[i];var r=g.rectTransform;
            r.anchorMin=r.anchorMax=r.pivot=new Vector2(.5f,.5f);
            r.anchoredPosition=center;r.sizeDelta=new Vector2(size,size);
            g.texture=texture;g.color=color;g.gameObject.SetActive(true);
        }
        private TGraphic Pool<TGraphic>(List<TGraphic> list,ref int cursor) where TGraphic:Graphic
        {
            TGraphic g;
            if(cursor==list.Count)
            {
                var o=new GameObject(typeof(TGraphic).Name,typeof(RectTransform));o.transform.SetParent(root,false);
                g=o.AddComponent<TGraphic>();g.raycastTarget=false;list.Add(g);
            }
            else g=list[cursor];
            cursor++;
            if(!g.gameObject.activeSelf)g.gameObject.SetActive(true);
            if(g.transform.GetSiblingIndex()!=drawOrder)g.transform.SetSiblingIndex(drawOrder);
            drawOrder++;return g;
        }
        private float VisualY(float y)
        {
            // Menus use the extra vertical room without shrinking their controls.
            // Gameplay coordinates, including the tray, remain shared with hit testing.
            return y+extraHeight*(page==Page.Play?.20f:.5f);
        }
        private void Place(RectTransform t,Rect r)
        {
            t.anchorMin=t.anchorMax=new Vector2(0,1);t.pivot=new Vector2(0,1);
            var pos=new Vector2(r.x,-VisualY(r.y));var size=new Vector2(r.width,r.height);
            if(t.anchoredPosition!=pos)t.anchoredPosition=pos;if(t.sizeDelta!=size)t.sizeDelta=size;
        }
        private void Fill(Rect r,Color color,Texture texture)
        {
            var g=Pool(images,ref imageCursor);if(g.rectTransform.localRotation!=Quaternion.identity)g.rectTransform.localRotation=Quaternion.identity;Place(g.rectTransform,r);if(g.texture!=texture)g.texture=texture;if(g.color!=color)g.color=color;
        }
        private void Glass(Rect r,GlassKind kind)
        {
            float radius=14,blur=4,tint=.24f,refraction=8;
            Color color=new Color(.13f,.37f,.66f);
            switch(kind)
            {
                case GlassKind.Card: radius=19;blur=4.5f;tint=.40f;refraction=11;break;
                case GlassKind.Board: radius=17;blur=5;tint=.24f;refraction=10;color=new Color(.76f,.91f,1);break;
                case GlassKind.Tile: radius=12;blur=4;tint=.54f;refraction=6;color=new Color(.79f,.89f,1);break;
                case GlassKind.Primary: radius=13;blur=3;tint=.68f;refraction=7;color=new Color(.38f,.94f,.87f);break;
                case GlassKind.Button: radius=12;blur=3;tint=.43f;refraction=7;break;
                case GlassKind.Combo: radius=18;blur=3;tint=.80f;refraction=7;color=new Color(1,.32f,.22f);break;
                case GlassKind.Legal: radius=12;blur=3;tint=.70f;refraction=7;color=new Color(.44f,1,.76f);break;
            }
            if(liquidGlassShader==null||!liquidGlassShader.isSupported)
            {Rounded(r,color);return;}
            int index=glassCursor;
            var g=Pool(glassImages,ref glassCursor);
            Place(g.rectTransform,r);
            if(g.texture!=backdrop)g.texture=backdrop;
            if(index==glassMaterials.Count)
            {
                var created=new Material(liquidGlassShader){name="INNEST Glass "+index,hideFlags=HideFlags.DontSave};
                glassMaterials.Add(created);
            }
            var m=glassMaterials[index];
            if(g.material!=m)g.material=m;
            if(g.color!=Color.white)g.color=Color.white;
            // Canvas is pixel-sized and the background covers the entire viewport.
            // Convert this element's exact rectangle to background UV, including safe area.
            float sw=Mathf.Max(1,Screen.width),sh=Mathf.Max(1,Screen.height);
            float x=root.anchoredPosition.x+r.x*canvasScale;
            float y=sh+root.anchoredPosition.y-(VisualY(r.y)+r.height)*canvasScale;
            m.SetVector("_BackgroundRect",new Vector4(x/sw,y/sh,r.width*canvasScale/sw,r.height*canvasScale/sh));
            m.SetVector("_PanelSize",new Vector4(r.width,r.height,canvasScale,0));
            m.SetVector("_Optics",new Vector4(radius,blur,tint,refraction));
            m.SetColor("_GlassTint",color);
            m.SetColor("_ThemeTint",backgroundImage!=null?backgroundImage.color:Color.white);
        }
        private void Label(Rect r,string value,TypeStyle style,float alpha=1)
        {
            var g=Pool(texts,ref textCursor);
            var tr=g.rectTransform;tr.anchorMin=tr.anchorMax=new Vector2(0,1);tr.pivot=new Vector2(0,1);
            var pos=new Vector2(r.x,-VisualY(r.y));if(tr.anchoredPosition!=pos)tr.anchoredPosition=pos;
            if(g.font!=uiFont)g.font=uiFont;if(g.text!=value)g.text=value;
            // Rasterize glyphs at actual display resolution, not at the 360px design resolution.
            float density=Mathf.Max(1,canvasScale);
            int physicalSize=Mathf.CeilToInt(style.size*density);
            var textScale=new Vector3(1/density,1/density,1);
            if(g.rectTransform.localScale!=textScale)g.rectTransform.localScale=textScale;
            var textSize=new Vector2(r.width*density,r.height*density);
            if(g.rectTransform.sizeDelta!=textSize)g.rectTransform.sizeDelta=textSize;
            if(g.fontSize!=physicalSize)g.fontSize=physicalSize;
            var fontStyle=style.bold?FontStyle.Bold:FontStyle.Normal;if(g.fontStyle!=fontStyle)g.fontStyle=fontStyle;
            if(g.alignment!=TextAnchor.MiddleCenter)g.alignment=TextAnchor.MiddleCenter;
            if(!g.resizeTextForBestFit)g.resizeTextForBestFit=true;
            int minSize=Mathf.CeilToInt(8*density);
            if(g.resizeTextMinSize!=minSize)g.resizeTextMinSize=minSize;if(g.resizeTextMaxSize!=physicalSize)g.resizeTextMaxSize=physicalSize;
            var color=style.color;color.a*=alpha;if(g.color!=color)g.color=color;
        }
        private void DrawPiece(Piece p,Rect r,float alpha=1)
        {
            if(p==null)return;
            float side=Mathf.Min(r.width,r.height)*0.98f;
            // Center the visible outer silhouette, not the transparent texture.
            // Offset the entire stack together so all nested layers retain their common origin.
            float outer=.25f+p.Outer*.24f;
            float offset=p.Shape==Shape.Triangle?outer*.25f:
                p.Shape==Shape.Star?outer*(1f-Mathf.Cos(Mathf.PI/5f))*.5f:0f;
            var rect=new Rect(r.center.x-side/2,r.center.y-side/2+offset*side/2f,side,side);
            Color tint=Colors[p.Outer];tint.a=.22f*alpha;
            Fill(Around(rect.center,side*1.12f),tint,glow);
            for(int n=p.Outer;n>=p.Inner;n--)
            {
                var shadow=rect;shadow.y+=2f;
                Fill(shadow,new Color(.12f,.18f,.40f,.25f*alpha),sprites[(int)p.Shape,n]);
            }
            for(int n=p.Outer;n>=p.Inner;n--)
                Fill(rect,new Color(1,1,1,alpha),sprites[(int)p.Shape,n]);
        }
        private static float Ease(float t){t=Mathf.Clamp01(t);return 1-Mathf.Pow(1-t,3);}
        private static float Bounce(float t)
        {
            t=Mathf.Clamp01(t);float v=t-1;return 1+2.25f*v*v*v+1.25f*v*v;
        }
        private bool ReturningNow()=>returning!=null && Time.unscaledTime-returnTime<ReturnDuration;
        private void BeginReturn()
        {
            returning=Held();returnSlot=source;returnTray=fromTray;returnStart=pointer;returnTime=Time.unscaledTime;
            if(returning!=null)Play(returnClip);
        }
        private bool ReturningAt(bool tray,int slot)=>ReturningNow()&&returnTray==tray&&returnSlot==slot;
        private void DrawReturn()
        {
            if(!ReturningNow()){returning=null;return;}
            float t=Mathf.Clamp01((Time.unscaledTime-returnTime)/ReturnDuration);
            var target=(returnTray?TrayRect(returnSlot):BoardRect(returnSlot)).center;
            DrawPiece(returning,Around(Vector2.Lerp(returnStart,target,Ease(t)),77*(1+.08f*(1-t))));
        }
        private void ResetFeel()
        {
            returning=null;returnSlot=-1;grabTime=returnTime=scoreTime=-10;
            scoreFrom=scoreTo=game==null?0:game.Score;
        }
        private long DisplayedScore()
        {
            if(game==null)return 0;
            if(scoreTo!=game.Score||Time.unscaledTime-scoreTime>=.48f)return game.Score;
            double t=Ease((Time.unscaledTime-scoreTime)/.48f);
            return scoreFrom+(long)((scoreTo-scoreFrom)*t);
        }
        private static Rect Around(Vector2 center,float size)
        {return new Rect(center.x-size/2,center.y-size/2,size,size);}
        private void DrawMotion(Rect r)
        {
            float age=Time.unscaledTime-moveTime;
            if(age<MoveDuration)
            {
                float t=Mathf.Clamp01(age/MoveDuration),travel=Ease(t);
                DrawPiece(destinationBefore,r);
                DrawPiece(moving,Around(Vector2.Lerp(moveStart,r.center,travel),77*(1+.08f*(1-t))));
                return;
            }
            float elapsed=age-MoveDuration;
            if(completed==null)
            {
                if(elapsed<.20f && moving!=null)
                {
                    float t=elapsed/.20f;
                    DrawPiece(game.Board(moveTarget),Around(r.center,77*(1+.09f*Mathf.Sin(t*Mathf.PI)*(1-t))));
                }
                return;
            }
            if(age>=ClearDuration)return;
            float burst=Mathf.Clamp01(elapsed/.55f);
            if(elapsed<.18f)
            {
                float t=elapsed/.18f;
                DrawPiece(completed,Around(r.center,77*(1+.10f*Mathf.Sin(t*Mathf.PI))*(1-Ease(t))),1-t*.35f);
            }
            // Small, muted fragments and a soft halo rather than a full-screen flash.
            float p=Ease(burst);
            Color halo=Colors[completed.Outer];halo.a=.17f*(1-burst);
            Fill(Around(r.center,65+65*p),halo,glow);
            for(int j=0;j<20;j++)
            {
                float angle=j*2.399963f;
                float distance=(22+j%5*7)*p;
                Vector2 pos=r.center+new Vector2(Mathf.Cos(angle),Mathf.Sin(angle))*distance;
                Color col=Colors[j%4];col.a=(1-burst)*(1-burst)*.9f;
                Rounded(Around(pos,2+5*(1-burst)),col);
            }
            Label(new Rect(r.x-12,r.y+20-34*p,r.width+24,40),"+"+gain,heading,1-burst);
        }
        private TypeStyle TextStyle(int size,Color color,bool bold=false)=>new TypeStyle{size=size,color=color,bold=bold};
        private void Navigate(Page next)
        {
            redraw=true;
            source=hover=activeFinger=-1;ResetFeel();page=next;pageEntered=Time.unscaledTime;pageRevision++;clickedButton=-1;
        }
        private void Rounded(Rect r,Color color)
        {
            if(r.width<=0||r.height<=0)return;
            var g=Pool(panels,ref panelCursor);Place(g.rectTransform,r);
            if(g.sprite!=roundedSprite)g.sprite=roundedSprite;if(g.type!=Image.Type.Sliced)g.type=Image.Type.Sliced;
            if(g.pixelsPerUnitMultiplier!=.7f)g.pixelsPerUnitMultiplier=.7f;if(g.color!=color)g.color=color;
        }
        private bool Action(Rect r,string label,bool primary=false)
        {
            Glass(r,primary?GlassKind.Primary:GlassKind.Button);
            Label(new Rect(r.x+6,r.y+2,r.width-12,r.height-4),label,TextStyle(17,primary?new Color32(14,65,95,255):Ink,true));
            int id=buttonCursor++;
            Button button;
            if(id==uiButtons.Count)
            {
                var obj=new GameObject("Button hit target",typeof(RectTransform),typeof(Image),typeof(Button));
                obj.transform.SetParent(root,false);
                var hit=obj.GetComponent<Image>();hit.color=Color.clear;hit.raycastTarget=true;
                button=obj.GetComponent<Button>();button.targetGraphic=hit;button.transition=Selectable.Transition.None;
                button.navigation=new Navigation{mode=Navigation.Mode.None};
                int captured=id;
                button.onClick.AddListener(()=>{clickedButton=captured;clickedPage=page;clickedRevision=pageRevision;});
                uiButtons.Add(button);
            }
            else button=uiButtons[id];
            if(!button.gameObject.activeSelf)button.gameObject.SetActive(true);
            Place((RectTransform)button.transform,r);
            if(button.transform.GetSiblingIndex()!=drawOrder)button.transform.SetSiblingIndex(drawOrder);
            drawOrder++;
            if(clickedButton==id&&clickedPage==page&&clickedRevision==pageRevision){clickedButton=-1;Play(buttonClip);return true;}
            return false;
        }
        private void NewRequest()
        {
            if(hasSession){confirmReturn=page;Navigate(Page.ConfirmNew);}else Restart();
        }
        private void Settings()
        {returnPage=page;Navigate(Page.Settings);}
        private void Card(Rect r,Color color)
        {
            Glass(r,GlassKind.Card);
        }
        private void DrawGameplayDecorations()
        {
            DrawPiece(decorDiamond,Around(new Vector2(4,22),92),.15f);
            DrawPiece(decorCircle,Around(new Vector2(9,638+extraHeight*.30f),112),.17f);
            DrawPiece(decorHex,Around(new Vector2(356,620+extraHeight*.30f),84),.13f);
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
            if(page==Page.Splash)
            {
                float t=Time.unscaledTime-pageEntered;
                Label(new Rect(0,112,360,68),"innest",wordmark);
                Label(new Rect(0,180,360,28),T("MAKE ROOM FOR MORE","ОСВОБОЖДАЙ ПРОСТРАНСТВО"),caption);
                var center=new Vector2(180,326);
                Fill(Around(center,245),new Color(.47f,.80f,.69f,.12f),glow);
                // Each ring has its own rotation; the central layer breathes.
                for(int n=3;n>=0;n--)
                {
                    float scale=n==0?1+.10f*Mathf.Sin(t*5):1;
                    Fill(Around(center,142*scale),Color.white,sprites[(int)Shape.Square,n]);
                    var tr=images[imageCursor-1].rectTransform;
                    tr.pivot=new Vector2(.5f,.5f);
                    tr.anchoredPosition=new Vector2(center.x,-VisualY(center.y));
                    tr.localRotation=Quaternion.Euler(0,0,n==0?0:t*(n==3?-28:n==2?42:-60));
                }
                Rounded(new Rect(82,435,196,5),Edge);
                if(bootProgress>0)Rounded(new Rect(82,435,196*bootProgress,5),Accent);
                string status=bootReady?T("Ready","Готово"):bootStage==0?T("Preparing shapes","Подготовка фигур"):bootStage==1?T("Preparing sound","Подготовка звука"):T("Restoring progress","Восстановление прогресса");
                Label(new Rect(0,452,360,32),status+(bootReady?"":"…"),caption);
                Label(new Rect(0,486,360,25),Mathf.RoundToInt(bootProgress*100)+"%",smallCaps);
                Label(new Rect(0,616,360,28),"G3R-STUDIO",smallCaps);
                return;
            }
            DrawDecorations();
            Label(new Rect(0,25,360,50),"innest",wordmark);
            if(page==Page.Home)
            {
                float pulse=1+.025f*Mathf.Sin(Time.unscaledTime*2);
                Card(new Rect(98,89,164,164),Surface);
                Fill(Around(new Vector2(180,171),145*pulse),Color.white,brandMark);
                Label(new Rect(0,260,360,42),T("MAKE ROOM FOR MORE","ОСВОБОЖДАЙ ПРОСТРАНСТВО"),caption);
                Card(new Rect(40,305,280,103),Surface);
                Label(new Rect(0,310,360,30),T("PERSONAL BEST","ЛИЧНЫЙ РЕКОРД"),smallCaps);
                Label(new Rect(0,340,360,62),Number(best),scoreStyle);
                if(Action(new Rect(40,418,280,48),hasSession?T("Continue","Продолжить"):T("Play","Играть"),true))
                {if(!tutorialDone)BeginTutorial();else if(hasSession)Navigate(Page.Play);else Restart();}
                if(hasSession&&Action(new Rect(40,474,135,43),T("New game","Новая игра")))NewRequest();
                if(Action(new Rect(hasSession?185:40,474,hasSession?135:280,43),T("Modes","Режимы")))Navigate(Page.Modes);
                if(Action(new Rect(40,525,135,43),T("Settings","Настройки")))Settings();
                if(Action(new Rect(185,525,135,43),T("Statistics","Статистика"))){statsReturn=Page.Home;Navigate(Page.Statistics);}
                if(Action(new Rect(40,576,135,43),T("Achievements","Достижения")))Navigate(Page.Achievements);
                if(Action(new Rect(185,576,135,43),T("Themes","Темы")))Navigate(Page.Themes);
                Label(new Rect(0,632,360,20),"G3R-STUDIO  /  BETA",smallCaps);
            }
            else if(page==Page.Modes)
            {
                Label(new Rect(0,90,360,50),T("Game modes","Режимы игры"),menuTitle);
                Card(new Rect(24,156,312,166),Surface);
                Label(new Rect(32,165,296,30),T("Daily challenge","Испытание дня"),heading);
                Label(new Rect(32,199,296,32),DailyLabel,smallCaps);
                Label(new Rect(32,229,296,28),T("Same daily start · 500 pts","Общий старт дня · 500 очков"),caption);
                if(Action(new Rect(42,265,276,43),T("Play daily","Играть"),true))StartChallenge(Mode.Daily);
                Card(new Rect(24,344,312,178),Surface);
                Label(new Rect(32,354,296,30),T("Sprint","Спринт"),heading);
                Label(new Rect(32,391,296,32),T("40 pieces · 500 pts","40 фигур · 500 очков"),caption);
                Label(new Rect(32,421,296,25),T("BEST ","РЕКОРД ")+Number(sprintBest),smallCaps);
                if(Action(new Rect(42,464,276,43),sprintSession?T("Continue sprint","Продолжить спринт"):T("Start sprint","Начать спринт"),true))StartChallenge(Mode.Sprint);
                if(Action(new Rect(45,592,270,48),T("Back","Назад")))Navigate(Page.Home);
            }
            else if(page==Page.Achievements)
            {
                Label(new Rect(0,82,360,48),T("Achievements","Достижения"),menuTitle);
                string[] names={T("First nest","Первое гнездо"),T("Collector","Коллекционер"),T("Deep thinker","Стратег"),T("Master","Мастер"),T("Daily success","Успех дня"),T("Sprinter","Спринтер")};
                string[] goals={T("Clear 1 stack","Уничтожить 1 фигуру"),T("Clear 10 stacks","Уничтожить 10 фигур"),T("Score 500","Набрать 500 очков"),T("Score 1200","Набрать 1200 очков"),T("Daily: finish with 500 pts","Испытание дня: 500 очков"),T("Sprint: finish with 500 pts","Спринт: 500 очков")};
                bool[] unlocked={Clears>=1,Clears>=10,best>=500,best>=1200,dailyWins>0,sprintWins>0};
                for(int i=0;i<names.Length;i++)
                {
                    int y=140+i*71;Card(new Rect(24,y,312,64),Surface);
                    Label(new Rect(30,y+3,45,56),unlocked[i]?"✓":"—",TextStyle(23,unlocked[i]?Accent:Muted,true));
                    Label(new Rect(76,y+4,250,27),names[i],heading);
                    Label(new Rect(76,y+31,250,25),goals[i],caption);
                }
                if(Action(new Rect(45,592,270,48),T("Back","Назад")))Navigate(Page.Home);
            }
            else if(page==Page.Themes)
            {
                Label(new Rect(0,90,360,50),T("Themes","Темы"),menuTitle);
                string[] names={"Lagoon","Ember","Twilight"};
                string[] goals={T("Default","Стандартная"),T("Clear 10 stacks","Уничтожить 10 фигур"),T("Score 1200","Набрать 1200 очков")};
                Color[] swatches={new Color32(37,185,215,255),new Color32(228,144,157,255),new Color32(114,112,224,255)};
                for(int i=0;i<3;i++)
                {
                    int y=155+i*132;Card(new Rect(24,y,312,118),Surface);
                    Rounded(new Rect(36,y+14,58,86),swatches[i]);
                    Label(new Rect(102,y+7,220,32),names[i],heading);
                    Label(new Rect(102,y+39,220,25),goals[i],caption);
                    if(ThemeUnlocked(i))
                    {if(Action(new Rect(111,y+70,202,36),theme==i?T("Selected","Выбрано"):T("Select","Выбрать"),theme==i)){theme=i;ApplyTheme();PlayerPrefs.SetInt("innest.theme",theme);PlayerPrefs.Save();}}
                    else Label(new Rect(102,y+70,220,35),T("Locked","Закрыто"),smallCaps);
                }
                if(Action(new Rect(45,592,270,48),T("Back","Назад")))Navigate(Page.Home);
            }
            else if(page==Page.Settings)
            {
                Card(new Rect(24,111,312,495),Surface);
                Label(new Rect(0,128,360,55),T("Settings","Настройки"),menuTitle);
                if(Action(new Rect(45,198,270,48),T("Sound: ","Звук: ")+(sound?T("ON","ВКЛ"):T("OFF","ВЫКЛ"))))
                {sound=!sound;if(!sound)audioSource.Stop();else Play(buttonClip);PlayerPrefs.SetInt("innest.sound",sound?1:0);PlayerPrefs.Save();}
                if(Action(new Rect(45,257,270,48),T("Music: ","Музыка: ")+(music?T("ON","ВКЛ"):T("OFF","ВЫКЛ"))))
                {music=!music;ApplyMusic();PlayerPrefs.SetInt("innest.music",music?1:0);PlayerPrefs.Save();}
                if(Action(new Rect(45,316,270,48),T("Vibration: ","Вибрация: ")+(vibration?T("ON","ВКЛ"):T("OFF","ВЫКЛ"))))
                {vibration=!vibration;PlayerPrefs.SetInt("innest.vibration",vibration?1:0);PlayerPrefs.Save();}
                if(Action(new Rect(45,375,270,48),T("Language: English","Язык: Русский")))
                {russian=!russian;PlayerPrefs.SetInt("innest.ru",russian?1:0);PlayerPrefs.Save();}
                if(mode==Mode.Classic && Action(new Rect(45,434,270,48),T("Tutorial","Обучение")))BeginTutorial();
                if(Action(new Rect(45,524,270,52),T("Back","Назад"),true))Navigate(returnPage);
            }
            else if(page==Page.Pause)
            {
                Card(new Rect(24,125,312,420),Surface);
                Label(new Rect(0,150,360,60),T("Paused","Пауза"),menuTitle);
                if(Action(new Rect(45,260,270,54),T("Resume","Продолжить"),true))Navigate(Page.Play);
                if(Action(new Rect(45,324,270,54),T("Restart","Начать заново")))NewRequest();
                if(Action(new Rect(45,388,270,54),T("Settings","Настройки")))Settings();
                if(Action(new Rect(45,452,270,54),T("Main menu","Главное меню")))ExitToHome();
            }
            else if(page==Page.ConfirmNew)
            {
                Card(new Rect(24,145,312,340),Surface);
                Label(new Rect(0,180,360,55),T("Start over?","Начать заново?"),menuTitle);
                Label(new Rect(0,245,360,36),T("Current game will be replaced.","Текущая партия будет потеряна."),caption);
                if(Action(new Rect(45,325,270,54),T("New game","Новая игра"),true))Restart();
                if(Action(new Rect(45,389,270,54),T("Cancel","Отмена")))Navigate(confirmReturn);
            }
            else if(page==Page.Statistics)
            {
                Label(new Rect(0,82,360,45),T("Statistics","Статистика"),menuTitle);
                int matches=stats.completed+stats.abandoned;
                string[] labels={T("Finished / abandoned","Завершено / прервано"),T("Average score","Средний счёт"),T("Max combo","Макс. комбо"),T("Cleared stacks","Собрано конструкций"),T("Play time (min)","Время игры (мин)")};
                string[] values={stats.completed+" / "+stats.abandoned,matches==0?"—":Number(stats.totalScore/matches,0),System.Math.Max(stats.maxCombo,stats.active?stats.current.combo:0).ToString(),(stats.totalClears+(stats.active?stats.current.clears:0)).ToString(),Number((stats.totalSeconds+(stats.active?stats.current.seconds:0))/60,1)};
                Card(new Rect(24,135,312,112),Surface);
                Label(new Rect(24,143,312,25),T("PERSONAL BEST","ЛИЧНЫЙ РЕКОРД"),smallCaps);
                Label(new Rect(24,169,312,65),Number(best),scoreStyle);
                for(int i=0;i<labels.Length;i++)
                {
                    int x=24+i%2*160,y=260+i/2*105;
                    int width=i==4?312:152;
                    Card(new Rect(x,y,width,94),Surface);
                    Label(new Rect(x+3,y+10,width-6,25),labels[i],smallCaps);
                    Label(new Rect(x+3,y+38,width-6,44),values[i],metric);
                }
                if(Action(new Rect(45,610,270,40),T("Back","Назад"),true))Navigate(statsReturn);
            }
            else if(page==Page.End)
            {
                Card(new Rect(24,125,312,440),Surface);
                Label(new Rect(0,145,360,55),mode==Mode.Classic?T("Game over","Игра окончена"):T("Challenge ended","Испытание окончено"),menuTitle);
                Label(new Rect(0,225,360,30),mode==Mode.Classic?T("FINAL SCORE","ИТОГОВЫЙ СЧЁТ"):game.Score>=500?T("GOAL REACHED","ЦЕЛЬ ДОСТИГНУТА"):T("GOAL NOT REACHED","ЦЕЛЬ НЕ ДОСТИГНУТА"),smallCaps);
                Label(new Rect(0,255,360,65),Number(game.Score),scoreStyle);
                Label(new Rect(0,330,360,38),T("BEST  ","РЕКОРД  ")+Number(mode==Mode.Daily?dailyBest:mode==Mode.Sprint?sprintBest:best),caption);
                if(Action(new Rect(45,420,270,54),T("Play again","Играть снова"),true))Restart();
                if(Action(new Rect(45,484,270,54),T("Main menu","Главное меню")))ExitToHome();
            }
        }
        private void LateUpdate()
        {
            if(root==null)return;
            Rect safe=Screen.safeArea;float scale=Mathf.Min(safe.width/360f,safe.height/660f);
            if(scale<=0)return;
            float now=Time.unscaledTime;
            bool layoutChanged=safe!=lastSafe||Screen.width!=lastWidth||Screen.height!=lastHeight;
            canvasScale=scale;
            if(layoutChanged)
            {
                lastSafe=safe;lastWidth=Screen.width;lastHeight=Screen.height;
                extraHeight=Mathf.Max(0,safe.height/scale-660);
                root.anchoredPosition=new Vector2(safe.x+(safe.width-360*scale)/2,-(Screen.height-safe.yMax));
                root.localScale=new Vector3(scale,scale,1);
            }
            UpdateDragOverlay();
            bool animating=now-pageEntered<.18f||page==Page.Splash||
                (page==Page.Play&&(ReturningNow()||now-moveTime<1f||now-trayTime<.42f||now-scoreTime<.5f||InLesson));
            bool menuTick=page!=Page.Play&&now>=nextMenuFrame;
            if(menuTick)nextMenuFrame=now+1f/20f;
            bool clicked=clickedButton>=0;
            if(!redraw&&!layoutChanged&&!clicked&&!animating&&!wasAnimating&&!menuTick)return;
            redraw=clicked;wasAnimating=animating;
            imageCursor=panelCursor=textCursor=buttonCursor=glassCursor=drawOrder=0;
            float age=Mathf.Clamp01((Time.unscaledTime-pageEntered)/.16f);
            pageGroup.alpha=.84f+.16f*age;
            if(page==Page.Play && InLesson && moveTarget>=0 && Time.unscaledTime-moveTime>=.95f)
            {if(lesson==4)EndTutorial(true);else LoadLesson(lesson+1);}
            if(page==Page.Play && !InLesson && over && Time.unscaledTime-moveTime>=.85f)Navigate(Page.End);
            if(page!=Page.Play)
            {
                DrawMenu();FinishFrame();return;
            }
            DrawGameplayDecorations();
            if(Action(new Rect(296,12,44,32),InLesson?"X":"II")){if(InLesson)EndTutorial(false);else Navigate(Page.Pause);FinishFrame();return;}
            if(mode==Mode.Classic)Fill(new Rect(119,1,15,15),Color.white,sparkle);
            Label(new Rect(60,4,230,46),mode==Mode.Daily?T("Daily","Испытание дня"):mode==Mode.Sprint?T("Sprint","Спринт"):"innest",mode==Mode.Classic?TextStyle(34,Ink,true):heading);
            Card(new Rect(20,54,320,99),Surface);
            Label(new Rect(25,60,112,22),T("SCORE","СЧЁТ"),smallCaps);
            float scorePulse=1+.065f*Mathf.Sin(Mathf.PI*Mathf.Clamp01((Time.unscaledTime-scoreTime)/.48f));
            Label(new Rect(25,84,112,55),Number(DisplayedScore()),TextStyle(Mathf.RoundToInt(34*scorePulse),Ink,true));
            Rounded(new Rect(138,76,1,55),Edge);
            Rounded(new Rect(223,76,1,55),Edge);
            Label(new Rect(226,60,109,22),InLesson?T("LESSON","УРОК"):mode==Mode.Sprint?T("PIECES LEFT","ОСТАЛОСЬ"):T("BEST","РЕКОРД"),smallCaps);
            Label(new Rect(226,84,109,55),InLesson?(lesson+1)+"/5":mode==Mode.Sprint?(SprintLimit-sprintMoves).ToString():Number(mode==Mode.Daily?dailyBest:best),metric);
            if(game.Combo>0)
            {
                Fill(Around(new Vector2(181,104),104),new Color(1,.48f,.23f,.25f),glow);
                Glass(new Rect(144,83,74,40),GlassKind.Combo);
                Label(new Rect(146,85,70,16),T("COMBO","КОМБО"),TextStyle(10,Ink,true));
                Label(new Rect(146,100,70,22),"×"+game.Combo,TextStyle(19,new Color32(255,246,160,255),true));
            }
            else Label(new Rect(144,83,74,40),T("COMBO","КОМБО")+" —",TextStyle(10,Muted,true));
            Glass(new Rect(9,163,342,342),GlassKind.Board);
            for(int i=0;i<Game.BoardSize;i++)
            {
                Rect r=BoardRect(i);
                Glass(r,hover==i&&Legal(i)?GlassKind.Legal:GlassKind.Tile);
                var p=game.Board(i);
                if(p!=null && (fromTray||source!=i)&&!ReturningAt(false,i)&&(i!=moveTarget||Time.unscaledTime-moveTime>=MoveDuration+.20f)) DrawPiece(p,r);
                if(hover==i && Legal(i)&&p!=null)DrawPiece(Piece.Join(Held(),p),r,0.65f);
                if(flash==i)
                {
                    float f=1-(Time.unscaledTime-flashTime)/0.5f;
                    if(f>0)Fill(r,new Color(.47f,.80f,.69f,f*.13f),panel);
                }
            }
            if(moveTarget>=0 && (completed!=null||fromTray||source!=moveTarget) && !ReturningAt(false,moveTarget))DrawMotion(BoardRect(moveTarget));
            if(over)Label(new Rect(0,503,360,24),mode==Mode.Sprint&&sprintMoves>=SprintLimit?T("LIMIT REACHED","ЛИМИТ ИСЧЕРПАН"):T("NO MOVES LEFT","НЕТ ХОДОВ"),comboStyle);
            var trayCenter=new Vector2(180,TrayRect(0).center.y+18);
            Fill(new Rect(12,trayCenter.y-27,336,62),Color.white,trayPlate);
            for(int i=0;i<Game.TraySize;i++)
            {
                Rect r=TrayRect(i);
                float appear=Mathf.Clamp01((Time.unscaledTime-trayTime-i*0.045f)/0.24f);
                if((!fromTray||source!=i)&&!ReturningAt(true,i))DrawPiece(game.Tray(i),Around(r.center,77*(0.65f+.35f*Bounce(appear))),appear);
            }
            if(InLesson)Label(new Rect(8,620+extraHeight*.30f,344,30),LessonHint(),caption);
            LessonGuide();
            DrawReturn();
            // Drag is rendered independently above the board.
            
            FinishFrame();
        }
        private void FinishFrame()
        {
            for(int i=imageCursor;i<images.Count;i++)if(images[i].gameObject.activeSelf)images[i].gameObject.SetActive(false);
            for(int i=glassCursor;i<glassImages.Count;i++)if(glassImages[i].gameObject.activeSelf)glassImages[i].gameObject.SetActive(false);
            for(int i=panelCursor;i<panels.Count;i++)if(panels[i].gameObject.activeSelf)panels[i].gameObject.SetActive(false);
            for(int i=textCursor;i<texts.Count;i++)if(texts[i].gameObject.activeSelf)texts[i].gameObject.SetActive(false);
            for(int i=buttonCursor;i<uiButtons.Count;i++)if(uiButtons[i].gameObject.activeSelf)uiButtons[i].gameObject.SetActive(false);
            clickedButton=-1;
        }
        private void OnDestroy()
        {
            if(roundedSprite!=null)Destroy(roundedSprite);
            if(roundedTexture!=null)Destroy(roundedTexture);
            if(brandMark!=null)Destroy(brandMark);
            if(panel!=null)Destroy(panel);
            if(backdrop!=null)Destroy(backdrop);
            if(glow!=null)Destroy(glow);
            foreach(var material in glassMaterials)if(material!=null)Destroy(material);
            if(trayPlate!=null)Destroy(trayPlate);if(sparkle!=null)Destroy(sparkle);
            foreach(var t in sprites)if(t!=null)Destroy(t);
            if(audioSource!=null)audioSource.Stop();if(musicSource!=null)musicSource.Stop();
            foreach(var clip in new[]{pickClip,placeClip,clearClip,returnClip,buttonClip,musicClip})if(clip!=null)Destroy(clip);
            foreach(var clip in mergeClips)if(clip!=null)Destroy(clip);
        }
        private void OnApplicationQuit(){Persist();if(saveDue>=0)FlushSave();}
        private void OnApplicationFocus(bool focus){redraw=true;if(!focus){source=hover=activeFinger=-1;returning=null;clickedButton=-1;Persist();if(saveDue>=0)FlushSave();}}
        private void OnApplicationPause(bool paused){redraw=true;appPaused=paused;ApplyMusic();if(paused&&audioSource!=null)audioSource.Stop();if(paused){source=hover=activeFinger=-1;returning=null;clickedButton=-1;Persist();if(saveDue>=0)FlushSave();if(page==Page.Play&&!over&&!InLesson)Navigate(Page.Pause);}}
    }
}
