using UnityEngine;

namespace NestPop.Presentation
{
    public sealed partial class Prototype
    {
        private Texture2D[] geroLayers;
        private bool geroLoaded;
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
        private float geroTapAt = -100f;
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
                for (int i = 0; i < geroLayers.Length; i++)
                    geroLayers[i] = Resources.Load<Texture2D>("GERO/" + GeroLayerNames[i]);
                string[] rig = { "rig_body", "arm_left", "arm_right", "foot_left", "foot_right", "crest" };
                geroRig = new Texture2D[rig.Length];
                for (int i = 0; i < rig.Length; i++) geroRig[i] = Resources.Load<Texture2D>("GERO/" + rig[i]);
                string[] faces = { "eyes_happy", "eyes_sad", "eyes_sleep", "mouth_happy", "mouth_sad", "mouth_surprise", "mouth_sleep" };
                geroFaces = new Texture2D[faces.Length];
                for (int i = 0; i < faces.Length; i++) geroFaces[i] = Resources.Load<Texture2D>("GERO/" + faces[i]);
            }
            foreach (var layer in geroLayers)
                if (layer == null) return false;
            return true;
        }

        // Uses the existing pooled UI renderer and home menu's 30 Hz redraw.
        private void DrawGero()
        {
            if (!LoadGero()) return;
            float now = Time.unscaledTime;
            if (!settingsOpen && Action(new Rect(128, 172, 104, 104), "", silent: true, invisible: true))
            { geroTapAt = now; SetGeroMood(GeroMood.Happy, 1.4f); }
            if (now >= geroMoodUntil) geroMood = GeroMood.Neutral;
            float tap = Mathf.Clamp01((now - geroTapAt) / .45f);
            float bounce = reducedEffects ? 0f : Mathf.Sin(tap * Mathf.PI) * 7f;
            float idleTime = geroIdleAt >= 0f ? now - geroIdleAt : now;
            float breath = reducedEffects ? 0f : Mathf.Sin(idleTime * 1.8f) * 1.2f;
            if (!reducedEffects && geroMood == GeroMood.Celebrate) bounce += Mathf.Abs(Mathf.Sin(now * 10f)) * 8f;
            var bounds = new Rect(128, 172 - bounce, 104, 104 + breath);
            bool rigReady = System.Array.TrueForAll(geroRig, texture => texture != null);
            if (rigReady)
            {
                float motion = reducedEffects ? 0f : 1f;
                float greetingAge = now - Mathf.Max(pageEntered, geroGreetingAt);
                float wave = greetingAge >= 0f && greetingAge < 1.2f ? Mathf.Sin(greetingAge * Mathf.PI / 1.2f) * (35f + 22f * Mathf.Sin(greetingAge * 19f)) : 0f;
                float pulse = Mathf.Sin(tap * Mathf.PI);
                float joy = geroMood == GeroMood.Celebrate ? Mathf.Sin(now * 10f) : 0f;
                float sad = geroMood == GeroMood.Sad ? 1f : 0f;
                float happy = geroMood == GeroMood.Happy ? 1f : 0f;
                float surprise = geroMood == GeroMood.Surprise ? 1f : 0f;
                float sleep = geroMood == GeroMood.Sleep ? 1f : 0f;
                float stretch = motion * (.06f * pulse + .035f * joy + .07f * surprise - .035f * sad - .025f * sleep);
                float oldBottom = bounds.yMax;
                float oldCenter = bounds.center.x;
                bounds.height *= 1f + stretch;
                bounds.width *= 1f - stretch * .65f;
                bounds.y = oldBottom - bounds.height;
                bounds.x = oldCenter - bounds.width * .5f;
                float sway = Mathf.Sin(now * 1.8f);
                GeroPart(bounds, geroRig[3], 130, 210, motion * (3f * sway + 12f * pulse + 10f * joy));
                GeroPart(bounds, geroRig[4], 202, 212, motion * (-3f * sway - 12f * pulse - 10f * joy));
                Fill(bounds, Color.white, geroRig[0]);
                // Front-facing arms: keep the shoulder attached and prevent inward swings.
                // Screen-left lifts clockwise, screen-right lifts counterclockwise.
                float leftLift = Mathf.Clamp(4f * sway + 22f * pulse + 28f * happy + 35f * joy - 12f * sad, -8f, 65f);
                float rightLift = Mathf.Clamp(4f * sway + wave + 22f * pulse + 28f * happy + 35f * joy - 12f * sad, -8f, 75f);
                GeroPart(bounds, geroRig[1], 103, 151, -motion * leftLift);
                GeroPart(bounds, geroRig[2], 237, 145, motion * rightLift);
                GeroPart(bounds, geroRig[5], 167, 66, motion * (5f * Mathf.Sin(now * 2.4f - .8f) + 18f * Mathf.Sin(tap * Mathf.PI * 2f) * (1f - tap) + 12f * Mathf.Sin(now * 10f - 1f) * (geroMood == GeroMood.Celebrate ? 1f : 0f)));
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
        // Rotate a full-canvas layer about its anatomical attachment point.
        private void GeroPart(Rect bounds, Texture2D texture, float svgX, float svgY, float angle)
        {
            Vector2 pivot = new Vector2(bounds.x + (svgX - 42f) / 256f * bounds.width,
                bounds.y + (svgY - 12f) / 256f * bounds.height);
            Vector2 delta = bounds.position - pivot;
            float a = -angle * Mathf.Deg2Rad;
            float c = Mathf.Cos(a), sn = Mathf.Sin(a);
            bounds.position = pivot + new Vector2(delta.x * c - delta.y * sn, delta.x * sn + delta.y * c);
            Fill(bounds, Color.white, texture);
            images[imageCursor - 1].rectTransform.localRotation = Quaternion.Euler(0, 0, angle);
        }

#if UNITY_EDITOR
        private bool geroDebugOpen;
        private void OnGUI()
        {
            if (page != Page.Home || settingsOpen) return;
            // Use the same logical 360-wide coordinate space as the game UI.
            float scale = Mathf.Min(Screen.width / 360f, Screen.height / 660f);
            if (scale <= 0f) return;
            Matrix4x4 previousMatrix = GUI.matrix;
            GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(scale, scale, 1f));
            float width = 168f;
            GUILayout.BeginArea(new Rect(8, 8, width, geroDebugOpen ? 440 : 42), GUI.skin.box);
            if (GUILayout.Button(geroDebugOpen ? "GERO test: close" : "GERO test", GUILayout.Height(30)))
                geroDebugOpen = !geroDebugOpen;
            if (geroDebugOpen)
            {
                GUILayout.Label(LoadGero() ? "Textures: OK" : "Textures: missing");
                GUILayout.Label(geroRig != null && System.Array.TrueForAll(geroRig, t => t != null) ? "Rig: OK" : "Rig: missing");
                if (GUILayout.Button("Idle / breathing", GUILayout.Height(28))) GeroDebugPlay(0);
                if (GUILayout.Button("Blink", GUILayout.Height(28))) GeroDebugPlay(1);
                if (GUILayout.Button("Greeting / arms", GUILayout.Height(28))) GeroDebugPlay(2);
                if (GUILayout.Button("Tap / jump + smile", GUILayout.Height(28))) GeroDebugPlay(3);
                if (GUILayout.Button("Reset preview", GUILayout.Height(28))) GeroDebugPlay(4);
                if (GUILayout.Button("Happy", GUILayout.Height(26))) SetGeroMood(GeroMood.Happy, 3f);
                if (GUILayout.Button("Sad", GUILayout.Height(26))) SetGeroMood(GeroMood.Sad, 3f);
                if (GUILayout.Button("Surprise", GUILayout.Height(26))) SetGeroMood(GeroMood.Surprise, 3f);
                if (GUILayout.Button("Celebrate", GUILayout.Height(26))) SetGeroMood(GeroMood.Celebrate, 3f);
                if (GUILayout.Button("Sleep", GUILayout.Height(26))) SetGeroMood(GeroMood.Sleep, 5f);
                bool reduced = GUILayout.Toggle(reducedEffects, "Reduced effects");
                if (reduced != reducedEffects) { reducedEffects = reduced; redraw = true; }
            }
            GUILayout.EndArea();
            GUI.matrix = previousMatrix;
        }

        private void GeroDebugPlay(int animation)
        {
            float now = Time.unscaledTime;
            geroTapAt = geroGreetingAt = geroBlinkAt = -100f;
            geroIdleAt = now;
            SetGeroMood(GeroMood.Neutral, 0f);
            switch (animation)
            {
                case 1: geroBlinkAt = now; break;
                case 2: geroGreetingAt = now; break;
                case 3: geroTapAt = now; break;
            }
            redraw = true;
        }
#endif
    }
}
