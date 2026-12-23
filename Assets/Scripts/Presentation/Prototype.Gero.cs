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
            if (!settingsOpen && Action(new Rect(143, 204, 74, 64), "", silent: true, invisible: true))
                geroTapAt = now;
            float tap = Mathf.Clamp01((now - geroTapAt) / .45f);
            float bounce = reducedEffects ? 0f : Mathf.Sin(tap * Mathf.PI) * 7f;
            float breath = reducedEffects ? 0f : Mathf.Sin(now * 1.8f) * 1.2f;
            var bounds = new Rect(143, 198 - bounce, 74, 74 + breath);
            for (int i = 0; i < geroLayers.Length; i++)
            {
                var rect = bounds;
                // Eye texture has common canvas bounds; collapse around eye center.
                if (i == 3 && !reducedEffects)
                {
                    float phase = Mathf.Repeat(now, 4.7f);
                    float blink = phase < .16f ? Mathf.Max(.08f, Mathf.Abs(phase - .08f) / .08f) : 1f;
                    float pivot = rect.y + rect.height * (120f / 256f);
                    rect.height *= blink;
                    rect.y = pivot - rect.height * (120f / 256f);
                }
                Fill(rect, Color.white, geroLayers[i]);
            }
        }
    }
}
