# Additional game lifecycle

The selection screen contains only labels and shared UI. OrbitPop and LayerPop state is deserialized or created only when selected. OrbitPop's dedicated circle texture is generated on first draw. Leaving either game saves its state and clears the active state reference; OrbitPop also clears animation snapshots and releases its dedicated texture after removing pooled image references. Shared UI pools and common assets remain resident intentionally. Reopening restores the saved state. No separate scene, Addressables bundle or downloadable code is introduced; compiled game code remains in the player.

Validate in Unity: cold start, open selection without playing, open each game, make moves, return, reopen, compare score/board, repeat and inspect Memory Profiler. Editor/device validation pending.
