using UnityEngine;
using G3R.Mascot;

namespace NestPop.Presentation
{
    public sealed partial class Prototype
    {
        private Texture2D geroMaster;
        private bool geroLoadAttempted;
        private float geroReactionAt = -100f;

        private void DrawGeroHome()
        {
            if (!geroLoadAttempted)
            {
                geroLoadAttempted = true;
                geroMaster = Resources.Load<Texture2D>("G3R/Mascot/GeroMaster");
            }
            if (geroMaster == null) return;
            var bounds = new Rect(124, 153, 112, 112);
            if (!settingsOpen && Action(bounds, "", invisible:true, silent:true))
                geroReactionAt = Time.unscaledTime;
            Fill(GeroMotion.Pose(bounds, Time.unscaledTime, reducedEffects,
                Time.unscaledTime - geroReactionAt), Color.white, geroMaster);
        }
    }
}
