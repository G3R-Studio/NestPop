# Performance update 1

Profiles: Eco caps requested FPS at 30, disables ambient layers and popup framebuffer blur. Balanced (default) caps at 60, uses static ambient lighting and no popup framebuffer blur. High caps at 120 and retains full ambient effects and blur. Actual FPS depends on display, platform and workload. Settings are persisted. Existing reduced effects preference remains independent.

Static OrbitPop/LayerPop no longer participate in periodic menu redraw; gestures, animation and state changes still request redraw. Orbit radial guides use one rotated image instead of 15 discs. Existing baked textures are retained.

Validation required in Unity: all menus and settings, profile cycling, popup open/close, gesture input, animation completion, sprint timer, Android and WebGL. Compare CPU/GPU frame time, GC allocations, startup time and thermal behavior using Profiler on device. No measurements or editor tests performed. Canvas separation and adaptive idle FPS remain future work.
