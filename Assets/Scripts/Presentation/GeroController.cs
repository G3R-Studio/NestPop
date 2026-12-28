using UnityEngine;
namespace NestPop.Presentation
{
    internal sealed class GeroController
    {
        internal Texture2D[] geroLayers;
        private bool geroLoaded;
        internal Texture2D[] geroFaces;
        internal Texture2D[] geroRig;
        private static readonly string[] GeroLayerNames = { "eyes", "mouth" };

        internal bool LoadGero()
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
            return System.Array.TrueForAll(geroRig, texture => texture != null)
                && System.Array.TrueForAll(geroLayers, texture => texture != null);
        }

    }
}
