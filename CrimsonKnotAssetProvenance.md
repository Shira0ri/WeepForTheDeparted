# Crimson Knot Runtime Asset Provenance

The selected runtime artwork is **A — Source Sweep** from the approved v4 preview set. These assets are source-derived mathematical reconstructions, not independent artwork; this record is not legal clearance. Original source PNGs remain outside the repository and are not shipped.

## Source inputs

| Use | Filename | SHA-256 |
|---|---|---|
| Purple silhouette/core mask | `SpecialMark01_Acheron_ed8f4cd02508f2831122a454e51a8589.png` | `f7a0aaedfeace7b4cf83b4d3df46f49f0983fdf04f638a00aeb3ab3f63607cd1` |
| Slash feature mask | `TempSpecialMark02_Acheron_ed8f4cd02508f2831122a454e51a8589.png` | `a403ccca746358898a1588fb6b075c572966c4930c108eb368d400f03af5bf09` |

## Reproducible derivation

- Generator: `Tools/generate_knot_assets.py`, SHA-256 `affaab707567f0471cc3b9b172aaa1d463edaf4f65e7e0459aef6f121ad92624`.
- Command: `python Tools/generate_knot_assets.py --source <base.png> --slash-source <slashed.png> --out-dir <output-directory>`.
- Selected parameters: `A-source-sweep` (`twist=0.035`, `radial=0.012`, `phase=0.0`); 3x supersampling to 256×256, bounded 768×768 warp grids.
- Runtime art uses `previews-128` composites. The flower and blade were separately resampled and the independent cut reapplied on the destination 128px grid before export; runtime draws these 128×128 textures at 62px (boss scale 1.2), providing 2x supersampling for the 62px / 74px display sizes.
- The primary texture is the approved composite of the two-piece cut flower, northwest seam, and continuous white blade.

## Shipped output hashes

| Runtime path | SHA-256 |
|---|---|
| `Content/Projectiles/CrimsonKnotPurple.png` | `bb26ec244f836d8d2c8aec7664df26bbf4d8a52cdc2003c605fad77943c86625` |
| `Content/Projectiles/CrimsonKnotRed.png` | `809e07f18b6fa80dbc4a420273d9a40e7487b3c5ee00553ffc876891b3e0e9df` |
| `Content/Projectiles/CrimsonKnotPrimarySlash.png` | `f90e1f754264b4269a9b7c18d68b71d49fd7323daafa6a648f9d47f9ae838656` |
