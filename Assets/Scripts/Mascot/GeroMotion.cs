using UnityEngine;

namespace G3R.Mascot
{
    // Pure menu animation; no game state, input polling or background updates.
    public static class GeroMotion
    {
        public static Rect Pose(Rect bounds, float time, bool reduced, float reactionAge)
        {
            if (reduced) return bounds;
            float breath = Mathf.Sin(time * 2.4f);
            float jump = reactionAge >= 0f && reactionAge < .65f
                ? Mathf.Sin(Mathf.PI * reactionAge / .65f) * 12f : 0f;
            float w = bounds.width * (1f - .012f * breath);
            float h = bounds.height * (1f + .018f * breath);
            return new Rect(bounds.center.x - w * .5f, bounds.yMax - h - jump, w, h);
        }
    }
}
