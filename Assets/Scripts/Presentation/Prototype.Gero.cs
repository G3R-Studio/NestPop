using UnityEngine;

namespace NestPop.Presentation
{
    public sealed partial class Prototype
    {
        private Texture2D[] geroLayers;
        private bool geroLoaded;
        private float geroTapAt = -100f;
        private static readonly string[] GeroLayerNames = { "feet", "arms", "body", "eyes", "mouth" };

        private bool LoadGero()
        {
            if (!geroLoaded)
            {
                geroLoaded = true;
                geroLayers = new Texture2D[GeroLayerNames.Length];
                for (int i = 0; i < geroLayers.Length; i++)
                    geroLayers[i] = Resources.Load<Texture2D>("GERO/" + GeroLayerNames[i]);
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
                geroTapAt = now;
            float tap = Mathf.Clamp01((now - geroTapAt) / .45f);
            float bounce = reducedEffects ? 0f : Mathf.Sin(tap * Mathf.PI) * 7f;
            float breath = reducedEffects ? 0f : Mathf.Sin(now * 1.8f) * 1.2f;
            var bounds = new Rect(128, 172 - bounce, 104, 104 + breath);
            for (int i = 0; i < geroLayers.Length; i++)
            {
                var rect = bounds;
                float greeting = now - pageEntered;
                if (i == 1 && !reducedEffects && greeting >= 0f && greeting < 1.2f)
                    rect.y -= Mathf.Sin(greeting * Mathf.PI / 1.2f) * (3f + 2f * Mathf.Sin(greeting * 18f));
                // Eye texture has common canvas bounds; collapse around eye center.
                if (i == 3 && !reducedEffects)
                {
                    float phase = Mathf.Repeat(now, 4.7f);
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
                Fill(rect, Color.white, geroLayers[i]);
            }
        }
    }
}
