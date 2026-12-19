# Crimson Knot Runtime Asset Provenance

The selected runtime artwork is **A — Source Sweep** from the approved v4 preview set. These assets are source-derived mathematical reconstructions, not independent artwork; this record is not legal clearance. Original source PNGs remain outside the repository and are not shipped.

## Source inputs

| Use | Filename | SHA-256 |
|---|---|---|
| Purple silhouette/core mask | `SpecialMark01_Acheron_ed8f4cd02508f2831122a454e51a8589.png` | `f7a0aaedfeace7b4cf83b4d3df46f49f0983fdf04f638a00aeb3ab3f63607cd1` |
| Slash feature mask | `TempSpecialMark02_Acheron_ed8f4cd02508f2831122a454e51a8589.png` | `a403ccca746358898a1588fb6b075c572966c4930c108eb368d400f03af5bf09` |

## Reproducible derivation

- Generator: `Tools/generate_knot_assets.py`, SHA-256 `d2606cc5f01f802481786c2e0d624e0e293ebd477c4f065e1975cdb7883be681`.
- Command: `python Tools/generate_knot_assets.py --source <base.png> --slash-source <slashed.png> --out-dir <output-directory>`.
- Selected parameters: `A-source-sweep` (`twist=0.035`, `radial=0.012`, `phase=0.0`); 3x supersampling to 256×256, bounded 768×768 warp grids.
- Runtime art uses `previews-128` composites. The flower and blade were separately resampled and the independent cut reapplied on the destination 128px grid before export; runtime draws these 128×128 textures at 62px (boss scale 1.2), providing 2x supersampling for the 62px / 74px display sizes.
- The primary texture is the approved composite of the two-piece cut flower, northwest seam, and continuous white blade.

## Shipped output hashes

| Runtime path | SHA-256 |
|---|---|
| `Content/Projectiles/CrimsonKnotPurple.png` | `ed2e0c67b14034cd17f7fb578e28b77c263f93f4f8a04e99ba45645fd1f03f50` |
| `Content/Projectiles/CrimsonKnotRed.png` | `361a44acef6c0bafd7b14d0af1a6eace05c20554ffc43f17dff0dec9da4e7406` |
| `Content/Projectiles/CrimsonKnotPrimarySlash.png` | `506c033afdcca4affe79ac5d6242ffce99e74d7259dd6223500523867f5fd5e3` |
