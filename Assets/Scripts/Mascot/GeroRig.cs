using UnityEngine;

namespace G3R.Mascot
{
    // Full-canvas transparent layers share the master coordinate system.
    // The host supplies drawing, so the rig works with pooled UI in any studio game.
    public sealed class GeroRig
    {
        private static readonly string[] Names = {
            "FootLeft", "FootRight", "ArmRight", "Body", "Crest",
            "Belly", "Cheeks", "EyesOpen", "MouthSmile", "ArmLeft"
        };
        private readonly Texture2D[] layers = new Texture2D[Names.Length];
        private readonly Texture2D eyesClosed;
        public bool Ready { get; private set; }

        public GeroRig()
        {
            Ready = true;
            for (int i = 0; i < Names.Length; i++)
            {
                layers[i] = Resources.Load<Texture2D>("G3R/Mascot/Rig/" + Names[i]);
                if (layers[i] == null || layers[i].width != layers[i].height) Ready = false;
                if (i > 0 && layers[i] != null && layers[0] != null && layers[i].width != layers[0].width) Ready = false;
            }
            eyesClosed = Resources.Load<Texture2D>("G3R/Mascot/Rig/EyesClosed");
            if (eyesClosed == null || layers[0] == null || eyesClosed.width != layers[0].width || eyesClosed.height != layers[0].height) Ready = false;
        }

        public int Count => layers.Length;

        public Texture2D TextureAt(int index, bool closed)
        {
            return index == 7 && closed ? eyesClosed : layers[index];
        }

        public void PartPose(int index, float time, float entry, float reaction,
            float idle, bool still, out Vector2 pivot, out float angle, out Vector2 offset)
        {
            pivot = new Vector2(.5f, .5f);
            angle = 0f;
            offset = Vector2.zero;
            if (index == 0) pivot = new Vector2(.38f, .79f);
            if (index == 1) pivot = new Vector2(.62f, .79f);
            if (index == 2) pivot = new Vector2(.75f, .54f);
            if (index == 9) pivot = new Vector2(.25f, .54f);
            if (index == 4) pivot = new Vector2(.46f, .22f);
            // Neutral registration in 112-unit menu coordinates.
            // Keep the slight perspective asymmetry of the original character.
            if (index == 0) offset = new Vector2(3f, -2f);
            if (index == 1) offset = new Vector2(-3f, -2f);
            if (index == 2) offset = new Vector2(-3f, 2f);
            if (index == 9) offset = new Vector2(3f, -1f);
            if (index == 4) offset = new Vector2(-3f, 2f);
            if (index == 5) offset = new Vector2(0f, -2f);
            if (index == 6) offset = new Vector2(0f, -1f);
            if (index == 7) offset = new Vector2(0f, 1f);
            if (index == 8) offset = new Vector2(0f, 1f);
            if (still) return;
            float wave = entry >= 0f && entry < 1.8f
                ? Mathf.Sin(entry * 12f) * Mathf.Sin(Mathf.PI * entry / 1.8f) : 0f;
            float joy = reaction >= 0f && reaction < .65f
                ? Mathf.Sin(Mathf.PI * reaction / .65f) : 0f;
            float awake = 1f - Mathf.Clamp01((idle - 25f) / 3f);
            if (index == 9) angle = (wave * 10f + joy * 7f + Mathf.Sin(time * 2f) * 3f) * awake;
            if (index == 2) angle = (-joy * 9f + Mathf.Sin(time * 2f + 1f) * 3f) * awake;
            if (index == 4) angle = Mathf.Sin(time * 3f) * 2f * awake - joy * 5f;
            if (index == 7 && idle < 28f) offset += new Vector2(Mathf.Sin(time * .7f) * .65f * awake, 0f);
            if (index == 0 || index == 1) angle = (index == 0 ? 1f : -1f) * joy * 5f;
        }
    }
}
