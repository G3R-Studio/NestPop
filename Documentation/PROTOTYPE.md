# Prototype 0.0.8

Open the existing Unity project (editor version in ProjectSettings/ProjectVersion.txt), pull main, and enter Play Mode. Drag equal shapes with adjacent size ranges together. Complete all four layers to clear a construction. Green slots accept the held piece. The board-aware generator from 0.0.3 is unchanged.

New: easing on placement, collapsing complete pieces, particles, floating score, staggered tray appearance, procedural sound, mobile vibration on clears, versioned local session snapshots, sound/vibration toggles, introductory hint until first clear. Restart replaces the saved session. Save uses PlayerPrefs, not a crash-proof transactional file store.

Verification: source commits accepted; Unity compilation, tests, audio output, and physical mobile haptics not executed in this environment. Full interactive tutorial and production UI remain planned.

## Visual overhaul 0.0.5
Procedurally generated beveled shape textures at 256x256, directional highlights, contact shadows, tinted glow, dark radial backdrop and inset board tiles. Existing IMGUI presentation, game rules, generator and saved session format remain unchanged. Background is static; a retained-mode Unity UI migration and production typography remain future work. Verify appearance, drag feedback, compilation and frame time on the target device.

## Balance update 0.0.6
12 candidate trays, reduced compatible-piece bias, selection from increasingly challenging ranks among proven playable candidates at score thresholds 500, 1500 and 3500. No personal-best input. Existing snapshots remain readable; future refills use the new algorithm. Bounded search may miss valid routes. Difficulty and performance require playtesting; tests not executed here. Main menu remains planned.

## Navigation update 0.0.7
Home, Continue, New Game with confirmation, Pause, Settings, Game Over; persisted English/Russian choice and sound/vibration preferences. Automatic pause on application suspension. Revised square geometry, enlarged tray and custom IMGUI buttons. Existing game rules, difficulty and snapshot format remain unchanged. Canvas migration and animated page transitions are not implemented yet. Unity compilation and device tests remain unverified.

## Tutorial and polish 0.0.8
Five fixed guided scenarios using the real Game snapshot and move rules. Tutorial state is isolated from regular session and best score. New players without an active save enter tutorial on Play; completion returns to the originating screen; Settings allows replay. X exits without marking completion. Nine-slice custom buttons preserve corners; redundant lower pause removed. English/Russian hints. IMGUI remains in use; Canvas migration, custom font and page transitions remain pending. Verify all five lessons, cancel/resume, saved game isolation and mobile touch in Unity; compilation not run here.
