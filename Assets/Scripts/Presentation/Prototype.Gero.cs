using UnityEngine;
using UnityEngine.UI;

namespace NestPop.Presentation
{
    public sealed partial class Prototype
    {
        private Texture2D[] geroLayers;
        private bool geroLoaded;
        private bool geroRigReady;
        private int geroDrawStart=-1,geroDrawOrder;
        private void RefreshGeroOnly()
        {
            if(geroDrawStart<0){redraw=true;return;}
            int previousCursor=imageCursor,previousOrder=drawOrder;
            imageCursor=geroDrawStart;drawOrder=geroDrawOrder;
            DrawGero(true);
            imageCursor=previousCursor;drawOrder=previousOrder;
        }
        private readonly System.Collections.Generic.List<Texture2D> geroBakedTextures = new System.Collections.Generic.List<Texture2D>();
        private enum GeroMood { Neutral, Happy, Sad, Surprise, Celebrate, Sleep }
        private GeroMood geroMood;
        private float geroMoodUntil;
        private Texture2D[] geroFaces;
        private Texture2D[] geroRig;
        private void SetGeroMood(GeroMood mood, float duration)
        {
            geroMood = mood;
            geroMoodUntil = Time.unscaledTime + duration;
            redraw = true;
        }
        private const float GeroTapMotionDuration = .68f;
        private const float GeroTapReactionDuration = GeroTapMotionDuration;
        private float geroTapAt = -100f;
        private float GeroTapProgress(float now) => Mathf.Clamp01((now - geroTapAt) / GeroTapMotionDuration);
        private bool TryGeroTap(float now)
        {
            if (GeroTapProgress(now) < 1f) return false;
            geroTapAt = now;
            SetGeroMood(GeroMood.Happy, GeroTapReactionDuration);
            return true;
        }
        private float geroGreetingAt = -100f;
        private float geroBlinkAt = -100f;
        private float geroIdleAt = -100f;
        private static readonly string[] GeroLayerNames = { "feet", "arms", "body", "eyes", "mouth" };

        private bool LoadGero()
        {
            if (!geroLoaded)
            {
                geroLoaded = true;

                geroLayers = new Texture2D[GeroLayerNames.Length];
                for (int i = 3; i < geroLayers.Length; i++)
                    geroLayers[i] = Resources.Load<Texture2D>("GERO/" + GeroLayerNames[i]);
                string[] rig = { "rig_body", "arm_left", "arm_right", "foot_left", "foot_right", "crest" };
                geroRig = new Texture2D[rig.Length];
                for (int i = 0; i < rig.Length; i++) geroRig[i] = Resources.Load<Texture2D>("GERO/" + rig[i]);
                geroRigReady = System.Array.TrueForAll(geroRig, texture => texture != null);
                if(geroRigReady)
                {
                    for (int i = 0; i < geroRig.Length; i++) geroRig[i] = BakeGeroVolume(geroRig[i]);
                }
                else
                {
                    for (int i = 0; i < 3; i++) geroLayers[i] = BakeGeroVolume(Resources.Load<Texture2D>("GERO/" + GeroLayerNames[i]));
                }
                string[] faces = { "eyes_happy", "eyes_sad", "eyes_sleep", "mouth_happy", "mouth_sad", "mouth_surprise", "mouth_sleep" };
                geroFaces = new Texture2D[faces.Length];
                for (int i = 0; i < faces.Length; i++) geroFaces[i] = Resources.Load<Texture2D>("GERO/" + faces[i]);
            }
            for(int i=geroRigReady?3:0;i<geroLayers.Length;i++)
                if(geroLayers[i]==null)return false;
            return true;
        }

        // Bake lighting into the original alpha masks once; the rig UVs and pivots stay intact.
        private Texture2D BakeGeroVolume(Texture2D source)
        {
            if (source == null) return null;
            int w = source.width, h = source.height;
            var previous = RenderTexture.active;
            var rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Default);
            Texture2D baked = null;
            try
            {
                Graphics.Blit(source, rt);
                RenderTexture.active = rt;
                baked = new Texture2D(w, h, TextureFormat.RGBA32, true);
                baked.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                var pixels = baked.GetPixels32();
                int left=w, right=0, bottom=h, top=0;
                for(int y=0;y<h;y++) for(int x=0;x<w;x++)
                    if(pixels[y*w+x].a>128){left=Mathf.Min(left,x);right=Mathf.Max(right,x);bottom=Mathf.Min(bottom,y);top=Mathf.Max(top,y);}
                float rx=Mathf.Max(1,(right-left)*.5f), ry=Mathf.Max(1,(top-bottom)*.5f);
                float cx=(left+right)*.5f, cy=(bottom+top)*.5f;
                for(int y=0;y<h;y++) for(int x=0;x<w;x++)
                {
                    int i=y*w+x; Color32 p=pixels[i]; if(p.a==0)continue;
                    float nx=(x-cx)/rx, ny=(y-cy)/ry;
                    float nz=Mathf.Sqrt(Mathf.Max(0,1-nx*nx-ny*ny));
                    float diffuse=Mathf.Clamp01(-.38f*nx+.48f*ny+.79f*nz);
                    float light=.90f+.12f*diffuse;
                    // A restrained inner bevel on the lower/right edge, never outside the alpha mask.
                    int step=Mathf.Max(1,Mathf.RoundToInt(Mathf.Min(rx,ry)*.09f));
                    int sx=Mathf.Min(w-1,x+step), sy=Mathf.Max(0,y-step);
                    float rim=Mathf.Clamp01((p.a-pixels[sy*w+sx].a)/255f);
                    light-=.055f*rim;
                    // Preserve hue, facial markings and the exact transparency.
                    p.r=(byte)Mathf.Clamp(Mathf.RoundToInt(p.r*light),0,255);
                    p.g=(byte)Mathf.Clamp(Mathf.RoundToInt(p.g*light),0,255);
                    p.b=(byte)Mathf.Clamp(Mathf.RoundToInt(p.b*light),0,255);
                    pixels[i]=p;
                }
                // Extend edge RGB into fully transparent texels before mip generation.
                // Keep alpha unchanged; each pass reads only the previous pass.
                var known = new bool[pixels.Length];
                for (int i = 0; i < pixels.Length; i++) known[i] = pixels[i].a > 0;
                for (int pass = 0; pass < 4; pass++)
                {
                    var next = (bool[])known.Clone();
                    for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                    {
                        int i = y*w+x;
                        if (known[i]) continue;
                        int rr=0, gg=0, bb=0, count=0;
                        for (int dy=-1; dy<=1; dy++)
                        for (int dx=-1; dx<=1; dx++)
                        {
                            int xx=x+dx, yy=y+dy;
                            if (xx<0 || xx>=w || yy<0 || yy>=h) continue;
                            int j=yy*w+xx;
                            if (!known[j]) continue;
                            rr+=pixels[j].r; gg+=pixels[j].g; bb+=pixels[j].b; count++;
                        }
                        if (count==0) continue;
                        pixels[i]=new Color32((byte)(rr/count),(byte)(gg/count),(byte)(bb/count),0);
                        next[i]=true;
                    }
                    known=next;
                }
                baked.SetPixels32(pixels, 0);
                // Downsample straight-alpha textures using alpha-weighted RGB.
                int mw=w, mh=h;
                var level=pixels;
                for (int mip=1; mip<baked.mipmapCount; mip++)
                {
                    int nw=Mathf.Max(1,mw/2), nh=Mathf.Max(1,mh/2);
                    var lower=new Color32[nw*nh];
                    for(int y=0;y<nh;y++) for(int x=0;x<nw;x++)
                    {
                        int a=0, rr=0, gg=0, bb=0, ur=0, ug=0, ub=0;
                        for(int dy=0;dy<2;dy++) for(int dx=0;dx<2;dx++)
                        {
                            var p=level[Mathf.Min(mh-1,y*2+dy)*mw+Mathf.Min(mw-1,x*2+dx)];
                            a+=p.a; rr+=p.r*p.a; gg+=p.g*p.a; bb+=p.b*p.a;
                            ur+=p.r; ug+=p.g; ub+=p.b;
                        }
                        lower[y*nw+x]=new Color32(
                            (byte)(a>0?(rr+a/2)/a:ur/4),
                            (byte)(a>0?(gg+a/2)/a:ug/4),
                            (byte)(a>0?(bb+a/2)/a:ub/4),
                            (byte)((a+2)/4));
                    }
                    baked.SetPixels32(lower,mip);
                    level=lower; mw=nw; mh=nh;
                }
                baked.Apply(false,true);
                baked.filterMode=FilterMode.Trilinear; baked.mipMapBias=-.1f; baked.wrapMode=TextureWrapMode.Clamp;
                geroBakedTextures.Add(baked); return baked;
            }
            catch(System.Exception e)
            {
                if(baked!=null)Destroy(baked);
                Debug.LogWarning("GERO texture bake failed: "+e.Message); return source;
            }
            finally { RenderTexture.active=previous; RenderTexture.ReleaseTemporary(rt); }
        }

        // Uses the pooled UI renderer at the active home display cadence.
        private Texture2D[] studioGeroLayers;
        private Texture2D[] studioGeroRig;
        private void DrawStudioGero(float time)
        {
            if(studioGeroLayers==null)
            {
                studioGeroLayers=new Texture2D[GeroLayerNames.Length];
                for(int i=0;i<studioGeroLayers.Length;i++)studioGeroLayers[i]=Resources.Load<Texture2D>("GERO/"+GeroLayerNames[i]);
                string[] rig={"rig_body","arm_left","arm_right","foot_left","foot_right","crest"};
                studioGeroRig=new Texture2D[rig.Length];
                for(int i=0;i<rig.Length;i++)studioGeroRig[i]=Resources.Load<Texture2D>("GERO/"+rig[i]);
            }
            float alpha=Ease(Mathf.Clamp01(time/.24f));
            float breath=reducedEffects?0:Mathf.Sin(time*4f)*1.5f;
            const float seatAnchor=212f/256f;
            var bounds=new Rect(135,207+7*(1-alpha)-breath*seatAnchor,90,90+breath);
            bool seated=System.Array.TrueForAll(studioGeroRig,tex=>tex!=null);
            if(seated)
            {
                var tint=new Color(1,1,1,alpha);
                Fill(bounds,tint,studioGeroRig[1]);Fill(bounds,tint,studioGeroRig[2]);
                Fill(bounds,tint,studioGeroRig[0]);Fill(bounds,tint,studioGeroRig[5]);
                var feet=bounds;feet.y+=2f;
                Fill(feet,tint,studioGeroRig[3]);Fill(feet,tint,studioGeroRig[4]);
            }
            // Match the home rig layer order; retain a fallback for missing assets.
            for(int layer=seated?3:0;layer<studioGeroLayers.Length;layer++)
            {
                int i=layer==0?1:layer==1?2:layer==2?0:layer;
                var tex=studioGeroLayers[i];if(tex==null)continue;
                var rect=bounds;
                if(i==0)rect.y+=2f;
                if(i==3&&!reducedEffects)
                {
                    float blink=1-.9f*Mathf.Clamp01(1-Mathf.Abs(time-.55f)/.08f);
                    float pivot=rect.y+rect.height*120f/256f;
                    rect.height*=blink;rect.y=pivot-rect.height*120f/256f;
                }
                Fill(rect,new Color(1,1,1,alpha),tex);
            }
        }
        private static readonly Rect GeroHomeBounds = new Rect(240, 289, 76, 76);

        private void DrawGero(bool animateOnly=false)
        {
            if (!LoadGero()) return;
            float now = Time.unscaledTime;
            if(!animateOnly)
            {
                // The visible seated mascot has priority over the small overlapping button area.
                var hit=GeroHomeBounds;hit.x+=8f;hit.width-=16f;hit.y+=5f;hit.height-=10f;
                if(!settingsOpen&&Action(hit,"",silent:true,invisible:true))TryGeroTap(now);
                geroDrawStart=imageCursor;geroDrawOrder=drawOrder;
            }
            if (now >= geroMoodUntil) geroMood = GeroMood.Neutral;
            float tap = GeroTapProgress(now);
            float age = tap * GeroTapMotionDuration;
            float flight = Mathf.Clamp01((age - .10f) / .30f);
            float bounce = reducedEffects ? 0f : 40f * flight * (1f - flight);
            float idleTime = geroIdleAt >= 0f ? now - geroIdleAt : now;
            float breath = reducedEffects ? 0f : Mathf.Sin(idleTime * 1.8f) * .75f;
            if (!reducedEffects && geroMood == GeroMood.Celebrate) bounce += Mathf.Abs(Mathf.Sin(now * 10f)) * 8f;
            // Keep motion proportional to the compact side placement.
            float sizeScale = GeroHomeBounds.width / 104f;
            var bounds = GeroHomeBounds;
            bounds.y -= bounce * sizeScale;
            const float seatAnchor = 212f / 256f;
            bounds.height += breath * sizeScale;
            bounds.y -= breath * sizeScale * seatAnchor;
            bool rigReady = geroRigReady;
            if (rigReady)
            {
                float motion = reducedEffects ? 0f : 1f;
                float greetingAge = now - Mathf.Max(pageEntered, geroGreetingAt);
                float wave = greetingAge >= 0f && greetingAge < 1.2f ? Mathf.Sin(greetingAge * Mathf.PI / 1.2f) * (35f + 22f * Mathf.Sin(greetingAge * 19f)) : 0f;
                float pulse = Mathf.Sin(flight * Mathf.PI);
                float anticipation = age < .10f ? Mathf.Sin(age / .10f * Mathf.PI) : 0f;
                float landing = age >= .40f && age < .53f ? Mathf.Sin((age-.40f)/.13f*Mathf.PI) : 0f;
                float joy = geroMood == GeroMood.Celebrate ? Mathf.Sin(now * 10f) : 0f;
                float sad = geroMood == GeroMood.Sad ? 1f : 0f;
                float happy = geroMood == GeroMood.Happy ? Mathf.SmoothStep(0f,1f,Mathf.Clamp01((geroMoodUntil-now)/.30f)) : 0f;
                if (geroMood == GeroMood.Happy && tap < 1f) happy *= Mathf.SmoothStep(0f,1f,Mathf.Clamp01(tap*5f));
                float surprise = geroMood == GeroMood.Surprise ? 1f : 0f;
                float sleep = geroMood == GeroMood.Sleep ? 1f : 0f;
                float stretch = motion * (-.10f * anticipation - .12f * landing + .10f * pulse + .035f * joy + .07f * surprise - .035f * sad - .025f * sleep);
                float oldBottom = bounds.y + bounds.height * seatAnchor;
                float oldCenter = bounds.center.x;
                bounds.height *= 1f + stretch;
                bounds.width /= 1f + stretch;
                bounds.y = oldBottom - bounds.height * seatAnchor;
                bounds.x = oldCenter - bounds.width * .5f;
                float sway = Mathf.Sin(now * 1.8f);
                // Bend each limb along its length, keeping the root inside the body.
                float leftLift = Mathf.Clamp(1.5f * sway + 22f * pulse + 28f * happy + 35f * Mathf.Max(0f, joy) - 8f * sad, -5f, 68f);
                float rightLift = Mathf.Clamp(1.5f * sway + wave + 22f * pulse + 28f * happy + 35f * Mathf.Max(0f, joy) - 8f * sad, -5f, 75f);
                float crestBend = motion * (4f * Mathf.Sin(now * 2.4f - .8f)
                    + 12f * Mathf.Sin(tap * Mathf.PI * 2f - .5f) * (1f - tap) * Mathf.SmoothStep(0f,1f,Mathf.Clamp01(tap*5f))
                    + 9f * Mathf.Sin(now * 10f - 1f) * (geroMood == GeroMood.Celebrate ? 1f : 0f));
#if UNITY_EDITOR
                if (geroDebugManualPose)
                {
                    leftLift = rightLift = geroDebugArmLift;
                    crestBend = motion * geroDebugCrestBend;
                }
#endif
                // Arms behind body: the overlapping roots are hidden by the body silhouette.
                GeroSoftPart(bounds, geroRig[1], 103, 151, -.5f, .866f, 48f, motion * leftLift, 0f, new Rect(55, 134, 72, 78));
                GeroSoftPart(bounds, geroRig[2], 237, 145, .588f, .809f, 48f, -motion * rightLift, 0f, new Rect(213, 127, 70, 78));
                // The green silhouette includes the crest base. Warp it and the gold
                // overlay identically, so no undeformed silhouette is left behind.
                GeroSoftPart(bounds, geroRig[0], 167, 76, 0, -1, 45f, 0f, crestBend, new Rect(75, 24, 188, 210));
                GeroSoftPart(bounds, geroRig[5], 167, 76, 0, -1, 45f, 0f, crestBend, new Rect(143, 24, 48, 58));
                // Feet overlap the lower body and button face in the seated pose.
                var feetBounds = bounds;
                feetBounds.y += 2f;
                GeroSoftPart(feetBounds, geroRig[3], 130, 210, 0, 1, 25f, motion * (2f * Mathf.Sin(idleTime * 2.5f) + 12f * pulse + 10f * joy), 0f, new Rect(98, 194, 64, 48));
                GeroSoftPart(feetBounds, geroRig[4], 202, 212, 0, 1, 25f, motion * (2f * Mathf.Sin(idleTime * 2.5f + Mathf.PI) - 12f * pulse - 10f * joy), 0f, new Rect(170, 196, 64, 48));
            }
            for (int i = rigReady ? 3 : 0; i < geroLayers.Length; i++)
            {
                var rect = bounds;
                float greeting = now - Mathf.Max(pageEntered, geroGreetingAt);
                if (i == 1 && !reducedEffects && greeting >= 0f && greeting < 1.2f)
                    rect.y -= Mathf.Sin(greeting * Mathf.PI / 1.2f) * (3f + 2f * Mathf.Sin(greeting * 18f));
                // Eye texture has common canvas bounds; collapse around eye center.
                if (i == 3 && !reducedEffects)
                {
                    float phase = now - geroBlinkAt < .16f ? now - geroBlinkAt : Mathf.Repeat(now, 4.7f);
                    float blink = phase < .16f ? Mathf.Max(.08f, Mathf.Abs(phase - .08f) / .08f) : 1f;
                    if (geroMood == GeroMood.Happy && geroMoodUntil-now < .20f)
                        blink = Mathf.Min(blink, Mathf.Lerp(.08f,1f,Mathf.Clamp01((geroMoodUntil-now)/.20f)));
                    else if (geroMood == GeroMood.Neutral && now-geroMoodUntil >= 0f && now-geroMoodUntil < .14f && now-geroTapAt < GeroTapReactionDuration+.14f)
                        blink = Mathf.Min(blink, Mathf.Lerp(.08f,1f,Mathf.Clamp01((now-geroMoodUntil)/.14f)));
                    if (tap < 1f) blink = Mathf.Min(blink, .35f + .65f * Mathf.Abs(2f * tap - 1f));
                    float pivot = rect.y + rect.height * (120f / 256f);
                    rect.height *= blink;
                    rect.y = pivot - rect.height * (120f / 256f);
                }
                if (i == 4 && tap < 1f && !reducedEffects)
                {
                    float smile = 1f + .22f * Mathf.Sin(tap * Mathf.PI);
                    float center = rect.center.x;
                    rect.width *= smile;
                    rect.x = center - rect.width * .5f;
                }
                Texture2D texture = geroLayers[i];
                int face = -1;
                if (i == 3)
                {
                    if (geroMood == GeroMood.Happy || geroMood == GeroMood.Celebrate) face = 0;
                    else if (geroMood == GeroMood.Sad) face = 1;
                    else if (geroMood == GeroMood.Sleep) face = 2;
                }
                if (i == 4)
                {
                    if (geroMood == GeroMood.Happy || geroMood == GeroMood.Celebrate) face = 3;
                    else if (geroMood == GeroMood.Sad) face = 4;
                    else if (geroMood == GeroMood.Surprise) face = 5;
                    else if (geroMood == GeroMood.Sleep) face = 6;
                }
                if (face >= 0 && geroFaces[face] != null) texture = geroFaces[face];
                Fill(rect, Color.white, texture);
            }
        }
        private void GeroSoftPart(Rect bounds, Texture2D texture, float x, float y,
            float dx, float dy, float length, float angle, float bend, Rect sourceRegion)
        {
            Fill(bounds, Color.white, texture, true);
            RawImage image = images[imageCursor - 1];
            var mesh = image.GetComponent<GeroSoftMesh>();
            if (mesh == null) mesh = image.gameObject.AddComponent<GeroSoftMesh>();
            mesh.Configure(new Vector2(x, y), new Vector2(dx, dy), length, angle, bend, sourceRegion);
        }

#if UNITY_EDITOR
        private bool geroDebugOpen;
        private static bool geroDebugVisible;
        [UnityEditor.MenuItem("Nest Pop/Toggle GERO Diagnostics")]
        private static void ToggleGeroDiagnostics()=>geroDebugVisible=!geroDebugVisible;
        private int geroDebugFilter = 2;
        private float geroDebugMipBias = -.1f;
        private void ApplyGeroDebugSampling()
        {
            foreach (var texture in geroBakedTextures)
            {
                if (texture == null) continue;
                texture.filterMode = (FilterMode)geroDebugFilter;
                texture.mipMapBias = geroDebugMipBias;
            }
        }
        private bool geroDebugManualPose;
        private float geroDebugArmLift;
        private float geroDebugCrestBend;
        private void OnGUI()
        {
            if (page != Page.Home || settingsOpen || !geroDebugVisible) return;
            // Use the same logical 360-wide coordinate space as the game UI.
            float scale = Mathf.Min(Screen.width / 360f, Screen.height / 660f);
            if (scale <= 0f) return;
            Matrix4x4 previousMatrix = GUI.matrix;
            GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(scale, scale, 1f));
            float width = geroDebugOpen ? 165f : 92f;
            GUILayout.BeginArea(new Rect(8, 8, width, geroDebugOpen ? 610 : 30), GUI.skin.box);
            if (GUILayout.Button(geroDebugOpen ? "GERO test: close" : "GERO test", GUILayout.Height(20)))
                geroDebugOpen = !geroDebugOpen;
            if (geroDebugOpen)
            {
                GUILayout.Label("FPS: " + Mathf.RoundToInt(1f / Mathf.Max(.0001f, Time.unscaledDeltaTime)));
                GUILayout.Label(LoadGero() ? "Textures: OK" : "Textures: missing");
                GUILayout.Label(geroRig != null && System.Array.TrueForAll(geroRig, t => t != null) ? "Soft rig: OK" : "Rig: missing");
                if (GUILayout.Button("Idle / breathing", GUILayout.Height(20))) GeroDebugPlay(0);
                if (GUILayout.Button("Blink", GUILayout.Height(20))) GeroDebugPlay(1);
                if (GUILayout.Button("Greeting / arms", GUILayout.Height(20))) GeroDebugPlay(2);
                if (GUILayout.Button("Tap / jump + smile", GUILayout.Height(20))) GeroDebugPlay(3);
                if (GUILayout.Button("Reset preview", GUILayout.Height(20))) GeroDebugPlay(4);
                if (GUILayout.Button("Happy", GUILayout.Height(20))) SetGeroMood(GeroMood.Happy, 3f);
                if (GUILayout.Button("Sad", GUILayout.Height(20))) SetGeroMood(GeroMood.Sad, 3f);
                if (GUILayout.Button("Surprise", GUILayout.Height(20))) SetGeroMood(GeroMood.Surprise, 3f);
                if (GUILayout.Button("Celebrate", GUILayout.Height(20))) SetGeroMood(GeroMood.Celebrate, 3f);
                if (GUILayout.Button("Sleep", GUILayout.Height(20))) SetGeroMood(GeroMood.Sleep, 5f);
                GUILayout.Label("Screen: " + Screen.width + " x " + Screen.height);
                GUILayout.Label("Baked layers: " + geroBakedTextures.Count);
                if (geroBakedTextures.Count > 0)
                    GUILayout.Label("Texture: " + geroBakedTextures[0].width + " x " + geroBakedTextures[0].height);
                GUILayout.Label("Filter: " + ((FilterMode)geroDebugFilter).ToString());
                if (GUILayout.Button("Change filter", GUILayout.Height(20)))
                { geroDebugFilter = (geroDebugFilter + 1) % 3; ApplyGeroDebugSampling(); }
                GUILayout.Label("Mip bias: " + geroDebugMipBias.ToString("F2"));
                float bias = GUILayout.HorizontalSlider(geroDebugMipBias, -1.5f, .5f);
                if (bias != geroDebugMipBias) { geroDebugMipBias = bias; ApplyGeroDebugSampling(); }
                bool manual = GUILayout.Toggle(geroDebugManualPose, "Manual soft rig pose");
                if (manual != geroDebugManualPose) { geroDebugManualPose = manual; redraw = true; }
                if (geroDebugManualPose)
                {
                    GUILayout.Label("Arm lift: " + Mathf.RoundToInt(geroDebugArmLift));
                    float lift = GUILayout.HorizontalSlider(geroDebugArmLift, -5f, 75f);
                    GUILayout.Label("Crest bend: " + Mathf.RoundToInt(geroDebugCrestBend));
                    float bend = GUILayout.HorizontalSlider(geroDebugCrestBend, -18f, 18f);
                    if (lift != geroDebugArmLift || bend != geroDebugCrestBend)
                    { geroDebugArmLift = lift; geroDebugCrestBend = bend; redraw = true; }
                }
                bool reduced = GUILayout.Toggle(reducedEffects, "Reduced effects");
                if (reduced != reducedEffects) { reducedEffects = reduced; redraw = true; }
            }
            GUILayout.EndArea();
            GUI.matrix = previousMatrix;
        }

        private void GeroDebugPlay(int animation)
        {
            float now = Time.unscaledTime;
            geroDebugManualPose = false;
            geroTapAt = geroGreetingAt = geroBlinkAt = -100f;
            geroIdleAt = now;
            SetGeroMood(GeroMood.Neutral, 0f);
            switch (animation)
            {
                case 1: geroBlinkAt = now; break;
                case 2: geroGreetingAt = now; break;
                case 3: TryGeroTap(now); break;
            }
            redraw = true;
        }
#endif
    }
}
