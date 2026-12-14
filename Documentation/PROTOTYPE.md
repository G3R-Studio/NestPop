# Prototype 0.0.1 — source preview

## Run
Install Unity 6 with Android Build Support if needed. Create a fresh Unity 6 2D project and copy the repository Assets folder into it (merge folders). Install Unity Test Framework via Package Manager. Open any empty scene and enter Play Mode; the bootstrap creates a temporary interface automatically. Run EditMode tests in Test Runner.

This repository is not yet a complete Unity project: Packages, ProjectSettings and generated .meta files are not pinned. No APK or iOS build is provided. No Unity execution or compilation has been verified yet.

## Controls
Tap a tray or board piece, then tap a board destination. Equal shapes with contiguous size ranges merge in either direction. A complete 3→0 chain clears. The prototype uses numeric size labels rather than final geometry, and tap rather than drag. Nine root slots, three tray pieces, uniform seeded generator. Restart starts a new session.

## Next
Pin editor project files, run tests, replace temporary UI with geometric rendering and drag controls, implement save/replay and balance simulations. Add explicit game-over and scoring scenario tests.
