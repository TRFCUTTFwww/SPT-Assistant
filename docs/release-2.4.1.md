# SPT Assistant 2.4.1

Changes since 2.4, including its 2026-11-28 release refresh.

## Supported versions and limitations

- Windows x64; EFT **1.3.5.1.48982**; SPT **5.0.0 BE**. The validation baseline is BE `2ed6fc3` (2026-11-29).
- **No backward compatibility.** These release binaries do not support EFT 48558, earlier clients or older SPT versions.
- **This release has not been broadly tested. Features may fail to work or produce unexpected results.** Successful builds, targeted checks and limited raid testing do not establish compatibility with every map, quest, item or combination of other mods.

## Client and visuals

- Adapted camera access and related native interfaces to the 48982 Unity 6 / RenderStack pipeline, fixing features that still depended on older interfaces.
- Restored extended optic zoom in the new camera pipeline, covering fixed and variable optics, native magnification switching, sensitivity scaling and restoration after leaving ADS.
- Unified ESP and scene-marker positioning, visibility and clipping around the final display output resolution. This fixes offsets caused by DLSS / FSR internal rendering resolutions across character, item, corpse, extraction, transit and related screen markers.
- Use current-frame, non-jittered projection data and reject stale frames or resolutions. Editor pointer picking and crosshair rays now share the output coordinates, fixing mismatches between visible targets and right-click editing.
- Added automatic and manual UI scaling across the main menu, ammunition page, dropdowns, floating status and performance windows, ESP text, optic range and editing controls, context menus and native-screen annotations. Updated click, drag and hit regions accordingly.

## Other 48982 adaptations

- Restored scene-light suppression for full-screen and optic night vision, covering the new area, tube and volumetric lights, with restoration when disabling, leaving a raid or unloading. Retained NW11 presets; when ambient-probe access is unavailable, scene ambient color is no longer substituted for the old probe fill.
- AI spawning, teleportation, director movement and scene restoration now use the actor's native navigation type and validate placement radius, floor and terrain collisions, reducing invalid or unintended roof/floor placements. Spawn failures retain their specific reason in the panel.
- Keep operation notifications visible when editor windows return early, restore entry-card consumption protection, and guard actor updates during incomplete initialization or teardown.
- Replaced current and next-raid time entry with separate hour, minute and second fields for second-precision changes.

## Ammunition and presets

- Added per-ammunition damage, penetration and ricochet editing, with filters for name, template ID, caliber and original penetration tier.
- Store separate global, player-victim and AI-victim settings for each ammunition type. Rules follow the character being hit, with field inheritance, individual pause/reset controls and an independent global-settings switch.
- Apply target-specific values before hit resolution, accounting for repeated penetration, fragmentation attenuation and pooled projectiles so values do not leak between targets. Shared ammunition templates remain intact.
- Added SQLite named presets, overwrite/load operations and recovery of the working configuration, with migration of existing ammunition JSON settings. Preserve numeric input text, including Int32, Int64, decimals, scientific notation and ricochet percentages outside 0–100%; native floating-point precision applies when values reach the game.

## Editor, corpses and stability

- Fixed corpse deletion leaving searchable or interactive objects behind after the model disappeared. Cleanup now covers world and inventory registration, colliders and interaction objects, and is shared by deletion, revival and rollback.
- Fixed flickering and incomplete red AI hover highlighting. Highlights temporarily override materials on the original character renderers and restore them when switching targets, disabling the feature or unloading.
- Removed extraction-result array queries and interception associated with native access violations. Loaded extraction records are read instead, fixing the affected raid-entry and runtime crash paths.

## Extractions and map markers

- Fixed forced extraction granting eligibility without activating the native trigger area. Ordinary same-faction exits now use native activation, and missing entries are added to the game's double-O list, including Streets' Courtyard.
- Preserve active extraction countdowns and special extraction flows. Restoration and unloading remove Assistant-added list entries. Explicitly disabled exits are excluded, and cross-faction extraction control remains removed.
- Resolve transit labels from destination-map metadata, fixing the Streets-to-Labs entrance label. Hide the retired Scav Checkpoint marker and distinguish extraction points from map-transfer entrances.

## PvE flea prices

- Switched PvE pricing to recent low-price data, covering newer items omitted by the previous source, including the RB-PKPTS key. This fixes missing live prices falling back to persistently low local estimates.
- Refresh PvE data every five minutes, with a PvE fallback source. Retain valid cached data, separate PvP pricing and manual overrides.
- Track source, price basis and observation time; detect and replace legacy average-price caches. The UI distinguishes recent lows, manual prices and local estimates.
- Refresh native AI flea offers and ESP valuations together while preserving player/trader offers and native price variation. Actual offers can therefore differ from the reference feed price.

## Performance and build identification

- Save the raid stash when inventory changes, avoiding full serialization every two seconds while an unchanged stash is open. Required saves still run when closing the UI, ending a raid or reloading.
- Cache quest-location triggers for the raid instead of repeatedly scanning the entire scene, reducing the associated periodic frame-time spikes.
- Updated the release version to **2.4.1**. Build identifiers now use a readable date and time with an explicit **UTC+08:00 (Beijing time)** offset.
