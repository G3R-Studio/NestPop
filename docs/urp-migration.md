# URP migration

Unity 6000.6.1f1 is retained. URP 17.5.0 is declared in the manifest; Unity Package Manager must resolve and regenerate packages-lock.json on first import. The default Graphics pipeline points to NestPopURP; all quality tiers inherit it. Forward renderer is used because gameplay is Screen Space Overlay uGUI, with no custom materials or shaders. HDR, shadows, depth and opaque textures are disabled.

After import, check Graphics settings, Console, Play Mode, all game screens, popup blur and screenshots, Android and WebGL builds. Commit Unity-generated lockfile and any URP global settings or asset upgrades. If package resolution fails, select the URP version offered by Package Manager for the installed editor. No editor or build validation was performed when preparing this migration.
