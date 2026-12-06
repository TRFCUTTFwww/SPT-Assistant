# SPT Assistant 2.4.1

First release adapted for **EFT 1.3.5.1.48982 (Unity 6)** and **SPT 5.0.0 BE**.

## Compatibility & Installation

- **Target Environment**: Windows x64 · EFT **`1.3.5.1.48982`** · SPT **`5.0.0 BE`**.
- **No Backward Compatibility**: Built specifically for client 48982; earlier clients such as 48558 are not supported.
- **How to Install**: Close the game and SPT server and run `SPT-Assistant-2.4.1-Setup.exe` for fresh installs or upgrades from 2.4. Once on the matching host, `Local.Spt5.ESP.Core.module` can be hot-loaded from **Settings & Hotkeys → Version Update**.

## Unity 6 / 48982 Rendering & UI

- **RenderStack Camera & Extended Optic Zoom**: Adapted camera hooks to the 48982 RenderStack pipeline, restoring extended zoom across fixed and variable optics, native magnification toggling, ADS sensitivity scaling, and clean reset on exit.
- **Zero-Drift DLSS / FSR Projection**: Unified all ESP boxes, world markers, and editor raycasts around final output resolution and current-frame unjittered matrices, eliminating marker drift under temporal upscalers and fixing right-click target mismatches in the World Editor.
- **High-DPI UI Scaling**: Added automatic and manual scaling across the main menu, ammo editor, dropdowns, floating HUD/performance panels, ESP labels, scope overlays, and context menus, with matching hit-box and drag bounds.
- **Night Vision Light Suppression & Exact Clock**: Updated full-screen and scope night vision to suppress Unity 6 area, tube, and volumetric lights with automatic restoration on disable or raid exit; upgraded raid and pre-raid time inputs to separate `Hour / Minute / Second` fields.

## Per-Ammo Tuning & SQLite Presets

- **Per-Cartridge Ballistics**: Edit damage, penetration power, and ricochet chance per ammo type, with instant filtering by name, template ID, caliber, and base penetration tier.
- **Target-Aware Rules**: Maintain independent **Global**, **Hit Player**, and **Hit AI** profiles per cartridge. Overrides apply dynamically at hit resolution without mutating shared templates or leaking across penetrations, fragments, or pooled projectiles.
- **Named SQLite Presets**: Save, overwrite, and switch named ammo presets backed by SQLite, with automatic migration from legacy JSON configs.

## Extractions, World Editor & Stability

- **Forced Extractions & Transit Labels**: Forced extraction now activates native trigger volumes for same-faction exits and populates missing entries in the double-`O` exit list (including Streets Courtyard). Transit markers resolve accurate destination map names and hide retired checkpoint markers.
- **Crash & Protection Fixes**: Replaced native eligibility-array detours that caused access violations with safe loaded-record reads; restored Labs entry keycard protection and added lifecycle guards during actor setup and teardown.
- **Corpse Cleanup & AI Navigation**: Fixed deleted corpses leaving behind interactive colliders, replaced flickering AI hover highlights with clean renderer material overrides, and validated AI spawn/teleport landings against native per-role NavMesh filters.

## Live PvE Flea Pricing & Frame-Time Optimization

- **Live PvE Recent-Low Feed**: Switched PvE flea valuation to a 5-minute recent-low feed with automatic failover, covering newly added keys (such as RB-PKPTS) and updating both AI flea offers and ESP item valuations.
- **Eliminated Periodic Raid Stutters**: Raid stash access now serializes only when inventory state is dirty rather than every two seconds, and quest zone triggers are cached once per raid instead of rescanning the scene.
- **Readable Build Timestamps**: Updated version to **2.4.1** with clear `UTC+08:00` build timestamps.
