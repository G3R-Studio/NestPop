# GERO — G3R Studio mascot

GERO is a friendly, curious, supportive little companion shared across studio games. Use only on main menus, never on the active puzzle board, results, splash or settings screens. Keep gameplay, balance and navigation unchanged.

## Canonical references

- [Original silhouette](references/GERO_Original.svg)
- [Studio logo concept](references/GERO_StudioLogoConcept.svg)
- [Character sheet](references/GERO_CharacterSheet.png)
- [Master sprite](references/GERO_Master.png)
- [Menu concepts](references/GERO_MenuConcepts.png)

Preserve mint rounded body, asymmetric golden crest, dark oval eyes, pink cheeks, cream belly with green 3, tiny limbs and soft 2.5D shading. Do not redesign or recolor the character without approval. Accessories may vary by game: nested tile, space helmet, paintbrush. References are outside Assets to avoid importing concept sheets.

## Implementation v0.1

The original master PNG is reused without resampling in Assets/Resources/G3R/Mascot/GeroMaster.png. GeroMotion is independent of NestPop; the partial Prototype adapter draws only on Page.Home using existing pooled UI and menu redraw pacing. Tap triggers a short jump; reduced effects disables movement. Missing texture fails gracefully. No new gameplay dependencies.

## Remaining production work

Separate body, limbs, face and crest into aligned transparent layers; create blink, wave, look, sleep and wake poses and game-specific accessories. Do not cut the flattened master into overlapping pieces without reconstructing occluded areas. OrbitPop and LayerPop integration requires dedicated main-menu screens, not active session pages.

## Acceptance checks (pending Unity execution)

- Import PNG with alpha, inspect edges on light and dark themes; check texture size and memory.
- Open home at narrow and tall portrait safe areas; logo, mascot, record and buttons must not overlap.
- Tap mascot: jump only, no navigation or gameplay action.
- Reduced effects: static mascot. Open settings: no mascot input.
- Start/resume game and navigate to other screens: no mascot draw or animation.
- Return home; verify pooled UI and no repeated texture loads.
- Profile Android and WebGL builds; verify frame pacing, memory and no regressions.

## v0.2 — menu motion

Approved home composition: preserve the 112 × 112 design bounds at (124,153). Entry bounce, breathing, subtle sway, tap jump, idle settling after 25 seconds and wake stretch are implemented. Reduced effects and settings use a static pose. Optional aligned transparent GeroBlink.png and GeroSleep.png in Assets/Resources/G3R/Mascot enable eye poses; until supplied the master remains visible. Actual wave and gaze require separate art. Unity/device testing pending.
