# Architecture v0.1

## Layers
- Core: pure C# model, no UnityEngine references. ShapeKind, Piece (immutable chain), GameState, Move, Rules, MoveSearch, Scoring, Generator.
- Application: session controller, commands, snapshots, persistence interface.
- Presentation: Unity scene, drag input, hit testing, visual previews, animation, audio and haptics. Views never mutate core state directly.
- Infrastructure: versioned JSON save, deterministic PRNG, atomic save replacement with recovery.

## Invariants
A piece contains at most one child; child has same shape and size exactly one lower; size 0 cannot contain children. Every piece belongs to exactly one board root or tray. All legal moves are atomic; invalid moves leave state, score and RNG unchanged. Full chains are resolved before end-of-game check. No cycles. Board merges decrease root count. Score must use 64-bit arithmetic with overflow handling.

## API proposal
TryApplyMove(state, move) -> result containing next state and events.
EnumerateLegalMoves(state) -> moves.
HasReachableTrayMove(state) -> bool, searches board merges before declaring loss.
GenerateTray(state, rng) -> three pieces and next RNG state.
SaveSnapshot / LoadSnapshot -> versioned snapshot.

## Testing
EditMode tests: compatibility matrix, preserving children, invalid move immutability, complete-chain scoring, game-over after board-merge search, tray refill, deterministic replay, save roundtrip. PlayMode: touch drag, previews, cancel, layout/safe area, pause/resume. Simulation: random and heuristic agents over fixed seeds; record score distribution, moves, clear rates and dead-end causes.

## Unity setup
Unity 6, portrait, Android/iOS. Pin exact editor and package versions once the project is generated. Commit Assets and .meta files, Packages and ProjectSettings; omit generated caches. Prototype uses procedural 2D visuals before investing in art. No binary or editor project has been generated yet.
