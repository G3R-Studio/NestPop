# Prototype 0.0.2 — geometric UI

## Run
Use the existing Unity 6 project and replace Assets/Scripts/Presentation/Prototype.cs with the updated repository file. For a fresh project, create a Unity 6 2D project and copy Assets into it. Open an empty scene and enter Play Mode. Install Unity Test Framework for EditMode tests.

## Controls
Drag a tray or board piece onto a board slot. Green slots accept the held piece. Matching shapes with adjacent size ranges merge in either direction. A complete four-layer construction clears and scores points. Invalid drops cancel. Restart starts a new session. Best score persists locally via PlayerPrefs.

## Limitations
Procedural IMGUI presentation, mouse-style drag events (mobile touch behavior needs device verification), simple completion flash, uniform generator, no interactive tutorial or current session save yet. Unity compilation and tests for this revision have not been executed. No APK or complete pinned Unity project is provided.
