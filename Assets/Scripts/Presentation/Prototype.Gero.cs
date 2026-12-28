using UnityEngine;
using UnityEngine.UI;

namespace NestPop.Presentation
{
    public sealed partial class Prototype
    {
        private int geroDrawStart=-1,geroDrawOrder;
        private void RefreshGeroOnly()
        {
            if(geroDrawStart<0){redraw=true;return;}
            int previousCursor=imageCursor,previousOrder=drawOrder;
            imageCursor=geroDrawStart;drawOrder=geroDrawOrder;
            if(page==Page.Play)DrawGero(true,GeroPlayBounds);
            else DrawGero(true);
            imageCursor=previousCursor;drawOrder=previousOrder;
        }
        private enum GeroMood { Neutral, Happy, Sad, Surprise, Celebrate, Sleep }
        private GeroMood geroMood;
        private float geroMoodUntil;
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
        private const float GeroGreetingLeadIn = .35f;
        private const float GeroGreetingMotionDuration = 1.55f;
        private const float GeroGreetingDuration = GeroGreetingLeadIn + GeroGreetingMotionDuration;
        private float geroGreetingAt = -100f;
        private float GeroGreetingAge(float now) => now - Mathf.Max(pageEntered, geroGreetingAt);
        private bool GeroGreetingFinished(float now) => GeroGreetingAge(now) >= GeroGreetingDuration;
        private float geroBlinkAt = -100f;
        private float geroIdleAt = -100f;
        private float geroNextIdleReaction=-1f;
        private int geroIdleReactionIndex;
        private static readonly GeroMood[] GeroIdleReactions =
        {
            GeroMood.Happy, GeroMood.Surprise, GeroMood.Sleep,
            GeroMood.Happy, GeroMood.Celebrate
        };
        private readonly System.Random geroRandom=new System.Random();
        private void UpdateGeroIdleReaction(float now)
        {
            if(reducedEffects||settingsOpen||now-pageEntered<2f||GeroTapProgress(now)<1f)
            {
                geroNextIdleReaction=now+12f;
                return;
            }
#if UNITY_EDITOR
            if(geroDebugManualPose||geroDebugVisible){geroNextIdleReaction=now+12f;return;}
#endif
            if(geroNextIdleReaction<pageEntered)geroNextIdleReaction=now+12f;
            if(now<geroNextIdleReaction||geroMood!=GeroMood.Neutral)return;
            var mood=GeroIdleReactions[geroIdleReactionIndex++%GeroIdleReactions.Length];
            float duration=mood==GeroMood.Sleep?3.5f:mood==GeroMood.Celebrate?1.2f:1.6f;
            SetGeroMood(mood,duration);
            geroNextIdleReaction=now+duration+(12f+10f*(float)geroRandom.NextDouble());
        }

        private readonly GeroController gero=new GeroController();
        private Texture2D[] geroLayers=>gero.geroLayers;
        private Texture2D[] geroFaces=>gero.geroFaces;
        private Texture2D[] geroRig=>gero.geroRig;
        private bool LoadGero()=>gero.LoadGero();

        // Uses the pooled UI renderer at the active home display cadence.
        private void DrawStudioGero(float time)
        {
            // Same original textures, soft mesh and seated pose as the home mascot.
            DrawGero(false, new Rect(135,207,90,90));
        }
        private static readonly Rect GeroPlayBounds = new Rect(150,10,60,60);
        private bool ShowPlayGero=>page==Page.Play&&mode==Mode.Classic&&!InLesson;
        private void DrawPlayGero()
        {
            if(!LoadGero())return;
            geroDrawStart=imageCursor;geroDrawOrder=drawOrder;
            DrawGero(false,GeroPlayBounds);
        }
        private static readonly Rect GeroHomeBounds = new Rect(240, 289, 76, 76);

        private void DrawGero(bool animateOnly=false, Rect? studioBounds=null)
        {
            if (!LoadGero()) return;
            float now = Time.unscaledTime;
            if(!animateOnly && !studioBounds.HasValue)
            {
                // The mascot's hit target stops at the Continue button's top edge.
                var hit=GeroHomeBounds;hit.height=Mathf.Min(hit.height,350f-hit.y);
                if(!settingsOpen&&Action(hit,"",silent:true,invisible:true))TryGeroTap(now);
                geroDrawStart=imageCursor;geroDrawOrder=drawOrder;
            }
            if (now >= geroMoodUntil) geroMood = GeroMood.Neutral;
            if(!studioBounds.HasValue&&page==Page.Home)UpdateGeroIdleReaction(now);
            float tap = GeroTapProgress(now);
            float age = tap * GeroTapMotionDuration;
            float flight = Mathf.Clamp01((age - .10f) / .30f);
            float bounce = 40f * flight * (1f - flight);
            float greetingAge = GeroGreetingAge(now)-GeroGreetingLeadIn;
            float greetingJump = 0f, greetingSquash = 0f;
            if (!reducedEffects && greetingAge >= 0f && greetingAge < GeroGreetingMotionDuration)
            {
                float j = Mathf.Clamp01((greetingAge-.12f)/.38f);
                greetingJump = Mathf.Sin(j*Mathf.PI);
                bounce += 14f*greetingJump;
                if(greetingAge<.12f) greetingSquash = Mathf.Sin(greetingAge/.12f*Mathf.PI);
                else if(greetingAge>=.50f && greetingAge<.65f) greetingSquash = Mathf.Sin((greetingAge-.50f)/.15f*Mathf.PI);
            }
            float idleTime = geroIdleAt >= 0f ? now - geroIdleAt : now;
            float breath = reducedEffects ? 0f : Mathf.Sin(idleTime * 1.8f) * .75f;
            if (!reducedEffects && geroMood == GeroMood.Celebrate) bounce += Mathf.Abs(Mathf.Sin(now * 10f)) * 8f;
            // Keep motion proportional to the compact side placement.
            var bounds = studioBounds ?? GeroHomeBounds;
            float sizeScale = bounds.width / 104f;
            bounds.y -= bounce * sizeScale;
            const float seatAnchor = 212f / 256f;
            bounds.height += breath * sizeScale;
            bounds.y -= breath * sizeScale * seatAnchor;
            {
                float motion = reducedEffects && tap >= 1f ? 0f : 1f;
                // Raise the arm once, wave gently around the raised pose, then lower it.
                float wave = 0f;
                if (greetingAge >= 0f && greetingAge < GeroGreetingMotionDuration)
                {
                    float t = Mathf.Clamp01((greetingAge-.40f)/(GeroGreetingMotionDuration-.40f));
                    float lift = Mathf.SmoothStep(0f,1f,Mathf.Clamp01(t/.24f));
                    float lower = 1f-Mathf.SmoothStep(0f,1f,Mathf.Clamp01((t-.76f)/.24f));
                    float w = Mathf.Clamp01((t-.24f)/.52f);
                    float gesture = Mathf.Sin(w*Mathf.PI*4f)*Mathf.Sin(w*Mathf.PI);
                    wave = lift*lower*(105f+24f*gesture);
                }
                float pulse = Mathf.Sin(flight * Mathf.PI);
                float anticipation = age < .10f ? Mathf.Sin(age / .10f * Mathf.PI) : 0f;
                float landing = age >= .40f && age < .53f ? Mathf.Sin((age-.40f)/.13f*Mathf.PI) : 0f;
                float joy = geroMood == GeroMood.Celebrate ? Mathf.Sin(now * 10f) : 0f;
                float sad = geroMood == GeroMood.Sad ? 1f : 0f;
                float happy = geroMood == GeroMood.Happy ? Mathf.SmoothStep(0f,1f,Mathf.Clamp01((geroMoodUntil-now)/.30f)) : 0f;
                if (geroMood == GeroMood.Happy && tap < 1f) happy *= Mathf.SmoothStep(0f,1f,Mathf.Clamp01(tap*5f));
                float surprise = geroMood == GeroMood.Surprise ? 1f : 0f;
                float sleep = geroMood == GeroMood.Sleep ? 1f : 0f;
                float stretch = motion * (-.10f * anticipation - .12f * landing + .10f * pulse + .07f*greetingJump - .09f*greetingSquash + .035f * joy + .07f * surprise - .035f * sad - .025f * sleep);
                float oldBottom = bounds.y + bounds.height * seatAnchor;
                float oldCenter = bounds.center.x;
                bounds.height *= 1f + stretch;
                bounds.width /= 1f + stretch;
                bounds.y = oldBottom - bounds.height * seatAnchor;
                bounds.x = oldCenter - bounds.width * .5f;
                float sway = Mathf.Sin(now * 1.8f);
                // Bend each limb along its length, keeping the root inside the body.
                float leftLift = Mathf.Clamp(1.5f * sway + 22f * pulse + 28f * happy + 35f * Mathf.Max(0f, joy) - 8f * sad, -5f, 68f);
                float rightLift = Mathf.Clamp(1.5f * sway + wave + 22f * pulse + 28f * happy + 35f * Mathf.Max(0f, joy) - 8f * sad, -5f, wave>0f?135f:75f);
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
            for (int i = 0; i < geroLayers.Length; i++)
            {
                var rect = bounds;
                // Eye texture has common canvas bounds; collapse around eye center.
                bool greeting = greetingAge >= 0f && greetingAge < GeroGreetingMotionDuration;
                if (i == 0 && !reducedEffects && !greeting)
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
                if (i == 1 && tap < 1f && !reducedEffects)
                {
                    float smile = 1f + .22f * Mathf.Sin(tap * Mathf.PI);
                    float center = rect.center.x;
                    rect.width *= smile;
                    rect.x = center - rect.width * .5f;
                }
                Texture2D texture = geroLayers[i];
                int face = -1;
                if (i == 0)
                {
                    if (geroMood == GeroMood.Happy || geroMood == GeroMood.Celebrate) face = 0;
                    else if (geroMood == GeroMood.Sad) face = 1;
                    else if (geroMood == GeroMood.Sleep) face = 2;
                }
                if (i == 1)
                {
                    if (geroMood == GeroMood.Happy || geroMood == GeroMood.Celebrate) face = 3;
                    else if (geroMood == GeroMood.Sad) face = 4;
                    else if (geroMood == GeroMood.Surprise) face = 5;
                    else if (geroMood == GeroMood.Sleep) face = 6;
                }
                if (greeting && i == 1 && geroFaces[3] != null) texture = geroFaces[3];
                else if (face >= 0 && geroFaces[face] != null) texture = geroFaces[face];
                if (i == 0 && !reducedEffects)
                {
                    // Separate the two eyes using the existing transparent eye atlas.
                    float winkAge = greetingAge-.78f;
                    float wink = greeting ? Mathf.SmoothStep(0f,1f,Mathf.Clamp01(winkAge/.055f)) *
                        (1f-Mathf.SmoothStep(0f,1f,Mathf.Clamp01((winkAge-.255f)/.065f))) : 0f;
                    Rect left = rect; left.width *= .5f;
                    Rect right = left; right.x += left.width;
                    Rect closedEye = right;
                    float pivot = right.y + right.height*(120f/256f);
                    right.height *= 1f-.55f*wink;
                    right.y = pivot-right.height*(120f/256f);
                    Fill(left,Color.white,texture,false,new Rect(0,0,.5f,1));
                    // Fade the open eye (including its highlight) into the existing closed eyelid artwork.
                    float lid = Mathf.SmoothStep(0f,1f,Mathf.Clamp01(wink/.85f));
                    Fill(right,new Color(1f,1f,1f,1f-lid),texture,false,new Rect(.5f,0,.5f,1));
                    // Keep the pooled image count fixed during mascot-only redraws.
                    // Otherwise the extra eyelid image can overwrite the next board cell.
                    Fill(closedEye,new Color(1f,1f,1f,greeting && geroFaces[2] != null ? lid : 0f),
                        geroFaces[2] != null ? geroFaces[2] : texture,false,new Rect(.5f,0,.5f,1));
                }
                else Fill(rect, Color.white, texture);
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
                GUILayout.Label("Original SVG textures: bilinear");
                if (geroRig != null && geroRig[0] != null)
                    GUILayout.Label("Texture: " + geroRig[0].width + " x " + geroRig[0].height);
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
