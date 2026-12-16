using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.Build.Profile;
using UnityEngine;

namespace Within.Editor
{
    // Postprocess every Web build, including builds launched from Build Profiles.
    public sealed class NestPopWebBuild : IPostprocessBuildWithReport
    {
        public int callbackOrder => 1000;
        private const string ProfilePath="Assets/Settings/Build Profiles/Web.asset";
        private const string PendingKey="NestPop.WebBuild.Pending";
        [MenuItem("Nest Pop/Bake Static Textures")]
        public static void BakeTextures()=>Within.Presentation.Prototype.BakeStaticTextures();
        [MenuItem("Nest Pop/Build PWA")]
        public static void Build()
        {
            if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.WebGL, BuildTarget.WebGL))
                throw new BuildFailedException("Install Web Build Support in Unity Hub.");
            var profile=AssetDatabase.LoadAssetAtPath<BuildProfile>(ProfilePath);
            if(profile==null)throw new BuildFailedException("Missing Nest Pop Web build profile.");
            if(EditorUserBuildSettings.activeBuildTarget==BuildTarget.WebGL && BuildProfile.GetActiveBuildProfile()==profile)
            {
                BuildActive(profile);return;
            }
            SessionState.SetBool(PendingKey,true);
            try { BuildProfile.SetActiveBuildProfile(profile); }
            catch { SessionState.EraseBool(PendingKey);throw; }
            QueuePending();
        }
        [InitializeOnLoadMethod]
        private static void QueuePending()
        {
            if(!SessionState.GetBool(PendingKey,false))return;
            EditorApplication.update-=ResumeBuild;
            EditorApplication.update+=ResumeBuild;
        }
        private static void ResumeBuild()
        {
            if(EditorApplication.isCompiling||EditorApplication.isUpdating||BuildPipeline.isBuildingPlayer)return;
            EditorApplication.update-=ResumeBuild;
            if(!SessionState.GetBool(PendingKey,false))return;
            SessionState.EraseBool(PendingKey);
            var profile=AssetDatabase.LoadAssetAtPath<BuildProfile>(ProfilePath);
            if(profile==null||EditorUserBuildSettings.activeBuildTarget!=BuildTarget.WebGL||BuildProfile.GetActiveBuildProfile()!=profile)
            {
                Debug.LogError("Nest Pop: Web profile switch did not complete. Select Web in Build Profiles and retry.");return;
            }
            BuildActive(profile);
        }
        private static void BuildActive(BuildProfile profile)
        {
            if(EditorUserBuildSettings.development || EditorUserBuildSettings.allowDebugging)
                throw new BuildFailedException("Disable Development Build and Script Debugging in the Web profile for a protected release.");
            // Only clean the selected platform's generated output, never Android or project assets.
            const string output="Builds/Web";
            string root=Path.GetFullPath(output);
            if(Directory.Exists(root))Directory.Delete(root,true);
            Directory.CreateDirectory(root);
            try
            {
                Within.Presentation.Prototype.BakeStaticTextures();
                PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Brotli;
                PlayerSettings.WebGL.decompressionFallback = false;
                PlayerSettings.WebGL.initialMemorySize = 64;
                var web=NamedBuildTarget.WebGL;
                PlayerSettings.SetIl2CppCodeGeneration(web,Il2CppCodeGeneration.OptimizeSize);
                PlayerSettings.SetManagedStrippingLevel(web,ManagedStrippingLevel.High);
                // The Web module is optional on Android-only editor installations.
                var webSettings=Type.GetType("UnityEditor.WebGL.UserBuildSettings, UnityEditor.WebGL.Extensions",false);
                var optimization=webSettings?.GetProperty("codeOptimization",System.Reflection.BindingFlags.Public|System.Reflection.BindingFlags.Static);
                if(optimization!=null && optimization.CanWrite && optimization.PropertyType.IsEnum &&
                    Enum.GetNames(optimization.PropertyType).Contains("DiskSizeLTO"))
                    optimization.SetValue(null,Enum.Parse(optimization.PropertyType,"DiskSizeLTO"));
                else Debug.LogWarning("Nest Pop: Web Disk Size LTO setting unavailable; keeping current optimization.");
                Debug.Log("Nest Pop Web settings: IL2CPP="+PlayerSettings.GetIl2CppCodeGeneration(web)+
                    ", stripping="+PlayerSettings.GetManagedStrippingLevel(web)+
                    ", WASM="+(optimization?.GetValue(null)?.ToString()??"default"));

                var report=BuildPipeline.BuildPlayer(new BuildPlayerWithProfileOptions {
                    buildProfile=profile,locationPathName=output,options=BuildOptions.DetailedBuildReport
                });
                if(report.summary.result!=BuildResult.Succeeded)throw new BuildFailedException("Web build failed: "+report.summary.result);
            }
            catch
            {
                if(Directory.Exists(root))Directory.Delete(root,true);
                throw;
            }
        }
        private static bool IsUnusedTemplateImage(string root,string path)
        {
            if(!string.Equals(Path.GetDirectoryName(path),Path.Combine(root,"TemplateData"),StringComparison.OrdinalIgnoreCase))return false;
            string name=Path.GetFileName(path);
            return name.StartsWith("unity-logo",StringComparison.OrdinalIgnoreCase)||
                   name.StartsWith("progress-bar-",StringComparison.OrdinalIgnoreCase)||
                   name=="favicon.ico"||name=="fullscreen-button.png"||name=="MemoryProfiler.png"||name=="webmemd-icon.png";
        }
        public void OnPostprocessBuild(BuildReport report)
        {
            if (report.summary.platform != BuildTarget.WebGL) return;
            string root = Path.GetFullPath(report.summary.outputPath);
            string buildDir=Path.Combine(root,"Build");
            if(Directory.Exists(buildDir) && Directory.GetFiles(buildDir,"*.unityweb",SearchOption.AllDirectories).Length>0)
                throw new BuildFailedException("Nest Pop Web: Unity produced .unityweb files. In the active Web Build Profile Player Settings overrides, set Compression Format to Brotli and disable Decompression Fallback, then rebuild.");
            string source = Path.Combine(Application.dataPath, "WebSupport");
            foreach (string file in new[]{"manifest.webmanifest","sw.js","pwa.css","pwa.js"})
                File.Copy(Path.Combine(source,file),Path.Combine(root,file),true);
            // Generate opaque, correctly sized icons from the original studio artwork.
            var original = new Texture2D(2,2);
            try
            {
                if (!original.LoadImage(File.ReadAllBytes(Path.Combine(Application.dataPath,"Branding/INNEST-Custom-Icon.png"))))
                    throw new BuildFailedException("Could not read Nest Pop icon.");
                foreach (int size in new[]{16,32,48,180,192,512})
                {
                    var icon=new Texture2D(size,size,TextureFormat.RGB24,false);
                    try {
                        var pixels=new Color[size*size];
                        for(int y=0;y<size;y++)for(int x=0;x<size;x++){
                            Color c=original.GetPixelBilinear((x+.5f)/size,(y+.5f)/size);
                            pixels[y*size+x]=Color.Lerp(new Color(.35f,.23f,.20f),c,c.a);
                        }
                        icon.SetPixels(pixels);icon.Apply();File.WriteAllBytes(Path.Combine(root,"icon-"+size+".png"),icon.EncodeToPNG());
                    } finally { UnityEngine.Object.DestroyImmediate(icon); }
                }
            } finally { UnityEngine.Object.DestroyImmediate(original); }
            string index=Path.Combine(root,"index.html");
            string html=File.ReadAllText(index);
            html=System.Text.RegularExpressions.Regex.Replace(html, @"<title>[^<]*</title>", "<title>Nest Pop</title>", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            // Remove the Unity template favicon before adding studio icons.
            html=System.Text.RegularExpressions.Regex.Replace(html,
                @"<link\b(?=[^>]*\brel\s*=\s*[""'](?:shortcut\s+)?icon[""'])[^>]*>", "",
                System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            const string marker="<!-- Nest Pop PWA -->";
            if(!html.Contains(marker)){
                int head=html.IndexOf("</head>",StringComparison.OrdinalIgnoreCase);
                if(head<0)throw new BuildFailedException("Web template has no head.");
                html=html.Insert(head,marker+"\n<link rel=\"icon\" type=\"image/png\" sizes=\"16x16\" href=\"icon-16.png\">\n<link rel=\"icon\" type=\"image/png\" sizes=\"32x32\" href=\"icon-32.png\">\n<link rel=\"icon\" type=\"image/png\" sizes=\"48x48\" href=\"icon-48.png\">\n<link rel=\"manifest\" href=\"manifest.webmanifest\">\n<link rel=\"apple-touch-icon\" href=\"icon-180.png\">\n<meta name=\"mobile-web-app-capable\" content=\"yes\">\n<meta name=\"apple-mobile-web-app-capable\" content=\"yes\">\n<meta name=\"apple-mobile-web-app-status-bar-style\" content=\"black-translucent\">\n<meta name=\"theme-color\" content=\"#211a2d\">\n<link rel=\"stylesheet\" href=\"pwa.css\">\n<script defer src=\"pwa.js\"></script>\n");
                File.WriteAllText(index,html);
            }
            // The default Unity mobile template may force devicePixelRatio=1.
            // Override immediately before startup, after all template-specific settings.
            const string resolutionMarker="/* Nest Pop HiDPI */";
            if(!html.Contains(resolutionMarker))
            {
                var startup=new System.Text.RegularExpressions.Regex(@"createUnityInstance\s*\(\s*canvas\s*,\s*config\s*,");
                if(!startup.IsMatch(html))throw new BuildFailedException("Unity Web startup call not found; cannot configure HiDPI.");
                html=startup.Replace(html,m=>"(/* Nest Pop HiDPI */ config.autoSyncPersistentDataPath=true, config.matchWebGLToCanvasSize=true, config.devicePixelRatio=Math.max(1,Math.min(window.devicePixelRatio||1,3)), createUnityInstance)(canvas, config,",1);
                File.WriteAllText(index,html);
            }
            // Cloudflare Pages needs explicit MIME and encoding for Unity precompressed assets.
            var headers=new StringBuilder();
            foreach(string file in Directory.GetFiles(root,"*",SearchOption.AllDirectories))
            {
                string rel=file.Substring(root.Length).TrimStart(Path.DirectorySeparatorChar,Path.AltDirectorySeparatorChar).Replace('\\','/');
                string encoding=rel.EndsWith(".br")?"br":rel.EndsWith(".gz")?"gzip":null;
                if(encoding==null)continue;
                string bare=rel.Substring(0,rel.Length-3);
                string mime=bare.EndsWith(".js")?"application/javascript":bare.EndsWith(".wasm")?"application/wasm":"application/octet-stream";
                headers.Append('/').Append(rel).Append("\n  Content-Type: ").Append(mime).Append("\n  Content-Encoding: ").Append(encoding).Append("\n  Cache-Control: no-cache\n\n");
            }
            headers.Append("/icon-16.png\n  Cache-Control: no-cache\n\n/icon-32.png\n  Cache-Control: no-cache\n\n/icon-48.png\n  Cache-Control: no-cache\n\n/icon-180.png\n  Cache-Control: no-cache\n\n/icon-192.png\n  Cache-Control: no-cache\n\n/icon-512.png\n  Cache-Control: no-cache\n\n/manifest.webmanifest\n  Cache-Control: no-cache\n\n/sw.js\n  Cache-Control: no-cache\n\n/index.html\n  Cache-Control: no-cache\n");
            File.WriteAllText(Path.Combine(root,"_headers"),headers.ToString());
            // Debug sidecars must never be published with the executable release.
            foreach(string file in Directory.GetFiles(root,"*",SearchOption.AllDirectories))
            {
                string name=Path.GetFileName(file).ToLowerInvariant();
                if(name.EndsWith(".map")||name.EndsWith(".pdb")||name.EndsWith(".mdb")||
                   name.Contains(".symbols.json")||name.EndsWith(".wasm.debug")||
                   name.EndsWith(".wasm.debug.br")||name.EndsWith(".wasm.debug.gz"))
                    File.Delete(file);
            }
            // Hash every build asset; a new release gets a new offline cache.
            var files=Directory.GetFiles(root,"*",SearchOption.AllDirectories)
                .Where(p=>!IsUnusedTemplateImage(root,p)&&!p.EndsWith(".map")&&!p.EndsWith(".DS_Store")&&Path.GetFileName(p)!="sw.js"&&Path.GetFileName(p)!="_headers")
                .OrderBy(p=>p,StringComparer.Ordinal).ToArray();
            var urls=new StringBuilder();var hashes=new StringBuilder(headers.ToString());
            using(var sha=SHA256.Create()){
                foreach(string file in files){
                    string rel=file.Substring(root.Length).TrimStart(Path.DirectorySeparatorChar,Path.AltDirectorySeparatorChar).Replace('\\','/');
                    if(urls.Length>0)urls.Append(',');
                    urls.Append('"').Append(Uri.EscapeDataString(rel).Replace("%2F","/")).Append('"');
                    using(var stream=File.OpenRead(file)) hashes.Append(Convert.ToBase64String(sha.ComputeHash(stream)));
                }
                string id=BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(hashes.ToString()))).Replace("-","").Substring(0,20);
                string sw=Path.Combine(root,"sw.js");
                File.WriteAllText(sw,File.ReadAllText(sw).Replace("__BUILD_ID__",id).Replace("__PRECACHE_URLS__",urls.ToString()));
            }
            var sizeReport=new StringBuilder("Nest Pop Web build size (on disk):");
            long total=0;
            foreach(string file in Directory.GetFiles(buildDir,"*",SearchOption.AllDirectories).OrderByDescending(file=>new FileInfo(file).Length))
            {
                long bytes=new FileInfo(file).Length;total+=bytes;
                sizeReport.Append("\n").Append(Path.GetFileName(file)).Append(": ").Append(bytes.ToString("N0")).Append(" bytes");
            }
            sizeReport.Append("\nTotal Build/: ").Append(total.ToString("N0")).Append(" bytes");
            Debug.Log(sizeReport.ToString());
            var resourceReport=new StringBuilder("Nest Pop packed assets (before outer Brotli compression):");
            var entries=report.packedAssets.SelectMany(asset=>asset.contents)
                .GroupBy(entry=>string.IsNullOrEmpty(entry.sourceAssetPath)?"<internal>":entry.sourceAssetPath)
                .Select(group=>new { path=group.Key, bytes=group.Aggregate(0UL,(sum,entry)=>sum+entry.packedSize) })
                .OrderByDescending(entry=>entry.bytes).ToArray();
            foreach(var entry in entries.Take(25))
                resourceReport.Append("\n").Append(entry.bytes.ToString("N0")).Append(" bytes | ").Append(entry.path);
            ulong generated=entries.Where(entry=>entry.path.StartsWith("Assets/Resources/NestPopGenerated/",StringComparison.Ordinal))
                .Aggregate(0UL,(sum,entry)=>sum+entry.bytes);
            resourceReport.Append("\nGenerated textures total: ").Append(generated.ToString("N0")).Append(" bytes");
            if(entries.Length==0)resourceReport.Append("\nNo packed asset entries available.");
            Debug.Log(resourceReport.ToString());
            // Keep internal asset paths out of the public Cloudflare deployment.
            File.WriteAllText(Path.GetFullPath("Builds/NestPop-Web-Assets.txt"),sizeReport.ToString()+"\n\n"+resourceReport.ToString());

            Debug.Log("Nest Pop PWA ready: "+root);
        }
    }
}
