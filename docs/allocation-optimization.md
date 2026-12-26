# Allocation reduction

Layer placement validation uses a lazily initialized shape cache; public Shape returns an independent copy. Target selection and blocked-cell counts avoid temporary arrays. Unity tests and profiler measurements pending.
