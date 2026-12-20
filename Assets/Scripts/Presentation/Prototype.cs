using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using System.Collections.Generic;
using NestPop.Core;

namespace NestPop.Presentation
{
    // Procedural UI, no imported sprites or scene setup required.
    public sealed partial class Prototype : MonoBehaviour
    {
        private Game game;
        private const string BakedFolder="NestPopGenerated/";
        private readonly HashSet<Texture2D> borrowedTextures=new HashSet<Texture2D>();
        private Texture2D LoadBaked(string name,System.Func<Texture2D> fallback)
        {
            var texture=Resources.Load<Texture2D>(BakedFolder+name);
            if(texture!=null){borrowedTextures.Add(texture);return texture;}
            return fallback();
        }
        private void ReleaseGenerated(Texture2D texture)
        {
            if(texture!=null&&!borrowedTextures.Contains(texture))Destroy(texture);
        }
        private static bool keepBakePixels;
#if UNITY_EDITOR
        public static void BakeStaticTextures()
        {
            const string folder="Assets/Resources/NestPopGenerated";
            System.IO.Directory.CreateDirectory(folder);
            UnityEditor.AssetDatabase.Refresh();
            keepBakePixels=true;
            try
            {
                BakeTexture(folder,"panel",MakePanel());
                BakeTexture(folder,"raised",MakePanel(1));
                BakeTexture(folder,"recessed",MakePanel(-1));
                BakeTexture(folder,"glow",MakeGlow());
                BakeTexture(folder,"gradient",MakeMenuGradient());
                BakeTexture(folder,"close",MakeCloseIcon());
                BakeTexture(folder,"grain",MakeAtmosphereGrain());
                BakeTexture(folder,"reflection",MakeButtonReflection());
                Texture2D pattern=null;
                var work=GenerateAtmospherePattern(t=>pattern=t);
                while(work.MoveNext()){}
                BakeTexture(folder,"pattern",pattern);
                for(int s=0;s<6;s++)for(int n=0;n<4;n++)
                    BakeTexture(folder,"shape_"+s+"_"+n,MakeShape((Shape)s,n));
                UnityEditor.AssetDatabase.SaveAssets();
            }
            finally{keepBakePixels=false;}
        }
        private static void BakeTexture(string folder,string name,Texture2D texture)
        {
            try
            {
                string path=folder+"/"+name+".png";
                byte[] png=texture.EncodeToPNG();
                if(png==null||png.Length==0)throw new System.InvalidOperationException("Failed to bake "+name);
                bool changed=!System.IO.File.Exists(path)||!System.Linq.Enumerable.SequenceEqual(System.IO.File.ReadAllBytes(path),png);
                if(changed)System.IO.File.WriteAllBytes(path,png);
                UnityEditor.AssetDatabase.ImportAsset(path,UnityEditor.ImportAssetOptions.ForceSynchronousImport);
                var importer=(UnityEditor.TextureImporter)UnityEditor.AssetImporter.GetAtPath(path);
                importer.textureType=UnityEditor.TextureImporterType.Default;
                importer.textureCompression=UnityEditor.TextureImporterCompression.Uncompressed;
                importer.npotScale=UnityEditor.TextureImporterNPOTScale.None;
                importer.maxTextureSize=512;
                importer.sRGBTexture=true;
                importer.alphaSource=UnityEditor.TextureImporterAlphaSource.FromInput;
                importer.alphaIsTransparency=false;
                importer.mipmapEnabled=texture.mipmapCount>1;
                importer.wrapMode=texture.wrapMode;
                importer.filterMode=texture.filterMode;
                importer.anisoLevel=texture.anisoLevel;
                importer.isReadable=false;
                if(name.StartsWith("shape_",System.StringComparison.Ordinal)||name=="pattern")
                {
                    var web=importer.GetPlatformTextureSettings("WebGL");
                    web.overridden=true;
                    web.maxTextureSize=512;
                    web.format=UnityEditor.TextureImporterFormat.ETC2_RGBA8;
                    web.textureCompression=UnityEditor.TextureImporterCompression.CompressedHQ;
                    web.compressionQuality=100;
                    importer.SetPlatformTextureSettings(web);
                }
                importer.SaveAndReimport();
            }
            finally{DestroyImmediate(texture);}
        }
#endif
        private Game classicGame;
        private bool classicOver,classicSession;
        private enum Mode { Classic, Daily, Sprint }
        private Mode mode;
        private int puzzleLevel=1;
        private bool puzzleSession;
        private int sprintLevel=1,sprintMoves;
        private float sprintSeconds,sprintSaveClock;
        private bool sprintWon;
        private int SprintGoal=>500+Mathf.Min(sprintLevel-1,18)*100;
        private int SprintLimit=>40+((sprintLevel-1)%3)*5;
        private int SprintDuration=>120-((sprintLevel-1)%4)*15;
        private string SprintClock { get {int s=Mathf.CeilToInt(Mathf.Max(0,sprintSeconds));return (s/60).ToString("00")+":"+(s%60).ToString("00");} }
        private bool sprintSession;
        private int dailyWins,sprintWins;
        private bool reducedEffects;
        private int themeResetSets;
        private string ThemeKey=>mode==Mode.Classic?"nestpop.theme.classic":mode==Mode.Daily?"nestpop.theme.puzzle":"nestpop.theme.sprint";
        private int MatchSets=>game==null?0:game.CompletedTraySets;
        private void LoadThemeProgress(bool fresh)
        {
            themeResetSets=fresh?0:Mathf.Clamp(PlayerPrefs.GetInt(ThemeKey+".resetSets",0),0,MatchSets);
            themeSeed=fresh?NewSessionSeed():unchecked((uint)PlayerPrefs.GetInt(ThemeKey+".seed",0));
            if(themeSeed==0)themeSeed=NewSessionSeed();
            SaveThemeProgress();
        }
        private void SaveThemeProgress()
        {
            PlayerPrefs.SetInt(ThemeKey+".resetSets",themeResetSets);
            PlayerPrefs.SetInt(ThemeKey+".seed",unchecked((int)themeSeed));
        }
        private MatchRecord challengeSummary=new MatchRecord();
        private readonly Queue<int> achievementQueue=new Queue<int>();
        private int achievementMask, activeAchievement=-1;
        private float achievementAt=-10;
        private bool sharing;
        private float shareNoticeAt=-10;
        private int themeTarget;
        private uint themeSeed=1;
        private float themeChangedAt=-10;
        private const float ThemeTransitionDuration=1.65f;
        private GameplayPalette themeFrom,themeCurrent;
        private RawImage backgroundImage;

        private PlayerStatistics stats;
        
        private float checkpoint;
        private float saveDue=-1;
        private bool bootReady;
#if UNITY_WEBGL && !UNITY_EDITOR
        [System.Runtime.InteropServices.DllImport("__Internal")]
        private static extern void NestPopMenuReady();
        [System.Runtime.InteropServices.DllImport("__Internal")]
        private static extern void NestPopFrameQuality(double fps,double p95,int slow);
        // Only sample frames needed by adaptive resolution, never emit telemetry.
        private readonly float[] frameSamples=new float[4096];
        private int frameCount,slowFrames;
        private double frameWindow,frameLast;
        private void UpdateWebResolution()
        {
            double now=Time.realtimeSinceStartupAsDouble;
            if(!bootReady||appPaused||!Application.isFocused||page!=Page.Play||settingsOpen||source>=0||frameLast==0||now-frameLast>1)
            {
                frameCount=slowFrames=0;
                frameWindow=frameLast=now;return;
            }
            float ms=(float)((now-frameLast)*1000);frameLast=now;
            if(frameCount<frameSamples.Length)frameSamples[frameCount++]=ms;
            if(ms>33.333f)slowFrames++;
            double elapsed=now-frameWindow;
            if(elapsed<10)return;
            System.Array.Sort(frameSamples,0,frameCount);
            float p95=frameSamples[Mathf.Clamp(Mathf.CeilToInt(frameCount*.95f)-1,0,frameCount-1)];
            NestPopFrameQuality(frameCount/elapsed,p95,slowFrames);
            frameCount=slowFrames=0;frameWindow=now;
        }
#endif
        private int activeFinger=-1;
        private Vector2 touchOffset;
        
        private Page statsReturn=Page.Home;
        private int source = -1, hover = -1, flash = -1;
        private bool over;
        private float flashTime;
        private Vector2 pointer;
        private long best;
        private const string SaveKey = "nestpop.session.v3";
        private float moveTime = -10, trayTime = -10;
        private int moveTarget = -1;
        private Piece moving, completed, destinationBefore;
        private Vector2 moveStart;
        private long gain,scoreAward;
        private bool scoreClear;
        private int achievementPage;
        private float comboCelebrateAt=-10, recordCelebrateAt=-10;
        private bool recordCelebrated;
        private int clearCombo;
        private readonly Vector2[] trailPoints=new Vector2[5];
        private readonly float[] trailTimes=new float[5];
        private int trailCount;
        private float trailSampleAt=-10;
        private float grabTime=-10,returnTime=-10,scoreTime=-10;
        private Piece returning;
        private int returnSlot=-1;
        private Vector2 returnStart;
        private long scoreFrom,scoreTo;
        private const float MoveDuration=.23f, ReturnDuration=.24f, ClearDuration=.85f, TrayEnterDuration=.52f;
        private AudioSource audioSource;
        private AudioClip pickClip, placeClip, clearClip, returnClip, buttonClip;
        private readonly AudioClip[] mergeClips=new AudioClip[6];
        private bool appPaused;
        private float lastRenderActivity;
        private const float IdleRenderDelay=2f;
        private bool sound = true, vibration = true;
        private enum Page { Home, Play, End, Statistics, Modes, Achievements, Studio, Splash, NestXO, OtherGames, OrbitPop, LayerPop }
        private Page page=Page.Home;
        private bool settingsOpen, drawingSettings;
        private bool confirmNewOpen,confirmFromSettings;
        private Texture2D popupBlur;
        private bool popupBlurReady,popupBlurPending;
        private int popupBlurGeneration;
        private int settingsFirstButton=int.MaxValue;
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
        private readonly RawImage[] dragImages=new RawImage[8];
        private Piece dragVisual;
        private float canvasScale=1;
        private RectTransform studioHintTransform;
        private RectTransform root;
        private CanvasGroup pageGroup;
        private Font uiFont, mediumFont, boldFont, blackFont, fallbackFont;
        private enum FontWeight { Regular, Medium, Bold, Black }
        private Texture2D raisedTexture,recessedTexture,buttonReflection;
        private Sprite roundedSprite,raisedSprite,recessedSprite;
        private enum Relief { Flat, Raised, Recessed }
        private readonly List<RawImage> images=new List<RawImage>();
        private readonly List<Image> panels=new List<Image>();
        private readonly List<Text> texts=new List<Text>();
        private int imageCursor,panelCursor,textCursor,buttonCursor,drawOrder;
        private readonly List<Button> uiButtons=new List<Button>();
        private int clickedButton=-1;
        private bool endInputLocked;
        private const float EndInputDelay=.65f;
        private Page clickedPage;
        private int pageRevision,clickedRevision;
        private float pageEntered=-10;
        private bool redraw=true, wasAnimating;
        private Rect lastSafe;
        private int lastWidth,lastHeight;
        private float nextMenuFrame, nextAtmosphereFrame;

        private string T(string en,string ru)=>russian?ru:en;
        private System.Globalization.CultureInfo UiCulture=>System.Globalization.CultureInfo.GetCultureInfo(russian?"ru-RU":"en-US");
        private string Number(long value)=>value.ToString("0",UiCulture);
        private string Number(double value,int digits)=>value.ToString(digits==0?"0":"0.0",UiCulture);
        private float extraHeight;
        private static bool BackPressed()
        {
            return Input.GetKeyDown(KeyCode.Escape);

        }
        private void HandleBack()
        {
            if(confirmNewOpen){CancelNewPopup();return;}
            if(settingsOpen){CloseSettings();return;}
            switch(page)
            {
                case Page.Play: if(InLesson)EndTutorial(false);else if(!over)Settings();break;
                case Page.Statistics:Navigate(statsReturn);break;
                case Page.End:if(!endInputLocked)ExitToHome();break;
                case Page.Modes:case Page.Achievements:case Page.NestXO:case Page.OtherGames:Navigate(Page.Home);break;
                case Page.OrbitPop:case Page.LayerPop:Navigate(Page.OtherGames);break;
            }
        }
        private readonly Texture2D[,] sprites = new Texture2D[6,4];
        private Texture2D panel, glow, gear, menuGradient, closeIcon;
        private Texture2D atmosphereGrain, atmospherePattern;
        private RawImage grainLayer, patternLayer, lightWarm, lightCool;
        private Texture2D soundOnIcon,soundOffIcon,vibrationOnIcon,vibrationOffIcon,trophyIcon,boltIcon,puzzleIcon,crownIcon,sparkleIcon,medalIcon,statisticsIcon;
        private TypeStyle smallCaps;
        private struct TypeStyle { public int size; public Color color; public FontWeight weight; }
        private TypeStyle heading, scoreStyle, caption, metric, menuTitle;
        private static readonly Color Ink=new Color32(255,255,255,255), Muted=new Color32(244,224,208,255), Surface=new Color32(89,60,54,255), Accent=new Color32(113,235,174,255);
        private static readonly Color ButtonColor=new Color32(112,75,64,255);
        private struct GameplayPalette
        {
            public Color background,board,cell,accent;
            public GameplayPalette(uint bg,uint b,uint c,uint a)
            {background=Rgb(bg);board=Rgb(b);cell=Rgb(c);accent=Rgb(a);}
            private static Color Rgb(uint hex)=>new Color32((byte)(hex>>16),(byte)(hex>>8),(byte)hex,255);
            public static GameplayPalette Blend(GameplayPalette a,GameplayPalette b,float t)
            {
                return new GameplayPalette{
                    background=Color.Lerp(a.background,b.background,t),
                    board=Color.Lerp(a.board,b.board,t),
                    cell=Color.Lerp(a.cell,b.cell,t),
                    accent=Color.Lerp(a.accent,b.accent,t)};
            }
        }
        // Piece colors encode layer size and never change with a theme.
        private static readonly GameplayPalette[] GameplayPalettes={
            new GameplayPalette(0x806052,0x392824,0x543D35,0xFFE0AE), // Lagoon
            new GameplayPalette(0x397B76,0x153F40,0x265554,0xB9F5D0), // Jade
            new GameplayPalette(0x73548E,0x36274D,0x4C3964,0xE4C4FF), // Orchid
            new GameplayPalette(0x986047,0x4A2C2B,0x65403A,0xFFD59B), // Sunset
            new GameplayPalette(0x3E778F,0x193C51,0x2D536A,0xB0F0FF), // Glacier
            new GameplayPalette(0x755B47,0x362B27,0x504036,0xFFE0A7), // Dune
            new GameplayPalette(0x805270,0x3D263F,0x57374F,0xFFC9E5), // Berry
            new GameplayPalette(0x4C7554,0x203D2D,0x35513B,0xD6F4A8), // Forest
            new GameplayPalette(0x535A9B,0x24294D,0x393F67,0xC6D5FF), // Twilight
            new GameplayPalette(0x8B5860,0x442C39,0x5C3C48,0xFFCFBD)  // Coral
        };
        private static readonly Color[] Colors = {
            new Color32(64,225,164,255), new Color32(255,193,52,255),
            new Color32(255,100,125,255), new Color32(101,164,255,255)
        };
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (FindAnyObjectByType<Prototype>() == null)
                new GameObject("Nest Pop Prototype").AddComponent<Prototype>();
        }
        private static void MigrateBrandPreferences()
        {
            const string oldPrefix="innest.", newPrefix="nestpop.";
            foreach(var key in new string[]{"session.v3","best","stats.v1","puzzle.save","sprint.save","puzzle.summary","sprint.summary","orbit.v1","layer.v1"})
                if(PlayerPrefs.HasKey(oldPrefix+key)&&!PlayerPrefs.HasKey(newPrefix+key)) PlayerPrefs.SetString(newPrefix+key,PlayerPrefs.GetString(oldPrefix+key));
            foreach(var key in new string[]{"ru","sound","vibration","tutorial.v1","puzzle.completed","puzzle.active","sprint.wins","sprint.level","sprint.active","fx.reduced","fx.shake","achievement.mask","sprint.moves","orbit.v1.best","layer.v1.best","theme.classic.resetSets","theme.classic.seed","theme.puzzle.resetSets","theme.puzzle.seed","theme.sprint.resetSets","theme.sprint.seed"})
                if(PlayerPrefs.HasKey(oldPrefix+key)&&!PlayerPrefs.HasKey(newPrefix+key)) PlayerPrefs.SetInt(newPrefix+key,PlayerPrefs.GetInt(oldPrefix+key));
            if(PlayerPrefs.HasKey(oldPrefix+"sprint.seconds")&&!PlayerPrefs.HasKey(newPrefix+"sprint.seconds")) PlayerPrefs.SetFloat(newPrefix+"sprint.seconds",PlayerPrefs.GetFloat(oldPrefix+"sprint.seconds"));
            PlayerPrefs.Save();
        }
        private void Awake()
        {
            MigrateBrandPreferences();
            themeSeed=NewSessionSeed();
#if !UNITY_WEBGL || UNITY_EDITOR
            Screen.orientation = ScreenOrientation.Portrait;
#endif
            ConfigureFramePacing();
            Application.onBeforeRender += RefreshDragBeforeRender;
            russian=PlayerPrefs.GetInt("nestpop.ru",Application.systemLanguage==SystemLanguage.Russian?1:0)!=0;
            panel=LoadBaked("panel",()=>MakePanel());glow=LoadBaked("glow",MakeGlow);gear=LoadIcon("settings");
            soundOnIcon=LoadIcon("volume_on");soundOffIcon=LoadIcon("volume_off");
            vibrationOnIcon=LoadIcon("notification_on");vibrationOffIcon=LoadIcon("notifications_off");
            trophyIcon=LoadIcon("cup");boltIcon=LoadIcon("stopwatch");
            puzzleIcon=LoadIcon("hint");crownIcon=LoadIcon("leaderboards");sparkleIcon=LoadIcon("star");
            medalIcon=LoadIcon("target");statisticsIcon=LoadIcon("leaderboards");
            menuGradient=LoadBaked("gradient",MakeMenuGradient);closeIcon=LoadBaked("close",MakeCloseIcon);
            atmosphereGrain=LoadBaked("grain",MakeAtmosphereGrain);
            BuildCanvas();Navigate(Page.Studio);
            StartCoroutine(InitializeGame());
        }
        private void ConfigureFramePacing()
        {
            // Mobile frame pacing follows the active display, including 90/120 Hz.
            // Avoid the desktop vSync setting overriding the requested frame rate.
            QualitySettings.vSyncCount=0;
            QualitySettings.globalTextureMipmapLimit=0;
            double refresh=Screen.currentResolution.refreshRateRatio.value;
            int display=refresh>=30?Mathf.Clamp(Mathf.RoundToInt((float)refresh),30,144):60;
            const int limit=120;
            Application.targetFrameRate=Mathf.Min(display,limit);
            UnityEngine.Rendering.OnDemandRendering.renderFrameInterval=1;
        }
        private void UpdateRenderPacing(float now,bool busy)
        {
#if !UNITY_WEBGL || UNITY_EDITOR
            // Keep simulation/input at display rate; only skip redundant GPU frames.
            if(busy)lastRenderActivity=now;
            int interval=1;
            if(bootReady&&!busy&&now-lastRenderActivity>=IdleRenderDelay)
                interval=Mathf.Max(1,Application.targetFrameRate/30);
            if(UnityEngine.Rendering.OnDemandRendering.renderFrameInterval!=interval)
                UnityEngine.Rendering.OnDemandRendering.renderFrameInterval=interval;
#endif
        }
        private void RefreshDragBeforeRender()
        {
            float now=Time.unscaledTime;
            if(now>=nextAtmosphereFrame){nextAtmosphereFrame=now+1f/30f;UpdateAtmosphere(now);}
            // Animate the hint independently of the throttled menu redraw and pixel snapping.
            if(page==Page.Home&&studioHintTransform!=null&&studioHintTransform.gameObject.activeInHierarchy)
                UpdateStudioHintMotion();
            // Only update the independent drag transform, not the board or the game state.
            if(root!=null&&dragRoot!=null&&page==Page.Play&&source>=0&&dragVisual!=null)
                UpdateDragOverlay();
        }
        private System.Collections.IEnumerator InitializeGame()
        {
            // Render the studio wordmark first; prepare its four loader sprites across frames.
            yield return null;
            for(int n=0;n<4;n++)
            {
                sprites[(int)Shape.Square,n]=LoadBaked("shape_"+(int)Shape.Square+"_"+n,()=>MakeShape(Shape.Square,n));
                yield return null;
            }
            while(Time.unscaledTime-pageEntered<.85f||appPaused)yield return null;
            Navigate(Page.Splash);
            yield return null;
            yield return StartCoroutine(BuildAtmospherePattern());
            for(int s=0;s<6;s++)for(int n=0;n<4;n++)
            {
                if(s==(int)Shape.Square)continue;
                sprites[s,n]=LoadBaked("shape_"+s+"_"+n,()=>MakeShape((Shape)s,n));
                yield return null;
            }
            yield return null;
            sound=PlayerPrefs.GetInt("nestpop.sound",1)!=0;
            vibration=PlayerPrefs.GetInt("nestpop.vibration",1)!=0;
            // Web browsers require a user gesture before initializing game audio.
#if !UNITY_WEBGL || UNITY_EDITOR
            if(sound)yield return StartCoroutine(PrepareAudio());
#endif
            yield return null;
            long.TryParse(PlayerPrefs.GetString("nestpop.best","0"),out best);
            stats=PlayerStatistics.Load();
            tutorialDone=PlayerPrefs.GetInt("nestpop.tutorial.v1",0)!=0;
            if(Game.TryLoad(PlayerPrefs.GetString(SaveKey,""),out game))
            {over=game.IsOver;best=System.Math.Max(best,game.Score);hasSession=!over;recordCelebrated=PlayerPrefs.GetInt("nestpop.session.record",0)!=0&&game.Score>0&&game.Score==best;}
            else{game=null;hasSession=false;}
            if(hasSession&&!stats.active){stats.Start();stats.current.score=game.Score;}
            if(!hasSession&&stats.active){if(game!=null)stats.Finish(game.Score,!over);else stats.active=false;}
            stats.Save();PlayerPrefs.Save();
            dailyWins=Mathf.Clamp(PlayerPrefs.GetInt("nestpop.puzzle.completed",0),0,int.MaxValue-1);puzzleLevel=dailyWins+1;puzzleSession=PlayerPrefs.GetInt("nestpop.puzzle.active",0)==1;sprintWins=PlayerPrefs.GetInt("nestpop.sprint.wins",0);
            PlayerPrefs.DeleteKey("nestpop.sprint.best");
            sprintLevel=Mathf.Clamp(PlayerPrefs.GetInt("nestpop.sprint.level",1),1,1000000);
            sprintSession=PlayerPrefs.GetInt("nestpop.sprint.active",0)==1;
            reducedEffects=PlayerPrefs.GetInt("nestpop.fx.reduced",0)!=0;
            // Migrate the old separate shake preference into the unified effects mode.
            if(PlayerPrefs.GetInt("nestpop.fx.shake",1)==0)reducedEffects=true;
            PlayerPrefs.SetInt("nestpop.fx.reduced",reducedEffects?1:0);
            PlayerPrefs.DeleteKey("nestpop.fx.shake");
            PlayerPrefs.DeleteKey("nestpop.highContrast");
            LoadThemeProgress(!hasSession);
            PlayerPrefs.DeleteKey("nestpop.theme.resetStage");
            achievementMask=PlayerPrefs.GetInt("nestpop.achievement.mask",UnlockedMask())|UnlockedMask();
            // Populate achievement glyphs and UI meshes while the loading screen is still visible.
            yield return StartCoroutine(PrewarmAchievements());
            bootReady=true;
            yield return null;
            while(Time.unscaledTime-pageEntered<1.15f||appPaused)yield return null;
            Navigate(Page.Home);
            yield return new WaitForEndOfFrame();
#if UNITY_WEBGL && !UNITY_EDITOR
            NestPopMenuReady();
#endif
        }
        private void Update()
        {
            #if UNITY_WEBGL && !UNITY_EDITOR
            UpdateWebResolution();
            if(bootReady && sound && audioSource==null && (Input.GetMouseButtonDown(0) || Input.touchCount>0 || Input.anyKeyDown)) BuildAudio();
            #endif
            if(saveDue>=0&&Time.unscaledTime>=saveDue&&source<0)FlushSave();
            if(page==Page.Studio||page==Page.Splash)return;
            if(page==Page.End&&endInputLocked&&Time.unscaledTime-pageEntered>=EndInputDelay&&Input.touchCount==0&&!Input.GetMouseButton(0))
            {endInputLocked=false;redraw=true;}
            if(BackPressed()){HandleBack();return;}
            if(appPaused)return;
            if(page==Page.Play&&mode==Mode.Sprint&&!over&&!InLesson&&!appPaused)
            {
                int previous=Mathf.CeilToInt(sprintSeconds);
                sprintSeconds=Mathf.Max(0,sprintSeconds-Time.unscaledDeltaTime);
                if(previous!=Mathf.CeilToInt(sprintSeconds))redraw=true;
                sprintSaveClock+=Time.unscaledDeltaTime;
                if(sprintSeconds<=0)
                {
                    over=true;hasSession=false;sprintWon=false;source=hover=activeFinger=-1;
                    Persist();Navigate(Page.End);return;
                }
                if(sprintSaveClock>=5f&&source<0){sprintSaveClock=0;Persist(false);}
            }
            if(page==Page.Play&&!InLesson&&!over&&!appPaused&&mode!=Mode.Classic)challengeSummary.seconds+=Time.unscaledDeltaTime;
            if(page==Page.NestXO){TickNestXO();return;}
            if(page==Page.OrbitPop){TickOrbit();return;}
            if(!settingsOpen)HandleCanvasInput();
            if(page==Page.Play && mode==Mode.Classic && !InLesson && !over && stats!=null)
            {
                stats.Tick(Time.unscaledDeltaTime);
                checkpoint+=Time.unscaledDeltaTime;
                if(checkpoint>=15f&&source<0){checkpoint=0;Persist(false);}
            }
        }
        private void FlushSave(){PlayerPrefs.Save();saveDue=-1;}
        private void QueueSave(){if(saveDue<0)saveDue=Time.unscaledTime+1f;}
        private void Persist(bool immediate=true)
        {
            if(!bootReady||game==null||InLesson)return;
            if(mode!=Mode.Classic){SaveChallenge(immediate);return;}
            PlayerPrefs.SetString(SaveKey,game.Save());
            PlayerPrefs.SetInt("nestpop.session.record",recordCelebrated?1:0);
            PlayerPrefs.SetString("nestpop.best",best.ToString());
            stats.Save();
            if(immediate)FlushSave();else QueueSave();
        }
        // Original procedural audio: no downloaded samples or external dependencies.
        private const int AudioRate=24000;
        private static readonly int[] NestNotes={60,62,64,67,69,72};
        private static double Hz(int midi)=>440.0*System.Math.Pow(2,(midi-69)/12.0);
        private static void Voice(float[] buffer,int offset,float duration,int midi,float volume)
        {
            int length=Mathf.Min(Mathf.RoundToInt(duration*AudioRate),buffer.Length-offset);
            double f=Hz(midi);
            for(int i=0;i<length;i++)
            {
                double t=i/(double)AudioRate,u=i/(double)length;
                double env=System.Math.Min(1,t/.008)*System.Math.Exp(-5*u)*System.Math.Min(1,(1-u)*12);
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
        private void BuildAudio()
        {
            if(audioSource!=null)return;
            var work=PrepareAudio();while(work.MoveNext()){}
        }
        private System.Collections.IEnumerator PrepareAudio()
        {
            if(audioSource!=null)yield break;
            audioSource=gameObject.AddComponent<AudioSource>();audioSource.playOnAwake=false;audioSource.spatialBlend=0;
            pickClip=Sequence("Lift",.12f,new[]{72},0,.13f);yield return null;
            placeClip=Sequence("Set",.17f,new[]{55,67},.035f,.11f);yield return null;
            returnClip=Sequence("Return",.20f,new[]{65,60},.055f,.07f);yield return null;
            buttonClip=Sequence("UI tap",.11f,new[]{79},0,.065f);yield return null;
            clearClip=Sequence("Complete",.72f,new[]{60,64,67,72,76},.085f,.12f);yield return null;
            for(int i=0;i<mergeClips.Length;i++)
            {mergeClips[i]=Sequence("Nest "+i,.34f,new[]{NestNotes[i],NestNotes[i]+7},.055f,.12f);yield return null;}
        }
        private void Play(AudioClip clip)
        {if(sound&&!appPaused&&audioSource!=null&&clip!=null)audioSource.PlayOneShot(clip);}
        private static uint NewSessionSeed()
        {
            uint seed=System.BitConverter.ToUInt32(System.Guid.NewGuid().ToByteArray(),0);
            return seed==0?1u:seed;
        }
        private void Restart()
        {
            if(mode!=Mode.Classic){StartChallenge(mode,true);return;}
            if(stats.active && game!=null)stats.Finish(game.Score,true);
            stats.Start();checkpoint=0;LoadThemeProgress(true);
            game = new Game(NewSessionSeed());
            source = hover = flash = moveTarget = -1; over = game.IsOver;
            moveTime=-10;trayTime=Time.unscaledTime;moving=completed=destinationBefore=null;recordCelebrated=false;
            hasSession=true; Persist(); Navigate(Page.Play);
        }
        private static uint PuzzleSeed(int level)
        {
            uint h=unchecked((uint)level*0x9e3779b9u);h^=h>>16;h=unchecked(h*0x7feb352du);h^=h>>15;h=unchecked(h*0x846ca68bu);h^=h>>16;
            return h==0?1u:h;
        }
        private void SaveChallenge(bool immediate=true)
        {
            if(mode==Mode.Daily)
            {
                puzzleSession=!over;
                PlayerPrefs.SetString("nestpop.puzzle.save",game.Save());
                PlayerPrefs.SetInt("nestpop.puzzle.active",puzzleSession?1:0);
                PlayerPrefs.SetInt("nestpop.puzzle.completed",dailyWins);
            }
            else if(mode==Mode.Sprint)
            {
                PlayerPrefs.SetInt("nestpop.sprint.wins",sprintWins);
                sprintSession=!over;
                PlayerPrefs.SetInt("nestpop.sprint.active",sprintSession?1:0);
                PlayerPrefs.SetInt("nestpop.sprint.moves",sprintMoves);
                PlayerPrefs.SetInt("nestpop.sprint.level",sprintWon?Mathf.Min(sprintLevel+1,1000000):sprintLevel);
                PlayerPrefs.SetFloat("nestpop.sprint.seconds",sprintSeconds);
                PlayerPrefs.SetString("nestpop.sprint.save",game.Save());
            }
            PlayerPrefs.SetString(mode==Mode.Daily?"nestpop.puzzle.summary":"nestpop.sprint.summary",JsonUtility.ToJson(challengeSummary));
            if(immediate)FlushSave();else QueueSave();
        }
        private void StartChallenge(Mode next,bool restart=false)
        {
            if(mode==Mode.Classic){Persist();classicGame=game;classicOver=over;classicSession=hasSession;}
            mode=next;bool freshRun=false;
            if(next==Mode.Daily)
            {
                puzzleLevel=dailyWins+1;
                if(restart||!puzzleSession||!Game.TryLoad(PlayerPrefs.GetString("nestpop.puzzle.save",""),out game)||!game.IsDailyPuzzle||game.IsOver)
                    {game=Game.CreateDaily(PuzzleSeed(puzzleLevel),puzzleLevel);freshRun=true;}
                over=game.IsOver;
            }
            else
            {
                sprintLevel=Mathf.Clamp(PlayerPrefs.GetInt("nestpop.sprint.level",1),1,1000000);
                sprintWon=false;sprintSaveClock=0;
                sprintMoves=PlayerPrefs.GetInt("nestpop.sprint.moves",0);
                sprintSeconds=PlayerPrefs.GetFloat("nestpop.sprint.seconds",0);
                if(restart||!sprintSession||sprintMoves<0||sprintMoves>=SprintLimit||
                    float.IsNaN(sprintSeconds)||sprintSeconds<=0||sprintSeconds>SprintDuration||
                    !Game.TryLoad(PlayerPrefs.GetString("nestpop.sprint.save",""),out game)||game.IsOver||game.Score>=SprintGoal)
                {game=new Game(NewSessionSeed(),false);sprintMoves=0;sprintSeconds=SprintDuration;freshRun=true;}
                over=false;
            }
            challengeSummary=new MatchRecord();
            if(!freshRun)
                try{challengeSummary=JsonUtility.FromJson<MatchRecord>(PlayerPrefs.GetString(next==Mode.Daily?"nestpop.puzzle.summary":"nestpop.sprint.summary",""))??new MatchRecord();}catch(System.ArgumentException){}
            LoadThemeProgress(freshRun);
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
                moveTarget=flash=-1;moveTime=-10;LoadThemeProgress(!hasSession);
            }
            Navigate(Page.Home);
        }
        private int Clears=>stats.totalClears+(stats.active?stats.current.clears:0);
        private int DesiredGameplayTheme()
        {
            return page==Page.Play&&!InLesson&&!over&&game!=null
                ? GameplayThemeCycle.Index(System.Math.Max(0,MatchSets-themeResetSets),true,themeSeed):0;
        }
        private void SnapTheme()
        {
            themeTarget=DesiredGameplayTheme();
            themeCurrent=themeFrom=GameplayPalettes[themeTarget];
            themeChangedAt=-10;
            RefreshBackground();
            redraw=true;
        }
        private bool TickTheme(float now)
        {
            int target=page==Page.Play&&over?themeTarget:DesiredGameplayTheme();
            if(target!=themeTarget)
            {
                themeFrom=themeCurrent;themeTarget=target;themeChangedAt=now;
            }
            if(now-themeChangedAt>=ThemeTransitionDuration)
            {
                themeCurrent=GameplayPalettes[themeTarget];
                RefreshBackground();
                return false;
            }
            float t=Mathf.Clamp01(((now-themeChangedAt)/ThemeTransitionDuration-.20f)/.58f);
            t=t*t*(3-2*t);
            themeCurrent=GameplayPalette.Blend(themeFrom,GameplayPalettes[themeTarget],t);
            RefreshBackground();
            return true;
        }
        private void RefreshBackground()
        {
            if(backgroundImage==null)return;
            bool menu=page!=Page.Play;
            Texture texture=page==Page.OrbitPop?Texture2D.whiteTexture:menu?menuGradient:Texture2D.whiteTexture;
            Color color=page==Page.OrbitPop?OrbitBg:menu?Color.white:themeCurrent.background;
            if(backgroundImage.texture!=texture)backgroundImage.texture=texture;
            if(backgroundImage.color!=color)backgroundImage.color=color;
        }
        private void ResetCurrentTheme()
        {
            if(game==null)return;
            themeResetSets=MatchSets;
            SaveThemeProgress();
            PlayerPrefs.Save();
            CloseSettings();
            TickTheme(Time.unscaledTime);
        }
        private void SaveComfort()
        {
            PlayerPrefs.SetInt("nestpop.fx.reduced",reducedEffects?1:0);
            PlayerPrefs.Save();SnapTheme();
        }

        private static readonly string[] LessonBoards={
            "-,-,-,-,-,-,-,-,-,-,-,-,-,-,-,-",
            "-,-,-,-,-,0:1:1,-,-,-,-,-,-,-,-,-,-",
            "-,-,-,-,-,1:1:0,-,-,-,-,-,-,-,-,-,-",
            "-,-,-,-,-,2:3:1,-,-,-,-,-,-,-,-,-,-",
            "0:3:1,1:2:2,2:3:2,3:1:1,1:0:0,2:1:1,0:2:2,4:2:2,2:0:0,1:3:3,0:1:1,5:1:1,4:2:2,5:3:3,3:0:0,4:0:0"
        };
        private static readonly string[] LessonTrays={
            "0:3:3,1:2:2,2:1:1",
            "0:0:0,1:3:3,2:2:2",
            "1:2:2,2:2:2,0:0:0",
            "2:0:0,1:1:1,0:2:2",
            "0:0:0,1:1:1,2:2:2"
        };
        private static int LessonTarget(int step)=>step==4?0:Game.BoardWidth+1;
        private void BeginTutorial()
        {
            Persist();
            regularGame=game;regularOver=over;regularSession=hasSession;lessonReturn=page;
            LoadLesson(0);
        }
        private void LoadLesson(int step)
        {
            string board=LessonBoards[step];
            string snapshot="10;7;0;0;"+board+";"+LessonTrays[step]+";0;0;-;0";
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
            if(finished){tutorialDone=true;PlayerPrefs.SetInt("nestpop.tutorial.v1",1);PlayerPrefs.Save();}
            if(finished&&lessonReturn==Page.Home&&!hasSession){Restart();return;}
            Navigate(lessonReturn);
        }
        private string LessonHint()
        {
            switch(lesson)
            {
                case 0:return T("Drag the blue ring to the highlighted cell","Перетащи синее кольцо в выделенную клетку");
                case 1:return T("Put the small core inside the ring","Вложи ядро внутрь кольца");
                case 2:return T("Add a layer from the tray; placed pieces stay fixed","Добавь слой из лотка. Фигуры на поле неподвижны");
                case 3:return T("Complete all four layers","Собери четыре слоя");
                default:return T("Free space on the full board","Освободи место на полном поле");
            }
        }
        private bool LessonSource(int i)=>!InLesson||i==0;
        private void LessonGuide()
        {
            if(!InLesson)return;
            var a=TrayRect(0);
            var b=BoardRect(LessonTarget(lesson));
            float pulse=.35f+.25f*Mathf.Sin(Time.unscaledTime*5);
            Fill(Around(a.center,76),new Color(.4f,.7f,1,pulse),glow);
            Fill(b,new Color(.35f,1,.75f,pulse),panel);
            if(source<0)
            {
                float t=Mathf.PingPong((Time.unscaledTime-lessonTime)*.75f,1);
                var p=Vector2.Lerp(a.center,b.center,t);
                Fill(Around(p,24),new Color(1,1,1,.7f),glow);
                Fill(Around(p,8),Color.white,panel);
            }
        }
        private static Texture2D MakeCloseIcon()
        {
            const int n=96;
            var t=new Texture2D(n,n,TextureFormat.RGBA32,false);
            t.wrapMode=TextureWrapMode.Clamp;t.filterMode=FilterMode.Bilinear;
            var pixels=new Color32[n*n];
            var a=new Vector2(23,23);var b=new Vector2(73,73);
            var c=new Vector2(23,73);var d=new Vector2(73,23);
            for(int y=0;y<n;y++)for(int x=0;x<n;x++)
            {
                var p=new Vector2(x+.5f,y+.5f);
                var ab=b-a;var cd=d-c;
                float k=Mathf.Clamp01(Vector2.Dot(p-a,ab)/ab.sqrMagnitude);
                float l=Mathf.Clamp01(Vector2.Dot(p-c,cd)/cd.sqrMagnitude);
                float distance=Mathf.Min(Vector2.Distance(p,a+k*ab),Vector2.Distance(p,c+l*cd));
                pixels[y*n+x]=new Color32(255,255,255,(byte)Mathf.RoundToInt(255*Mathf.Clamp01(8.5f-distance)));
            }
            t.SetPixels32(pixels);t.Apply(false,!keepBakePixels);return t;
        }
        private static Texture2D MakeMenuGradient()
        {
            var t=new Texture2D(8,256,TextureFormat.RGBA32,false);
            t.wrapMode=TextureWrapMode.Clamp;t.filterMode=FilterMode.Bilinear;
            var pixels=new Color[8*256];
            for(int y=0;y<256;y++)
            {
                Color col=Color.Lerp(new Color32(165,105,82,255),new Color32(99,64,65,255),y/255f);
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
            bool visible=page!=Page.Studio&&page!=Page.Splash&&page!=Page.OrbitPop;
            if(!visible){grainLayer.enabled=patternLayer.enabled=lightWarm.enabled=lightCool.enabled=false;return;}
            grainLayer.enabled=true;lightWarm.enabled=lightCool.enabled=true;
            float strength=play?.65f:1f;
            float w=Mathf.Max(1,Screen.width),h=Mathf.Max(1,Screen.height);
            float unit=Mathf.Min(w/360f,h/660f);
            float tile=Mathf.Max(1,340f*unit);
            var grainUV=new Rect(0,0,w/128f,h/128f);
            var patternUV=new Rect(.08f,.12f,w/tile,h/tile);
            if(grainLayer.uvRect!=grainUV)grainLayer.uvRect=grainUV;
            if(patternLayer.uvRect!=patternUV)patternLayer.uvRect=patternUV;
            grainLayer.color=new Color(1,1,1,.028f*strength);
            // Keep the playfield free of decorative shapes; retain grain and ambient lighting.
            patternLayer.enabled=visible&&!play;
            patternLayer.color=new Color(1,1,1,.045f*strength);
            float t=reducedEffects?0f:now;
            Color warm=play?Color.Lerp(themeCurrent.accent,Color.white,.20f):new Color(1f,.77f,.52f);
            Color cool=play?Color.Lerp(themeCurrent.background,Color.white,.36f):new Color(.83f,.47f,.48f);
            warm.a=.115f*strength;cool.a=.09f*strength;
            lightWarm.color=warm;lightCool.color=cool;
            float diameter=Mathf.Max(w,h)*1.12f;
            var lightSize=new Vector2(diameter,diameter);
            if(lightWarm.rectTransform.sizeDelta!=lightSize)lightWarm.rectTransform.sizeDelta=lightSize;
            if(lightCool.rectTransform.sizeDelta!=lightSize)lightCool.rectTransform.sizeDelta=lightSize;
            lightWarm.rectTransform.anchoredPosition=new Vector2(w*(-.27f+.08f*Mathf.Sin(t*.19f)),h*(.31f+.065f*Mathf.Cos(t*.16f)));
            lightCool.rectTransform.anchoredPosition=new Vector2(w*(.32f+.07f*Mathf.Cos(t*.14f)),h*(-.34f+.06f*Mathf.Sin(t*.18f)));
        }
        private static Texture2D LoadIcon(string name)
        {
            var texture=Resources.Load<Texture2D>("UI/Icons/ic_"+name+"_fill");
            if(texture==null)Debug.LogError("Nest Pop missing UI icon: "+name);
            return texture;
        }
        private void AccentIcon(Rect rect,Texture2D texture,float alpha=1)
        {
            if(texture==null)return;
            Color color=texture==statisticsIcon?new Color32(116,210,255,255):
                texture==boltIcon?new Color32(113,235,174,255):
                texture==puzzleIcon?new Color32(199,164,255,255):new Color32(255,209,75,255);
            color.a=alpha;DrawRaisedIcon(rect,color,texture);
        }
        private void DrawRaisedIcon(Rect rect,Color color,Texture texture)
        {
            if(texture==null)return;
            if(!drawingSettings&&texture!=gear&&texture!=closeIcon&&texture!=soundOnIcon&&texture!=soundOffIcon&&texture!=vibrationOnIcon&&texture!=vibrationOffIcon)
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
                    float edge=Mathf.Clamp01(1-distance/5f);
                    value=.94f+edge*(relief*light*.22f-.055f);
                    if(relief>0)value-=.18f*Mathf.Clamp01((4-distance)/4f)*Mathf.Clamp01(-light);
                }
                pixels[y*n+x]=new Color(value,value,value,alpha);
            }
            t.SetPixels(pixels); t.Apply(false,!keepBakePixels); return t;
        }
        private static Texture2D MakeButtonReflection()
        {
            const int n=64;
            var t=new Texture2D(n,n,TextureFormat.RGBA32,false);
            t.wrapMode=TextureWrapMode.Clamp;t.filterMode=FilterMode.Bilinear;
            var pixels=new Color32[n*n];
            for(int y=0;y<n;y++)for(int x=0;x<n;x++)
            {
                float u=(x+.5f)/n-.5f,v=(y+.5f)/n-.5f;
                // Compact diagonal specular mark, following the upper-left bevel.
                float a=(u+v)*.7071068f,b=(v-u)*.7071068f;
                float d=Mathf.Sqrt(a*a/(.42f*.42f)+b*b/(.17f*.17f));
                float alpha=.88f*Mathf.Clamp01((1f-d)*5f);
                pixels[y*n+x]=new Color32(255,255,255,(byte)Mathf.RoundToInt(alpha*255f));
            }
            t.SetPixels32(pixels);t.Apply(false,!keepBakePixels);return t;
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
                Color col=baseColor*(.79f+.23f*bevel+.12f*y/n);
                col=Color.Lerp(col,new Color(.12f,.20f,.38f),edge*Mathf.Max(0,-light)*.48f);
                col=Color.Lerp(col,Color.white,Mathf.Clamp01(gloss*.37f+edge*Mathf.Max(0,light)*.42f));
                col.a=alpha;pixels[i]=col;
            }
            t.SetPixels32(pixels);t.Apply(true,!keepBakePixels);return t;
        }
        private const float BoardCell=77, BoardPitch=81;
        private static Rect BoardRect(int i)=>new Rect(20+i%Game.BoardWidth*BoardPitch,174+i/Game.BoardWidth*BoardPitch,BoardCell,BoardCell);
        private Rect TrayRect(int i)
        {
            var safe=Screen.safeArea;
            float scale=Mathf.Max(.001f,Mathf.Min(safe.width/360f,safe.height/660f));
            return new Rect(60.5f+i*81,520+Mathf.Max(0,safe.height/scale-660)*.30f,77,85);
        }
        private int Hit(Vector2 p,bool tray)
        {
            for(int i=0;i<(tray?Game.TraySize:Game.BoardSize);i++)
                if((tray?TrayRect(i):BoardRect(i)).Contains(p)) return i;
            return -1;
        }
        private Piece Held()=>source<0?null:game.Tray(source);
        private bool Legal(int i)
        {
            return (!InLesson||i==LessonTarget(lesson))&&game.CanMove(true,source,i);
        }
        private void Drop(int i)
        {
            if(!Legal(i))return;
            long old=game.Score;
            long visibleScore=DisplayedScore();
            var held=Held();
            var before=game.Board(i);
            var result=before==null?held:Piece.Join(held,before);
            bool refill=true;
            for(int j=0;j<Game.TraySize;j++)if(j!=source&&game.Tray(j)!=null)refill=false;
            if(game.Move(true,source,i))
            {
                over=game.IsOver;if(!InLesson)hasSession=!over;
                moveTarget=i;moveTime=Time.unscaledTime;moveStart=pointer;
                moving=held;destinationBefore=before;completed=result.Complete?result:null;
                gain=game.Score-old;
                clearCombo=game.Combo;
                if(gain>0){scoreFrom=visibleScore;scoreTo=game.Score;scoreTime=moveTime;scoreAward=gain;scoreClear=completed!=null;}
                if(completed!=null&&game.Combo>1)comboCelebrateAt=moveTime;
                if(refill)trayTime=Time.unscaledTime;
                Play(completed!=null?clearClip:before!=null?mergeClips[(int)result.Shape]:placeClip);
                if(completed==null&&vibration)ShortHaptic(false);
                if(completed!=null)
                {
                    flash=i;flashTime=moveTime;
                    #if UNITY_ANDROID || UNITY_IOS
                    if(vibration)ShortHaptic(true);
                    #endif
                }
                if(!InLesson)
                {
                    if(mode==Mode.Classic){stats.Move(game.Score,game.Combo,completed!=null);if(over)stats.Finish(game.Score,false);if(game.Score>best&&!recordCelebrated){recordCelebrateAt=moveTime;recordCelebrated=true;}best=System.Math.Max(best,game.Score);}
                    else if(mode==Mode.Daily)
                    {
                        if(game.DailySolved&&dailyWins==puzzleLevel-1&&dailyWins<int.MaxValue-1)dailyWins++;
                    }
                    else
                    {
                        sprintMoves++;
                        sprintWon=game.Score>=SprintGoal;
                        over=over||sprintWon||sprintMoves>=SprintLimit;hasSession=!over;
                        if(sprintWon&&sprintWins<int.MaxValue)sprintWins++;
                    }
                    if(mode!=Mode.Classic){challengeSummary.moves++;challengeSummary.score=game.Score;challengeSummary.combo=Mathf.Max(challengeSummary.combo,game.Combo);if(completed!=null)challengeSummary.clears++;}
                    CheckAchievements();
                    Persist(over);
                }
            }
        }
        private static bool hapticWarningLogged;
        private static void ShortHaptic(bool strong=false)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using(var unity=new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using(var activity=unity.GetStatic<AndroidJavaObject>("currentActivity"))
                using(var vibrator=activity.Call<AndroidJavaObject>("getSystemService","vibrator"))
                {
                    if(vibrator==null||!vibrator.Call<bool>("hasVibrator"))return;
                    using(var effects=new AndroidJavaClass("android.os.VibrationEffect"))
                    using(var effect=effects.CallStatic<AndroidJavaObject>("createOneShot",strong?45L:25L,strong?-1:150))
                        vibrator.Call("vibrate",effect);
                }
            }
            catch(System.Exception ex)
            {
                if(!hapticWarningLogged){hapticWarningLogged=true;Debug.LogWarning("Nest Pop haptics: "+ex);}
            }
#elif UNITY_IOS && !UNITY_EDITOR
            if(strong)Handheld.Vibrate();
#endif
        }
        private void BuildCanvas()
        {
            var obj=new GameObject("Nest Pop Canvas",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler),typeof(GraphicRaycaster));
            obj.transform.SetParent(transform,false);
            canvas=obj.GetComponent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceOverlay;canvas.sortingOrder=99;canvas.pixelPerfect=false;
            var scaler=obj.GetComponent<CanvasScaler>();scaler.uiScaleMode=CanvasScaler.ScaleMode.ConstantPixelSize;
            fallbackFont=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            uiFont=Resources.Load<Font>("Fonts/Rubik-Regular")??fallbackFont;
            mediumFont=Resources.Load<Font>("Fonts/Rubik-Medium")??uiFont;
            boldFont=Resources.Load<Font>("Fonts/Rubik-Bold")??uiFont;
            blackFont=Resources.Load<Font>("Fonts/Rubik-Black")??boldFont;
            raisedTexture=LoadBaked("raised",()=>MakePanel(1));recessedTexture=LoadBaked("recessed",()=>MakePanel(-1));
            buttonReflection=LoadBaked("reflection",MakeButtonReflection);
            roundedSprite=PanelSprite(panel);raisedSprite=PanelSprite(raisedTexture);recessedSprite=PanelSprite(recessedTexture);
            var bg=new GameObject("Lagoon background",typeof(RectTransform),typeof(RawImage));
            bg.transform.SetParent(obj.transform,false);
            var br=(RectTransform)bg.transform;br.anchorMin=Vector2.zero;br.anchorMax=Vector2.one;br.offsetMin=br.offsetMax=Vector2.zero;
            var bi=bg.GetComponent<RawImage>();bi.texture=Texture2D.whiteTexture;bi.color=GameplayPalettes[0].background;bi.raycastTarget=false;backgroundImage=bi;
            lightWarm=AtmosphereLayer(obj.transform,"Ambient warm light",glow,false);
            lightCool=AtmosphereLayer(obj.transform,"Ambient cool light",glow,false);
            patternLayer=AtmosphereLayer(obj.transform,"Nested shape pattern",atmospherePattern,true);
            grainLayer=AtmosphereLayer(obj.transform,"Fine grain",atmosphereGrain,true);
            UpdateAtmosphere(0);
            // Isolate moving ambient graphics from the pooled foreground UI.
            var pageObject=new GameObject("Safe area content",typeof(RectTransform),typeof(CanvasGroup),typeof(Canvas),typeof(GraphicRaycaster));
            root=(RectTransform)pageObject.transform;root.SetParent(obj.transform,false);
            root.anchorMin=root.anchorMax=new Vector2(0,1);root.pivot=new Vector2(0,1);root.sizeDelta=new Vector2(360,660);
            pageGroup=pageObject.GetComponent<CanvasGroup>();
            var contentCanvas=pageObject.GetComponent<Canvas>();contentCanvas.overrideSorting=true;contentCanvas.sortingOrder=100;
            var dragObject=new GameObject("Nest Pop Drag Overlay",typeof(RectTransform),typeof(Canvas));
            dragRoot=(RectTransform)dragObject.transform;dragRoot.SetParent(obj.transform,false);
            dragRoot.anchorMin=dragRoot.anchorMax=new Vector2(0,1);dragRoot.pivot=new Vector2(.5f,.5f);
            dragRoot.sizeDelta=new Vector2(BoardCell,BoardCell);
            dragCanvas=dragObject.GetComponent<Canvas>();dragCanvas.overrideSorting=true;dragCanvas.sortingOrder=101;
            for(int i=0;i<dragImages.Length;i++)
            {
                var layer=new GameObject("Drag layer "+i,typeof(RectTransform),typeof(RawImage));
                layer.transform.SetParent(dragRoot,false);
                dragImages[i]=layer.GetComponent<RawImage>();dragImages[i].raycastTarget=false;
                layer.SetActive(false);
            }
            dragObject.SetActive(false);
            heading=TextStyle(22,Ink,true);metric=TextStyle(26,Accent,FontWeight.Medium);
            scoreStyle=TextStyle(44,Ink,FontWeight.Black);smallCaps=TextStyle(11,Muted,FontWeight.Medium);
            caption=TextStyle(13,Muted);menuTitle=TextStyle(30,Ink,true);
            if(EventSystem.current==null && FindAnyObjectByType<EventSystem>()==null)
            {
                var es=new GameObject("Nest Pop EventSystem",typeof(EventSystem));es.transform.SetParent(transform,false);
                es.AddComponent<StandaloneInputModule>();

            }
        }
        private bool ReadPointer(out Vector2 screen,out bool down,out bool held,out bool up,out bool touch)
        {
            screen=Vector2.zero;down=held=up=touch=false;
            if(Input.touchCount>0)
            {
                Touch p=Input.GetTouch(0);
                if(activeFinger>=0)
                {
                    bool found=false;
                    for(int i=0;i<Input.touchCount;i++)if(Input.GetTouch(i).fingerId==activeFinger){p=Input.GetTouch(i);found=true;break;}
                    if(!found)return false;
                }
                screen=p.position;down=p.phase==TouchPhase.Began;up=p.phase==TouchPhase.Ended;
                held=!up&&p.phase!=TouchPhase.Canceled;touch=true;return true;
            }
            if(activeFinger>=0)return false;
            screen=Input.mousePosition;down=Input.GetMouseButtonDown(0);held=Input.GetMouseButton(0);up=Input.GetMouseButtonUp(0);return true;

        }
        private Vector2 Logical(Vector2 screen)
        {
            var safe=Screen.safeArea;float scale=Mathf.Max(.001f,Mathf.Min(safe.width/360f,safe.height/660f));
            return new Vector2((screen.x-safe.x-(safe.width-360*scale)/2)/scale,
                (safe.yMax-screen.y)/scale-Mathf.Max(0,safe.height/scale-660)*.20f);
        }
        private void HandleCanvasInput()
        {
            if(settingsOpen||page!=Page.Play||game==null||over||(InLesson&&moveTarget>=0))return;
            if(!ReadPointer(out var screen,out bool down,out bool held,out bool up,out bool touch))
            {if(source>=0){BeginReturn();source=hover=activeFinger=-1;redraw=true;}return;}
            var pos=Logical(screen);
            if(down && source<0)
            {
                int t=Hit(pos,true);
                if(t>=0&&LessonSource(t)&&game.Tray(t)!=null){source=t;}
                else return;
                if(ReturningAt(source))returning=null;
                activeFinger=touch?Input.GetTouch(0).fingerId:-1;touchOffset=touch?new Vector2(0,-38):Vector2.zero;grabTime=Time.unscaledTime;trailCount=0;trailSampleAt=-10;Play(pickClip);
            }
            if(source<0)return;
            int previousHover=hover;
            pointer=pos+touchOffset;hover=Hit(pointer,false);
            float sampleNow=Time.unscaledTime;
            if(sampleNow-trailSampleAt>=.025f&&(trailCount==0||Vector2.Distance(pointer,trailPoints[0])>=5))
            {
                for(int k=Mathf.Min(trailCount,trailPoints.Length-1);k>0;k--){trailPoints[k]=trailPoints[k-1];trailTimes[k]=trailTimes[k-1];}
                trailPoints[0]=pointer;trailTimes[0]=sampleNow;trailCount=Mathf.Min(trailCount+1,trailPoints.Length);trailSampleAt=sampleNow;redraw=true;
            }
            if(previousHover!=hover||dragVisual!=Held()||up||!held)redraw=true;
            if(up){if(Legal(hover))Drop(hover);else BeginReturn();source=hover=activeFinger=-1;}
            else if(!held){BeginReturn();source=hover=activeFinger=-1;}
        }
        private void UpdateDragOverlay()
        {
            var p=page==Page.Play&&!settingsOpen?Held():null;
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
            int visualHover=Hit(visual,false);
            if(visualHover>=0&&Legal(visualHover))visual=Vector2.Lerp(visual,BoardRect(visualHover).center,.24f);
            Vector2 position=root.anchoredPosition+new Vector2(visual.x,-VisualY(visual.y))*canvasScale;
            if(dragRoot.anchoredPosition!=position)dragRoot.anchoredPosition=position;
            float lift=1+.09f*Bounce((Time.unscaledTime-grabTime)/.16f);
            Vector3 visualScale=Vector3.one*(canvasScale*lift);
            if(dragRoot.localScale!=visualScale)dragRoot.localScale=visualScale;
            if(dragVisual==p)return;
            dragVisual=p;
            float side=BoardCell*.98f,outer=.25f+p.Outer*.24f;
            float offset=p.Shape==Shape.Triangle?outer*.25f:p.Shape==Shape.Star?outer*(1-Mathf.Cos(Mathf.PI/5))*.5f:0;
            Vector2 center=new Vector2(0,-offset*side/2);
            int k=0;
            for(int n=p.Outer;n>=p.Inner;n--)SetDragLayer(k++,sprites[(int)p.Shape,n],center+Vector2.down*2.5f,side,new Color(.10f,.15f,.25f,.40f));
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
            var anchor=new Vector2(0,1);
            if(t.anchorMin!=anchor)t.anchorMin=anchor;if(t.anchorMax!=anchor)t.anchorMax=anchor;if(t.pivot!=anchor)t.pivot=anchor;
            var pos=new Vector2(r.x,-VisualY(r.y));var size=new Vector2(r.width,r.height);
            if(t.anchoredPosition!=pos)t.anchoredPosition=pos;if(t.sizeDelta!=size)t.sizeDelta=size;
        }
        private void Fill(Rect r,Color color,Texture texture)
        {
            var g=Pool(images,ref imageCursor);if(g.rectTransform.localRotation!=Quaternion.identity)g.rectTransform.localRotation=Quaternion.identity;Place(g.rectTransform,r);if(g.texture!=texture)g.texture=texture;if(g.color!=color)g.color=color;
        }
        private void Label(Rect r,string value,TypeStyle style,float alpha=1,bool logo=false,bool rainbow=false,float rainbowDepth=1f)
        {
            var g=Pool(texts,ref textCursor);
            var gradient=g.GetComponent<ScoreRainbow>();
            if(rainbow&&gradient==null)gradient=g.gameObject.AddComponent<ScoreRainbow>();
            if(gradient!=null){if(gradient.enabled!=rainbow)gradient.enabled=rainbow;if(rainbow){gradient.Brightness=rainbowDepth;g.SetVerticesDirty();}}
            var tr=g.rectTransform;if(tr.localRotation!=Quaternion.identity)tr.localRotation=Quaternion.identity;
            var anchor=new Vector2(0,1);if(tr.anchorMin!=anchor)tr.anchorMin=anchor;if(tr.anchorMax!=anchor)tr.anchorMax=anchor;if(tr.pivot!=anchor)tr.pivot=anchor;
            float pixelScale=Mathf.Max(.01f,canvasScale);
            Vector2 origin=root.anchoredPosition;
            var pos=new Vector2((Mathf.Round(origin.x+r.x*pixelScale)-origin.x)/pixelScale,
                (Mathf.Round(origin.y-VisualY(r.y)*pixelScale)-origin.y)/pixelScale);
            if(tr.anchoredPosition!=pos)tr.anchoredPosition=pos;
            var font=ResolveFont(style,value);if(g.font!=font)g.font=font;if(g.text!=value)g.text=value;
            // Rasterize glyphs at actual display resolution, not at the 360px design resolution.
            // Supersample small UI glyphs and keep large glyphs within a practical atlas size.
            float density=Mathf.Max(1,canvasScale)*(logo?2.5f:1.5f);
            density=Mathf.Min(density,(logo?512f:384f)/Mathf.Max(1,style.size));
            int physicalSize=Mathf.CeilToInt(style.size*density);
            var textScale=new Vector3(1/density,1/density,1);
            if(g.rectTransform.localScale!=textScale)g.rectTransform.localScale=textScale;
            var textSize=new Vector2(r.width*density,r.height*density);
            if(g.rectTransform.sizeDelta!=textSize)g.rectTransform.sizeDelta=textSize;
            if(g.fontSize!=physicalSize)g.fontSize=physicalSize;
            var fontStyle=ResolveFontStyle(font,style);if(g.fontStyle!=fontStyle)g.fontStyle=fontStyle;
            if(g.alignment!=TextAnchor.MiddleCenter)g.alignment=TextAnchor.MiddleCenter;
            if(g.resizeTextForBestFit==logo)g.resizeTextForBestFit=!logo;

            int minSize=Mathf.CeilToInt(8*density);
            if(g.resizeTextMinSize!=minSize)g.resizeTextMinSize=minSize;if(g.resizeTextMaxSize!=physicalSize)g.resizeTextMaxSize=physicalSize;
            var color=style.color;color.a*=alpha;if(g.color!=color)g.color=color;
        }
        private readonly TextGenerator iconLabelMeasure=new TextGenerator();
        // Center the icon and the actual text together, not in separate columns.
        private void IconLabel(Rect r,string value,TypeStyle style,Texture2D icon,float size,float gap=6)
        {
            if(icon==null){Label(r,value,style);return;}
            float density=Mathf.Min(Mathf.Max(1,canvasScale)*1.5f,384f/Mathf.Max(1,style.size));
            var font=ResolveFont(style,value);
            var settings=new TextGenerationSettings
            {
                font=font,fontSize=Mathf.CeilToInt(style.size*density),
                fontStyle=ResolveFontStyle(font,style),
                scaleFactor=1,lineSpacing=1,richText=false,
                horizontalOverflow=HorizontalWrapMode.Overflow,
                verticalOverflow=VerticalWrapMode.Overflow,
                generationExtents=new Vector2(r.width*density,r.height*density),
                textAnchor=TextAnchor.MiddleCenter,pivot=new Vector2(.5f,.5f),color=Color.white
            };
            float width=Mathf.Clamp(Mathf.Ceil(iconLabelMeasure.GetPreferredWidth(value,settings)/density)+4,1,Mathf.Max(1,r.width-size-gap));
            float x=r.center.x-(size+gap+width)*.5f;
            AccentIcon(new Rect(x,r.center.y-size*.5f,size,size),icon);
            Label(new Rect(x+size+gap,r.y,width,r.height),value,style);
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
            for(int n=p.Outer;n>=p.Inner;n--)
            {
                var shadow=rect;shadow.y+=2.5f;
                Fill(shadow,new Color(.10f,.15f,.25f,.40f*alpha),sprites[(int)p.Shape,n]);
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
            returning=Held();returnSlot=source;returnStart=pointer;returnTime=Time.unscaledTime;
            if(returning!=null)Play(returnClip);
        }
        private bool ReturningAt(int slot)=>ReturningNow()&&returnSlot==slot;
        private void DrawReturn()
        {
            if(!ReturningNow()){returning=null;return;}
            float t=Mathf.Clamp01((Time.unscaledTime-returnTime)/ReturnDuration);
            var target=TrayRect(returnSlot).center;
            DrawPiece(returning,Around(Vector2.Lerp(returnStart,target,Ease(t)),Mathf.Lerp(BoardCell,77,Ease(t))*(1+.08f*(1-t))));
        }
        private void ResetFeel()
        {
            returning=null;returnSlot=-1;grabTime=returnTime=scoreTime=comboCelebrateAt=-10;scoreAward=0;scoreClear=false;recordCelebrateAt=-10;trailCount=0;
            scoreFrom=scoreTo=game==null?0:game.Score;
        }
        private long DisplayedScore()
        {
            if(game==null)return 0;
            if(scoreTo!=game.Score||Time.unscaledTime-scoreTime>=.65f)return game.Score;
            double t=Ease((Time.unscaledTime-scoreTime)/.65f);
            return scoreFrom+(long)((scoreTo-scoreFrom)*t);
        }
        private void DrawScoreFeedback(float now)
        {
            float age=now-scoreTime;
            float t=Mathf.Clamp01(age/.65f);
            float strength=reducedEffects?0:scoreClear?.22f:.10f;
            float pulse=1+strength*Mathf.Sin(Mathf.PI*t)*(1-.35f*t);
            bool rainbow=mode==Mode.Classic&&!InLesson&&recordCelebrated&&game.Score>0;
            Color tint=rainbow?Color.white:Color.Lerp(Ink,themeCurrent.accent,.65f*Mathf.Sin(Mathf.PI*t));
            if(!reducedEffects&&age<.65f&&scoreAward>0)
            {
                Color halo=themeCurrent.accent;halo.a=.16f*Mathf.Sin(Mathf.PI*t);
                Fill(new Rect(72,70,216,83),halo,glow);
            }
            // Match the wordmark extrusion while keeping the score aligned and readable.
            string digits=Number(DisplayedScore());
            int size=Mathf.RoundToInt(52*pulse);
            var face=new Rect(14,77,332,73);
            for(int depth=4;depth>=1;depth--)
            {
                var side=face;side.y+=depth*.65f;
                float light=1f-depth*.095f;
                Color shade=Color.Lerp(tint,themeCurrent.accent,depth*.055f)*light;shade.a=1;
                Label(side,digits,TextStyle(size,shade,FontWeight.Black),rainbow:rainbow,rainbowDepth:light);
            }
            Label(face,digits,TextStyle(size,tint,FontWeight.Black),rainbow:rainbow);
            if(age>=0&&age<1.05f&&scoreAward>0)
            {
                float p=Mathf.Clamp01(age/1.05f);
                float opacity=1-Ease(Mathf.Clamp01((p-.45f)/.55f));
                Label(new Rect(225,65-18*Ease(p),120,30),"+"+Number(scoreAward),TextStyle(scoreClear?23:18,themeCurrent.accent,true),opacity);
            }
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
                DrawPiece(moving,Around(Vector2.Lerp(moveStart,r.center,travel),BoardCell*(1+.08f*(1-t))));
                return;
            }
            float elapsed=age-MoveDuration;
            if(completed==null)
            {
                if(elapsed<.20f && moving!=null)
                {
                    float t=elapsed/.20f;
                    DrawPiece(game.Board(moveTarget),Around(r.center,BoardCell*(1+(gain>0?.23f:.09f)*Mathf.Sin(t*Mathf.PI)*(1-t))));
                }
                if(!reducedEffects&&elapsed<.32f&&moving!=null)
                {
                    float q=Mathf.Clamp01(elapsed/.32f);
                    DrawFxFragments(r.center,Colors[moving.Outer],q,8,24,3,false);
                }
                if(gain>0&&elapsed<.55f)
                {
                    float progress=Mathf.Clamp01(elapsed/.55f);
                    Color ring=themeCurrent.accent;ring.a=.20f*(1-progress);
                    if(!reducedEffects)Fill(Around(r.center,BoardCell*(.8f+.65f*Ease(progress))),ring,glow);
                    Label(new Rect(r.x-12,r.y+10-30*Ease(progress),r.width+24,36),"+"+gain,TextStyle(20,themeCurrent.accent,true),1-progress);
                }
                return;
            }
            if(age>=ClearDuration)return;
            float burst=Mathf.Clamp01(elapsed/.55f);
            if(elapsed<.18f)
            {
                float t=elapsed/.18f;
                DrawPiece(completed,Around(r.center,BoardCell*(1+.10f*Mathf.Sin(t*Mathf.PI))*(1-Ease(t))),1-t*.35f);
            }
            float p=Ease(burst);
            float power=1+Mathf.Min(5,Mathf.Max(0,clearCombo-1))*.13f;
            Color halo=Colors[completed.Outer];halo.a=.25f*(1-burst);
            if(!reducedEffects)Fill(Around(r.center,(65+65*p)*power),halo,glow);
            DrawFxRing(r.center,(18+48*p)*power,Colors[completed.Outer],.8f*(1-burst),20);
            DrawShapeBurst(completed.Shape,r.center,burst,power);
            if(clearCombo>=5)DrawFxFragments(r.center,Colors[completed.Outer],burst,12+Mathf.Min(clearCombo,15),65*power,4,true);
            Label(new Rect(r.x-12,r.y+20-34*p,r.width+24,40),"+"+gain,heading,1-burst);
        }
        private void DrawShapeBurst(Shape shape,Vector2 center,float t,float power)
        {
            if(reducedEffects)return;
            int count=shape==Shape.Circle?12:shape==Shape.Triangle?9:shape==Shape.Star?10:shape==Shape.Cross?12:8;
            float travel=Ease(t),fade=(1-t)*(1-t);
            for(int j=0;j<count;j++)
            {
                float angle=j*Mathf.PI*2/count-Mathf.PI*.5f;
                Vector2 dir=new Vector2(Mathf.Cos(angle),Mathf.Sin(angle));
                float reach=(29+40*travel)*power*(.82f+.18f*(j%3));
                Vector2 pos=center+dir*reach+Vector2.down*(-14*t*t);
                Color tint=Color.white;tint.a=fade*.9f;
                float size=(24+4*(j%3))*(1-.65f*t);
                Fill(Around(pos,size),tint,sprites[(int)shape,j%4]);
                var tr=images[imageCursor-1].rectTransform;
                tr.pivot=new Vector2(.5f,.5f);tr.anchoredPosition=new Vector2(pos.x,-VisualY(pos.y));
                tr.localRotation=Quaternion.Euler(0,0,j*31+(j%2==0?1:-1)*t*100);
            }
        }
        // All effects use the existing pooled UI graphics; no per-frame particle objects.
        private void DrawFxRing(Vector2 center,float radius,Color color,float alpha,int count)
        {
            if(reducedEffects)return;
            color.a=Mathf.Clamp01(alpha);
            for(int j=0;j<count;j++)
            {
                float a=j*Mathf.PI*2/count;
                Vector2 pos=center+new Vector2(Mathf.Cos(a),Mathf.Sin(a))*radius;
                Rounded(Around(pos,3),color);
            }
        }
        private void DrawFxFragments(Vector2 center,Color color,float t,int count,float reach,float size,bool rainbow)
        {
            if(reducedEffects)return;
            float p=Ease(t);
            for(int j=0;j<count;j++)
            {
                float angle=j*2.399963f,dist=reach*(.45f+(j%7)*.09f)*p;
                Vector2 pos=center+new Vector2(Mathf.Cos(angle)*dist,Mathf.Sin(angle)*dist+12*t*t);
                Color tint=rainbow?Colors[j%4]:color;tint.a=(1-t)*(1-t)*.95f;
                Fill(Around(pos,Mathf.Max(1,size*(1-.65f*t))),tint,Texture2D.whiteTexture);
                var tr=images[imageCursor-1].rectTransform;
                tr.pivot=new Vector2(.5f,.5f);tr.anchoredPosition=new Vector2(pos.x,-VisualY(pos.y));
                tr.localRotation=Quaternion.Euler(0,0,j*37+t*150);
            }
        }
        private void DrawDragTrail(float now)
        {
            var held=Held();if(held==null||reducedEffects)return;
            for(int k=trailCount-1;k>=1;k--)
            {
                float age=now-trailTimes[k];if(age>=.14f)continue;
                float fade=1-age/.14f;
                Color color=Colors[held.Outer];color.a=.20f*fade*(1-k/(float)trailPoints.Length);
                Fill(Around(trailPoints[k],BoardCell*(.27f+.22f*fade)),color,glow);
            }
        }
        private void DrawRecordFeedback(float now)
        {
            float age=now-recordCelebrateAt;if(age<0||age>=1.15f)return;
            float t=age/1.15f,fade=1-Ease(Mathf.Clamp01((t-.58f)/.42f));
            Color gold=new Color32(255,215,95,255);
            Color halo=gold;halo.a=.32f*fade;
            Fill(Around(new Vector2(72,20),76),halo,glow);
            if(trophyIcon!=null)AccentIcon(Around(new Vector2(72,24),23+9*Mathf.Sin(Mathf.PI*t)),trophyIcon,fade);
            DrawFxFragments(new Vector2(180,61),gold,t,24,110,5,true);
            Label(new Rect(95,48,170,26),T("New best!","Новый рекорд!"),TextStyle(15,gold,FontWeight.Black),fade);
        }
        private TypeStyle TextStyle(int size,Color color,bool bold=false)=>TextStyle(size,color,bold?FontWeight.Bold:FontWeight.Regular);
        private TypeStyle TextStyle(int size,Color color,FontWeight weight)=>new TypeStyle{size=size,color=color,weight=weight};
        private Font ResolveFont(TypeStyle style,string value)
        {
            Font font=style.weight==FontWeight.Black?blackFont:style.weight==FontWeight.Bold?boldFont:style.weight==FontWeight.Medium?mediumFont:uiFont;
            // Keep unsupported symbols (such as the achievement checkmark) visible.
            foreach(char glyph in value)
                if(!char.IsControl(glyph)&&!char.IsWhiteSpace(glyph)&&!font.HasCharacter(glyph)&&fallbackFont.HasCharacter(glyph))return fallbackFont;
            return font;
        }
        private FontStyle ResolveFontStyle(Font font,TypeStyle style)=>
            font==fallbackFont&&(style.weight==FontWeight.Bold||style.weight==FontWeight.Black)?FontStyle.Bold:FontStyle.Normal;
        private void Navigate(Page next)
        {
            if(page!=next)ReleaseOtherGame(page);
            settingsOpen=false;drawingSettings=false;settingsFirstButton=int.MaxValue;
            confirmNewOpen=confirmFromSettings=false;
            studioHintTransform=null;
            InvalidatePopupBlur();
            redraw=true;
            ResetOrbitGesture();source=hover=activeFinger=-1;ResetFeel();page=next;nextAtmosphereFrame=0;pageEntered=Time.unscaledTime;pageRevision++;clickedButton=-1;
            endInputLocked=next==Page.End;
            if(endInputLocked)foreach(var button in uiButtons)button.interactable=false;
            SnapTheme();
        }
        private static Sprite PanelSprite(Texture2D texture)
        {
            float scale=texture.width/128f;
            return Sprite.Create(texture,new Rect(0,0,texture.width,texture.height),new Vector2(.5f,.5f),200*scale,0,SpriteMeshType.FullRect,new Vector4(30,30,30,30)*scale);
        }
        private void Rounded(Rect r,Color color,float cornerScale=1f,Relief relief=Relief.Flat)
        {
            if(r.width<=0||r.height<=0)return;
            var g=Pool(panels,ref panelCursor);Place(g.rectTransform,r);
            var sprite=relief==Relief.Raised?raisedSprite:relief==Relief.Recessed?recessedSprite:roundedSprite;
            if(g.sprite!=sprite)g.sprite=sprite;if(g.type!=Image.Type.Sliced)g.type=Image.Type.Sliced;
            if(g.pixelsPerUnitMultiplier!=cornerScale)g.pixelsPerUnitMultiplier=cornerScale;if(g.color!=color)g.color=color;
        }
        private bool Action(Rect r,string label,bool primary=false,Color? face=null,int fontSize=17,Texture icon=null,bool silent=false,bool invisible=false)
        {
            Color buttonFace=face??(primary?Accent:drawingSettings&&page==Page.Play?GameplaySettingsButtonColor():ButtonColor);
            // One raised button style across every page, including compact icon buttons.
            if(!invisible)
            {
            float depth=Mathf.Clamp(r.height*.075f,2.5f,4f);
            // Solid side wall, no detached shadow or glossy bevel.
            if(drawingSettings&&!primary)buttonFace=Color.Lerp(buttonFace,Color.white,.09f);
            Color side=Color.Lerp(buttonFace,Color.black,drawingSettings?.48f:.23f);
            if(drawingSettings&&page==Page.Play)
            {
                Color window=Color.Lerp(themeCurrent.board,themeCurrent.cell,.55f);
                float luminance=.2126f*window.r+.7152f*window.g+.0722f*window.b;
                // Keep the side wall distinct from the actual window, not merely the face.
                float target=Mathf.Max(0f,luminance-.19f);
                float current=.2126f*side.r+.7152f*side.g+.0722f*side.b;
                if(luminance<.23f)
                {
                    side=Color.Lerp(window,Color.white,.22f);
                    if(!primary)buttonFace=Color.Lerp(side,Color.white,.24f);
                }
                else if(current>target)side*=target/Mathf.Max(.001f,current);
                depth=Mathf.Max(depth,4f);
            }
            side.a=buttonFace.a;
            Rounded(new Rect(r.x,r.y+depth,r.width,r.height-depth),side,.85f);
            Rounded(new Rect(r.x,r.y,r.width,r.height-depth),buttonFace,.85f,Relief.Flat);
            if(icon!=null)DrawRaisedIcon(Around(r.center,Mathf.Min(r.width,r.height)*.68f),primary?new Color32(22,58,56,255):Ink,icon);
            else Label(new Rect(r.x+6,r.y+2,r.width-12,r.height-4),label,TextStyle(fontSize,primary?new Color32(22,58,56,255):Ink,true));
            }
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
                button.onClick.AddListener(()=>{if((page==Page.End&&endInputLocked)||(settingsOpen&&captured<settingsFirstButton))return;clickedButton=captured;clickedPage=page;clickedRevision=pageRevision;});
                uiButtons.Add(button);
            }
            else button=uiButtons[id];
            if(!button.gameObject.activeSelf)button.gameObject.SetActive(true);
            button.interactable=(!settingsOpen||drawingSettings)&&(page!=Page.End||!endInputLocked);
            Place((RectTransform)button.transform,r);
            if(button.transform.GetSiblingIndex()!=drawOrder)button.transform.SetSiblingIndex(drawOrder);
            drawOrder++;
            if(button.interactable&&clickedButton==id&&clickedPage==page&&clickedRevision==pageRevision){clickedButton=-1;if(!silent)Play(buttonClip);return true;}
            return false;
        }
        private bool BackButton()
        {
            return Action(new Rect(45,592,270,48),T("Back","Назад"),false,ButtonColor,17);
        }
        private void NewRequest()
        {
            if(page!=Page.NestXO&&(page!=Page.Play||mode==Mode.Classic||InLesson))return;
            if(!hasSession&&page!=Page.Play&&page!=Page.NestXO){Restart();return;}
            confirmFromSettings=settingsOpen&&!confirmNewOpen;confirmNewOpen=true;settingsOpen=true;
            settingsFirstButton=int.MaxValue;pageRevision++;clickedButton=-1;redraw=true;
            foreach(var button in uiButtons)button.interactable=false;
        }
        private void Settings()
        {
            if(settingsOpen)return;
            if(page==Page.Play){source=hover=activeFinger=-1;returning=null;trailCount=0;Persist();}
            settingsOpen=true;settingsFirstButton=int.MaxValue;pageRevision++;clickedButton=-1;redraw=true;
            foreach(var button in uiButtons)button.interactable=false;
        }
        private void CloseSettings()
        {
            settingsOpen=false;settingsFirstButton=int.MaxValue;pageRevision++;clickedButton=-1;redraw=true;
            InvalidatePopupBlur();
            foreach(var button in uiButtons)button.interactable=false;
        }
        private void Card(Rect r,Color color)
        {
            Rounded(r,color,1.1f,Relief.Raised);
        }
        private void DrawNestedMark(Vector2 center,float size,float angle=0,float spread=0)
        {
            // A single recognizable concentric Nest Pop emblem, not a polyomino.
            for(int n=3;n>=0;n--)
            {
                float rotation=angle+(3-n)*spread;
                Fill(Around(center,size),Color.white,sprites[(int)Shape.Square,n]);
                var tr=images[imageCursor-1].rectTransform;
                tr.pivot=new Vector2(.5f,.5f);
                tr.anchoredPosition=new Vector2(center.x,-VisualY(center.y));
                tr.localRotation=Quaternion.Euler(0,0,rotation);
            }
        }
        private void UpdateStudioHintMotion()
        {
            float offset=reducedEffects?0f:2f*Mathf.Sin(Time.unscaledTime*2.4f);
            var position=new Vector2(174,-VisualY(667+offset));
            if(studioHintTransform.anchoredPosition!=position)studioHintTransform.anchoredPosition=position;
        }
        private void DrawStudioFooter()
        {
            Color white=new Color32(244,247,252,255);
            Color gold=new Color32(255,209,75,255);
            const string name="G3R";
            for(int i=0;i<name.Length;i++)
                Label(new Rect(148+i*21,609,22,25),name[i].ToString(),TextStyle(23,i==1?gold:white,FontWeight.Black));
            const string subtitle="Studio";
            for(int i=0;i<subtitle.Length;i++)
                Label(new Rect(148+i*10.5f,635,10.5f,13),subtitle[i].ToString(),TextStyle(9,white,FontWeight.Medium));
            var hintColor=Color.white;
            Label(new Rect(174,667,85,18),T("*click*","*клик*"),TextStyle(8,hintColor,true));
            studioHintTransform=texts[textCursor-1].rectTransform;
            studioHintTransform.localRotation=Quaternion.Euler(0,0,38);
            UpdateStudioHintMotion();
            if(Action(new Rect(135,601,157,58),"",invisible:true))Navigate(Page.NestXO);
        }

        // Independent, session-only endless tic-tac-toe Easter egg.
        private readonly int[] xoBoard=new int[9];
        private static readonly int[,] XoLines={{0,1,2},{3,4,5},{6,7,8},{0,3,6},{1,4,7},{2,5,8},{0,4,8},{2,4,6}};
        private int xoWins,xoLosses,xoWinner;
        private readonly List<int> xoPlayer=new List<int>(3),xoBot=new List<int>(3);
        private readonly int[] xoDestroyed={-1,-1};
        private readonly float[] xoDestroyedAt={-10f,-10f};
        private const float XoBurstDuration=.55f;
        private float xoBotAt=-1;
        private bool xoBotPending;
        private void ResetNestXO()
        {
            System.Array.Clear(xoBoard,0,9);xoPlayer.Clear();xoBot.Clear();
            for(int i=0;i<2;i++){xoDestroyed[i]=-1;xoDestroyedAt[i]=-10f;}
            xoWinner=0;xoBotPending=false;xoBotAt=-1;redraw=true;
        }
        private static bool XoWon(int[] board,int side)
        {
            for(int i=0;i<8;i++)
                if(board[XoLines[i,0]]==side&&board[XoLines[i,1]]==side&&board[XoLines[i,2]]==side)return true;
            return false;
        }
        private void XoMove(int cell,int side)
        {
            if(xoBoard[cell]!=0||xoWinner!=0)return;
            var order=side==1?xoPlayer:xoBot;
            if(order.Count==3)
            {
                int old=order[0];order.RemoveAt(0);xoBoard[old]=0;
                xoDestroyed[side-1]=old;xoDestroyedAt[side-1]=Time.unscaledTime;Play(clearClip);
            }
            xoBoard[cell]=side;order.Add(cell);
            if(XoWon(xoBoard,side)){xoWinner=side;if(side==1)xoWins++;else xoLosses++;}
            redraw=true;
        }
        private int XoChoose()
        {
            // Casual opponent: sometimes misses tactics instead of playing perfectly.
            var free=new List<int>();
            for(int i=0;i<9;i++)if(xoBoard[i]==0)free.Add(i);
            if(free.Count==0)return -1;
            float decision=UnityEngine.Random.value;
            if(decision<.35f)return free[UnityEngine.Random.Range(0,free.Count)];
            bool defend=decision>=.55f;
            int bestValue=int.MinValue;var choices=new List<int>();
            for(int i=0;i<9;i++)
            {
                if(xoBoard[i]!=0)continue;
                var board=(int[])xoBoard.Clone();
                if(xoBot.Count==3)board[xoBot[0]]=0;
                board[i]=2;
                int value=i==4?3:i%2==0?2:1;
                if(XoWon(board,2))value+=1000;
                else if(defend)for(int j=0;j<9;j++)
                {
                    if(board[j]!=0)continue;
                    var reply=(int[])board.Clone();
                    if(xoPlayer.Count==3)reply[xoPlayer[0]]=0;
                    reply[j]=1;
                    if(XoWon(reply,1))value-=100;
                }
                if(value>bestValue){choices.Clear();bestValue=value;}
                if(value==bestValue)choices.Add(i);
            }
            return choices.Count==0?-1:choices[UnityEngine.Random.Range(0,choices.Count)];
        }
        private void TickNestXO()
        {
            if(!xoBotPending||Time.unscaledTime<xoBotAt)return;
            xoBotPending=false;int cell=XoChoose();if(cell>=0)XoMove(cell,2);redraw=true;
        }
        private void DrawXoShapeBurst(Vector2 center,string glyph,float t)
        {
            if(reducedEffects)return;
            const int count=12;
            float travel=Ease(t),fade=(1-t)*(1-t);
            for(int j=0;j<count;j++)
            {
                float angle=j*Mathf.PI*2/count-Mathf.PI*.5f;
                Vector2 dir=new Vector2(Mathf.Cos(angle),Mathf.Sin(angle));
                float reach=(29+40*travel)*(.82f+.18f*(j%3));
                Vector2 pos=center+dir*reach+Vector2.down*(-14*t*t);
                float size=(24+4*(j%3))*(1-.65f*t);
                Color tint=Colors[j%4];tint.a=fade*.9f;
                float tilt=j*31+(j%2==0?1:-1)*t*100;
                Label(Around(pos,size*1.5f),glyph,TextStyle(Mathf.Max(8,Mathf.RoundToInt(size)),tint,FontWeight.Regular),1,true);
                var tr=texts[textCursor-1].rectTransform;
                tr.pivot=new Vector2(.5f,.5f);
                tr.anchoredPosition=new Vector2(pos.x,-VisualY(pos.y));
                tr.localRotation=Quaternion.Euler(0,0,tilt);
            }
        }
        private void DrawNestXO()
        {
            Color pink=new Color32(255,112,161,255),blue=new Color32(63,206,244,255),gold=new Color32(255,209,75,255);
            DrawWordmark(new Vector2(180,78),.90f,1,xo:true);
            Label(new Rect(15,133,330,24),T("Endless tic-tac-toe","Бесконечные крестики-нолики"),heading);
            Card(new Rect(36,174,140,61),Surface);Card(new Rect(184,174,140,61),Surface);
            Label(new Rect(36,178,140,20),T("YOU","ТЫ"),TextStyle(12,Accent,true));
            Label(new Rect(36,198,140,31),Number(xoWins),TextStyle(26,Ink,true));
            Label(new Rect(184,178,140,20),T("BOT","БОТ"),TextStyle(12,pink,true));
            Label(new Rect(184,198,140,31),Number(xoLosses),TextStyle(26,Ink,true));
            string status=xoWinner==1?T("You win!","Ты победил!"):xoWinner==2?T("Bot wins!","Бот победил!"):xoBotPending?T("Bot is thinking...","Бот думает..."):T("Your turn","Твой ход");
            Label(new Rect(15,244,330,30),status,TextStyle(21,xoWinner==2?pink:Accent,true));
            Rounded(new Rect(36,285,288,288),Surface,.85f,Relief.Recessed);
            for(int i=0;i<9;i++)
            {
                var r=new Rect(45+(i%3)*92,294+(i/3)*92,86,86);
                Rounded(r,ButtonColor,.85f,Relief.Raised);
                int mark=xoBoard[i];
                if(mark!=0)
                {
                    Color tint=mark==1?blue:pink;
                    var order=mark==1?xoPlayer:xoBot;
                    bool oldest=xoWinner==0&&order.Count==3&&order[0]==i;
                    float opacity=oldest?.55f:1f;
                    Label(new Rect(r.x,r.y-1,r.width,r.height),mark==1?"X":"O",TextStyle(57,new Color(.20f,.10f,.10f,.8f),FontWeight.Black),opacity);
                    Label(new Rect(r.x,r.y-5,r.width,r.height),mark==1?"X":"O",TextStyle(57,tint,FontWeight.Black),opacity);
                }
                if(Action(r,"",silent:true,invisible:true)&&mark==0&&!xoBotPending&&xoWinner==0)
                {
                    XoMove(i,1);Play(placeClip);
                    if(xoWinner==0){xoBotPending=true;xoBotAt=Time.unscaledTime+.32f;}
                    // Stop drawing after a state change; the following frame refreshes all cells.
                    return;
                }
            }
            for(int side=0;side<2;side++)
            {
                int cell=xoDestroyed[side];float age=Time.unscaledTime-xoDestroyedAt[side];
                if(cell<0||age>=XoBurstDuration||reducedEffects)continue;
                float t=Mathf.Clamp01(age/XoBurstDuration),p=Ease(t);
                Vector2 center=new Vector2(88+(cell%3)*92,337+(cell/3)*92);
                Color tint=side==0?blue:pink;
                Color halo=tint;halo.a=.25f*(1-t);
                Fill(Around(center,55+75*p),halo,glow);
                if(age<.18f)
                {
                    float q=age/.18f;
                    Label(Around(center,86*(1-Ease(q))),side==0?"X":"O",TextStyle(Mathf.Max(1,Mathf.RoundToInt(57*(1-Ease(q)))),tint,FontWeight.Black),1-q);
                }
                DrawFxRing(center,18+48*p,tint,.8f*(1-t),20);
                DrawXoShapeBurst(center,side==0?"X":"O",t);
            }
            Label(new Rect(18,575,324,20),T("Your oldest mark breaks before the fourth.","Четвёртый знак разрушает самый старый."),TextStyle(11,Muted));
            if(Action(new Rect(36,603,140,42),xoWinner==0?T("Restart","Заново"):T("Next round","Ещё раунд"),true,null,15)){if(xoWinner==0)NewRequest();else ResetNestXO();}
            if(Action(new Rect(184,603,140,42),T("Back","Назад"),false,null,15))Navigate(Page.Home);
        }

        private void DrawStudioWordmark(float time)
        {
            // Independent, flat studio identity: the signature gold 3 is part of the name.
            float alpha=Ease(Mathf.Clamp01(time/.24f));
            float rise=7*(1-alpha);
            Color white=new Color32(244,247,252,255);
            Color gold=new Color32(255,209,75,255);
            const string name="G3R";
            float[] centers={111,180,249};
            for(int i=0;i<name.Length;i++)
                Label(new Rect(centers[i]-44,269+rise,88,84),name[i].ToString(),
                    TextStyle(88,i==1?gold:white,FontWeight.Black),alpha);
            const string subtitle="Studio";
            for(int i=0;i<subtitle.Length;i++)
                Label(new Rect(111+i*23,357+rise,23,26),subtitle[i].ToString(),
                    TextStyle(17,white,FontWeight.Medium),alpha);
        }
        private static readonly Color32[] LogoColors={
            new Color32(255,199,43,255),new Color32(57,207,250,255),
            new Color32(255,107,153,255),new Color32(255,178,52,255),
            new Color32(107,232,174,255),new Color32(179,136,255,255),new Color32(57,207,250,255)};
        private static readonly float[] LogoOffsets={-83,-28,28,83,-59,0,59}, XoLogoOffsets={-145,-89,-33,23,92,148};
        private static readonly float[] LogoTilt={-7,2,-3,7,-6,3,-3};
        private static readonly float[] LogoLift={3,-3,-3,3,3,-3,2};
        private void LogoGlyph(Rect rect,string glyph,Color color,float tilt,float scale=1)
        {
            Label(rect,glyph,TextStyle(Mathf.Max(8,Mathf.RoundToInt(76*scale)),color,FontWeight.Black),1,true);
            var tr=texts[textCursor-1].rectTransform;
            tr.pivot=new Vector2(.5f,.5f);
            tr.anchoredPosition=new Vector2(rect.center.x,-VisualY(rect.center.y));
            tr.localRotation=Quaternion.Euler(0,0,tilt);
        }
        private void DrawHomeWordmark() => DrawWordmark(new Vector2(180,166),1,1);
        private void DrawWordmark(Vector2 center,float scale,float alpha,float phase=-1,bool xo=false)
        {
            // NEST / POP: compact two-line wordmark with the original extruded style.
            string name=xo?"NESTXO":"NESTPOP";
            float[] offsets=xo?XoLogoOffsets:LogoOffsets;
            for(int i=0;i<name.Length;i++)
            {
                float rowScale=xo||i<4?1f:1.04f;
                float letterScale=scale*rowScale,letterAlpha=alpha,tilt=LogoTilt[i],lift=0;
                bool compact=scale<.7f;
                if(compact)tilt*=.6f;
                if(phase>=0)
                {
                    float enter=Mathf.Clamp01((phase-i*.042f)/.23f);
                    float exit=Mathf.Clamp01((phase-.69f-i*.018f)/.22f);
                    letterAlpha=alpha*Ease(enter)*(1-Ease(exit));
                    if(letterAlpha<=.001f)continue;
                    letterScale=scale*rowScale*(.55f+.45f*Bounce(enter))*(1-.18f*exit);
                    lift=42*(1-Ease(enter))-38*Ease(exit);
                    tilt+=(i%2==0?1:-1)*24*(1-Ease(enter))+12*exit;
                }
                // Gentle independent bobbing; the extrusion and decorations follow the glyph.
                if(!reducedEffects)lift+=2.2f*scale*Mathf.Sin(Time.unscaledTime*2.2f+i*.85f);
                var face=new Rect(center.x+offsets[i]*scale-32*letterScale,
                    center.y+(LogoLift[i]+(xo?0:i<4?-31:35))*scale-56*letterScale+lift,64*letterScale,112*letterScale);
                Color color=LogoColors[i];color.a=letterAlpha;
                int layers=compact?5:9;
                for(int depth=layers;depth>=1;depth--)
                {
                    var layer=face;layer.y+=depth*letterScale;layer.x+=depth*(compact?.18f:.23f)*letterScale;
                    Color side=Color.Lerp(color*.48f,color*.77f,1-depth/(float)layers);side.a=letterAlpha;
                    LogoGlyph(layer,name[i].ToString(),side,tilt,letterScale);
                }
                LogoGlyph(face,name[i].ToString(),color,tilt,letterScale);
                if(i==1&&crownIcon!=null)
                {
                    float angle=tilt*Mathf.Deg2Rad;
                    float x=5*letterScale,y=-49*letterScale;
                    var crown=face.center+new Vector2(x*Mathf.Cos(angle)+y*Mathf.Sin(angle),-x*Mathf.Sin(angle)+y*Mathf.Cos(angle));
                    int crownLayers=compact?3:7;
                    for(int depth=crownLayers;depth>=1;depth--)
                    {
                        Color goldSide=Color.Lerp(new Color(.43f,.25f,.045f,letterAlpha),new Color(.83f,.56f,.12f,letterAlpha),1-depth/(float)crownLayers);
                        Fill(Around(crown+new Vector2(depth*.23f,depth)*letterScale,(compact?26:31)*letterScale),goldSide,crownIcon);
                        images[imageCursor-1].rectTransform.localRotation=Quaternion.Euler(0,0,tilt);
                    }
                    Fill(Around(crown,(compact?26:31)*letterScale),new Color(1f,.82f,.29f,letterAlpha),crownIcon);
                    images[imageCursor-1].rectTransform.localRotation=Quaternion.Euler(0,0,tilt);
                }
                // The star balances the crown at the lower right of T.
                // Keep its position and extrusion attached to the animated glyph.
                if(i==name.Length-1&&sparkleIcon!=null)
                {
                    float angle=tilt*Mathf.Deg2Rad;
                    float x=24*letterScale,y=29*letterScale;
                    var tip=face.center+new Vector2(x*Mathf.Cos(angle)+y*Mathf.Sin(angle),-x*Mathf.Sin(angle)+y*Mathf.Cos(angle));
                    for(int depth=compact?2:4;depth>=1;depth--)
                    {
                        Fill(Around(tip+new Vector2(depth*.23f,depth)*letterScale,(compact?21:25)*letterScale),new Color(.58f,.39f,.08f,letterAlpha),sparkleIcon);
                        images[imageCursor-1].rectTransform.localRotation=Quaternion.Euler(0,0,tilt-15);
                    }
                    Fill(Around(tip,(compact?21:25)*letterScale),new Color(1f,.82f,.29f,letterAlpha),sparkleIcon);
                    images[imageCursor-1].rectTransform.localRotation=Quaternion.Euler(0,0,tilt-15);
                }
            }
        }
        private Color GameplaySettingsButtonColor()=>Color.Lerp(themeCurrent.cell,themeCurrent.background,.42f);
        private void CancelNewPopup()
        {
            bool restore=confirmFromSettings;confirmNewOpen=confirmFromSettings=false;
            if(restore){settingsFirstButton=int.MaxValue;pageRevision++;clickedButton=-1;redraw=true;foreach(var b in uiButtons)b.interactable=false;}
            else CloseSettings();
        }
        private void InvalidatePopupBlur()
        {
            popupBlurGeneration++;popupBlurPending=popupBlurReady=false;
            if(popupBlur!=null){Destroy(popupBlur);popupBlur=null;}
        }
        private System.Collections.IEnumerator CapturePopupBlur(int generation)
        {
            // Capture the fully rendered overlay UI, before drawing the modal.
            yield return new WaitForEndOfFrame();
            if(generation!=popupBlurGeneration||!settingsOpen)yield break;
            Texture2D full=null,result=null;
            RenderTexture previous=RenderTexture.active;
            try
            {
                int w=Mathf.Max(1,Mathf.RoundToInt(Screen.width/(Mathf.Max(.01f,canvasScale)*2f)));
                int h=Mathf.Max(1,Mathf.RoundToInt(Screen.height/(Mathf.Max(.01f,canvasScale)*2f)));
                // Read the displayed framebuffer in Texture2D coordinates.
                // Avoid render-target Blit orientation differences across graphics APIs.
                RenderTexture.active=null;
                full=new Texture2D(Screen.width,Screen.height,TextureFormat.RGBA32,false);
                full.ReadPixels(new Rect(0,0,Screen.width,Screen.height),0,0,false);
                var source=full.GetPixels32();
                int sw=full.width,sh=full.height;
                var pixels=new Color32[w*h];var tmp=new Color32[pixels.Length];
                for(int y=0;y<h;y++)for(int x=0;x<w;x++)
                {
                    float sx=(x+.5f)*sw/w-.5f,sy=(y+.5f)*sh/h-.5f;
                    int x0=Mathf.Clamp(Mathf.FloorToInt(sx),0,sw-1),y0=Mathf.Clamp(Mathf.FloorToInt(sy),0,sh-1);
                    int x1=Mathf.Min(x0+1,sw-1),y1=Mathf.Min(y0+1,sh-1);
                    float fx=Mathf.Clamp01(sx-x0),fy=Mathf.Clamp01(sy-y0);
                    pixels[y*w+x]=Color32.Lerp(Color32.Lerp(source[y0*sw+x0],source[y0*sw+x1],fx),
                        Color32.Lerp(source[y1*sw+x0],source[y1*sw+x1],fx),fy);
                }
                // Separable five-tap Gaussian, at half logical resolution.
                BlurPopupPixels(pixels,tmp,w,h,true);
                BlurPopupPixels(tmp,pixels,w,h,false);
                result=new Texture2D(w,h,TextureFormat.RGBA32,false);
                result.SetPixels32(pixels);result.filterMode=FilterMode.Bilinear;result.wrapMode=TextureWrapMode.Clamp;
                result.Apply(false,!keepBakePixels);
                popupBlur=result;result=null;
            }
            catch(System.Exception ex){Debug.LogWarning("Nest Pop popup blur: "+ex.Message);}
            finally
            {
                RenderTexture.active=previous;
                if(full!=null)Destroy(full);
                if(result!=null)Destroy(result);
            }
            popupBlurPending=false;popupBlurReady=true;redraw=true;
        }
        private static void BlurPopupPixels(Color32[] src,Color32[] dst,int w,int h,bool horizontal)
        {
            for(int y=0;y<h;y++)for(int x=0;x<w;x++)
            {
                int r=0,g=0,b=0;
                for(int k=-2;k<=2;k++)
                {
                    int weight=k==0?6:Mathf.Abs(k)==1?4:1;
                    int sx=horizontal?Mathf.Clamp(x+k,0,w-1):x;
                    int sy=horizontal?y:Mathf.Clamp(y+k,0,h-1);
                    Color32 c=src[sy*w+sx];r+=c.r*weight;g+=c.g*weight;b+=c.b*weight;
                }
                dst[y*w+x]=new Color32((byte)(r/16),(byte)(g/16),(byte)(b/16),255);
            }
        }
        private void DrawPopupBackdrop()
        {
            float width=Screen.width/canvasScale,height=Screen.height/canvasScale;
            var rect=new Rect(-root.anchoredPosition.x/canvasScale,root.anchoredPosition.y/canvasScale-extraHeight*(page==Page.Play?.20f:.5f),width,height);
            if(popupBlur!=null)Fill(rect,Color.white,popupBlur);
            Fill(rect,new Color(0,0,0,.88f),Texture2D.whiteTexture);
        }
        private void DrawNewPopup()
        {
            drawingSettings=true;settingsFirstButton=buttonCursor;
            DrawPopupBackdrop();
            bool paused=page==Page.Play;
            const float height=218;float top=(660-height)*.5f+(paused?extraHeight*.30f:0);
            Color face=paused?Color.Lerp(themeCurrent.board,themeCurrent.cell,.55f):Surface;
            Color shadow=paused?Color.Lerp(themeCurrent.board,Color.black,.30f):new Color32(47,30,27,255);
            Color button=paused?GameplaySettingsButtonColor():ButtonColor;
            Rounded(new Rect(24,top+5,312,height),shadow,1f);Card(new Rect(24,top,312,height),face);
            Label(new Rect(42,top+12,248,42),T("Start over?","Начать заново?"),TextStyle(25,Ink,true));
            if(Action(new Rect(289,top+12,34,34),"",false,button,icon:closeIcon)){CancelNewPopup();drawingSettings=false;return;}
            Label(new Rect(40,top+61,280,42),T("Current game will be replaced.","Текущая партия будет потеряна."),caption);
            if(Action(new Rect(55,top+116,250,42),T("Restart","Начать заново"),true))
            {
                if(page==Page.NestXO){confirmNewOpen=confirmFromSettings=false;CloseSettings();ResetNestXO();}else Restart();
                drawingSettings=false;return;
            }
            if(Action(new Rect(55,top+166,250,36),T("Cancel","Отмена"),false,button)){CancelNewPopup();drawingSettings=false;return;}
            drawingSettings=false;
        }
        private void DrawSettingsPopup()
        {
            if(!popupBlurReady)
            {
                if(!popupBlurPending){popupBlurPending=true;StartCoroutine(CapturePopupBlur(popupBlurGeneration));}
                return;
            }
            if(confirmNewOpen){DrawNewPopup();return;}
            drawingSettings=true;settingsFirstButton=buttonCursor;
            // Cover the complete display, including safe-area margins.
            DrawPopupBackdrop();
            bool paused=page==Page.Play;
            bool canRestart=paused&&mode!=Mode.Classic&&!InLesson;
            float height=paused?(canRestart?386:333):227,top=(660-height)*.5f;
            if(paused)top+=extraHeight*.30f;
            Color popupFace=paused?Color.Lerp(themeCurrent.board,themeCurrent.cell,.55f):Surface;
            Color popupShadow=paused?Color.Lerp(themeCurrent.board,Color.black,.30f):new Color32(47,30,27,255);
            Color popupButton=paused?GameplaySettingsButtonColor():ButtonColor;
            Rounded(new Rect(24,top+5,312,height),popupShadow,1f);
            Card(new Rect(24,top,312,height),popupFace);
            Label(new Rect(62,top+15,236,42),T("Settings","Настройки"),menuTitle);
            if(Action(new Rect(289,top+12,34,34),"",false,popupButton,icon:closeIcon)){CloseSettings();drawingSettings=false;return;}
            if(Action(new Rect(62,top+72,56,56),"",sound,null,icon:sound?soundOnIcon:soundOffIcon,silent:true))
            {sound=!sound;if(!sound){if(audioSource!=null)audioSource.Stop();}else {
                if(audioSource==null)BuildAudio();
                Play(buttonClip);}PlayerPrefs.SetInt("nestpop.sound",sound?1:0);PlayerPrefs.Save();}
            if(Action(new Rect(152,top+72,56,56),"",vibration,null,icon:vibration?vibrationOnIcon:vibrationOffIcon))
            {vibration=!vibration;PlayerPrefs.SetInt("nestpop.vibration",vibration?1:0);PlayerPrefs.Save();if(vibration)ShortHaptic(true);}
            if(Action(new Rect(242,top+72,56,56),russian?"Ru":"En",false,popupButton,22))
            {russian=!russian;PlayerPrefs.SetInt("nestpop.ru",russian?1:0);PlayerPrefs.Save();}
            Label(new Rect(46,top+132,88,23),T("Sound","Звук"),caption);
            Label(new Rect(136,top+132,88,23),T("Vibration","Вибрация"),caption);
            Label(new Rect(226,top+132,88,23),T("Language","Язык"),caption);
            if(Action(new Rect(55,top+166,250,42),T("Effects: ","Эффекты: ")+(reducedEffects?T("Reduced","Меньше"):T("Full","Полные"))))
            {reducedEffects=!reducedEffects;SaveComfort();}
            if(paused&&Action(new Rect(55,top+219,250,42),T("Reset theme","Сбросить тему"),silent:true)) {ResetCurrentTheme();drawingSettings=false;return;}
            if(canRestart&&Action(new Rect(55,top+272,250,42),T("Restart","Начать заново"))) {NewRequest();drawingSettings=false;return;}
            if(paused&&Action(new Rect(55,top+(canRestart?325:272),250,42),T("Main menu","Главное меню"))) {ExitToHome();drawingSettings=false;return;}
            drawingSettings=false;
        }
        private void DrawMenu()
        {
            if(page==Page.Studio)
            {
                float t=Time.unscaledTime-pageEntered;
                DrawStudioWordmark(t);
                return;
            }
            if(page==Page.Splash)
            {
                float t=Time.unscaledTime-pageEntered;
                DrawWordmark(new Vector2(180,116),.90f,1);
                float turns=t/.85f;
                float phase=turns-Mathf.Floor(turns);
                float turn=Mathf.Floor(turns)*90+90*Ease(Mathf.Clamp01(phase/.68f));
                float spread=8*Mathf.Sin(Mathf.PI*Mathf.Clamp01(phase/.68f));
                var center=new Vector2(180,332-7*Mathf.Sin(phase*Mathf.PI));
                DrawNestedMark(center,122,turn,spread);
                Label(new Rect(0,438,360,38),T("Loading...","Загрузка..."),TextStyle(20,Ink,FontWeight.Medium));
                return;
            }
            if(page==Page.Home)
            {
                if(Action(new Rect(308,9,38,38),"",false,ButtonColor,17,gear))Settings();
                // The wordmark is the only hero element on the home screen.
                DrawHomeWordmark();
                
                IconLabel(new Rect(24,272,312,30),T("Personal best","Личный рекорд"),smallCaps,trophyIcon,24);
                Label(new Rect(0,302,360,36),Number(best),TextStyle(29,Ink,FontWeight.Medium));
                if(Action(new Rect(42,350,276,60),hasSession?T("Continue","Продолжить"):T("Play","Играть"),true,null,25))
                {if(!tutorialDone)BeginTutorial();else if(hasSession)Navigate(Page.Play);else Restart();return;}
                if(Action(new Rect(42,424,276,54),T("Game modes","Режимы игры"),false,ButtonColor,21)){Navigate(Page.Modes);return;}
#if UNITY_EDITOR
                if(Action(new Rect(42,491,276,42),T("Other games","Другие игры"),false,ButtonColor,18)){Persist();Navigate(Page.OtherGames);return;}
#endif
#if UNITY_EDITOR
                const float secondaryMenuY=548;
#else
                const float secondaryMenuY=491;
#endif
                if(Action(new Rect(42,secondaryMenuY,134,42),T("Statistics","Статистика"),false,ButtonColor,15)){statsReturn=Page.Home;Navigate(Page.Statistics);return;}
                if(Action(new Rect(184,secondaryMenuY,134,42),T("Achievements","Достижения"),false,ButtonColor,14)){achievementPage=0;Navigate(Page.Achievements);return;}
                DrawStudioFooter();
                return;
            }
            if(page==Page.OtherGames||page==Page.OrbitPop||page==Page.LayerPop){DrawOtherGames();return;}
            if(page==Page.NestXO){DrawNestXO();return;}
            if(page==Page.Modes)DrawWordmark(new Vector2(180,70),.86f,1);
            else if(page!=Page.End)DrawWordmark(new Vector2(180,49),.64f,1);
            if(page==Page.Modes)
            {
                Label(new Rect(0,153,360,44),T("Game modes","Режимы игры"),menuTitle);
                Card(new Rect(24,204,312,166),Surface);
                
                IconLabel(new Rect(32,213,296,30),T("Puzzles","Головоломки"),heading,puzzleIcon,27);
                Label(new Rect(32,247,296,32),T("Completed: ","Пройдено: ")+Number(dailyWins),smallCaps);
                Label(new Rect(32,277,296,28),T("Clear the board · Fixed pieces","Очисти поле · Фиксированные фигуры"),caption);
                if(Action(new Rect(42,313,276,43),puzzleSession?T("Continue","Продолжить"):T("Start puzzle","Начать"),true))StartChallenge(Mode.Daily);
                Card(new Rect(24,392,312,150),Surface);
                
                IconLabel(new Rect(32,402,296,30),T("Sprint","Спринт")+" "+sprintLevel,heading,boltIcon,27);
                Label(new Rect(32,439,296,32),Number(SprintGoal)+T(" pts · "," очков · ")+SprintDuration+T(" sec"," сек")+" · "+SprintLimit+T(" pieces"," фигур"),caption);
                if(Action(new Rect(42,485,276,43),sprintSession?T("Continue sprint","Продолжить спринт"):T("Start sprint","Начать спринт"),true))StartChallenge(Mode.Sprint);
                if(BackButton())Navigate(Page.Home);
            }
            else if(page==Page.Achievements)
            {
                string[] names=AchievementNames(),goals=AchievementGoals();
                long[] progress=AchievementProgress(),targets=AchievementTargets;
                int unlocked=0;for(int i=0;i<targets.Length;i++)if((achievementMask&(1<<i))!=0||progress[i]>=targets[i])unlocked++;
                IconLabel(new Rect(16,105,328,39),T("Achievements","Достижения"),menuTitle,medalIcon,29);
                Label(new Rect(0,144,360,23),T("Unlocked","Открыто")+" "+unlocked+" / "+targets.Length,TextStyle(15,Accent,true));
                const int perPage=4;
                int pages=(targets.Length+perPage-1)/perPage;
                for(int slot=0;slot<perPage;slot++)
                {
                    int i=achievementPage*perPage+slot;if(i>=targets.Length)break;
                    int y=174+slot*84;bool achieved=(achievementMask&(1<<i))!=0||progress[i]>=targets[i];
                    Card(new Rect(24,y,312,77),Surface);
                    if(achieved)Label(new Rect(30,y+7,44,55),"✓",TextStyle(25,Accent,true));
                    else AccentIcon(new Rect(40,y+21,24,24),medalIcon,.75f);
                    Label(new Rect(76,y+4,248,27),names[i],TextStyle(18,Ink,true));
                    Label(new Rect(76,y+29,248,22),goals[i]+" · "+Number(achieved?targets[i]:System.Math.Min(progress[i],targets[i]))+"/"+Number(targets[i]),TextStyle(12,Muted));
                    Rounded(new Rect(82,y+59,236,6),new Color(.19f,.11f,.12f,.65f),2f);
                    float ratio=achieved?1f:Mathf.Clamp01((float)progress[i]/targets[i]);
                    if(ratio>0)Rounded(new Rect(82,y+59,236*ratio,6),Accent,2f);
                }
                if(achievementPage>0&&Action(new Rect(24,527,72,42),"<")){achievementPage--;redraw=true;}
                Label(new Rect(100,527,160,42),(achievementPage+1)+" / "+pages,caption);
                if(achievementPage+1<pages&&Action(new Rect(264,527,72,42),">")){achievementPage++;redraw=true;}
                if(BackButton())Navigate(Page.Home);
            }
            else if(page==Page.Statistics)
            {
                IconLabel(new Rect(16,105,328,40),T("Statistics","Статистика"),menuTitle,statisticsIcon,29);
                int matches=stats.completed+stats.abandoned;
                string[] labels={T("Finished / abandoned","Завершено / прервано"),T("Average points","В среднем очков"),T("Max combo","Макс. комбо"),T("Cleared stacks","Собрано конструкций"),T("Play time (min)","Время игры (мин)")};
                string[] values={stats.completed+" / "+stats.abandoned,matches==0?"-":Number(stats.totalScore/matches,0),System.Math.Max(stats.maxCombo,stats.active?stats.current.combo:0).ToString(),(stats.totalClears+(stats.active?stats.current.clears:0)).ToString(),Number((stats.totalSeconds+(stats.active?stats.current.seconds:0))/60,1)};
                Card(new Rect(24,151,312,100),Surface);
                
                Label(new Rect(24,157,312,23),T("Personal best","Личный рекорд"),smallCaps);
                IconLabel(new Rect(36,181,288,60),Number(best),scoreStyle,trophyIcon,39,9);
                for(int i=0;i<labels.Length;i++)
                {
                    int x=24+i%2*160,y=260+i/2*105;
                    int width=i==4?312:152;
                    Card(new Rect(x,y,width,94),Surface);
                    Label(new Rect(x+3,y+10,width-6,25),labels[i],smallCaps);
                    Label(new Rect(x+3,y+38,width-6,44),values[i],metric);
                }
                if(BackButton())Navigate(statsReturn);
            }
            else if(page==Page.End)
            {
                DrawEndScreen();
            }
        }
        private System.Collections.IEnumerator PrewarmAchievements()
        {
            // Use the real renderer and physical font sizes; never show or activate a menu.
            // No frame is yielded while the temporary page is selected.
            for(int i=0;i<4;i++)
            {
                if(page!=Page.Splash)yield break;
                int savedPage=achievementPage;
                Page saved=page;
                imageCursor=panelCursor=textCursor=buttonCursor=drawOrder=0;
                try
                {
                    page=Page.Achievements;achievementPage=i;
                    DrawMenu();
                    FinishFrame();
                    Canvas.ForceUpdateCanvases();
                }
                finally
                {
                    page=saved;achievementPage=savedPage;
                    imageCursor=panelCursor=textCursor=buttonCursor=drawOrder=0;
                    DrawMenu();
                    FinishFrame();
                    redraw=true;
                }
                yield return null;
            }
        }
        private string[] AchievementNames(){return new string[]{T("First nest","Первое гнездо"),T("Collector","Коллекционер"),T("Nest expert","Мастер вложений"),T("Architect","Архитектор"),
                    T("Deep thinker","Стратег"),T("Master","Мастер"),T("Champion","Чемпион"),T("Legend","Легенда"),
                    T("Double clear","Двойной успех"),T("Five in a row","Пять подряд"),T("Unstoppable","Неудержимый"),T("Veteran","Ветеран"),
                    T("Puzzle solver","Решатель"),T("Puzzle expert","Знаток головоломок"),T("Sprinter","Спринтер"),T("Marathoner","Марафонец")};}
        private string[] AchievementGoals(){return new string[]{T("Clear stacks","Уничтожить фигуры"),T("Clear stacks","Уничтожить фигуры"),T("Clear stacks","Уничтожить фигуры"),T("Clear stacks","Уничтожить фигуры"),
                    T("High score","Рекорд"),T("High score","Рекорд"),T("High score","Рекорд"),T("High score","Рекорд"),
                    T("Best combo","Лучшее комбо"),T("Best combo","Лучшее комбо"),T("Best combo","Лучшее комбо"),T("Finish games","Завершить партии"),
                    T("Puzzles solved","Решено головоломок"),T("Puzzles solved","Решено головоломок"),T("Sprint wins","Победы спринта"),T("Sprint wins","Победы спринта")};}
        private long[] AchievementProgress(){long combo=System.Math.Max(stats.maxCombo,stats.active?stats.current.combo:0);
                return new long[]{Clears,Clears,Clears,Clears,best,best,best,best,combo,combo,combo,stats.completed,dailyWins,dailyWins,sprintWins,sprintWins};}
        private static readonly long[] AchievementTargets={1,50,250,1500,10000,50000,250000,1000000,2,5,12,100,5,50,5,50};
        private int UnlockedMask()
        {
            if(stats==null)return 0;
            var progress=AchievementProgress();int mask=0;
            for(int i=0;i<AchievementTargets.Length;i++)if(progress[i]>=AchievementTargets[i])mask|=1<<i;
            return mask;
        }
        private void CheckAchievements()
        {
            int mask=UnlockedMask(),fresh=mask&~achievementMask;
            achievementMask|=mask;
            for(int i=0;i<AchievementTargets.Length;i++)if((fresh&(1<<i))!=0)achievementQueue.Enqueue(i);
            if(fresh!=0)PlayerPrefs.SetInt("nestpop.achievement.mask",achievementMask);
        }
        private void DrawAchievementToast(float now)
        {
            if(activeAchievement>=0&&now-achievementAt>=2.8f)activeAchievement=-1;
            if(activeAchievement<0&&achievementQueue.Count>0){activeAchievement=achievementQueue.Dequeue();achievementAt=now;}
            if(activeAchievement<0)return;
            float age=now-achievementAt,opacity=Ease(age/.18f)*(1-Ease((age-2.5f)/.3f));
            float y=page==Page.Play?72:12;
            y-=reducedEffects?0:12*(1-opacity);
            Color bg=new Color32(82,51,43,255);bg.a=opacity;
            Rounded(new Rect(24,y,312,58),bg,1f,Relief.Raised);
            if(medalIcon!=null)AccentIcon(new Rect(36,y+12,32,32),medalIcon,opacity);
            Label(new Rect(76,y+4,244,20),T("Achievement unlocked","Достижение открыто"),TextStyle(11,new Color32(255,215,95,255),FontWeight.Bold),opacity);
            Label(new Rect(76,y+24,244,28),AchievementNames()[activeAchievement],TextStyle(19,Ink,true),opacity);
        }
        private string DurationText(float seconds)
        {
            int value=Mathf.Max(0,Mathf.FloorToInt(seconds));
            return (value/60).ToString("00")+":"+(value%60).ToString("00");
        }
        private void EndMetric(Rect r,string label,string value)
        {
            Label(new Rect(r.x,r.y,r.width,20),label,TextStyle(11,Muted,FontWeight.Medium));
            Label(new Rect(r.x,r.y+21,r.width,32),value,TextStyle(22,Ink,FontWeight.Bold));
        }
        private void DrawEndScreen()
        {
            bool classic=mode==Mode.Classic;
            bool success=mode==Mode.Sprint?sprintWon:mode==Mode.Daily&&game.DailySolved;
            float t=reducedEffects?1:Ease((Time.unscaledTime-pageEntered)/.85f);
            var summary=classic?(stats.lastFinished??new MatchRecord()):challengeSummary;
            DrawWordmark(new Vector2(180,49),.64f,1);
            Label(new Rect(12,104,336,43),classic?T("Game over","Игра окончена"):
                success?T("Victory!","Победа!"):T("Challenge ended","Испытание окончено"),TextStyle(28,Ink,true));
            Card(new Rect(24,156,312,280),Surface);
            IconLabel(new Rect(42,172,276,24),classic&&game.Score>0&&game.Score>=best?T("Personal best","Личный рекорд"):T("Final score","Итоговый счёт"),smallCaps,trophyIcon,20);
            Label(new Rect(40,197,280,72),Number(t>=1?game.Score:(long)(game.Score*(double)t)),TextStyle(54,Ink,FontWeight.Black));
            Label(new Rect(40,270,280,26),classic?T("Best  ","Рекорд  ")+Number(best):!success?T("Failed","Провалено"):mode==Mode.Sprint?T("Goal  ","Цель  ")+Number(SprintGoal):T("Solved","Решено"),TextStyle(15,!classic&&!success?new Color32(255,111,111,255):new Color32(255,215,146,255),FontWeight.Medium));
            Rounded(new Rect(44,304,272,1),new Color(1,1,1,.16f));
            EndMetric(new Rect(42,316,92,55),T("Best combo","Комбо"),"×"+summary.combo);
            EndMetric(new Rect(134,316,92,55),T("Cleared","Собрано"),Number(summary.clears));
            EndMetric(new Rect(226,316,92,55),T("Time","Время"),DurationText(summary.seconds));
            Label(new Rect(40,386,280,32),T("Moves: ","Ходов: ")+Number(summary.moves),caption);
            if(Action(new Rect(42,451,276,52),mode==Mode.Daily&&game.DailySolved?T("Next puzzle","Следующая задача"):mode==Mode.Sprint&&sprintWon?T("Next sprint","Следующий спринт"):T("Play again","Играть снова"),true,null,22)){Restart();return;}
            if(Action(new Rect(42,515,276,44),T("Share score","Поделиться результатом"))&&!sharing)StartCoroutine(ShareResult());
            if(Action(new Rect(42,571,276,44),T("Main menu","Главное меню"))){ExitToHome();return;}
            if(Time.unscaledTime-shareNoticeAt<2f)Label(new Rect(12,622,336,25),T("Result copied","Результат скопирован"),caption);
        }
        private System.Collections.IEnumerator ShareResult()
        {
            sharing=true;
            string message="Nest Pop - "+T("My score: ","Мой результат: ")+Number(game.Score)+" · G3R Studio";
            while(page==Page.End&&!reducedEffects&&Time.unscaledTime-pageEntered<.85f)yield return null;
            if(page!=Page.End){sharing=false;yield break;}
            yield return new WaitForEndOfFrame();
            byte[] png=null;
            Texture2D card=null;
            try
            {
                var safe=Screen.safeArea;float scale=canvasScale;
                int x=Mathf.RoundToInt(safe.x+(safe.width-360*scale)/2+18*scale);
                int y=Mathf.RoundToInt(safe.yMax-VisualY(442)*scale);
                int w=Mathf.Min(Screen.width-x,Mathf.RoundToInt(324*scale));
                int h=Mathf.Min(Screen.height-y,Mathf.RoundToInt(426*scale));
                if(x>=0&&y>=0&&w>0&&h>0){card=new Texture2D(w,h,TextureFormat.RGB24,false);card.ReadPixels(new Rect(x,y,w,h),0,0);card.Apply();png=card.EncodeToPNG();}
            }
            catch(System.Exception ex){Debug.LogWarning("Nest Pop card capture: "+ex.Message);}
            finally{if(card!=null)Destroy(card);}
            ShareNative(message,png);
            sharing=false;redraw=true;
        }
        private void ShareNative(string message,byte[] png)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using(var unity=new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using(var activity=unity.GetStatic<AndroidJavaObject>("currentActivity"))
                using(var intent=new AndroidJavaObject("android.content.Intent","android.intent.action.SEND"))
                using(var version=new AndroidJavaClass("android.os.Build$VERSION"))
                {
                    intent.Call<AndroidJavaObject>("setType","text/plain").Dispose();
                    intent.Call<AndroidJavaObject>("putExtra","android.intent.extra.TEXT",message).Dispose();
                    if(png!=null&&version.GetStatic<int>("SDK_INT")>=29)
                    {
                        try
                        {
                            using(var media=new AndroidJavaClass("android.provider.MediaStore$Images$Media"))
                            using(var collection=media.GetStatic<AndroidJavaObject>("EXTERNAL_CONTENT_URI"))
                            using(var resolver=activity.Call<AndroidJavaObject>("getContentResolver"))
                            using(var values=new AndroidJavaObject("android.content.ContentValues"))
                            {
                                values.Call("put","_display_name","NestPop_"+System.DateTime.UtcNow.Ticks+".png");
                                values.Call("put","mime_type","image/png");
                                values.Call("put","relative_path","Pictures/Nest Pop");
                                using(var uri=resolver.Call<AndroidJavaObject>("insert",collection,values))
                                {
                                    if(uri!=null)
                                    {
                                        try
                                        {
                                            using(var output=resolver.Call<AndroidJavaObject>("openOutputStream",uri)){output.Call("write",png);output.Call("close");}
                                            intent.Call<AndroidJavaObject>("putExtra","android.intent.extra.STREAM",uri).Dispose();
                                            intent.Call<AndroidJavaObject>("addFlags",1).Dispose();
                                            intent.Call<AndroidJavaObject>("setType","image/png").Dispose();
                                        }
                                        catch{resolver.Call<int>("delete",uri,null,null);throw;}
                                    }
                                }
                            }
                        }
                        catch(System.Exception ex){Debug.LogWarning("Nest Pop image sharing: "+ex.Message);}
                    }
                    using(var cls=new AndroidJavaClass("android.content.Intent"))
                    using(var chooser=cls.CallStatic<AndroidJavaObject>("createChooser",intent,T("Share score","Поделиться результатом")))
                        activity.Call("startActivity",chooser);
                }
                return;
            }
            catch(System.Exception ex){Debug.LogWarning("Nest Pop sharing: "+ex.Message);}
#endif
            if(png!=null)
                try{System.IO.File.WriteAllBytes(System.IO.Path.Combine(Application.persistentDataPath,"NestPop-score.png"),png);}catch(System.Exception){}
            GUIUtility.systemCopyBuffer=message;
            shareNoticeAt=Time.unscaledTime;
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
                if(settingsOpen)InvalidatePopupBlur();
                lastSafe=safe;lastWidth=Screen.width;lastHeight=Screen.height;
                extraHeight=Mathf.Max(0,safe.height/scale-660);
                root.anchoredPosition=new Vector2(safe.x+(safe.width-360*scale)/2,-(Screen.height-safe.yMax));
                root.localScale=new Vector3(scale,scale,1);
            }
            UpdateDragOverlay();
            bool themeAnimating=TickTheme(now);
            bool animating=(page==Page.OrbitPop&&OrbitAnimating())||(page==Page.NestXO&&!reducedEffects&&(now-xoDestroyedAt[0]<XoBurstDuration||now-xoDestroyedAt[1]<XoBurstDuration))||((page==Page.Play||page==Page.Home||page==Page.End)&&(activeAchievement>=0||achievementQueue.Count>0))||now-shareNoticeAt<2f||themeAnimating||now-pageEntered<.18f||page==Page.Studio||page==Page.Splash||(page==Page.End&&now-pageEntered<1.0f)||
                (page==Page.Play&&(ReturningNow()||now-moveTime<1f||now-trayTime<TrayEnterDuration+.12f||now-scoreTime<1.05f||now-comboCelebrateAt<1.15f||now-recordCelebrateAt<1.15f||source>=0||InLesson));
            bool menuTick=(page==Page.Play&&mode==Mode.Classic&&!InLesson&&recordCelebrated&&!reducedEffects||page==Page.Modes||(!reducedEffects&&(page==Page.Home||page==Page.End||page==Page.Statistics||page==Page.Achievements)))&&now>=nextMenuFrame;
            if(menuTick)nextMenuFrame=now+1f/30f;
            bool clicked=clickedButton>=0;
            // Only throttle settled gameplay and static optional-game selection/session pages.
            bool idleEligible=page==Page.Play||page==Page.OrbitPop||page==Page.LayerPop||page==Page.OtherGames;
            UpdateRenderPacing(now,!idleEligible||redraw||layoutChanged||clicked||animating||wasAnimating||menuTick||settingsOpen||popupBlurPending||Input.touchCount>0||Input.GetMouseButton(0)||Input.anyKeyDown);
            if(!redraw&&!layoutChanged&&!clicked&&!animating&&!wasAnimating&&!menuTick)return;
            redraw=clicked;wasAnimating=animating;
            imageCursor=panelCursor=textCursor=buttonCursor=drawOrder=0;
            pageGroup.alpha=1f;
            if(page==Page.Play && InLesson && moveTarget>=0 && Time.unscaledTime-moveTime>=.95f)
            {if(lesson==4)EndTutorial(true);else LoadLesson(lesson+1);}
            if(page==Page.Play && !InLesson && over && Time.unscaledTime-moveTime>=.85f)Navigate(Page.End);
            if(page!=Page.Play)
            {
                DrawMenu();if(page==Page.End||page==Page.Home)DrawAchievementToast(now);if(settingsOpen)DrawSettingsPopup();FinishFrame();return;
            }
            if(Action(new Rect(298,12,42,38),InLesson?"X":"",false,InLesson?ButtonColor:GameplaySettingsButtonColor(),17,InLesson?null:gear)){if(InLesson){EndTutorial(false);FinishFrame();return;}else if(!over)Settings();}
            if(!InLesson&&mode==Mode.Classic)
                IconLabel(new Rect(14,9,116,20),T("Best","Рекорд"),smallCaps,trophyIcon,18,4);
            else
                Label(new Rect(18,9,108,20),InLesson?T("Lesson","Урок"):mode==Mode.Sprint?T("Time left","Время"):T("Pieces left","Осталось"),smallCaps);
            Label(new Rect(14,29,116,29),InLesson?(lesson+1)+"/5":mode==Mode.Sprint?SprintClock:mode==Mode.Daily?game.DailyRemaining.ToString():Number(best),TextStyle(23,mode==Mode.Sprint&&sprintSeconds<=15?new Color32(255,111,111,255):themeCurrent.accent,FontWeight.Medium));
            if(mode!=Mode.Classic)Label(new Rect(126,14,164,30),mode==Mode.Daily?T("Puzzle","Задача")+" "+puzzleLevel:T("Sprint","Спринт")+" "+sprintLevel,TextStyle(20,Ink,true));
            if(mode==Mode.Daily)Label(new Rect(120,39,174,20),T("Clear the board","Очисти поле"),TextStyle(12,Muted));
            if(mode==Mode.Sprint)Label(new Rect(120,39,174,20),T("Goal ","Цель ")+Number(SprintGoal)+" · "+(SprintLimit-sprintMoves)+T(" left"," ост."),TextStyle(12,Muted));
            DrawScoreFeedback(now);
            if(game.Combo>1)
            {
                int tier=game.Combo>=15?3:game.Combo>=10?2:game.Combo>=5?1:0;
                float wave=reducedEffects?0:Mathf.Sin(Mathf.PI*Mathf.Clamp01((now-comboCelebrateAt)/.65f));
                Color gold=new Color32(255,216,99,255);
                if(tier>0&&!reducedEffects&&now-comboCelebrateAt<1.05f)
                {
                    float t=Mathf.Clamp01((now-comboCelebrateAt)/1.05f);
                    Color halo=gold;halo.a=.28f*(1-t);
                    Fill(new Rect(80,130,200,40),halo,glow);
                    DrawFxFragments(new Vector2(180,151),gold,t,6+tier*4,75+tier*14,3+tier,false);
                }
                Label(new Rect(0,138-3*wave,360,31),T("Combo ×","Комбо ×")+game.Combo,TextStyle(Mathf.RoundToInt(15+(9+tier*3)*wave),gold,true));
            }
            float shakeAge=now-moveTime-MoveDuration;
            float shake=!reducedEffects&&completed!=null&&clearCombo>=4&&shakeAge>=0&&shakeAge<.22f?Mathf.Sin(shakeAge*105)*Mathf.Min(3,clearCombo*.48f)*(1-shakeAge/.22f):0;
            Rounded(new Rect(10+shake,164,340,340),themeCurrent.board,1f,Relief.Recessed);
            for(int i=0;i<Game.BoardSize;i++)
            {
                Rect r=BoardRect(i);r.x+=shake;
                bool legalHover=hover==i&&Legal(i);
                Rounded(r,legalHover?Color.Lerp(themeCurrent.cell,themeCurrent.accent,.35f):themeCurrent.cell,2f,Relief.Recessed);
                var p=game.Board(i);
                if(p!=null && (i!=moveTarget||Time.unscaledTime-moveTime>=MoveDuration+.20f)) DrawPiece(p,r);
                if(legalHover)
                {
                    var ghost=p!=null?Piece.Join(Held(),p):Held();
                    if(ghost!=null&&ghost.Complete)
                    {
                        Color ready=new Color32(113,235,174,255);
                        float pulse=reducedEffects?1f:.75f+.25f*Mathf.Sin(now*8f);
                        Color halo=ready;halo.a=.28f*pulse;
                        Fill(r,halo,panel);
                        DrawPiece(ghost,r,.82f);
                    }
                    else DrawPiece(ghost,r,p!=null?.65f:.32f);
                }
                if(flash==i)
                {
                    float f=1-(Time.unscaledTime-flashTime)/0.5f;
                    if(f>0)Fill(r,new Color(.47f,.80f,.69f,f*.13f),panel);
                }
            }
            if(moveTarget>=0)DrawMotion(BoardRect(moveTarget));
            for(int i=0;i<Game.TraySize;i++)
            {
                Rect r=TrayRect(i);
                float appear=reducedEffects?1f:Mathf.Clamp01((now-trayTime-i*.06f)/TrayEnterDuration);
                if(source!=i&&!ReturningAt(i))
                {
                    Vector2 center=r.center+new Vector2(0,20*(1-Ease(appear)));
                    DrawPiece(game.Tray(i),Around(center,77*(.60f+.40f*Bounce(appear))),Ease(appear));
                }
            }
            if(InLesson)Label(new Rect(8,620+extraHeight*.30f,344,30),LessonHint(),caption);
            LessonGuide();
            DrawReturn();
            DrawDragTrail(now);
            DrawRecordFeedback(now);
            if(themeAnimating&&!reducedEffects&&!InLesson&&!over)
            {
                float phase=Mathf.Clamp01((now-themeChangedAt)/ThemeTransitionDuration);
                float opacity=Ease(phase/.16f)*(1-Ease((phase-.78f)/.22f));
                Fill(new Rect(0,-extraHeight*.20f,360,660+extraHeight),new Color(.12f,.07f,.06f,.34f*opacity),Texture2D.whiteTexture);
                DrawWordmark(new Vector2(180,334),1,1,phase);
            }
            DrawAchievementToast(now);
            // Drag is rendered independently above the board.
            if(settingsOpen)DrawSettingsPopup();
            FinishFrame();
        }
        private void FinishFrame()
        {
            for(int i=imageCursor;i<images.Count;i++)if(images[i].gameObject.activeSelf)images[i].gameObject.SetActive(false);
            for(int i=panelCursor;i<panels.Count;i++)if(panels[i].gameObject.activeSelf)panels[i].gameObject.SetActive(false);
            for(int i=textCursor;i<texts.Count;i++)if(texts[i].gameObject.activeSelf)texts[i].gameObject.SetActive(false);
            for(int i=buttonCursor;i<uiButtons.Count;i++)if(uiButtons[i].gameObject.activeSelf)uiButtons[i].gameObject.SetActive(false);
            clickedButton=-1;
        }
        private void OnDestroy()
        {
            UnityEngine.Rendering.OnDemandRendering.renderFrameInterval=1;
            Application.onBeforeRender -= RefreshDragBeforeRender;
            if(orbitDisc!=null)Destroy(orbitDisc);
            InvalidatePopupBlur();
            if(roundedSprite!=null)Destroy(roundedSprite);
            if(raisedSprite!=null)Destroy(raisedSprite);if(recessedSprite!=null)Destroy(recessedSprite);
            ReleaseGenerated(raisedTexture);ReleaseGenerated(recessedTexture);
            ReleaseGenerated(buttonReflection);


            ReleaseGenerated(menuGradient);
            ReleaseGenerated(atmosphereGrain);
            ReleaseGenerated(atmospherePattern);
            ReleaseGenerated(closeIcon);
            ReleaseGenerated(panel);
            ReleaseGenerated(glow);
            foreach(var t in sprites)ReleaseGenerated(t);
            if(audioSource!=null)audioSource.Stop();
            foreach(var clip in new[]{pickClip,placeClip,clearClip,returnClip,buttonClip})if(clip!=null)Destroy(clip);
            foreach(var clip in mergeClips)if(clip!=null)Destroy(clip);
        }
        private void OnApplicationQuit(){Persist();if(saveDue>=0)FlushSave();}
        private void OnApplicationFocus(bool focus){redraw=true;if(focus)ConfigureFramePacing();if(!focus){source=hover=activeFinger=-1;returning=null;clickedButton=-1;Persist();if(saveDue>=0)FlushSave();}}
        private void OnApplicationPause(bool paused){redraw=true;appPaused=paused;if(paused&&audioSource!=null)audioSource.Stop();if(paused){source=hover=activeFinger=-1;returning=null;clickedButton=-1;Persist();if(saveDue>=0)FlushSave();if(page==Page.Play&&!over&&!InLesson)Settings();}}
    }
}
