# SPT Assistant 2.4.3

Client/server update for **EFT 1.3.5.1.48982 / SPT 5.0.0 BE** featuring AI spawn-rate synchronization fixes, per-category loot weighting, global & vehicle pause controls, upgraded airdrop & armored train controls, live rendering/season controls, weapon details HUD, and built-in configuration presets.

## Compatibility & Installation

- **Target Environment**: Windows x64 · EFT **`1.3.5.1.48982`** · SPT **`5.0.0 BE`**.
- **Recommended Upgrade**: Close the game and SPT server, then run **`SPT-Assistant-2.4.3-Setup.exe`** (or extract **`SPT-Assistant-2.4.3-experimental.zip`** and run `Install.ps1`) to update both client and server modules.

## AI Spawn Rate & Local Raid Synchronization Fix

- **Sync Server-Generated Raid Data into `LocalGame.Create`**: Fixed an EFT 48982 local-raid issue where the client initialized AI spawners and raid duration from the cached `/client/locations` snapshot rather than the `/client/match/local/start` (`locationLoot`) response. `LocalGame.Create` now receives `raidSettings.selectedLocation` (and updated `sessionTime` when `EscapeTimeLimit` is customized), restoring faction spawn multipliers, server AI parameter overrides (`BotMax`, waves, boss chances), and `NextRaidMinutes`.

## Per-Category Loot Weighting & Airdrop Controls

- **Per-Category Loot & High-Value Weights**: Configure probability weights and independent high-value multipliers across 17 item categories for loose loot, containers, and airdrops, with explicit per-item weight precedence and zero-weight exclusion.
- **Class-Based Airdrop Pools & Live Summary**: Apply per-item and quality weights to SPT 5.0 class-based airdrop pools, save crate type/quality selections immediately, verify aircraft targeting on manual drops, and show the latest generated crate summary in Airdrop Information.

## Global Simulation Pause, BTR & Armored Train Controls

- **Player-Friendly Global Pause**: Added configurable global pause (default `Pause` key) that keeps the local player and ballistics responsive while freezing AI controllers/animators, raid/extraction timers, daylight progression, BTR, and train movement, with clean deadline compensation on resume.
- **Independent BTR & Armored Train Controls**: Added independent BTR pause/hotkey and full armored train controls (native arrival/departure triggers plus independent train pause/resume via UI or `/train pause` & `/train resume`, properly layered with global pause).

## Visuals, Seasons, Weapon Details & Utilities

- **Live Rendering & Raid Seasons**: Added **Visuals → Rendering** (fill light, color inversion, 20 color controls, corrected native LUT sampling) and live in-raid season switching (**Raid → Time and environment**) with a compacted card layout.
- **Weapon Details HUD & AI Editor Stances**: Display aimed and inspected weapon details with offline origin flags and HUD layout support; added AI stance actions and moving rotation in the scene editor; added multiline JavaScript corner text.
- **Built-In Config Presets & Quick Profile Utilities**: Added tiered built-in configuration presets with a cycle hotkey, quick profile map unlock utilities, expanded buff management, and fixes for raid-end state buttons, text inputs, and English localization.
