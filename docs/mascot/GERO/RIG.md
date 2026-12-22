# GERO layered rig — asset contract

This is a runtime transform rig, not yet a Unity SpriteSkin mesh rig. It uses the existing pooled RawImage renderer and falls back atomically to the approved master when any required layer is missing.

Export all layers as transparent PNGs with identical canvas dimensions and registration matching GeroMaster.png. Do not crop individual layers. Paint hidden areas beneath moving parts. Keep the approved silhouette and lighting. No labels, background or baked shadow.

Place in Assets/Resources/G3R/Mascot/Rig:
FootLeft.png, FootRight.png, ArmRight.png, Body.png, Crest.png, Belly.png, Cheeks.png, EyesOpen.png, MouthSmile.png, ArmLeft.png, EyesClosed.png.

Left/right refer to screen coordinates. Body must contain no face, limbs, crest or belly. Pivots are normalized top-left coordinates in GeroRig.cs and are provisional until calibrated against exported artwork. All layers are required to activate the rig.

The concept sheet is a visual reference only; it is not a usable sprite atlas. Verify neutral composite against the master before activation, then check wave, blink, gaze, sleep, jump, reduced effects, settings and navigation in Unity. Mesh deformation and pointer tracking remain future work.

## v0.4 atlas trial

The eleven replacement atlas layers are enabled for Unity testing. The original master remains the fallback if any texture is missing or dimensions disagree. Rotation amplitudes are conservative to limit seams. Pivots remain provisional pending visual motion checks. Test neutral composition, wave, tap, blink, sleep, reduced effects and navigation before release. This is a transform rig, not mesh skinning.
