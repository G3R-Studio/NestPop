using UnityEngine;
using G3R.Mascot;

namespace NestPop.Presentation
{
    public sealed partial class Prototype
    {
        private Texture2D geroMaster, geroBlink, geroSleep;
        private bool geroLoadAttempted;
        private float geroReactionAt = -100f, geroWakeAt = -100f;
        private float geroActivityAt, geroEntry = -1f, geroNextBlink, geroBlinkUntil;
        private uint geroRandom = 123456789u;

        private float GeroBlinkDelay()
        {
            geroRandom = unchecked(1664525u * geroRandom + 1013904223u);
            return 3f + (geroRandom >> 8) / 16777215f * 3f;
        }

        private void DrawGeroHome()
        {
            if (!geroLoadAttempted)
            {
                geroLoadAttempted = true;
                geroMaster = Resources.Load<Texture2D>("G3R/Mascot/GeroMaster");
                geroBlink = Resources.Load<Texture2D>("G3R/Mascot/GeroBlink");
                geroSleep = Resources.Load<Texture2D>("G3R/Mascot/GeroSleep");
            }
            if (geroMaster == null) return;
            float now = Time.unscaledTime;
            if (geroEntry != pageEntered)
            {
                geroEntry = pageEntered;
                geroActivityAt = now;
                geroReactionAt = geroWakeAt = -100f;
                geroNextBlink = now + GeroBlinkDelay();
                geroBlinkUntil = -1f;
            }
            var bounds = new Rect(124, 153, 112, 112);
            bool tapped = !settingsOpen && Action(bounds, "", invisible:true, silent:true);
            bool active = tapped || Input.GetMouseButton(0) || Input.touchCount > 0 || Input.anyKeyDown || settingsOpen;
            if (active)
            {
                if (now - geroActivityAt >= 25f) geroWakeAt = now;
                geroActivityAt = now;
            }
            if (tapped) geroReactionAt = now;
            if (now >= geroNextBlink)
            {
                geroBlinkUntil = now + .13f;
                geroNextBlink = now + GeroBlinkDelay();
            }
            float idle = now - geroActivityAt;
            bool still = reducedEffects || settingsOpen;
            Texture2D frame = geroMaster;
            if (!still)
            {
                if (idle >= 28f && geroSleep != null) frame = geroSleep;
                else if (now < geroBlinkUntil && geroBlink != null) frame = geroBlink;
            }
            Fill(GeroMotion.Pose(bounds, now, still, now - geroReactionAt,
                now - geroEntry, idle, now - geroWakeAt), Color.white, frame);
        }
    }
}
