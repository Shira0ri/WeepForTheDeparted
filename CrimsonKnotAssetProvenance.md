# Crimson Knot Runtime Asset Provenance

The selected runtime artwork is **A — Source Sweep** from the approved v4 preview set. These assets are source-derived mathematical reconstructions, not independent artwork; this record is not legal clearance. Original source PNGs remain outside the repository and are not shipped.

## Source inputs

| Use | Filename | SHA-256 |
|---|---|---|
| Purple silhouette/core mask | `SpecialMark01_Acheron_ed8f4cd02508f2831122a454e51a8589.png` | `f7a0aaedfeace7b4cf83b4d3df46f49f0983fdf04f638a00aeb3ab3f63607cd1` |
| Slash feature mask | `TempSpecialMark02_Acheron_ed8f4cd02508f2831122a454e51a8589.png` | `a403ccca746358898a1588fb6b075c572966c4930c108eb368d400f03af5bf09` |

## Reproducible derivation

- Generator: `Tools/generate_knot_assets.py`, SHA-256 `9475ea85a217dc8a251f7df984bf3928926cf6942013e77cf185077636f0eac3`.
- Command: `python Tools/generate_knot_assets.py --source <base.png> --slash-source <slashed.png> --out-dir <output-directory>`.
- Selected parameters: `A-source-sweep` (`twist=0.035`, `radial=0.012`, `phase=0.0`); 3x supersampling to 256×256, bounded 768×768 warp grids.
- Runtime art uses the approved `previews-62` outputs directly. The flower and blade were separately resampled and the independent cut reapplied on the destination 62px grid before those preview composites were saved. Runtime draws these 62×62 composites at 62px (boss scale 1.2); it does not minify a flattened 256px image.
- The primary texture is the approved composite of the two-piece cut flower, northwest seam, and continuous white blade.

## Shipped output hashes

| Runtime path | SHA-256 |
|---|---|
| `Content/Projectiles/CrimsonKnotPurple.png` | `59500bad6c5317a81684e53e56426a01a874a84530c794321b1d8159a5dd1c2a` |
| `Content/Projectiles/CrimsonKnotRed.png` | `0e23a33fe0a62f3fecddd472b2c7b9edc69de58492623911acb6709701e75c1e` |
| `Content/Projectiles/CrimsonKnotPrimarySlash.png` | `b77671c5990a7237fcf0e0509b65b2415b0d28090cdb254f4947bee9fb95956f` |
