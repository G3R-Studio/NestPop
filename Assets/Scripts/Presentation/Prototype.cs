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
        private Vector2 touchOffset;
        private Vector2 DragLiftOffset()=>touchOffset*(reducedEffects?1f:Ease((Time.unscaledTime-grabTime)/.18f));
        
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
        private const int TrailCapacity=32;
        private const float TrailSpacing=10f;
        private readonly Vector2[] trailPoints=new Vector2[TrailCapacity];
        private readonly float[] trailTimes=new float[TrailCapacity];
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
        private AudioClip mergeClip, mergeThirdClip;
        private bool appPaused;
        private float lastRenderActivity;
        private const float IdleRenderDelay=2f;
        private bool sound = true, vibration = true;
        private enum Page { Home, Play, End, Statistics, Modes, Achievements, Studio, Splash, NestXO, OtherGames }
        private Page page=Page.Home;
        private bool settingsOpen, drawingSettings;
        private bool confirmNewOpen,confirmFromSettings;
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
        private IconRegion soundOnIcon,soundOffIcon,vibrationOnIcon,vibrationOffIcon,trophyIcon,boltIcon,puzzleIcon,crownIcon,sparkleIcon,medalIcon,statisticsIcon,playIcon,homeIcon,refreshIcon,giftIcon,shareIcon;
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
            const float minimumStudioSeconds=2.5f; // Full GERO greeting plus a short resting pose.
            float studioStarted=Time.realtimeSinceStartup;
            // Present the studio first, then prepare assets in small frame-sized batches.
            yield return null;
            gear=LoadIcon("settings");closeIcon=LoadIcon("close");
            soundOnIcon=LoadIcon("volume_on");soundOffIcon=LoadIcon("volume_off");
            yield return null;
            vibrationOnIcon=LoadIcon("notification_on");vibrationOffIcon=LoadIcon("notifications_off");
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
            int prepared=0;
            for(int s=0;s<6;s++)for(int n=0;n<4;n++)
            {
                if(s==(int)Shape.Square||prepared>=8)continue;
                sprites[s,n]=LoadBaked("shape_"+s+"_"+n,()=>MakeShape((Shape)s,n));
                prepared++;
                yield return null;
            }
            sound=PlayerPrefs.GetInt("nestpop.sound",1)!=0;
            vibration=PlayerPrefs.GetInt("nestpop.vibration",1)!=0;
            reducedEffects=PlayerPrefs.GetInt("nestpop.fx.reduced",0)!=0;
#if !UNITY_WEBGL || UNITY_EDITOR
            if(sound)yield return StartCoroutine(PrepareAudio());
#endif
            if(logUiDiagnostics&&(Application.isEditor||Debug.isDebugBuild))Debug.Log($"NestPop boot: studio work elapsed {Time.realtimeSinceStartup-studioStarted:F3}s");
            while(Time.unscaledTime-pageEntered<minimumStudioSeconds||appPaused)yield return null;
            Navigate(Page.Splash);
            float splashStarted=Time.realtimeSinceStartup;
            yield return null;
            yield return StartCoroutine(BuildAtmospherePattern());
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
            if(!hasSession&&stats.active){if(game!=null)stats.Finish(game.Score,!over);else stats.active=false;}
            stats.Save();PlayerPrefs.Save();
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
            bootReady=true;
            yield return null;
            while(Time.unscaledTime-pageEntered<minimumStageSeconds||appPaused)yield return null;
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
            if(saveDue>=0&&Time.unscaledTime>=saveDue&&source<0&&(page!=Page.Play||Time.unscaledTime-moveTime>=1.15f))FlushSave();
            if(page==Page.Studio||page==Page.Splash)return;
            if(page==Page.End&&endInputLocked&&Time.unscaledTime-pageEntered>=EndInputDelay&&Input.touchCount==0&&!Input.GetMouseButton(0))
            {endInputLocked=false;redraw=true;}
            if(appPaused)return;
            if(BackPressed()){HandleBack();return;}
            if(page==Page.Play&&mode==Mode.Sprint&&!over&&!InLesson&&!appPaused&&!settingsOpen)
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
            if(page==Page.Play&&!InLesson&&!over&&!appPaused&&!settingsOpen&&mode!=Mode.Classic)challengeSummary.seconds+=Time.unscaledDeltaTime;
            if(page==Page.NestXO){TickNestXO();return;}
            if(!settingsOpen)HandleCanvasInput();
            if(page==Page.Play && mode==Mode.Classic && !InLesson && !over && !settingsOpen && stats!=null)
            {
                stats.Tick(Time.unscaledDeltaTime);
                checkpoint+=Time.unscaledDeltaTime;
                if(checkpoint>=15f&&source<0){checkpoint=0;Persist(false);}
            }
        }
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
#if UNITY_EDITOR
            if(logGeneratorTrays)Debug.Log("[NestPop Generator] "+game.LastGeneration);
#endif
            source = hover = flash = moveTarget = -1; over = game.IsOver;
            moveTime=-10;trayTime=Time.unscaledTime;moving=completed=destinationBefore=null;recordCelebrated=false;
            hasSession=true; Persist(); Navigate(Page.Play);
        }
        private static uint PuzzleSeed(int level)
        {
            uint h=unchecked((uint)level*0x9e3779b9u);h^=h>>16;h=unchecked(h*0x7feb352du);h^=h>>15;h=unchecked(h*0x846ca68bu);h^=h>>16;
            return h==0?1u:h;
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
                    !Game.TryLoad(PlayerPrefs.GetString("nestpop.sprint.save",""),out game)||game.IsDailyPuzzle||game.AdaptiveDifficulty||game.IsOver||game.Score>=SprintGoal)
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
            // Never leave a temporary lesson board attached to the real session.
            if(InLesson){EndTutorial(false);return;}
            Persist();
            if(mode!=Mode.Classic)
            {
                game=classicGame;over=classicOver;hasSession=classicSession;classicGame=null;mode=Mode.Classic;
                moveTarget=flash=-1;moveTime=-10;LoadThemeProgress(!hasSession);
            }
            Navigate(Page.Home);
        }
        private long Clears=>(long)stats.totalClears+(stats.active?stats.current.clears:0);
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
            if(trayTime>Time.unscaledTime)trayTime=Time.unscaledTime;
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
            Texture texture=menu?menuGradient:Texture2D.whiteTexture;
            Color color=menu?Color.white:themeCurrent.background;
            if(backgroundImage.texture!=texture)backgroundImage.texture=texture;
            if(backgroundImage.color!=color)backgroundImage.color=color;
        }
        private void ResetCurrentTheme()
        {
            if(game==null)return;
            themeResetSets=MatchSets;
            // Manual reset never hides or respawns an existing tray.
            if(trayTime>Time.unscaledTime)trayTime=Time.unscaledTime-TrayEnterDuration-.12f;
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
                case 0:return T("Drag the ring into the glowing cell","Перетащи кольцо в подсвеченную клетку");
                case 1:return T("Drag the small piece inside the matching ring","Перетащи маленькую фигуру внутрь кольца");
                case 2:return T("Add another layer from below. Board pieces stay in place.","Добавь слой снизу. Фигуры на поле остаются на месте.");
                case 3:return T("Complete four layers to clear the cell","Собери четыре слоя, чтобы освободить клетку");
                default:return T("Complete the highlighted stack to make room","Собери выделенную фигуру, чтобы освободить место");
            }
        }
        private bool LessonSource(int i)=>!InLesson||i==0;
        private void LessonGuide()
        {
            if(!InLesson||moveTarget>=0)return;
            var a=TrayRect(0);
            var b=BoardRect(LessonTarget(lesson));
            float pulse=reducedEffects?.48f:.35f+.25f*Mathf.Sin(Time.unscaledTime*5);
            Fill(Around(a.center,76),new Color(.4f,.7f,1,pulse),glow);
            Fill(b,new Color(.35f,1,.75f,pulse),panel);
            if(source<0&&!reducedEffects)
            {
                float t=Mathf.PingPong((Time.unscaledTime-lessonTime)*.75f,1);
                var p=Vector2.Lerp(a.center,b.center,t);
                Fill(Around(p,24),new Color(1,1,1,.7f),glow);
                Fill(Around(p,8),Color.white,panel);
            }
        }
        private static Rect BoardRect(int i)=>new Rect(20+i%Game.BoardWidth*BoardPitch,174+i/Game.BoardWidth*BoardPitch,BoardCell,BoardCell);
        private Rect TrayRect(int i)
        {
            var safe=Screen.safeArea;
            float scale=Mathf.Max(.001f,Mathf.Min(safe.width/360f,safe.height/660f));
            return new Rect(60.5f+i*81,520+Mathf.Max(0,safe.height/scale-660)*.30f,77,85);
        }
        private int Hit(Vector2 p,bool tray)
        {
            if(tray&&Time.unscaledTime<trayTime)return -1;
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
                if(refill)
                 {
                     float now=Time.unscaledTime;
                     bool changingTheme=!over&&!InLesson&&DesiredGameplayTheme()!=themeTarget;
                     if(changingTheme)TickTheme(now);
                     trayTime=changingTheme&&!reducedEffects?themeChangedAt+ThemeTransitionDuration:now;
                 }
#if UNITY_EDITOR
                if(refill&&logGeneratorTrays&&!InLesson&&mode==Mode.Classic)
                    Debug.Log("[NestPop Generator] "+game.LastGeneration);
#endif
                if(ShowPlayGero)
                {
                    if(completed!=null)SetGeroMood(game.Combo>1?GeroMood.Celebrate:GeroMood.Happy,game.Combo>1?1.2f:.9f);
                    else if(before!=null)SetGeroMood(GeroMood.Happy,.65f);
                }
                Play(completed!=null?clearClip:before!=null?(result.Outer-result.Inner>=2?mergeThirdClip:mergeClip):placeClip);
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
                    if(mode==Mode.Classic){stats.Move(game.Score,game.Combo,completed!=null);if(over)stats.Finish(game.Score,false);if(game.Score>best&&!recordCelebrated){recordCelebrateAt=moveTime;recordCelebrated=true;if(ShowPlayGero)SetGeroMood(GeroMood.Celebrate,1.5f);}best=System.Math.Max(best,game.Score);}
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
                activeFinger=touch?Input.GetTouch(0).fingerId:-1;touchOffset=new Vector2(0,-(130f+BoardPitch));grabTime=Time.unscaledTime;trailCount=0;trailSampleAt=-10;Play(pickClip);
            }
            if(source<0)return;
            int previousHover=hover;
            pointer=pos+DragLiftOffset();hover=Hit(pointer,false);
            if(!reducedEffects)SampleDragTrail(pointer,Time.unscaledTime);
            if(previousHover!=hover||dragVisual!=Held()||up||!held)redraw=true;
            if(up){if(Legal(hover))Drop(hover);else BeginReturn();source=hover=activeFinger=-1;}
            else if(!held){BeginReturn();source=hover=activeFinger=-1;}
        }
        private void PushDragTrail(Vector2 point,float time)
        {
            for(int k=Mathf.Min(trailCount,trailPoints.Length-1);k>0;k--){trailPoints[k]=trailPoints[k-1];trailTimes[k]=trailTimes[k-1];}
            trailPoints[0]=point;trailTimes[0]=time;trailCount=Mathf.Min(trailCount+1,trailPoints.Length);
        }
        private void SampleDragTrail(Vector2 point,float now)
        {
            if(trailCount==0){PushDragTrail(point,now);trailSampleAt=now;redraw=true;return;}
            Vector2 start=trailPoints[0],delta=point-start;
            float distance=delta.magnitude;
            int steps=Mathf.FloorToInt(distance/TrailSpacing);
            if(steps<=0)return;
            float startTime=Mathf.Max(trailSampleAt,now-.14f);
            for(int j=Mathf.Max(1,steps-TrailCapacity+1);j<=steps;j++)
            {
                float t=j*TrailSpacing/distance;
                PushDragTrail(start+delta*t,Mathf.Lerp(startTime,now,t));
            }
            trailSampleAt=now;redraw=true;
        }
        private void UpdateDragOverlay()
        {
            var p=page==Page.Play&&!settingsOpen&&!appPaused&&game!=null?Held():null;
            if(p==null)
            {
                if(dragRoot.gameObject.activeSelf)dragRoot.gameObject.SetActive(false);
                dragVisual=null;return;
            }
            if(!dragRoot.gameObject.activeSelf)dragRoot.gameObject.SetActive(true);
            // Sample the latest pointer for rendering only; release/validation stays in Update.
            Vector2 visual=pointer;
            if(ReadPointer(out var screen,out bool down,out bool held,out bool up,out bool touch)&&held)
                visual=Logical(screen)+DragLiftOffset();
            Vector2 position=root.anchoredPosition+new Vector2(visual.x,-VisualY(visual.y))*canvasScale;
            if(dragRoot.anchoredPosition!=position)dragRoot.anchoredPosition=position;
            float lift=reducedEffects?1.40f:Mathf.LerpUnclamped(77f/BoardCell,1.40f,Bounce((Time.unscaledTime-grabTime)/.18f));
            Vector3 visualScale=Vector3.one*(canvasScale*lift);
            if(dragRoot.localScale!=visualScale)dragRoot.localScale=visualScale;
            if(dragVisual==p)return;
            dragVisual=p;
            float side=BoardCell*.98f,outer=.25f+p.Outer*.24f;
            float offset=p.Shape==Shape.Triangle?outer*.25f:p.Shape==Shape.Star?outer*(1-Mathf.Cos(Mathf.PI/5))*.5f:0;
            Vector2 center=new Vector2(0,-offset*side/2);
            int k=0;
            for(int n=p.Outer;n>=p.Inner;n--)SetDragLayer(k++,sprites[(int)p.Shape,n],center+new Vector2(2f,-4f),side,new Color(.10f,.15f,.25f,.40f));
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
        private sealed class AnimationLayer
        {
            public RectTransform root;
            public readonly List<RawImage> images=new List<RawImage>();
            public readonly List<Image> panels=new List<Image>();
            public readonly List<Text> texts=new List<Text>();
            public readonly List<TextMeshProUGUI> sdf=new List<TextMeshProUGUI>();
            public int imagesUsed,panelsUsed,textsUsed,sdfUsed,order;
        }
        private AnimationLayer scoreLayer,motionLayer,activeLayer;
        private AnimationLayer CreateAnimationLayer(string name,int rawCount,int panelCount,int textCount,int sdfCount)
        {
            var o=new GameObject(name,typeof(RectTransform),typeof(Canvas));
            var tr=(RectTransform)o.transform;tr.SetParent(root,false);tr.anchorMin=tr.anchorMax=tr.pivot=new Vector2(0,1);tr.anchoredPosition=Vector2.zero;tr.sizeDelta=root.sizeDelta;
            var layer=new AnimationLayer{root=tr};
            WarmLayer(layer.images,tr,rawCount);WarmLayer(layer.panels,tr,panelCount);WarmLayer(layer.texts,tr,textCount);WarmLayer(layer.sdf,tr,sdfCount);
            return layer;
        }
        private void WarmLayer<T>(List<T> list,RectTransform parent,int count) where T:Graphic
        {
            for(int i=0;i<count;i++){var o=new GameObject(typeof(T).Name,typeof(RectTransform));o.SetActive(false);o.transform.SetParent(parent,false);var g=o.AddComponent<T>();g.raycastTarget=false;list.Add(g);}
        }
        private void BeginLayer(AnimationLayer layer)
        {
            activeLayer=layer;if(layer.root.GetSiblingIndex()!=drawOrder)layer.root.SetSiblingIndex(drawOrder);drawOrder++;
        }
        private void ResetLayer(AnimationLayer layer){layer.imagesUsed=layer.panelsUsed=layer.textsUsed=layer.sdfUsed=layer.order=0;}
        private void RetireLayer<T>(List<T> list,int used) where T:Graphic
        {for(int i=used;i<list.Count;i++)if(list[i].gameObject.activeSelf)list[i].gameObject.SetActive(false);}
        private void FinishLayer(AnimationLayer layer)
        {RetireLayer(layer.images,layer.imagesUsed);RetireLayer(layer.panels,layer.panelsUsed);RetireLayer(layer.texts,layer.textsUsed);RetireLayer(layer.sdf,layer.sdfUsed);}
        private TGraphic LayerPool<TGraphic>(List<TGraphic> list,ref int cursor) where TGraphic:Graphic
        {
            if(cursor==list.Count)WarmLayer(list,activeLayer.root,1);
            var g=list[cursor++];if(!g.gameObject.activeSelf)g.gameObject.SetActive(true);
            if(g.transform.GetSiblingIndex()!=activeLayer.order)g.transform.SetSiblingIndex(activeLayer.order);activeLayer.order++;return g;
        }
        private TGraphic Pool<TGraphic>(List<TGraphic> list,ref int cursor) where TGraphic:Graphic
        {
            if(activeLayer!=null)
            {
                if(typeof(TGraphic)==typeof(RawImage))return (TGraphic)(Graphic)LayerPool(activeLayer.images,ref activeLayer.imagesUsed);
                if(typeof(TGraphic)==typeof(Image))return (TGraphic)(Graphic)LayerPool(activeLayer.panels,ref activeLayer.panelsUsed);
                if(typeof(TGraphic)==typeof(Text))return (TGraphic)(Graphic)LayerPool(activeLayer.texts,ref activeLayer.textsUsed);
                if(typeof(TGraphic)==typeof(TextMeshProUGUI))return (TGraphic)(Graphic)LayerPool(activeLayer.sdf,ref activeLayer.sdfUsed);
            }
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
        private void Fill(Rect r,Color color,IconRegion icon)
        {
            if(icon==null)return;
            Fill(r,color,icon.texture,false,icon.uv);
        }
        private void Fill(Rect r,Color color,Texture texture,bool softMesh=false,Rect? atlasUv=null)
        {
            var g=Pool(images,ref imageCursor);if(!softMesh&&g.TryGetComponent<GeroSoftMesh>(out var soft)&&soft.enabled)soft.enabled=false;if(g.rectTransform.localRotation!=Quaternion.identity)g.rectTransform.localRotation=Quaternion.identity;Place(g.rectTransform,r);if(g.texture!=texture)g.texture=texture;var uv=atlasUv??new Rect(0,0,1,1);if(g.uvRect!=uv)g.uvRect=uv;if(g.color!=color)g.color=color;
        }
        private void FillParticle(Vector2 center,float size,Color color,Texture texture,float angle)
        {
            var g=Pool(images,ref imageCursor);
            if(g.TryGetComponent<GeroSoftMesh>(out var soft)&&soft.enabled)soft.enabled=false;
            var tr=g.rectTransform;var anchor=new Vector2(0,1);var pivot=new Vector2(.5f,.5f);
            if(tr.anchorMin!=anchor)tr.anchorMin=anchor;if(tr.anchorMax!=anchor)tr.anchorMax=anchor;
            if(tr.pivot!=pivot)tr.pivot=pivot;
            var pos=new Vector2(center.x,-VisualY(center.y));var dimensions=new Vector2(size,size);
            if(tr.anchoredPosition!=pos)tr.anchoredPosition=pos;if(tr.sizeDelta!=dimensions)tr.sizeDelta=dimensions;
            var rotation=Quaternion.Euler(0,0,angle);if(tr.localRotation!=rotation)tr.localRotation=rotation;
            if(g.texture!=texture)g.texture=texture;var uv=new Rect(0,0,1,1);if(g.uvRect!=uv)g.uvRect=uv;if(g.color!=color)g.color=color;
        }
        private void PrepareGameplayFonts()
        {
            if(sdfAttempted)return;sdfAttempted=true;
            sdfBlack=LoadGameplayFont("Black",blackFont);sdfBold=LoadGameplayFont("Bold",boldFont);
            sdfRegular=LoadGameplayFont("Regular",uiFont);sdfMedium=LoadGameplayFont("Medium",mediumFont);
        }
        private TMP_FontAsset LoadGameplayFont(string weight,Font source)
        {
            var asset=Resources.Load<TMP_FontAsset>("NestPopSdf/"+weight);
            if(asset==null)asset=CreateGameplayFont(source);
            if(asset==null)Debug.LogError("NestPop SDF unavailable: "+weight+"; legacy fallback active");
            else if(logUiDiagnostics&&(Application.isEditor||Debug.isDebugBuild))Debug.Log("NestPop SDF ready: "+weight+" / "+asset.atlasPopulationMode+" / "+asset.material.shader.name);
            return asset;
        }
        private TMP_FontAsset CreateGameplayFont(Font sourceFont)
        {
            if(sourceFont==null||Shader.Find("TextMeshPro/Distance Field")==null)return null;
            var asset=TMP_FontAsset.CreateFontAsset(sourceFont,96,9,UnityEngine.TextCore.LowLevel.GlyphRenderMode.SDFAA,2048,2048);
            if(asset==null)return null;
            bool complete=asset.TryAddCharacters(GameplayGlyphs+"%?!…—–’‘“”()[]#&★✓←→↑↓∞№=<>\\\"_@;|−");
            if(complete)asset.atlasPopulationMode=AtlasPopulationMode.Static;
            if(!complete)Debug.LogWarning("NestPop: gameplay SDF atlas has missing glyphs: "+sourceFont.name);
            var atlas=asset.atlasTexture;if(atlas!=null){atlas.filterMode=FilterMode.Bilinear;atlas.wrapMode=TextureWrapMode.Clamp;}
            var material=asset.material;if(material!=null&&material.HasProperty("_Sharpness"))material.SetFloat("_Sharpness",0f);
            if(material!=null&&material.HasProperty("_OutlineSoftness"))material.SetFloat("_OutlineSoftness",.045f);
            return asset;
        }
        private void AnimatedLabel(Rect r,string value,TypeStyle style,float alpha=1)
        {
            if(!SdfLabel(r,value,style,alpha))Label(r,value,style,alpha);
        }
        private sealed class SdfRainbowState
        {
            public bool enabled;
            public float brightness,alpha;
        }
        private readonly Dictionary<TextMeshProUGUI,SdfRainbowState> sdfRainbow=new Dictionary<TextMeshProUGUI,SdfRainbowState>();
        private static void PaintSdfRainbow(TMP_TextInfo info,SdfRainbowState state)
        {
            float left=float.PositiveInfinity,right=float.NegativeInfinity;
            for(int i=0;i<info.characterCount;i++)
            {
                var ch=info.characterInfo[i];if(!ch.isVisible)continue;
                left=Mathf.Min(left,ch.bottomLeft.x);right=Mathf.Max(right,ch.topRight.x);
            }
            if(right<=left)return;
            float hue=Mathf.Repeat(Time.unscaledTime*.35f,1);
            for(int i=0;i<info.characterCount;i++)
            {
                var ch=info.characterInfo[i];if(!ch.isVisible)continue;
                var mesh=info.meshInfo[ch.materialReferenceIndex];
                for(int j=0;j<4;j++)
                {
                    int v=ch.vertexIndex+j;
                    float t=Mathf.Clamp01((mesh.vertices[v].x-left)/(right-left));
                    var c=Color.HSVToRGB(Mathf.Repeat(hue+t*.22f,1),.65f,state.brightness);
                    c.a=state.alpha;mesh.colors32[v]=c;
                }
            }
        }
        private void RefreshSdfRainbowColors()
        {
            foreach(var entry in sdfRainbow)
            {
                var label=entry.Key;var state=entry.Value;
                if(!state.enabled||label==null||!label.isActiveAndEnabled)continue;
                // Force TMP to regenerate even when its text and layout are unchanged.
                // Upload the current hue explicitly to the final mesh.
                label.ForceMeshUpdate(false, false);
                PaintSdfRainbow(label.textInfo,state);
                label.UpdateVertexData(TMP_VertexDataUpdateFlags.Colors32);
            }
        }
        private bool SdfLabel(Rect r,string value,TypeStyle style,float alpha=1,float tilt=0,bool rainbow=false,float brightness=1,float preciseSize=0)
        {
            PrepareGameplayFonts();
            var asset=style.weight==FontWeight.Bold?sdfBold:style.weight==FontWeight.Black?sdfBlack:style.weight==FontWeight.Medium?sdfMedium:sdfRegular;
            if(asset==null)asset=sdfBlack??sdfBold??sdfRegular??sdfMedium;
            if(asset==null)return false;
            var g=Pool(sdfTexts,ref sdfCursor);
            if(g.font!=asset)g.font=asset;
            if(g.text!=value)g.text=value;
            float fontSize=preciseSize>0?preciseSize:style.size;
            const float baseSize=52f;
            if(g.fontSize!=baseSize)g.fontSize=baseSize;
            if(g.enableAutoSizing)g.enableAutoSizing=false;
            float glyphScale=fontSize/baseSize;
            if(g.alignment!=TextAlignmentOptions.Center)g.alignment=TextAlignmentOptions.Center;
            if(g.textWrappingMode!=TextWrappingModes.NoWrap)g.textWrappingMode=TextWrappingModes.NoWrap;
            if(g.overflowMode!=TextOverflowModes.Overflow)g.overflowMode=TextOverflowModes.Overflow;
            if(g.richText)g.richText=false;if(g.raycastTarget)g.raycastTarget=false;
            var color=style.color;color.a*=alpha;
            if(g.enableVertexGradient)g.enableVertexGradient=false;
            if(g.color!=(rainbow?Color.white:color))g.color=rainbow?Color.white:color;
            if(!sdfRainbow.TryGetValue(g,out var state))
            {
                state=new SdfRainbowState();sdfRainbow.Add(g,state);
                g.OnPreRenderText+=info=>{if(state.enabled)PaintSdfRainbow(info,state);};
            }
            if(state.enabled!=rainbow){state.enabled=rainbow;g.SetVerticesDirty();}
            if(state.brightness!=brightness||state.alpha!=color.a)
            {state.brightness=brightness;state.alpha=color.a;if(rainbow)g.SetVerticesDirty();}
            // Geometry changes already trigger OnPreRenderText; idle animation updates colors only.
            var tr=g.rectTransform;var anchor=new Vector2(0,1);var pivot=new Vector2(.5f,.5f);
            if(tr.anchorMin!=anchor)tr.anchorMin=anchor;if(tr.anchorMax!=anchor)tr.anchorMax=anchor;if(tr.pivot!=pivot)tr.pivot=pivot;
            var glyphTransformScale=new Vector3(glyphScale,glyphScale,1);
            if(tr.localScale!=glyphTransformScale)tr.localScale=glyphTransformScale;
            var size=new Vector2(r.width/glyphScale,r.height/glyphScale);if(tr.sizeDelta!=size)tr.sizeDelta=size;
            var position=new Vector2(r.center.x,-VisualY(r.center.y));if(tr.anchoredPosition!=position)tr.anchoredPosition=position;
            var rotation=Quaternion.Euler(0,0,tilt);if(tr.localRotation!=rotation)tr.localRotation=rotation;lastSdfTransform=tr;
            return true;
        }
        private void Label(Rect r,string value,TypeStyle style,float alpha=1,bool logo=false,bool rainbow=false,float rainbowDepth=1f)
        {
            if(!logo&&SdfLabel(r,value,style,alpha,rainbow:rainbow,brightness:rainbowDepth))return;
            var g=Pool(texts,ref textCursor);
            g.TryGetComponent<ScoreRainbow>(out var gradient);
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
            if(font!=null&&font.material!=null&&font.material.mainTexture!=null&&font.material.mainTexture.filterMode!=FilterMode.Bilinear)font.material.mainTexture.filterMode=FilterMode.Bilinear;
            // Rasterize glyphs at actual display resolution, not at the 360px design resolution.
            // Supersample small UI glyphs and keep large glyphs within a practical atlas size.
            bool largeGlyph=style.size>=44;
            float density=Mathf.Max(1,canvasScale)*(logo?3f:largeGlyph?2.5f:1.5f);
            density=Mathf.Min(density,(logo||largeGlyph?512f:384f)/Mathf.Max(1,style.size));
            int physicalSize=Mathf.CeilToInt(style.size*density);
            var textScale=new Vector3(1/density,1/density,1);
            if(g.rectTransform.localScale!=textScale)g.rectTransform.localScale=textScale;
            var textSize=new Vector2(r.width*density,r.height*density);
            if(g.rectTransform.sizeDelta!=textSize)g.rectTransform.sizeDelta=textSize;
            if(g.fontSize!=physicalSize)g.fontSize=physicalSize;
            var fontStyle=ResolveFontStyle(font,style);if(g.fontStyle!=fontStyle)g.fontStyle=fontStyle;
            if(g.alignment!=TextAnchor.MiddleCenter)g.alignment=TextAnchor.MiddleCenter;
            bool bestFit=!logo&&page!=Page.Play;
            if(g.resizeTextForBestFit!=bestFit)g.resizeTextForBestFit=bestFit;

            int minSize=Mathf.CeilToInt(8*density);
            if(g.resizeTextMinSize!=minSize)g.resizeTextMinSize=minSize;if(g.resizeTextMaxSize!=physicalSize)g.resizeTextMaxSize=physicalSize;
            var color=style.color;color.a*=alpha;if(g.color!=color)g.color=color;
        }
        private readonly TextGenerator iconLabelMeasure=new TextGenerator();
        // Center the icon and the actual text together, not in separate columns.
        private void IconLabel(Rect r,string value,TypeStyle style,IconRegion icon,float size,float gap=6,bool flat=false)
        {
            if(icon==null){Label(r,value,style);return;}
            float density=Mathf.Min(Mathf.Max(1,canvasScale)*1.5f,384f/Mathf.Max(1,style.size));
            var asset=style.weight==FontWeight.Bold?sdfBold:style.weight==FontWeight.Black?sdfBlack:style.weight==FontWeight.Medium?sdfMedium:sdfRegular;
            if(asset!=null)
            {
                float measured=0;foreach(char ch in value)if(asset.characterLookupTable.TryGetValue(ch,out var character))measured+=character.glyph.metrics.horizontalAdvance;
                float sdfWidth=Mathf.Clamp(Mathf.Ceil(measured*style.size/asset.faceInfo.pointSize*asset.faceInfo.scale)+4,1,Mathf.Max(1,r.width-size-gap));
                float left=r.center.x-(size+gap+sdfWidth)*.5f;
                var iconBounds=new Rect(left,r.center.y-size*.5f,size,size);
                if(flat)Fill(iconBounds,style.color,icon);else AccentIcon(iconBounds,icon);
                Label(new Rect(left+size+gap,r.y,sdfWidth,r.height),value,style);return;
            }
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
            var iconRect=new Rect(x,r.center.y-size*.5f,size,size);
            if(flat)Fill(iconRect,style.color,icon);else AccentIcon(iconRect,icon);
            Label(new Rect(x+size+gap,r.y,width,r.height),value,style);
        }
        private void DrawPiece(Piece p,Rect r,float alpha=1,bool trayShadow=false)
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
                var shadow=rect;shadow.x+=trayShadow?2f:0f;shadow.y+=trayShadow?4f:2.5f;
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
            DrawPiece(returning,Around(Vector2.Lerp(returnStart,target,Ease(t)),Mathf.Lerp(BoardCell*1.40f,77,Ease(t))));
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
            bool rainbow=!reducedEffects&&mode==Mode.Classic&&!InLesson&&recordCelebrated&&game.Score>0;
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
            for(int step=8;step>=1;step--)
            {
                float depth=step*.5f;
                var side=face;side.y+=depth*.65f;
                float light=1f-depth*.095f;
                Color shade=Color.Lerp(tint,themeCurrent.accent,depth*.055f)*light;shade.a=1;
                if(!SdfLabel(side,digits,TextStyle(size,shade,FontWeight.Black),rainbow:rainbow,brightness:light,preciseSize:52*pulse))Label(side,digits,TextStyle(size,shade,FontWeight.Black),rainbow:rainbow,rainbowDepth:light);
            }
            if(!SdfLabel(face,digits,TextStyle(size,tint,FontWeight.Black),rainbow:rainbow,preciseSize:52*pulse))Label(face,digits,TextStyle(size,tint,FontWeight.Black),rainbow:rainbow);
            if(age>=0&&age<1.05f&&scoreAward>0)
            {
                float p=Mathf.Clamp01(age/1.05f);
                float opacity=1-Ease(Mathf.Clamp01((p-.45f)/.55f));
                AnimatedLabel(new Rect(225,65-18*Ease(p),120,30),"+"+Number(scoreAward),TextStyle(scoreClear?23:18,themeCurrent.accent,true),opacity);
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
                DrawPiece(moving,Around(Vector2.Lerp(moveStart,r.center,travel),BoardCell*Mathf.Lerp(1.40f,1f,travel)));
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
                    AnimatedLabel(new Rect(r.x-12,r.y+10-30*Ease(progress),r.width+24,36),"+"+gain,TextStyle(20,themeCurrent.accent,true),1-progress);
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
            AnimatedLabel(new Rect(r.x-12,r.y+20-34*p,r.width+24,40),"+"+gain,heading,1-burst);
        }
        private void DrawShapeBurst(Shape shape,Vector2 center,float t,float power)
        {
            if(reducedEffects||t>=1f)return;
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
                FillParticle(pos,size,tint,sprites[(int)shape,j%4],j*31+(j%2==0?1:-1)*t*100);
            }
        }
        // All effects use the existing pooled UI graphics; no per-frame particle objects.
        private void DrawFxRing(Vector2 center,float radius,Color color,float alpha,int count)
        {
            if(reducedEffects||alpha<=0f)return;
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
            if(reducedEffects||t>=1f)return;
            float p=Ease(t),fade=(1-t)*(1-t)*.95f;
            float fragmentSize=Mathf.Max(1,size*(1-.65f*t));
            for(int j=0;j<count;j++)
            {
                float angle=j*2.399963f,dist=reach*(.45f+(j%7)*.09f)*p;
                Vector2 pos=center+new Vector2(Mathf.Cos(angle)*dist,Mathf.Sin(angle)*dist+12*t*t);
                Color tint=rainbow?Colors[j%4]:color;tint.a=fade;
                FillParticle(pos,fragmentSize,tint,Texture2D.whiteTexture,j*37+t*150);
            }
        }
        private void DrawDragTrail(float now)
        {
            var held=Held();if(held==null||reducedEffects)return;
            for(int k=trailCount-1;k>=0;k--)
            {
                float age=now-trailTimes[k];if(age>=.14f)continue;
                float fade=1-age/.14f;
                Color color=Colors[held.Outer];color.a=.13f*fade*(1-k/(float)trailPoints.Length);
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
            AnimatedLabel(new Rect(95,48,170,26),T("New best!","Новый рекорд!"),TextStyle(15,gold,FontWeight.Black),fade);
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
            settingsOpen=false;drawingSettings=false;settingsFirstButton=int.MaxValue;
            confirmNewOpen=confirmFromSettings=false;
            geroDrawStart=-1;
            if(page==Page.Play||next==Page.Play){geroMood=GeroMood.Neutral;geroMoodUntil=0;geroTapAt=-100f;}
            
            redraw=true;
            source=hover=activeFinger=-1;ResetFeel();page=next;nextAtmosphereFrame=0;pageEntered=Time.unscaledTime;pageRevision++;clickedButton=-1;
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
        private bool Action(Rect r,string label,bool primary=false,Color? face=null,int fontSize=17,IconRegion icon=null,bool silent=false,bool invisible=false,IconRegion flatIcon=null)
        {
            if(icon==null&&flatIcon==null&&(label=="Back"||label=="Назад"))flatIcon=BackArrowIcon();
            Color buttonFace=face??(primary?Accent:ButtonColor);
            // One raised button style across every page, including compact icon buttons.
            if(!invisible)
            {
            float depth=Mathf.Clamp(r.height*.075f,2.5f,4f);
            // Solid side wall, no detached shadow or glossy bevel.
            if(drawingSettings&&!primary)buttonFace=Color.Lerp(buttonFace,Color.white,.09f);
            Color side=Color.Lerp(buttonFace,Color.black,drawingSettings?.48f:.23f);
            side.a=buttonFace.a;
            Rounded(new Rect(r.x,r.y+depth,r.width,r.height-depth),side,.85f);
            Rounded(new Rect(r.x,r.y,r.width,r.height-depth),buttonFace,.85f,Relief.Flat);
            if(icon!=null)Fill(Around(r.center,Mathf.Min(r.width,r.height)*.68f),primary?new Color32(22,58,56,255):Ink,icon);
            else if(flatIcon!=null)IconLabel(new Rect(r.x+6,r.y+2,r.width-12,r.height-4),label,TextStyle(fontSize,primary?new Color32(22,58,56,255):Ink,true),flatIcon,fontSize*.92f,6,true);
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
            bool interactable=(!settingsOpen||drawingSettings)&&(page!=Page.End||!endInputLocked);
            if(button.interactable!=interactable)button.interactable=interactable;
            Place((RectTransform)button.transform,r);
            if(button.transform.GetSiblingIndex()!=drawOrder)button.transform.SetSiblingIndex(drawOrder);
            drawOrder++;
            if(button.interactable&&clickedButton==id&&clickedPage==page&&clickedRevision==pageRevision){clickedButton=-1;if(!silent)Play(buttonClip);return true;}
            return false;
        }
        private IconRegion backArrowIcon;
        private IconRegion BackArrowIcon()
        {
            if(backArrowIcon!=null)return backArrowIcon;
            // Original HardArtcore SimpleIcons filled back arrow.
            var texture=new Texture2D(2,2,TextureFormat.RGBA32,false);
            texture.LoadImage(System.Convert.FromBase64String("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"),true);
            texture.filterMode=FilterMode.Bilinear;
            texture.wrapMode=TextureWrapMode.Clamp;
            backArrowIcon=new IconRegion{texture=texture,uv=new Rect(0,0,1,1)};
            return backArrowIcon;
        }
        private bool BackButton()
        {
            return Action(new Rect(45,592,270,48),T("Back","Назад"),false,ButtonColor,17);
        }
        private void NewRequest()
        {
            if(page!=Page.NestXO&&(page!=Page.Play||mode==Mode.Classic||InLesson))return;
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
            bool animating=(page==Page.NestXO&&!reducedEffects&&(now-xoDestroyedAt[0]<XoBurstDuration||now-xoDestroyedAt[1]<XoBurstDuration))||((page==Page.Play||page==Page.Home||page==Page.End)&&(activeAchievement>=0||achievementQueue.Count>0))||now-shareNoticeAt<2f||themeAnimating||now-pageEntered<.18f||page==Page.Studio||page==Page.Splash||(page==Page.End&&now-pageEntered<1.0f)||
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
            imageCursor=panelCursor=textCursor=sdfCursor=buttonCursor=drawOrder=0;
            ResetLayer(scoreLayer);ResetLayer(motionLayer);
            if(pageGroup.alpha!=1f)pageGroup.alpha=1f;
            if(page==Page.Play && InLesson && !settingsOpen && moveTarget>=0 && Time.unscaledTime-moveTime>=.95f)
            {if(lesson==4)EndTutorial(true);else LoadLesson(lesson+1);}
            if(page==Page.Play && !InLesson && over && Time.unscaledTime-moveTime>=.85f)Navigate(Page.End);
            if(page!=Page.Play)
            {
                DrawMenu();if(page==Page.End||page==Page.Home)DrawAchievementToast(now);if(settingsOpen)DrawSettingsPopup();FinishFrame();return;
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
                    Vector2 center=r.center+new Vector2(0,20*(1-Ease(appear)));
                    DrawPiece(game.Tray(i),Around(center,77*(.60f+.40f*Bounce(appear))),Ease(appear),trayShadow:true);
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
                UnityEngine.Profiling.Profiler.BeginSample("NestPop.ThemeWordmark");
                try{DrawWordmark(new Vector2(180,334),1,1,phase);}finally{UnityEngine.Profiling.Profiler.EndSample();}
            }
            DrawAchievementToast(now);
            // Drag is rendered independently above the board.
            if(settingsOpen)DrawSettingsPopup();
            FinishFrame();
        }
        private int previousPanels,previousSdfTexts,previousTexts,previousButtons;
        private float nextFontDiagnostic;
        private void FinishFrame()
        {
            if(logUiDiagnostics&&(Application.isEditor||Debug.isDebugBuild)&&Time.unscaledTime>=nextFontDiagnostic)
            {
                nextFontDiagnostic=Time.unscaledTime+10;
                int legacy=textCursor+scoreLayer.textsUsed+motionLayer.textsUsed;
                int sdf=sdfCursor+scoreLayer.sdfUsed+motionLayer.sdfUsed;
                Debug.Log("NestPop text usage: legacy="+legacy+" SDF="+sdf);
            }
            FinishLayer(scoreLayer);FinishLayer(motionLayer);
            // Only retire objects that were used by the preceding full draw.
            for(int i=imageCursor;i<images.Count;i++)if(images[i].gameObject.activeSelf)images[i].gameObject.SetActive(false);
            for(int i=panelCursor;i<previousPanels;i++)if(panels[i].gameObject.activeSelf)panels[i].gameObject.SetActive(false);
            for(int i=sdfCursor;i<previousSdfTexts;i++)if(sdfTexts[i].gameObject.activeSelf)sdfTexts[i].gameObject.SetActive(false);
            for(int i=textCursor;i<previousTexts;i++)if(texts[i].gameObject.activeSelf)texts[i].gameObject.SetActive(false);
            for(int i=buttonCursor;i<previousButtons;i++)if(uiButtons[i].gameObject.activeSelf)uiButtons[i].gameObject.SetActive(false);
            previousPanels=panelCursor;previousSdfTexts=sdfCursor;previousTexts=textCursor;previousButtons=buttonCursor;
            clickedButton=-1;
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
            if(audioSource!=null)audioSource.Stop();
        }
        private void OnApplicationQuit(){Persist();if(saveDue>=0)FlushSave();}
        private void OnApplicationFocus(bool focus){redraw=true;if(focus)ConfigureFramePacing();if(!focus){source=hover=activeFinger=-1;returning=null;clickedButton=-1;Persist();if(saveDue>=0)FlushSave();}}
        private void OnApplicationPause(bool paused){redraw=true;appPaused=paused;if(!paused){ConfigureFramePacing();nextAtmosphereFrame=0;}if(paused&&audioSource!=null)audioSource.Stop();if(paused){source=hover=activeFinger=-1;returning=null;clickedButton=-1;Persist();if(saveDue>=0)FlushSave();if(page==Page.Play&&!over&&!InLesson)Settings();}}
    }
}
