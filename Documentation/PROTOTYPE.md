# Prototype 0.0.4

Open the existing Unity project (editor version in ProjectSettings/ProjectVersion.txt), pull main, and enter Play Mode. Drag equal shapes with adjacent size ranges together. Complete all four layers to clear a construction. Green slots accept the held piece. The board-aware generator from 0.0.3 is unchanged.

New: easing on placement, collapsing complete pieces, particles, floating score, staggered tray appearance, procedural sound, mobile vibration on clears, versioned local session snapshots, sound/vibration toggles, introductory hint until first clear. Restart replaces the saved session. Save uses PlayerPrefs, not a crash-proof transactional file store.

Verification: source commits accepted; Unity compilation, tests, audio output, and physical mobile haptics not executed in this environment. Full interactive tutorial and production UI remain planned.
