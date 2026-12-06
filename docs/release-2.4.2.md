# SPT Assistant 2.4.2

Feature expansion, World Editor upgrades, overhauled auto-pickup, and in-raid frame-time optimizations for **EFT 1.3.5.1.48982 / SPT 5.0.0 BE**.

## Compatibility & Installation

- **Target Environment**: Windows x64 · EFT **`1.3.5.1.48982`** · SPT **`5.0.0 BE`** (updated for the SPT `0208cf7` `Item.Location` union contract; not compatible with 48558 or older builds).
- **Recommended Upgrade**: Because both client and server modules are updated, close the game and SPT server and run **`SPT-Assistant-2.4.2-Setup.exe`** for a full installation.

## Overhauled Auto-Pickup (4-Tab Layout & Per-Item Rules)

- **Four-Tab Workspace**: Split container and corpse auto-pickup into **General**, **Category Lists**, **Property Rules**, and **Per-Item Rules**, preserving search text, scroll offsets, and unsaved drafts across tabs with labeled comparison dropdowns.
- **Dedicated Per-Item Rules & Context Menu Actions**: Configure per-template **Exclusive**, **Restrict**, **Supplement**, or **Block** rules covering Found-in-Raid status, **carried quantity caps (with automatic stack splitting to exact remaining allowance)**, durability & max-durability health, medical/food/resource/repair-kit remaining amounts, key uses, magazine round counts, and dogtag level/side. Right-click any item in your inventory, a container, or a corpse to whitelist, blacklist, or edit its dedicated rule on the spot.
- **Returned-Item Protection & Seamless Search Continuation**: Items manually placed back or swapped into a container/corpse stay excluded for the rest of the raid instead of being pulled back in; backpacks, rigs, and nested cases stay in place while their contents are evaluated item by item; newly searched compartments on an already open corpse or container immediately resume auto-pickup without reopening the UI.
- **Warehouse Targets & Case Auto-Placement**: Track target item quantities against your stash and automatically route picked-up items into matching carried storage cases.

## Visuals, ESP & HUD Enhancements

- **Skeleton ESP & Independent View Toggles**: Added full-body Skeleton ESP with head-outline circles and configurable pixel width. Every player ESP feature (boxes, skeletons, labels, tints) now offers independent **Normal View** and **Optical Scope** toggles, and loose-loot vs. container render ranges are controlled separately.
- **Depth-Tested 3D Bullet Trails & Sound Direction Arcs**: Upgraded bullet trajectories to world-space 3D glowing tubes with scene depth occlusion and configurable diameter/glow; added configurable footstep and gunshot direction arcs under **Visuals → Sound Visualization**.
- **HUD Picture Overlays, Gear Reminder & Ammo Box Inspection**: Overlay custom layered images on the HUD (with layer ordering and `Tab` preview pinning), show a compact top-line durability reminder for worn gear before raids, and display contained cartridge stats directly inside native ammo box inspection windows.

## World Editor Upgrades

- **Translucent Textured Previews & Surface Snapping**: Container and special-prop placement previews now preserve original model textures with semi-transparency, adding crosshair surface snapping (`V`), grid snapping (`X`), 3-axis rotation (`R` to cycle axis, `Alt` axis gizmo, `Home` reset), and a continuous-placement hotkey. Fixed `CAB-` bundle header packing for cross-map container models.
- **Shootable Special Props & Per-Drawer Recipes**: Place live claymores, oxygen tanks, orange gas cylinders, and fire extinguishers with native ballistic detonation; configure or reroll multi-drawer filing cabinets compartment by compartment or with weighted loot recipes.

## Raid, Traders, Personalization & Performance Fixes

- **Unrestricted Map Entry & Live Raid XP Editing**: Enter any map without item/quest gates and select The Labyrinth directly; set your final raid XP award either mid-raid or on the post-raid screen; added an opt-in **Debug Raid** switch (restores entry gear and skips raid history) plus optional post-raid GC cleanup.
- **Developer Trader, Independent Consumables & Scav Builds**: Restored the Developer Trader's custom avatar and unlocked purchasing for all physical item templates; separated **Infinite Injectors** from **Infinite Food & Drinks**; import native saved equipment builds into Scav loadouts; added multi-page raid history deletion with SQLite compaction.
- **Dedicated Personalization Sidebar**: Consolidated theme/layout, matchmaking & preparation stage captions, bottom-left corner text, JavaScript scripts, and event notifications into a single **Personalization** workspace.
- **Frame-Time & Reliability Fixes**: Moved full item catalog and bilingual command indexing onto background workers with progressive UI measurement; moved line-of-sight raycasts out of `OnGUI`, cached verified Raid resource pool templates, and eliminated per-frame `GUIContent` / delegate allocations in ESP overlays; fixed an IL2CPP `LODGroup` null-reference edge case, suppressed startup warnings when optional prop libraries are absent, and hardened `AssetBundle` reuse across hot reloads.
