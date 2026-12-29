using UnityEngine;
using UnityEngine.UI;
using TMPro;
using UnityEngine.EventSystems;
using System.Collections.Generic;
using NestPop.Core;

namespace NestPop.Presentation
{
    // Procedural UI, no imported sprites or scene setup required.
    public sealed partial class Prototype : MonoBehaviour
    {
        private Game game;
#if UNITY_EDITOR
        [SerializeField] private bool logGeneratorTrays;
#endif
        [SerializeField, Tooltip("Enable startup timing and SDF text diagnostics for development builds.")] private bool logUiDiagnostics;
        private const string BakedFolder="NestPopGenerated/";
        private readonly HashSet<Texture2D> borrowedTextures=new HashSet<Texture2D>();
        private Texture2D LoadBaked(string name,System.Func<Texture2D> fallback)
        {
            // Experimental art is generated once at startup so old baked textures cannot mask it.
            if(name.StartsWith("shape_")||name=="raised"||name=="recessed"||name=="gradient")return fallback();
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
                BakeTexture(folder,"grain",MakeAtmosphereGrain());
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
        private int cachedSprintSecond=-1;
        private string cachedSprintClock;
        private string SprintClock { get {int s=Mathf.CeilToInt(Mathf.Max(0,sprintSeconds));if(s!=cachedSprintSecond){cachedSprintSecond=s;cachedSprintClock=(s/60).ToString("00")+":"+(s%60).ToString("00");}return cachedSprintClock;} }
        private bool sprintSession;
        private int dailyWins,sprintWins;
        private readonly SettingsManager settings=new SettingsManager();
        private bool reducedEffects {get=>settings.ReducedEffects;set=>settings.ReducedEffects=value;}
        private long themeResetScore;
        private string ThemeKey=>mode==Mode.Classic?"nestpop.theme.classic":mode==Mode.Daily?"nestpop.theme.puzzle":"nestpop.theme.sprint";
        private long MatchScore=>game==null?0:game.Score;
        private void LoadThemeProgress(bool fresh)
        {
            themeResetScore=0;
            if(!fresh&&long.TryParse(PlayerPrefs.GetString(ThemeKey+".resetScore","0"),out long savedScore))
                themeResetScore=System.Math.Max(0,System.Math.Min(savedScore,MatchScore));
            themeSeed=fresh?NewSessionSeed():unchecked((uint)PlayerPrefs.GetInt(ThemeKey+".seed",0));
            if(themeSeed==0)themeSeed=NewSessionSeed();
            SaveThemeProgress();
        }
        private void SaveThemeProgress()
        {
            PlayerPrefs.SetString(ThemeKey+".resetScore",themeResetScore.ToString(System.Globalization.CultureInfo.InvariantCulture));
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
        private readonly SaveManager saves=new SaveManager();
        private float saveDue=>saves.Due;
        private bool bootReady;
#if UNITY_WEBGL && !UNITY_EDITOR
        [System.Runtime.InteropServices.DllImport("__Internal")]
        private static extern void NestPopMenuReady();
        [System.Runtime.InteropServices.DllImport("__Internal")]
        private static extern void NestPopFrameQuality(double fps,double p95,int slow,int target);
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
            if(ms>2000f/Mathf.Clamp(Application.targetFrameRate,30,60))slowFrames++;
            double elapsed=now-frameWindow;
            if(elapsed<10)return;
            System.Array.Sort(frameSamples,0,frameCount);
            float p95=frameSamples[Mathf.Clamp(Mathf.CeilToInt(frameCount*.95f)-1,0,frameCount-1)];
            NestPopFrameQuality(frameCount/elapsed,p95,slowFrames,Mathf.Max(30,Application.targetFrameRate));
            frameCount=slowFrames=0;frameWindow=now;
        }
#endif
        private int activeFinger=-1;
        private float dragGrabY;
        private Vector2 DragLiftOffset(Vector2 pos)
        {
            float bottom=BoardRect(Game.BoardSize-1).center.y;
            float initial=Mathf.Max(0,dragGrabY-bottom);
            // Preserve the existing minimum and maximum lift, but distribute
            // the increase over the entire distance from the tray to the board top.
            float boardBottom=BoardRect(Game.BoardSize-1).yMax+10f;
            float secondRow=BoardRect(Game.BoardWidth).center.y;
            float boardTop=BoardRect(0).yMin;
            float minimum=Mathf.Max(0,initial-BoardPitch*.55f);
            float maximum=Mathf.Max(minimum,boardBottom-secondRow-BoardPitch*.55f);
            float span=Mathf.Max(1f,dragGrabY-boardTop);
            float progress=Mathf.Clamp01((dragGrabY-pos.y)/span);
            float lift=Mathf.Lerp(minimum,maximum,progress);
            return new Vector2(0,-lift*(reducedEffects?1f:Ease((Time.unscaledTime-grabTime)/.18f)));
        }
        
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
        private float grabTime=-10,returnTime=-10,scoreTime=-10;
        private Piece returning;
        private int returnSlot=-1;
        private Vector2 returnStart;
        private long scoreFrom,scoreTo;
        private const float MoveDuration=.23f, ReturnDuration=.24f, ClearDuration=.85f, TrayEnterDuration=.52f;
        private float PlacementSettleDuration=>reducedEffects?.20f:gain>0?.48f:.30f;
        private readonly GameStateController lifecycle=new GameStateController();
        private bool appPaused {get=>lifecycle.Paused;set=>lifecycle.Paused=value;}
        private bool AppInactive=>lifecycle.Inactive;
        private bool GameplayActive=>bootReady&&!AppInactive&&!settingsOpen&&page==Page.Play&&!over&&!InLesson;
        private float lastRenderActivity;
        private const float IdleRenderDelay=2f;
        private bool vibration {get=>settings.Vibration;set=>settings.Vibration=value;}
        private enum Page { Home, Play, End, Statistics, Modes, Achievements, Studio, Splash, NestXO, OtherGames }
        private Page page=Page.Home;
        private bool settingsOpen, drawingSettings;
        private float popupOpenedAt=-100f,popupClosedAt=-100f;
        private bool PopupClosing=>!reducedEffects&&!settingsOpen&&Time.unscaledTime-popupClosedAt<.18f;
        private float popupOpacity=1f;
        private bool popupTransform;
        private float cardOffset;
        private bool confirmNewOpen,confirmFromSettings;
        private int settingsFirstButton=int.MaxValue;
        private bool russian {get=>settings.Russian;set=>settings.Russian=value;}
        private bool hasSession;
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
        private RectTransform root;
        private CanvasGroup pageGroup;
        private Font uiFont, mediumFont, boldFont, blackFont, fallbackFont;
        private enum FontWeight { Regular, Medium, Bold, Black }
        private Texture2D raisedTexture,recessedTexture;
        private Sprite roundedSprite,raisedSprite,recessedSprite;
        private enum Relief { Flat, Raised, Recessed }
        private readonly List<RawImage> images=new List<RawImage>();
        private readonly List<Image> panels=new List<Image>();
        private readonly List<Text> texts=new List<Text>();
        private readonly List<TextMeshProUGUI> sdfTexts=new List<TextMeshProUGUI>();
        private int sdfCursor;
        private TMP_FontAsset sdfBlack;
        private bool sdfAttempted;
        private TMP_FontAsset sdfBold,sdfRegular,sdfMedium;
        private const string GameplayGlyphs="0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz АБВГДЕЁЖЗИЙКЛМНОПРСТУФХЦЧШЩЪЫЬЭЮЯабвгдеёжзийклмнопрстуфхцчшщъыьэюя,+.×!:-/·";
        private RectTransform lastSdfTransform;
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
        // Bounded direct-mapped cache: repeated UI values do not allocate strings each redraw.
        private readonly long[] numberKeys=new long[256];
        private readonly string[] numberValues=new string[256];
        private bool numberCacheRussian;
        private string Number(long value)
        {
            if(numberCacheRussian!=russian){System.Array.Clear(numberValues,0,numberValues.Length);numberCacheRussian=russian;}
            int slot=(int)(unchecked((ulong)value*11400714819323198485UL)>>56);
            if(numberValues[slot]==null||numberKeys[slot]!=value)
            {
                numberKeys[slot]=value;numberValues[slot]=value.ToString("0",UiCulture);
            }
            return numberValues[slot];
        }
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
                case Page.NestXO:Navigate(Page.OtherGames);break;
                case Page.Modes:case Page.Achievements:case Page.OtherGames:Navigate(Page.Home);break;
            }
        }
        private readonly Texture2D[,] sprites = new Texture2D[6,4];
        private Texture2D panel, glow, menuGradient;
        private IconRegion gear, closeIcon;
        private Texture2D atmosphereGrain, atmospherePattern;
        private RawImage grainLayer, patternLayer, lightWarm, lightCool;
        private IconRegion soundOnIcon,soundOffIcon,vibrationOnIcon,vibrationOffIcon,musicOnIcon,musicOffIcon,trophyIcon,boltIcon,puzzleIcon,crownIcon,sparkleIcon,medalIcon,statisticsIcon,playIcon,homeIcon,refreshIcon,giftIcon,shareIcon;
        private TypeStyle smallCaps;
        private struct TypeStyle { public int size; public Color color; public FontWeight weight; }
        private TypeStyle heading, scoreStyle, caption, metric, menuTitle;
        private static readonly Color Ink=new Color32(255,255,255,255), Muted=new Color32(244,224,208,255), Surface=new Color32(57,48,77,255), Accent=new Color32(113,235,174,255);
        private static readonly Color ButtonColor=new Color32(112,99,140,255);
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
        private Texture2D gameplayGradient;
        private static readonly GameplayPalette[] GameplayPalettes={
            new GameplayPalette(0x65577F,0x40344F,0x594B6B,0xF5DDAE), // Lagoon
            new GameplayPalette(0x397B76,0x153F40,0x265554,0xB9F5D0), // Jade
            new GameplayPalette(0x73548E,0x36274D,0x4C3964,0xE4C4FF), // Orchid
            new GameplayPalette(0x986047,0x4A2C2B,0x65403A,0xFFD59B), // Sunset
            new GameplayPalette(0x3E778F,0x193C51,0x2D536A,0xB0F0FF), // Glacier
            new GameplayPalette(0x755B47,0x362B27,0x504036,0xFFE0A7), // Dune
            new GameplayPalette(0x805270,0x3D263F,0x57374F,0xFFC9E5), // Berry
            new GameplayPalette(0x4C7554,0x203D2D,0x35513B,0xD6F4A8), // Forest
            new GameplayPalette(0x535A9B,0x24294D,0x393F67,0xC6D5FF), // Twilight
            new GameplayPalette(0x8B5860,0x442C39,0x5C3C48,0xFFCFBD), // Coral
            new GameplayPalette(0x292D40,0x151824,0x222638,0xC5D5FF), // Midnight
            new GameplayPalette(0x245B80,0x102D46,0x20425E,0x8BE5FF), // Ocean
            new GameplayPalette(0x9988B7,0x493B63,0x695780,0xF2DFFF), // Lavender
            new GameplayPalette(0x69A795,0x254C43,0x39695C,0xD1FFEA), // Mint
            new GameplayPalette(0x934653,0x421C2B,0x632C3D,0xFFD0D8), // Cherry
            new GameplayPalette(0x50535B,0x22242A,0x363940,0xE5E8F0), // Graphite
            new GameplayPalette(0xAD8546,0x50391F,0x72552E,0xFFF0B4), // Honey
            new GameplayPalette(0x426A79,0x203444,0x304D59,0xA5FFE0), // Aurora
            new GameplayPalette(0xB17D91,0x583343,0x794B60,0xFFE0ED), // Sakura
            new GameplayPalette(0x818653,0x363D22,0x535B35,0xEFF4B3), // Olive
            new GameplayPalette(0x67473D,0x2C1C19,0x45302A,0xF4C9A3), // Mocha
            new GameplayPalette(0x829AAE,0x354A60,0x4C657C,0xE2F7FF), // Arctic
            new GameplayPalette(0x634263,0x2D1A36,0x462A4C,0xF4BDF7), // Plum
            new GameplayPalette(0xA16C50,0x4C3024,0x704735,0xFFDAAE) // Copper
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
        private void Awake()
        {
            themeSeed=NewSessionSeed();
#if !UNITY_WEBGL || UNITY_EDITOR
            Screen.orientation = ScreenOrientation.Portrait;
#endif
            ConfigureFramePacing();
            Application.onBeforeRender += RefreshDragBeforeRender;
            russian=PlayerPrefs.GetInt("nestpop.ru",Application.systemLanguage==SystemLanguage.Russian?1:0)!=0;
            panel=LoadBaked("panel",()=>MakePanel());glow=LoadBaked("glow",MakeGlow);
            menuGradient=LoadBaked("gradient",MakeMenuGradient);
            atmosphereGrain=LoadBaked("grain",MakeAtmosphereGrain);
            reducedEffects=PlayerPrefs.GetInt("nestpop.fx.reduced",0)!=0;
            BuildCanvas();LoadGero();Navigate(Page.Studio);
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
                interval=Mathf.Max(1,Mathf.RoundToInt(Application.targetFrameRate/30f));
            if(UnityEngine.Rendering.OnDemandRendering.renderFrameInterval!=interval)
                UnityEngine.Rendering.OnDemandRendering.renderFrameInterval=interval;
#endif
        }
        private void RefreshDragBeforeRender()
        {
            if(appPaused)return;
            float now=Time.unscaledTime;
            if(now>=nextAtmosphereFrame){nextAtmosphereFrame=now+1f/30f;UpdateAtmosphere(now);}
            // Only update the independent drag transform, not the board or the game state.
            if(root!=null&&dragRoot!=null&&page==Page.Play&&source>=0&&dragVisual!=null)
                UpdateDragOverlay();
        }
        private System.Collections.IEnumerator InitializeGame()
        {
            const float minimumStageSeconds=1f;
            // The greeting owns this stage: no game asset preparation while GERO waves.
            yield return null;
            while(AppInactive||!GeroGreetingFinished(Time.unscaledTime))
                yield return null;
            Navigate(Page.Splash);
            float splashStarted=Time.realtimeSinceStartup;
            yield return new WaitForEndOfFrame();
            yield return null;
            gear=LoadIcon("settings");closeIcon=LoadIcon("close");
            soundOnIcon=LoadIcon("volume_on");soundOffIcon=LoadIcon("volume_off");
            yield return null;
            vibrationOnIcon=LoadIcon("notification_on");vibrationOffIcon=LoadIcon("notifications_off");
            musicOnIcon=LoadIcon("music_on");musicOffIcon=LoadIcon("music_off");
            yield return null;
            trophyIcon=LoadIcon("cup");boltIcon=LoadIcon("stopwatch");
            yield return null;
            puzzleIcon=LoadIcon("hint");crownIcon=LoadIcon("leaderboards");sparkleIcon=LoadIcon("star");
            yield return null;
            medalIcon=LoadIcon("achievements");statisticsIcon=LoadIcon("target");
            yield return null;
            playIcon=LoadIcon("play");homeIcon=LoadIcon("home");refreshIcon=LoadIcon("refresh");giftIcon=LoadIcon("gift");shareIcon=LoadIcon("share");
            yield return null;
            // The animated NestPop loader needs all four square layers before transition.
            for(int n=0;n<4;n++)
            {
                sprites[(int)Shape.Square,n]=LoadBaked("shape_"+(int)Shape.Square+"_"+n,()=>MakeShape(Shape.Square,n));
                yield return null;
            }
            sound=PlayerPrefs.GetInt("nestpop.sound",1)!=0;
            music=PlayerPrefs.GetInt("nestpop.music",1)!=0;
            vibration=PlayerPrefs.GetInt("nestpop.vibration",1)!=0;
            reducedEffects=PlayerPrefs.GetInt("nestpop.fx.reduced",0)!=0;
#if !UNITY_WEBGL || UNITY_EDITOR
            if(sound)yield return StartCoroutine(PrepareAudio());
#endif
            yield return StartCoroutine(BuildAtmospherePattern());
            gameplayGradient=MakeGameplayGradient();
            PrepareButtonFaces();
            yield return null;
            for(int s=0;s<6;s++)for(int n=0;n<4;n++)
            {
                if(sprites[s,n]!=null)continue;
                sprites[s,n]=LoadBaked("shape_"+s+"_"+n,()=>MakeShape((Shape)s,n));
                yield return null;
            }
            yield return null;
            long.TryParse(PlayerPrefs.GetString("nestpop.best","0"),out best);
            stats=PlayerStatistics.Load();
            tutorialDone=PlayerPrefs.GetInt("nestpop.tutorial.v1",0)!=0;
            if(Game.TryLoad(PlayerPrefs.GetString(SaveKey,""),out game)&&!game.IsDailyPuzzle)
            {over=game.IsOver;best=System.Math.Max(best,game.Score);hasSession=!over;recordCelebrated=PlayerPrefs.GetInt("nestpop.session.record",0)!=0&&game.Score>0&&game.Score==best;}
            else{game=null;hasSession=false;}
            if(hasSession&&!stats.active){stats.Start();stats.current.score=game.Score;}
            if(!hasSession&&stats.active){if(game!=null&&over)stats.Finish(game.Score);else stats.active=false;}
            stats.Save();FlushSave();
            yield return null;
            dailyWins=Mathf.Clamp(PlayerPrefs.GetInt("nestpop.puzzle.completed",0),0,int.MaxValue-1);puzzleLevel=dailyWins+1;puzzleSession=PlayerPrefs.GetInt("nestpop.puzzle.active",0)==1;sprintWins=PlayerPrefs.GetInt("nestpop.sprint.wins",0);
            sprintLevel=Mathf.Clamp(PlayerPrefs.GetInt("nestpop.sprint.level",1),1,1000000);
            sprintSession=PlayerPrefs.GetInt("nestpop.sprint.active",0)==1;
            LoadThemeProgress(!hasSession);
            yield return null;
            int unlocked=UnlockedMask();
            achievementMask=PlayerPrefs.GetInt("nestpop.achievement.mask",unlocked)|unlocked;
            // Populate achievement glyphs and UI meshes while the loading screen is still visible.
            // Prewarm on demand: achievements are optional and should not delay the first menu.
            if(hasSession)yield return StartCoroutine(PrewarmAchievements());
            if(logUiDiagnostics&&(Application.isEditor||Debug.isDebugBuild))Debug.Log($"NestPop boot: splash work elapsed {Time.realtimeSinceStartup-splashStarted:F3}s");
            yield return null;
            while(Time.unscaledTime-pageEntered<minimumStageSeconds||AppInactive)yield return null;
            bootReady=true;
            Navigate(Page.Home);
            yield return new WaitForEndOfFrame();
#if UNITY_WEBGL && !UNITY_EDITOR
            NestPopMenuReady();
#endif
        }
        private void Update()
        {
            TickMusic();
            #if UNITY_WEBGL && !UNITY_EDITOR
            UpdateWebResolution();
            if(bootReady && sound && audioSource==null && (Input.GetMouseButtonDown(0) || Input.touchCount>0 || Input.anyKeyDown)) BuildAudio();
            #endif
            if(saveDue>=0&&Time.unscaledTime>=saveDue&&source<0&&(page!=Page.Play||Time.unscaledTime-moveTime>=1.15f))FlushSave();
            if(page==Page.Studio||page==Page.Splash)return;
            if(page==Page.End&&endInputLocked&&Time.unscaledTime-pageEntered>=EndInputDelay&&Input.touchCount==0&&!Input.GetMouseButton(0))
            {endInputLocked=false;redraw=true;}
            if(AppInactive){pressedVisualButton=-1;pressVisualHeld=false;pressVisualAmount=0;return;}
            if(pressVisualHeld&&Input.touchCount==0&&!Input.GetMouseButton(0))ReleaseVisualButton();
            TickVisualButton();
            if(BackPressed()){HandleBack();return;}
            if(GameplayActive&&mode!=Mode.Classic)
                challengeSummary.seconds+=mode==Mode.Sprint?Mathf.Min(sprintSeconds,Time.unscaledDeltaTime):Time.unscaledDeltaTime;
            if(GameplayActive&&mode==Mode.Sprint)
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
            if(page==Page.NestXO){if(!settingsOpen)TickNestXO();return;}
            if(!settingsOpen)HandleCanvasInput();
            if(GameplayActive && mode==Mode.Classic && stats!=null)
            {
                stats.Tick(Time.unscaledDeltaTime);
                checkpoint+=Time.unscaledDeltaTime;
                if(checkpoint>=15f&&source<0){checkpoint=0;Persist(false);}
            }
        }
        private void SaveComfort()
        {
            PlayerPrefs.SetInt("nestpop.fx.reduced",reducedEffects?1:0);
            FlushSave();SnapTheme();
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
            PrepareGameplayFonts();
            raisedTexture=LoadBaked("raised",()=>MakePanel(1));recessedTexture=LoadBaked("recessed",()=>MakePanel(-1));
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
            scoreLayer=CreateAnimationLayer("Score animation canvas",2,0,10,10);
            motionLayer=CreateAnimationLayer("Piece motion and burst canvas",56,20,1,1);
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
        private void Navigate(Page next)
        {
            settingsOpen=false;drawingSettings=false;settingsFirstButton=int.MaxValue;popupClosedAt=-100f;
            confirmNewOpen=confirmFromSettings=false;
            geroDrawStart=-1;
            if(page==Page.Play||next==Page.Play){geroMood=GeroMood.Neutral;geroMoodUntil=0;geroTapAt=-100f;}
            
            redraw=true;
            source=hover=activeFinger=-1;ResetFeel();page=next;nextAtmosphereFrame=0;pageEntered=Time.unscaledTime;pageRevision++;clickedButton=-1;
            endInputLocked=next==Page.End;
            if(endInputLocked)foreach(var button in uiButtons)button.interactable=false;
            SnapTheme();
        }
        private void NewRequest()
        {
            if(page!=Page.NestXO&&(page!=Page.Play||mode==Mode.Classic||InLesson))return;
            confirmFromSettings=settingsOpen&&!confirmNewOpen;confirmNewOpen=true;settingsOpen=true;
            settingsFirstButton=int.MaxValue;pageRevision++;clickedButton=-1;redraw=true;
            foreach(var button in uiButtons)button.interactable=false;
        }
        private void LateUpdate()
        {
            if(root==null||appPaused)return;
            Rect safe=Screen.safeArea;float scale=Mathf.Min(safe.width/360f,safe.height/660f);
            if(scale<=0)return;
            float now=Time.unscaledTime;
            bool layoutChanged=safe!=lastSafe||Screen.width!=lastWidth||Screen.height!=lastHeight;
            canvasScale=scale;
            if(layoutChanged)
            {
                // Cache layout metrics on every page, not only while settings are open.
                lastSafe=safe;lastWidth=Screen.width;lastHeight=Screen.height;
                extraHeight=Mathf.Max(0,safe.height/scale-660);
                root.anchoredPosition=new Vector2(safe.x+(safe.width-360*scale)/2,-(Screen.height-safe.yMax));
                root.localScale=new Vector3(scale,scale,1);
            }
            UpdateDragOverlay();
            bool themeAnimating=TickTheme(now);
            bool animating=PopupClosing||(!reducedEffects&&settingsOpen&&now-popupOpenedAt<.26f)||(!reducedEffects&&(page==Page.Statistics||page==Page.Achievements)&&now-pageEntered<.35f)||(page==Page.NestXO&&!reducedEffects&&(now-xoDestroyedAt[0]<XoBurstDuration||now-xoDestroyedAt[1]<XoBurstDuration))||((page==Page.Play||page==Page.Home||page==Page.End)&&(activeAchievement>=0||achievementQueue.Count>0))||now-shareNoticeAt<2f||themeAnimating||now-pageEntered<.18f||page==Page.Studio||page==Page.Splash||(page==Page.End&&now-pageEntered<1.0f)||
                (page==Page.Play&&(ReturningNow()||now-moveTime<1f||now-trayTime<TrayEnterDuration+.12f||now-scoreTime<1.05f||now-comboCelebrateAt<1.15f||now-recordCelebrateAt<1.15f||source>=0||(InLesson&&!reducedEffects)));
            bool geroTapActive=page==Page.Home&&!settingsOpen&&GeroTapProgress(now)<1f;
            bool geroFrame=(page==Page.Home||ShowPlayGero)&&!settingsOpen&&!reducedEffects;
            animating |= geroTapActive;
            bool scoreRainbowActive=page==Page.Play&&mode==Mode.Classic&&!InLesson&&recordCelebrated&&!reducedEffects&&game.Score>0;
            bool menuTick=(!reducedEffects&&(page==Page.Modes||page==Page.Home||page==Page.End||page==Page.Statistics||page==Page.Achievements||page==Page.OtherGames))&&now>=nextMenuFrame;
            if(menuTick)nextMenuFrame=now+1f/30f;
            bool clicked=clickedButton>=0;
            // Reduced-motion menus are static and can share settled gameplay render pacing.
            bool idleEligible=page==Page.Play||
                (reducedEffects&&(page==Page.Home||page==Page.Modes||page==Page.End||page==Page.Statistics||page==Page.Achievements||page==Page.OtherGames));
            UpdateRenderPacing(now,!idleEligible||redraw||layoutChanged||clicked||animating||wasAnimating||menuTick||scoreRainbowActive||settingsOpen||Input.touchCount>0||Input.GetMouseButton(0)||Input.anyKeyDown);
            if(scoreRainbowActive)RefreshSdfRainbowColors();
            if(!redraw&&!layoutChanged&&!clicked&&!animating&&!wasAnimating&&!menuTick)
            {
                if(geroFrame)RefreshGeroOnly();
                else if((page==Page.Home||ShowPlayGero)&&geroMood!=GeroMood.Neutral&&now>=geroMoodUntil)redraw=true;
                return;
            }
            geroDrawStart=-1;
            redraw=clicked;wasAnimating=animating;
            popupTransform=false;cardOffset=0;
            imageCursor=panelCursor=textCursor=sdfCursor=buttonCursor=drawOrder=0;
            ResetLayer(scoreLayer);ResetLayer(motionLayer);
            float menuAlpha=!reducedEffects&&page!=Page.Play&&page!=Page.Studio&&page!=Page.Splash?Mathf.Lerp(.72f,1f,Ease((now-pageEntered)/.18f)):1f;
            if(pageGroup.alpha!=menuAlpha)pageGroup.alpha=menuAlpha;
            if(page==Page.Play && InLesson && !settingsOpen && moveTarget>=0 && Time.unscaledTime-moveTime>=.95f)
            {if(lesson==4)EndTutorial(true);else LoadLesson(lesson+1);}
            if(page==Page.Play && !InLesson && over && Time.unscaledTime-moveTime>=.85f)Navigate(Page.End);
            if(page!=Page.Play)
            {
                DrawMenu();if(page==Page.End||page==Page.Home)DrawAchievementToast(now);if(settingsOpen||PopupClosing)DrawSettingsPopup();FinishFrame();return;
            }
            if(!InLesson)Fill(Around(new Vector2(319,31),26),new Color32(222,222,222,255),gear);
            if(Action(new Rect(298,12,42,38),InLesson?"X":"",false,ButtonColor,17,null,invisible:!InLesson)){if(InLesson){EndTutorial(false);FinishFrame();return;}else if(!over)Settings();}
            if(!InLesson&&mode==Mode.Classic)
                IconLabel(new Rect(14,9,116,20),T("Best","Рекорд"),smallCaps,trophyIcon,18,4);
            else
                Label(new Rect(18,9,108,20),InLesson?T("Lesson","Урок"):mode==Mode.Sprint?T("Time left","Время"):T("Pieces left","Осталось"),smallCaps);
            Label(new Rect(14,29,116,29),InLesson?(lesson+1)+"/5":mode==Mode.Sprint?SprintClock:mode==Mode.Daily?Number(game.DailyRemaining):Number(best),TextStyle(23,mode==Mode.Sprint&&sprintSeconds<=15?new Color32(255,111,111,255):themeCurrent.accent,FontWeight.Medium));
            if(mode!=Mode.Classic)Label(new Rect(126,14,164,30),mode==Mode.Daily?T("Puzzle","Задача")+" "+puzzleLevel:T("Sprint","Спринт")+" "+sprintLevel,TextStyle(20,Ink,true));
            if(mode==Mode.Daily)Label(new Rect(120,39,174,20),T("Clear the board","Очисти поле"),TextStyle(12,Muted));
            if(mode==Mode.Sprint)Label(new Rect(120,39,174,20),T("Goal ","Цель ")+Number(SprintGoal)+" · "+(SprintLimit-sprintMoves)+T(" left"," ост."),TextStyle(12,Muted));
            if(ShowPlayGero)DrawPlayGero();
            BeginLayer(scoreLayer);
            UnityEngine.Profiling.Profiler.BeginSample("NestPop.ScoreFeedback");
            try{DrawScoreFeedback(now);}finally{UnityEngine.Profiling.Profiler.EndSample();activeLayer=null;}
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
                AnimatedLabel(new Rect(0,138-3*wave,360,31),T("Combo ×","Комбо ×")+game.Combo,TextStyle(Mathf.RoundToInt(15+(9+tier*3)*wave),gold,true));
            }
            float shakeAge=now-moveTime-MoveDuration;
            float shake=!reducedEffects&&completed!=null&&clearCombo>=4&&shakeAge>=0&&shakeAge<.22f?Mathf.Sin(shakeAge*105)*Mathf.Min(3,clearCombo*.48f)*(1-shakeAge/.22f):0;
            Rounded(new Rect(7+shake,168,346,344),new Color(.06f,.04f,.08f,.26f),1f);
            Rounded(new Rect(8+shake,162,344,344),Color.Lerp(themeCurrent.board,Color.white,.28f),1f);
            Rounded(new Rect(11+shake,165,338,338),Color.Lerp(themeCurrent.board,Color.black,.12f),1f,Relief.Recessed);
            for(int i=0;i<Game.BoardSize;i++)
            {
                Rect r=BoardRect(i);r.x+=shake;
                bool legalHover=hover==i&&Legal(i);
                Color well=Color.Lerp(themeCurrent.cell,Color.white,.07f);
                Fill(r,legalHover?Color.Lerp(well,themeCurrent.accent,.40f):well,recessedTexture);
                var p=game.Board(i);
                if(p!=null && (i!=moveTarget||Time.unscaledTime-moveTime>=MoveDuration+(completed==null?PlacementSettleDuration:.20f))) DrawPiece(p,r);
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
                    else DrawPiece(ghost,r,p!=null ? .65f:.32f);
                }
                if(flash==i)
                {
                    float f=1-(Time.unscaledTime-flashTime)/0.5f;
                    if(f>0)Fill(r,new Color(.47f,.80f,.69f,f*.13f),panel);
                }
            }
            if(moveTarget>=0)
            {
                BeginLayer(motionLayer);
                UnityEngine.Profiling.Profiler.BeginSample("NestPop.PieceMotion");
                try{DrawMotion(BoardRect(moveTarget));}finally{UnityEngine.Profiling.Profiler.EndSample();activeLayer=null;}
            }
            for(int i=0;i<Game.TraySize;i++)
            {
                if(now<trayTime)continue;
                Rect r=TrayRect(i);
                float appear=reducedEffects?1f:Mathf.Clamp01((now-trayTime-i*.06f)/TrayEnterDuration);
                if(source!=i&&!ReturningAt(i))
                {
                    Vector2 center=r.center+new Vector2(0,13*(1-Ease(appear)));
                    float settle=1-Mathf.Pow(1-appear,3)+.12f*Mathf.Sin(appear*Mathf.PI*2f)*(1-appear);
                    DrawPiece(game.Tray(i),Around(center,77*(.72f+.28f*settle)),Ease(appear),trayShadow:true);
                }
            }
            if(InLesson)Label(new Rect(8,620+extraHeight*.30f,344,30),LessonHint(),caption);
            LessonGuide();
            DrawReturn();
            DrawRecordFeedback(now);
            if(themeAnimating&&!reducedEffects&&!InLesson&&!over)
            {
                float phase=Mathf.Clamp01((now-themeChangedAt)/ThemeTransitionDuration);
                float opacity=Ease(phase/.16f)*(1-Ease((phase-.78f)/.22f));
                Fill(new Rect(0,-extraHeight*.20f,360,660+extraHeight),new Color(.12f,.07f,.06f,.34f*opacity),Texture2D.whiteTexture);
                UnityEngine.Profiling.Profiler.BeginSample("NestPop.ThemeWordmark");
                try{DrawWordmark(new Vector2(180,334),1,1,phase);}finally{UnityEngine.Profiling.Profiler.EndSample();}
            }
            DrawAchievementToast(now);
            // Drag is rendered independently above the board.
            if(settingsOpen||PopupClosing)DrawSettingsPopup();
            FinishFrame();
        }
        private void OnDestroy()
        {
            UnityEngine.Rendering.OnDemandRendering.renderFrameInterval=1;
            Application.onBeforeRender -= RefreshDragBeforeRender;
            
            if(roundedSprite!=null)Destroy(roundedSprite);
            if(raisedSprite!=null)Destroy(raisedSprite);if(recessedSprite!=null)Destroy(recessedSprite);
            ReleaseGenerated(raisedTexture);ReleaseGenerated(recessedTexture);


            ReleaseGenerated(menuGradient);
            ReleaseGenerated(atmosphereGrain);
            ReleaseGenerated(atmospherePattern);
            ReleaseGenerated(panel);
            ReleaseGenerated(glow);
            foreach(var t in sprites)ReleaseGenerated(t);
            StopEffects();SuspendMusic();
        }
    }
}
