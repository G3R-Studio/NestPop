# Allocation reduction

Orbit placement and rotation previews no longer clone the board. Ring shifts are in-place, tray generation reuses one candidate array and preserves RNG order and scoring. Animation snapshots reuse a single buffer per active session. Layer placement validation uses a lazily initialized shape cache; public Shape still returns an independent copy. Target selection and blocked-cell counts avoid temporary arrays. No visual or gameplay changes intended. Unity tests and profiler measurements pending.
