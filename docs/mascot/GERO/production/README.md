# GERO — Production Master v0.1

Derived from references/GERO_Original.svg. Original paths and colors retained. Removed backdrop, lettering, shadow and decorative stars; neutralized the global -9° rotation for rigging. Transparent square 512 × 512 export, viewBox 42 12 256 256.

## Rig coordinates (SVG units)

| Part | Pivot |
|---|---|
| Body/root | 170, 228 |
| Left arm | 103, 151 |
| Right arm | 237, 145 |
| Left foot | 130, 210 |
| Right foot | 202, 212 |
| Eyes | 135, 132 / 202, 132 |
| Mouth | 169, 151 |

Each named group is independently addressable. Eyes and glints must move together. Body, horn, belly, brand-three, highlight and face should share the body transform. Preserve the 3 mark and original palette.

## Next

Compare all PNG reference sheets visually before approving the master. Export transparent raster layers with common bounds and consistent pivots; validate edges and mobile scale. Implement event-driven UI animation with reduced-effects support and no continuous idle rendering. Test Android and WebGL before merging. This is a source-art draft, not yet a Unity-ready asset or tested runtime implementation.
