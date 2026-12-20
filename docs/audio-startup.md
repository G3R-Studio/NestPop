# Audio startup

Muted native startup skips audio generation entirely. Enabled native startup prepares clips across loading frames, retaining the original synthesis parameters. WebGL retains synchronous gesture-triggered initialization. Enabling sound after muted startup initializes audio on demand on all platforms. Existing clips are retained after muting during a session to avoid repeated synthesis. Unity/device validation pending; measure startup duration and peak frame time separately.
