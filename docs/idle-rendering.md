# Idle rendering

Native builds keep Update and input at the configured display rate. After two seconds of settled gameplay or optional-game selection/session inactivity, OnDemandRendering skips GPU frames to target approximately 30–59 rendered FPS depending on display rate. Input, redraws, transitions, effects, settings and blur restore full rendering. Home and other animated menus retain full rate. WebGL is excluded to preserve existing adaptive-resolution measurements. No user-facing settings. Unity/device validation required, including first-touch latency and battery measurements.
