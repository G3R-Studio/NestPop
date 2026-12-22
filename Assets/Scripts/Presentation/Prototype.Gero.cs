using UnityEngine;
using G3R.Mascot;

namespace NestPop.Presentation
{
    public sealed partial class Prototype
    {
        private Texture2D geroMaster, geroBlink, geroSleep;
        private bool geroLoadAttempted;
        // Atlas-based rig enabled for device testing; missing layers fall back to master.
        private static readonly bool GeroRigArtApproved = true;
        private GeroRig geroRig;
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
                if (GeroRigArtApproved) geroRig = new GeroRig();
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
            var pose = GeroMotion.Pose(bounds, now, still, now - geroReactionAt,
                now - geroEntry, idle, now - geroWakeAt);
            if (geroRig != null && geroRig.Ready)
            {
                bool closed = !still && (idle >= 28f || now < geroBlinkUntil);
                for (int i = 0; i < geroRig.Count; i++)
                {
                    geroRig.PartPose(i, now, now - geroEntry, now - geroReactionAt,
                        idle, still, out Vector2 pivot, out float angle, out Vector2 offset);
                    var part = geroRig.Profile != null ? geroRig.Profile.Apply(i, pose) : pose;
                    if (geroRig.Profile != null) {
                        pivot = geroRig.Profile.parts[i].pivot;
                        angle += geroRig.Profile.parts[i].angle;
                    }
                    part.position += offset * (pose.width / 112f);
                    Fill(part, Color.white, geroRig.TextureAt(i, closed));
                    var tr = images[imageCursor - 1].rectTransform;
                    tr.pivot = new Vector2(pivot.x, 1f - pivot.y);
                    tr.anchoredPosition = new Vector2(part.x + part.width * pivot.x,
                        -VisualY(part.y + part.height * pivot.y));
                    tr.localRotation = Quaternion.Euler(0f, 0f, angle);
                }
            }
            else Fill(pose, Color.white, frame);
        }
    }
}
