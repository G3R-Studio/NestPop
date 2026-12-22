using UnityEngine;

namespace G3R.Mascot
{
    // Menu-local animation math. No allocations or gameplay dependencies.
    public static class GeroMotion
    {
        public static Rect Pose(Rect bounds, float time, bool reduced, float reactionAge,
            float entryAge = 100f, float idleAge = 0f, float wakeAge = 100f)
        {
            if (reduced) return bounds;
            float sleepy = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((idleAge - 25f) / 3f));
            float breath = Mathf.Sin(time * Mathf.Lerp(2.4f, 1.3f, sleepy));
            float jump = Pulse(reactionAge, .65f) * 12f;
            float welcome = Pulse(entryAge - .15f, .8f) * 5f;
            float wake = Pulse(wakeAge, .85f);
            float curious = Mathf.Sin(time * .65f) * (1f - sleepy);
            float w = bounds.width * (1f - .012f * breath + .035f * sleepy - .025f * wake);
            float h = bounds.height * (1f + .018f * breath - .045f * sleepy + .045f * wake);
            return new Rect(bounds.center.x - w * .5f + curious * 1.5f,
                bounds.yMax - h - jump - welcome, w, h);
        }

        private static float Pulse(float age, float duration)
        {
            return age >= 0f && age < duration ? Mathf.Sin(Mathf.PI * age / duration) : 0f;
        }
    }
}
