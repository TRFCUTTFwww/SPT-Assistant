# Changelog

## 2.4.2 — Per-item pickup rules, frame-time optimizations, bug fixes and GitHub release (2026-12-06)

- Integrate dedicated per-item auto-pickup rules (ItemPickupRules, right-click rule modal, carried-quantity stack splitting) with full English localization.
- Move character visibility raycasts out of OnGUI, cache verified Raid pool item templates, and eliminate recurring GUIContent and HUD delegate allocations in ESP overlays.
- Fix IL2CPP LODGroup empty-level null dereference in ContainerRendering, suppress startup warning spam when optional prop libraries have not been built yet, and reuse loaded AssetBundle instances across hot reloads in SpecialPropLibrary.
- Repair six UTF-8 corrupted documentation files, rewrite bilingual 2.4.1 and 2.4.2 release notes and READMEs, resolve all compiler warnings across client/host/server projects, and restore full Probe end-to-end verification.

## 48982 - Repair translucent previews, surface snapping and rotation axes (2026-12-06)

- Filter preview geometry to the highest native LOD, active model variants and visible materials. Stop shadow-only meshes and overlapping LODs from turning textured previews into opaque white shapes.
- Keep native RGB while separating opaque diffuse gloss alpha from transparency with shared GPU color copies. Preserve cutout/transparent coverage, source textures and UV metadata; release owned copies and materials on cancellation, setup failure and reload. Use 30% surface opacity to keep layered meshes visibly translucent.
- Add default-enabled surface snapping for floating container/special prop placement. Press V to toggle contact with ground, walls and other containers; X independently toggles grid snapping. Keep rotation and account for offset pivots, scale and rotated model bounds. Grow placement query buffers to process all hits.
- Hold Alt during placement to show X/Y/Z rotation axes and rings, with the current R-selected axis highlighted.
- Pass 37 material checks, 18 native GPU/geometry/surface checks and existing container editor regressions. Build against 48982 and publish the isolated core. [Controls and validation](docs/release-placement-snap-48982-20261206.md)

## 48982 - Textured semi-transparent placement previews (2026-12-06)

- Default container and special prop placement previews to 50% opacity while retaining each material's base texture, RGB color, tiling and offset. Expose "Semi-transparent placement preview" in scene editor settings; disabling it restores green/red previews.
- Keep overlap depth behavior and placement validation; invalid textured previews retain their native colors while the existing status text explains the blocked placement. Share preview materials by source material and release owned materials on cancellation, setup failure and reload.
- Pass 33 linked-source material ownership, opacity, depth and cleanup checks plus existing container editor regressions. Build against 48982 and confirm the deployed core loads successfully through the hot reload host. In-game visual acceptance remains with the user. [Controls and validation](docs/release-placement-transparency-48982-20261206.md)

## 48982 - Cross-map container model bundle layout (2026-12-06)

- Restore the CAB serialized file as the first UnityFS directory entry in the local container library. Resource-first archives caused Unity to reject later container bundles with "another AssetBundle with the same files is already loaded".
- Add a shared layout guard to both local model builders and a staging-only repair tool that verifies catalog hashes, preserves embedded native data byte-for-byte and rejects duplicate internal file names.
- Verify seven binary layout regressions, all 59 local bundles and 1,261 stream references; retain all 5,756 native objects without reserialization. Rebuild the drawer cabinet from the current 48982 installation. In-game cross-map loading and placement acceptance remains with the user. [Repair and validation](docs/release-container-cross-map-48982-20261206.md)

## 48982 - Independent views for each ESP feature; remove duplicate gates (2026-12-05)

- Give Box, Skeleton and Tint their own Direct view / Aiming button pair, with a separate feature switch on each of the three rows. The six mode choices are independent in normal, iron/red-dot and native optical rendering.
- Remove the shared view pair, redundant optic ESP gate and scope-only tint override after migrating defaults. Remove duplicate feature/master cards and per-button state entries from page layouts/search; keep the existing mute shortcut and resume display when the user explicitly enables a row or view.
- Preserve existing feature choices and new per-feature selections on reload. Migrate the former scope-only tint preference into Tint's own direct/aiming defaults, then remove obsolete configuration and orphan entries.
- Pass 462 checks covering all 64 six-button combinations, real production row-button handlers, duplicate removal, settings migration/reload and the loading lifecycle. Build the isolated client against 48982 references. In-game rendering acceptance remains with the user.

## 48982 - Three player ESP feature switches with shared view buttons (2026-12-05)

- Group Box, Skeleton and Tint into three independent switches above the shared Direct view / Aiming multi-select buttons; remove duplicate feature cards from page layouts and search results while retaining existing skeleton/tint and view selections.
- Add an independent Box switch for normal and native optical rendering, including its identity/health overlays. Disabling boxes keeps the independently selected skeleton and tint active; the existing player/corpse master and hotkey remain available.
- Build the isolated client against 48982 references and retain the existing rendering pipeline and settings keys.

## 48982 - Group player ESP view buttons (2026-12-05)

- Present direct view and aiming together as two independently selectable buttons on one Player ESP display-mode card; highlight each selected button and keep existing saved selections.
- Remove the duplicate aiming card from page layouts and global search results; both mode names still find the combined control. Build the isolated client against 48982 references.

## 48982 - Continuous special props, loading backdrop and player ESP views (2026-12-05)

- Reuse the container placement preview, floating/ground alignment, collision policy, rotation, snapping and repeated right-click placement for claymores, oxygen cylinders and extinguishers; left-click removal and Ctrl+Z retain native raid ownership checks. Preview meshes contain no gameplay scripts or collision. F7 remembers the selected special prop.
- Add the native orange gas cylinder alongside the existing oxygen cylinder. Build its original orange material, geometry, ballistic colliders and native explosion/trigger settings from this installation; preload all three prop assets and the claymore asynchronously without startup toasts. Extracted game assets remain local.
- Add independent countdown background opacity and early scene rendering under Personalization / Matchmaking text. Keep countdown text, timings and native input gates. Reveal a scene only after its local player and native camera exist; restore preview ownership on cancellation, setting changes and unload, and leave an actually started raid's camera active. Preserve the native fade color while temporarily hiding its renderer; use GameStatus rather than InRaid to distinguish loading from gameplay.
- Add independently selectable direct-view and aiming player ESP modes, including iron sights, red dots and optical scopes. Apply the same selection to boxes, skeletons, health, labels and tint without changing vehicle optics or corpse/item displays.
- Validate 29 linked-source lifecycle/view checks, the existing container placement/queue tests and 107 skeleton checks; build the isolated client against 48982. In-game visual and gameplay acceptance remains with the user. [Controls and validation](docs/release-placement-preview-48982-20261205.md)

## 48982 - Skeleton ESP; retire season feature (2026-12-05)

- Keep native season unlocking and the Season sidebar withdrawn after the startup recovery. The user has abandoned the season feature; retain the recovered PVE startup behavior and existing profiles.
- Add an optional Skeleton ESP switch and pixel line width under Camera & Visuals / Player display. Draw native head/neck, torso, arm and leg joints with existing player ESP range and faction colors, including magnified optical scope rendering.
- Resolve the native hierarchy paths and Base-prefixed leaves used by 48982, restoring elbows, knees and feet; add a head outline scaled from native head/neck joints. Verify all 19 joints against seven live actor snapshots and pass 107 clipping, mapping and head-contour checks.
- Cache skeleton references per actor, reuse pose/upload buffers and clean up on actor removal, raid change and module unload. Clip optic limbs before perspective division and clip screen segments without bending them at screen edges; use 32-bit mesh indices without silently truncating actor batches.
- Build the isolated client against 48982 references and validate the projection/clipping geometry in a standalone test runner. Visual raid acceptance remains with the user. [Usage and validation](docs/release-skeleton-esp-48982-20261205.md)

## 48982 - Recover startup by withdrawing native-mode/event update (2026-12-04)

- Restore the client and server source to the state before the native character/season and live-event update. The mode router sent an uncreated season account into GameStart's profile-fixer pipeline, which requires a complete character and failed in FixOrphanedInsurance. Withdraw this update and its two bootstrap follow-ups instead of shipping another incomplete startup workaround.
- Deploy the backed-up modules from before the update, preserve all existing profiles and native slot metadata, and return to the original PVE startup behavior. Regular/season unlocking, the Season sidebar, live event/season controls and the Labs changes from that update are withdrawn together.
- Verify the real server's mode query, GameStart, configuration, character selection and full existing profile response; observe the user's next client successfully complete those initial startup requests and load its data. Compile the isolated recovery source for server/client; preserve unrelated working changes. [Recovery scope and validation](docs/release-startup-recovery-48982-20261204.md)

## 48982 - Handle the native startup mode query (2026-12-04)

- Treat a null, omitted or empty sessionMode as the native startup query. Return the root account's saved region and native backend URL without switching, saving or creating a character.
- Reproduce the loading failure through the patched native asynchronous listener, then verify root/linked startup queries alongside explicit mode changes. All 111 isolated checks pass; live startup queries and launcher bootstrap requests return valid responses after server module generation 11 loads. [Repair and validation](docs/release-startup-mode-query-48982-20261204.md)

## 48982 - Restore launcher bootstrap after native mode routing (2026-12-04)

- Keep requests without a known profile on the native HTTP path. Use the non-throwing profile membership check before character routing and mode changes, so the launcher's unauthenticated bundle request can complete.
- Add regression coverage through the real patched asynchronous HTTP listener for empty/stale sessions, bootstrap before any profile exists, and native unauthenticated mode handling. All 93 isolated checks pass; live launcher GET/POST requests return valid bundle lists after the server module reload. [Repair and validation](docs/release-launch-bootstrap-48982-20261204.md)

## 48982 - Native character regions, season editing and live events (2026-12-04)

- Restore native regular/PVE/season character slots and mode responses. Keep independent native profile IDs, route saves and raid results to the selected character, preserve slot links during native recreation, and keep SPT raids local in every region.
- Add a Season sidebar with an explicit absent-character state, the native character-selection entry, signed native perk points and the full installed common/personal perk catalogue. Validate IDs and mutually exclusive effects, reject stale saves, back up before edits, and refresh the current character's native perk manager.
- Apply event and weather changes to the running server and client caches. Capture native event mutations for repeatable reversal, detect conflicting edits, restore cache/config/files on failure, and apply the native season controller during a raid.
- Initialize missing dark-Labs native local passcodes from installed lists and scene hints. Use registered raid lamp groups for dark-Labs default blackout and live light controls. Actual raid appearance and behavior remain user acceptance.


## 48982 - Unrestricted map entry and direct Labyrinth selection (2026-12-04)

- Add independent Miscellaneous switches for entry without access cards/toolsets and for selecting Labyrinth on the normal map screen. Remove menu/transit item requirements and stale selected entry items; retain each map's original data for restoration.
- Unlock entry level, quest and side restrictions on available maps. Enable Labyrinth's native selection and local raid route without enabling unfinished maps. Turning off either switch or unloading the module restores its original fields. [Usage and validation](docs/release-map-access-48982-20261204.md)

## 48982 - Edit settlement XP during the raid (2026-12-04)

- Replace the in-raid read-only preview with live base XP and an editable final award for the current raid. Apply, change or cancel the award before leaving; support zero and the actual native integer range.
- Apply the amount after native final calculation, synchronize the outgoing profile total, and keep repeated finalization from granting it again. Scope the change to the current raid and local character; preserve it across module reloads and clear it at the next raid or transit.
- Retain the existing latest-settlement editor outside raids. [Usage and validation](docs/release-in-raid-xp-48982-20261204.md)

## 48982 - Preparation captions, raid XP and special props (2026-12-04)

- Add an independent region caption for the preparation screens between map selection and raid start, preserving existing loading/countdown text and native-text restoration.
- Record the latest native PMC/Scav raid XP before settlement clears its counters. Add a result-screen entry and an editor that saves XP by delta, recomputes native levels, rejects stale writes and survives server restarts.
- Group claymores, shootable oxygen cylinders and extinguishers under the editor's Special placement tab. Retain native geometry and explosion behavior, assign unique trigger IDs, and support prop movement, rotation, deletion and undo. Build the local resource library from the user's 48982 assets.
- Pass client/admin builds, 250 XP checks, isolated native API persistence checks, 41 version checks, localization and 13 editor lifecycle checks. In-game acceptance remains user testing. [Details](docs/release-region-xp-special-48982-20261204.md)

## 48982 - Personalization, matching text and developer avatar (2026-12-04)

- Move theme/layout, corner text, JavaScript and notifications into a dedicated Personalization sidebar page without renaming saved settings. Add independent matching mode, 19 stage captions and four countdown captions, with per-entry native-text restoration.
- Bind the developer trader to its existing custom blue/white avatar through an independent image route, retain the legacy alias and register extensionless native lookup keys. Embed a fallback without replacing user images; support registration on the running server.
- Pass the client Release build, 41 version checks, localization checks and 17 trader checks. Verify both image routes byte-for-byte over native HTTP in production and an isolated server; preserve all 32 offers. Install verified modules with backups and confirm client/admin hot-load readiness. In-game appearance remains user acceptance. [Details](docs/release-personalization-48982-20261204.md)

## 48982 — Developer trader catalogue and unrestricted buying (2026-12-04)

- Restore the missing compatible Minecraft server component required by the enabled ProjectE and AllTheModium client modules. Verify all 32 custom items through the native trader assortment API in an isolated server copy.
- Cover every physical item template in the developer trader's buying rules and clear inherited purchase bans. Generate sale metadata from actual offers, repeat catalogue collection after optional item registration, and preserve assembled item trees and independent barter data across rebuilds.
- Pass 16 focused checks and isolated native assortment, price and ProjectE route checks; install three verified server components with rollback files. Restart the server and client to load the added item templates. In-game display and trading acceptance remain user tests. [Details / 修复与验证](docs/release-developer-trader-48982-20261204.md)

## 48982 — Post-raid result inventory guard and GC diagnostics (2026-12-04)

- Restore missing client equipment from native profile descriptors before result UI controllers are created; publish the focused fix through the existing universal hot module host.
- Wait for native post-raid resource cleanup before extra collection and log collection stages and duration. Verify 19 GC and 12 profile-refresh lifecycle checks and preserve the debug settlement snapshots. Native menu state alone did not confirm visible recovery; a follow-up found an opaque preloader overlay and cleared it once on the loaded hideout. Visual confirmation and the next full raid settlement remain user acceptance tests. [Details / 排查与验证](docs/release-post-raid-black-screen-48982-20261204.md)

## 48982 — SPT 0208cf7 compatibility update (2026-12-04)

- Update the local SPT installation from a4cd1c2 to 0208cf7 and rebuild custom modules for the new Item.Location union contract. Enable preview language support for 48982 references.
- Verify 45 active assemblies, 11,604 API references, 24 debug/build checks and all three PMC/Scav inventories, allowing only equivalent rotation enum serialization. Preserve local configuration and complete rollback files. [Details / 更新与验证](docs/release-spt-0208cf7-48982-20261204.md)

## 48982 — Debug raid inventory, post-raid collection and native Scav builds (2026-12-04)

- Add independent, default-off post-raid memory collection and debug raid switches. Debug raids restore their entry inventory JSON, skip history and automatic raid backups, and show a persistent red warning. Keep only the latest actual settlement inventory for confirmed recovery outside raids.
- Import native saved equipment builds into the existing Scav loadout draft editor; preserve nested equipment state, validate source revisions and retain once/always application modes.
- Validate 14 GC lifecycle checks, 24 inventory/build/server contract checks, 91 history/UI/timer checks and the BTR regression suite. Game appearance and raid acceptance remain user tests. [Details / 使用与验证](docs/release-debug-raids-gc-scav-builds-48982-20261204.md)

## 48982 — Carried quantity rules, item context editing and recurring CPU work (2026-12-04)

- Add an automatic pickup condition for the current quantity of the same item type carried by the player, including items brought into the raid. Recount after inventory changes and split stacks at the first disallowed quantity, while retaining blacklist priority and manual-return protection.
- Add Edit auto pickup rules to native item context menus. Open the selected item type's rules directly, save their template scope, and retain access to all rules. Also open the warehouse target page when requested from an item context menu.
- Reduce repeated held-weapon compatibility refreshes, absent-Fika reflection, hidden picture uploads, HUD sorting/scaling allocations and module discovery outside its settings page. Preserve synchronous feeding/apply preparation and pending module removal.
- Validate the 48982 Release build, quantity/placement/native contracts, item context actions, ammunition compatibility, image/warehouse/BTC behavior, module package lifecycle and localization. Gameplay and overall FPS acceptance remain with the user.

[Details / 使用与验证](docs/release-pickup-count-performance-48982-20261204.md)

## 2.4.2 — Pickup rules, sound directions and responsive item catalog (2026-12-03)

- Replace the left pre-raid durability panel with one transparent line centered above map selection. Summarize fitted protection by its outer garment name, rotate multiple affected items, and retain repair/replacement advice without listing internal parts or durability numbers. [Details / 顶部单行耐久提示](docs/release-compact-gear-reminder-48982-20261203.md).
- Fix picture overlays covering equal-layer HUD panels by drawing pictures behind ordinary panels at the same layer. Synchronize image selection with layer controls and use native screen routing as well as inventory visibility for the Tab pinning gate. [Details / 图片层级与 Tab 遮挡修复](docs/release-picture-layers-fix-48982-20261203.md).
- Add persistent HUD/image layer ordering and opt-in pinning above native Tab. Route automatic pickup through compatible secure-container cases before backpack cases and ordinary cells. Add movable pre-raid equipment condition reminders with repair/replacement advice, configurable thresholds and boosted-durability exclusion. [Details / 层级、自动收纳与入场耐久提醒](docs/release-layout-placement-readiness-48982-20261203.md).
- Accept live BTC status from both standalone and dotnet server hosts. Add independent picture overlays with animated GIF and native HEIF decoding. Read live hideout requirements and actual warehouse stock; add per-character quantity targets, always/toggle/hold overlays and native partial-stack auto pickup that stops at the target. [Details / BTC、图片悬浮窗与仓库目标](docs/release-pictures-goals-48982-20261203.md).
- Isolate pre-warmed PMC profiles and queued requests by native difficulty, validate backend difficulty, and expose explicit editor choices. Add per-character raid retention, cross-page manual deletion with snapshot confirmation, optional automatic cleanup, and actual SQLite/WAL compaction. Defaults retain all history. [Details / PMC 难度与战局清理](docs/release-pmc-history-48982-20261203.md).
- Separate ground-item and container ESP distances. Seed the new container range from the existing saved loot range, then persist each independently; container markers and event cabinet hints follow the container setting. [Details / 物品与容器独立范围](docs/release-loot-container-ranges-48982-20261203.md).
- Extend compartment loot editing with scene highlights, persistent cabinet presets, guaranteed entries and quantity ranges, refill/player-return protection, guarded undo, and previews applied without rerolling. Add random item types with relative weights and independent native rarity probability. [Details / 整柜预设、随机概率与物资预览](docs/release-container-loot-suite-48982-20261203.md).
- Configure and regenerate each drawer/compartment of selected containers independently in the world editor. Keep separate item pools, draw counts, weights and found-in-raid flags; generate one compartment or queue all using their own settings. [Details / 容器分区重刷](docs/release-container-sections-48982-20261203.md).
- Respect items deliberately returned from the player inventory for the rest of the raid, including split/merged stacks and returned bag contents; recheck queued automatic moves. Remove duplicate noclip toggle notifications. Add an independent toggle for actual contained-ammunition details in native ammo-box inspection windows. [Details / 放回忽略、穿墙通知与弹药包详情](docs/release-loot-interactions-48982-20261203.md).
- Split auto pickup into General, Category lists, Property rules and Item lists tabs with independent scroll state and retained rule drafts. Keep controls reachable in short windows. Replace cycling comparison symbols with labeled choice lists. [Details / 自动拾取分页与判断选项](docs/release-autoloot-pages-48982-20261203.md).
- Add native item right-click actions to whitelist, blacklist or remove an item type from the auto pickup lists. Persist the same sidebar settings, preserve blacklist precedence and support items still in loot sources. [Details / 右键名单操作与优先级](docs/release-pickup-context-menu-48982-20261203.md).
- Resume automatic pickup after native searching finishes while the corpse/container screen stays open. Read the local player search controller and wait for immediate-content discovery instead of the stale backing item flag. [Details / 搜索后自动续拾](docs/release-search-autoloot-resume-48982-20261203.md).
- Separate infinite injectors from infinite food/drinks (new switch defaults off). Scope shared native resource overrides to one call and restore their original state on completion or exceptions. [Details / 独立消耗开关](docs/release-consumable-switches-48982-20261203.md).
- Fix automatic corpse/container pickup taking whole backpacks by aggregate value. Leave backpack, rig and nested storage shells in place; filter searched contents individually and keep rescanning newly searched compartments. [Details / 包内逐件筛选](docs/release-corpse-contents-only-48982-20261203.md).
- Replace screen-space bullet lines with depth-tested world-space tubes, a shaded bright core and configurable outer glow. Preserve complete native paths without the old trace/sample caps. [Details / 三维弹道](docs/release-bullet-trails-3d-48982-20261203.md).
- Add dogtag category and native level/faction rules; apply the same policy to the currently opened corpse, respecting searched storage and serial native inventory transactions. [Details / 狗牌与尸体拾取](docs/release-dogtags-corpse-autoloot-48982-20261203.md).
- Scope pickup rule fields and new conditions to their item category; remember each category draft when switching and preserve existing/custom rule data. [Details / 条件分类](docs/release-pickup-rule-fields-48982-20261203.md).
- Add item/category/property whitelists and blacklists to container auto pickup, including caliber, damage, penetration and item resources. Keep blacklist priority, complete lists and unlimited finite thresholds.
- Add configurable footstep and gunshot direction arcs, with deeper colors for nearby sources, under a dedicated visual page.
- Build local/runtime item catalogs and bilingual search off the UI thread; measure wrapped item rows progressively.
- Consolidate character management under Data and theme/layout under Settings; preserve the approved shortcuts.
- Synchronize core, installer and packaging metadata to 2.4.2. Preserve retired AI pilot features and the shared text field fixes.

[中文发行说明](docs/release-2.4.2.zh-CN.md) · [English release notes](docs/release-2.4.2.md)

## 48982 — Retire AI spectating and possession (2026-12-03)

- Remove AI spectating, possession, death possession, dependent extraction mail, native ownership/camera/rendering hooks, UI and diagnostics. Retain AI editing, directors, free camera and third-person features.
- Filter retired actions from saved context menus and archive obsolete settings. Preserve existing extraction snapshots and profile receipts without processing them.
- Keep the shared native text-field fix, stable focus IDs, selection/caret handling, Unicode and Tab navigation.
- Validate Release builds and focused editor/localization/HUD, inventory JSON, hook-router, BTR and flea checks. Record the two unrelated full-suite fixture failures and the lack of a new in-game acceptance run.

[Details / 移除与验证](docs/release-ai-pilot-retired-48982-20261203.md)

## 48982 — Stabilize submenu text editing and pilot visibility (2026-12-03)

- Keep text control IDs stable across Layout, Repaint and input events, independently of read-only overlay control counts. Retain native text editing, cursor selection, Unicode and unlimited field lengths; support Tab and Shift+Tab focus transfer.
- During AI possession, keep native renderer groups, terrain regions and offline character models available to the viewed camera. Restore saved visibility and forced-rendering flags on exit and resume native sampling. This fallback can increase rendering and animation cost while possession is active.
- Validate native runtime editing and renderer restoration contracts alongside the 64 AI lifecycle/native contract checks. Visual and in-raid acceptance remain with the user.

[Details / 故障与验证](docs/release-ai-pilot-render-input-48982-20261203.md)

## 48982 — Fix native crash when preparing AI possession hands (2026-12-03)

- Read AI clothing MongoID values through guarded, boxed dictionary indexer returns. Avoid the generated generic out-value proxy, which allocates a pointer-sized slot for a larger native value and can terminate the game before hands loading begins.
- Keep the current native PlayerBody hands loader, camera ownership and per-actor customization behavior. Add a compiled-call regression that rejects this unsafe lookup; the previous module fails it.
- Verify the 48982 Release build and AI lifecycle/native contract checks. In-game possession and rendering acceptance remain with the user.

[Details / 故障与验证](docs/release-ai-pilot-crash-fix-48982-20261203.md)

## 48982 — Fix AI possession entry and control/UI leftovers (2026-12-02)

- Handle offline AI without a Hands skin when binding the RS camera; retain native optics and restore the original player on exit.
- Block the possessed actor's independent AICore decisions and bot movement, enable native movement axes, and use the player's configured mouse sensitivity with full restoration.
- Remove the editor crosshair during possession and read the controlled AI's health, hydration and energy in the vitals panel.
- Allow actual hits by the possessed AI through native friendly-fire suppression, retaining armor/health processing. Resolve offline AI region colliders and bind/restore the native visibility and character culling cameras.
- Record entry exceptions with their failing step. Add live native entry/inventory diagnostics and validate 61 AI lifecycle/native contract checks; distant rendering acceptance remains in progress.

[Details / 故障与验证](docs/release-ai-pilot-entry-fix-48982-20261202.md)

## 48982 — Native AI player control, first-person view and immediate inventory JSON refresh (2026-12-02)

- Transfer the existing native `PlayerOwner.Player`, movement/command translators, hands handlers, inventory context and battle UI to the selected AI. Use the game's normal controls, Tab equipment/backpack and native interactions; keep the original raid/account identity and its equipment intact.
- Switch the native first-person camera and render target to the controlled AI. Retarget terrain culling regions, scene streaming, trigger searches and AI activity, restoring the saved state when control ends.
- Keep possession independent of editor visibility. Use the configurable exit shortcut (default Ctrl+F8); opening menus pauses controls without ending the session.
- Apply confirmed stash JSON changes immediately through native inventory begin/success events and refresh the affected item/grid views. Preserve failed-save isolation and structural-change rollback.
- Validate native ownership/camera/culling contracts, original death settlement, extraction mail, inventory JSON, editor lifecycle and English UI. In-raid gameplay acceptance remains with the user.

[Details / 使用与验证](docs/release-ai-native-control-48982-20261202.md)

## 48982 — AI spectating, possession and extraction mail (2026-12-02)

- Add spectate and possess actions to the AI editor context menu, with a shoulder camera, configurable movement/combat controls, frozen original body and optional AI-ignore behavior.
- Add opt-in death possession: retain the real original death, choose the living killer or another AI, return to the choice when a controlled AI dies, or resume the original settlement exactly once.
- Extract controlled AI through eligible native exits. Return to a living original body or settle its saved death; deliver the AI inventory through separate, receipt-deduplicated mail without replacing player equipment.
- Persist pending deliveries per account, recover confirmed interrupted snapshots and expose ambiguous snapshots for recovery. Validate native APIs, 32 focused checks, server mail integrity, editor lifecycle and localization; gameplay acceptance remains with the user.

[Details / 使用与验证](docs/release-ai-pilot-48982-20261202.md)

## 48982 — Remove hard-coded feature ceilings (2026-12-02)

- Preserve the full custom pickup list, container loot choices and item search results. Use scrolling and draw only visible rows; remove the 100-item/100-draw container restrictions on both client and server.
- Remove queue and batch ceilings for container placement, AI spawning/equipment operations, toy tools and world items. Split world item quantities into native stacks and load/place them serially, including detailed command options.
- Remove arbitrary command numeric, text, nested item, scene/route and editable sticker ceilings while retaining storage types, valid enums, finite numbers, cycle detection and actual inventory capacity.
- Remove JSON search/inline, backup list/label/retention, history export/statistics and memory editor result/preset/history ceilings. Preserve user-configured quantities and complete paged navigation.
- Verify the current 48982 client, server module, large-list persistence, installed old-base Harmony compatibility, auto pickup/container/chat/memory/sticker regressions and localization. Record the user's no-artificial-ceilings requirement in local maintenance instructions.

[Details / 更新与验证](docs/release-remove-feature-limits-48982-20261202.md)

## 48982 — Opened-container auto pickup (2026-12-02)

- Add a dedicated Raid / Container auto pickup page with a ruble threshold and a persistent, searchable custom item list. Pick items that meet the threshold or appear in the list; support custom-list-only mode.
- Wait for the currently open map container's native search to complete, then reuse the serial native pickup queue. Cancel remaining work when the inventory closes, the source changes, the player dies or the raid ends.
- Keep native placement restrictions, skip items without room, verify inventory gains and wait for submitted transactions before hot reload. Keep manual range pickup independent.
- Validate the 48982 Release build, 52 targeted checks, existing container regressions and localization. Gameplay acceptance remains with the user.

[Details / 使用与验证](docs/release-container-autoloot-48982-20261202.md)

## 48982 — Simplify custom container loot editing (2026-12-02)

- Separate item search and selected loot into independently scrolling panels; use tabs when the dialog is narrow.
- Add draw-count steppers, 6/12/24 presets and an explicit empty-container option. Keep the apply action and validation summary visible.
- Hide probability editing until requested; show labeled weights, per-draw chances and an equal-chance reset. Preserve incomplete input and block applying invalid settings.
- Distinguish clearing the search, removing selected candidates and replacing actual container contents. Retain selected items when choosing an empty container.
- Cache bounded search results and selected names. Update both container-editor entry points and English labels.

[Details / 更新与验证](docs/release-container-loot-ui-48982-20261202.md)

## Toggle names and dense-AI display costs (2026-12-01)

- Name 17 legacy toggles explicitly and give generic notification names a feature heading.
- Bound tint distance and visibility sampling, preserve exact crosshair collisions with same-frame view caching, and prepare scope buffers before aiming.
- Publish complete background name snapshots so AI HUD/editor reads never parse template files or wait on the loader.
- Re-enable this installation's existing AI visual-sensing module at the user's renewed request; retain nearby/combat protections and original tuning.
- Both client versions compile; targeted regressions pass. The full historical probe retains a baseline corpse-revival assertion failure. Gameplay performance remains unverified.

[Details / 验证与部署](docs/release-toggle-ai-performance-48982-20261201.md)

## 48982 — Raid hitch follow-up and Labs event crate coordinates (2026-12-01)

- Replace periodic full-scene container and extraction-switch scans with loaded scene indices, and add sub-stage timings for World and StashUpdate.
- Repair 5,494 out-of-bounds item coordinates across 131 Labs event crates without altering item IDs, quantities, rotations or parent links.
- See [Details / 复查记录](docs/release-raid-hitch-followup-48982-20261201.md).

## 48982 — Reminder controls, native text selection and quest stash repair (2026-12-01)

- Expose the pre-exfiltration reminder in Navigation / Extraction controls, and clear its cached summary as soon as the switch changes.
- Synchronize focused IMGUI editor text, style and layout before editing, then clamp both selection endpoints. Cover named and unnamed fields and multiline editors through the same Unity 6 adapter.
- Prepare 219 managed combat/feedback methods on separate frames outside raids. Add bounded local-hit timings alongside frame diagnostics; native hit processing and Assistant feedback have separate timing fields.
- Repair the active profile's quest stash through the authenticated profile editor with automatic and local backups: relocate 29 conflicting items, preserving all 86 quest items and all 1873 inventory items. A fresh server read reports no remaining overlap.
- Validate the 48982 Release build, eight private native text editor checks, menu routing and 49 extraction regressions. Cold first-hit hitch and visible gameplay acceptance remain unverified.

[Details / 修复记录](docs/release-input-reminder-quest-grid-48982-20261201.md)

## 48982 — Restore forced exits without replacing native eligibility arrays (2026-12-01)

- Remove all Assistant writes to `EligibleEntryPoints`; grant only the current local player's recorded same-faction permission through an `InfiltrationMatch` prefix.
- Wait for `GameStatus.Started` before scanning or activating exits, after native extraction handlers are registered for the whole map. Preserve native activation and Scav ID assignment.
- Keep owned O-list rows synchronized through native availability/countdown calculation and detach status callbacks on removal. Support a native list that initially has no ordinary exits.
- Restore this installation's previously enabled Force unassigned exits setting with the repaired module; preserve the crash evidence and deployment backups.
- Validate the 48982 Release build and compiled safety regressions. Actual map entry, extraction and stability still require the user's gameplay acceptance.

[Details / 修复说明](docs/release-exfil-permission-fix-48982-20261201.md)

## 48982 — Guard exfiltration arrays during raid startup (2026-12-01)

- Investigate the 15:48:38 Interchange startup access violation: the native stack enters `ExfiltrationController.EligiblePoints(string)` and crashes while checking the class of the array passed to a LINQ predicate.
- Retain managed wrappers for both the original and replacement eligibility arrays throughout a force-exit override, and defer exfiltration scanning/mutation until the game timer has started.
- Temporarily disable the installed Force unassigned exits setting while preserving the previous configuration and crash evidence. Keep red ammo notices in the revised core; do not hot reload the crashed process.
- Release compilation and static native-stack analysis are separate from the user's next-raid acceptance; the minidump lacks the full object heap needed to prove the original invalidation source.

[Details / 排查与修复说明](docs/release-exfil-startup-guard-48982-20261201.md)

## 48982 — Effective ammo readouts, instant magazines and permanent-mail controls (2026-12-01)

- Disable the installed `ai-performance` module and its sensing scheduler setting.
- Show effective global and victim-specific ammo overrides in magazine, ballistic and incoming-damage readouts, with `!` markers and fractional damage, penetration and ricochet values.
- Render modified-ammo statistic rows and explanatory `!` notices in red, including the fading incoming-damage readout.
- Add independent, enabled-by-default instant magazine loading and unloading switches for the local living player, clearing both per-round timing and the initial cooldown while retaining native inventory operations.
- Add a Permanent action to insurance and both quest reward mail lifetime controls, using the installed server's negative-lifetime support.
- Validate the compatible 48982 Release build, ammo/timing/control regressions and native server permanent-mail conversion; gameplay acceptance remains with the user.

[Details / 更新说明](docs/release-ammo-speed-mail-48982-20261201.md)

## 48982 — Prepare optic overlays before first ADS (2026-12-01)

- Preload the most frequently selected saved sticker image from disk in the background; prepare its texture, alpha mask, draw resources and optional contrast targets on separate idle frames, outside ADS and editing.
- Replace per-pixel IL2CPP array access with contiguous RGBA processing that preserves every alpha level. Reuse contrast targets for up to 30 idle seconds, with cleanup on disable, failure and unload.
- Attempt only five overlay shader variants rather than warming the entire game. Keep the single-image cache and saved optic profiles.
- Validate the Release build, sticker regressions and live preload state in the running 48982 client. Cold ADS frame-time and visual acceptance remain outstanding.

[Details / 更新说明](docs/release-optic-preload-48982-20261201.md)

## 48982 — Distant AI visual sensing budget (2026-12-01)

- Add the independent `ai-performance` hot module: retain native visual sensing for nearby, nearest-budget, engaged, newly spawned, sniper and human-group AI, and stagger distant idle sensors at 0.2/0.5-second intervals.
- Preserve accumulated sensor delta without skipping the bot movement or firing loop. Support disabling through JSON, native fallback after a sensor error, and cleanup on reload.
- Compile against the installed 48982 interop and validate 23 policy/scheduler checks. Synthetic scan counts are not an FPS measurement; in-game acceptance remains outstanding.

[Details / 更新说明](docs/release-ai-sensing-performance-48982-20261201.md)

## 2.4.1 (2026-11-30)

- Target the EFT 1.3.5.1.48982 / SPT 5.0.0 BE release; no backward compatibility. Not broadly tested; features may fail or produce unexpected results.
- Add per-ammunition victim-specific settings and SQLite presets, and scale menus, HUDs and editor hit regions for high-resolution displays.
- Fix RenderStack optic zoom, DLSS/FSR output projection, editor picking, corpse cleanup and hover highlighting; remove unsafe native extraction queries.
- Restore native same-faction extraction activation and O-list entries, correct transit labels, and refresh PvE flea prices with current item coverage.
- Avoid unchanged raid-stash serialization and repeated quest-trigger scene scans.
- Show readable build dates and times in UTC+08:00.

[English release notes](docs/release-2.4.1.md) · [中文发行说明](docs/release-2.4.1.zh-CN.md)

## 2.4 — Remove periodic stash and quest-index stalls (2026-11-30)

- Skip idle full-stash serialization by tracking inventory changes; preserve autosave after edits and mandatory saves on close, raid end and reload.
- Keep in-flight save acknowledgements from clearing newer edits, and detach inventory listeners on reset.
- Cache the static quest-trigger index per raid and use an unsorted lookup; retain explicit refresh and normal objective updates.
- Validate both builds and 17 save/lifecycle checks each. A controlled 20-second open-stash sample reduced stash update peak from 313 ms to 0.022 ms and quest update peak from 186 ms to 0.80 ms.

[Details / 更新说明](docs/release-raid-periodic-hitch-20261130.md)

## 2.4 — Correct transit labels and cover missing live PvE item prices (2026-11-30)

- Resolve transit destinations from their map metadata and hide retired Chance=0/NotPresent extract markers, including the old Streets Scav checkpoint.
- Read recent PvE low prices directly, covering new templates such as RB-PKPTS that the old processed feed omitted; preserve manual overrides and independent PvP pricing.
- Refresh PvE snapshots every five minutes with same-mode failover, verified cache provenance, and AI offer regeneration when prices change. Label local estimates explicitly.
- Validate both client versions and server pricing integrations; confirm PKPTS at 750,000 in the live server and ESP snapshot, with regenerated native market offers.

[Details / 更新说明](docs/release-transit-live-pve-20261130.md)

## 2.4 — Activate forced exits and synchronize the native O list (2026-11-30)

- Start loaded, untimed same-faction ordinary exits through native initialization, rather than granting permissions while their trigger remains disabled.
- Synchronize missing native O-list rows with safe assignment reads; retain native timers and remove only Assistant-owned rows on restore.
- Reject map-disabled Chance=0 exits, preserve special activation flows, and keep cross-faction control removed.
- Validate both client builds, 25 extraction safety checks and 11 editor lifecycle checks per build; confirm courtyard activation in the existing Streets raid and user feedback.

[Details / 更新说明](docs/release-exfil-native-activation-20261130.md)

## 2.4 — Map screen overlays and editor picking to final display output (2026-11-30)

- Fix DLSS / FSR overlay offsets caused by applying the internal camera render viewport a second time. Project, clip and pick against the final display output for every quality ratio; preserve temporal projection and GUI scaling.
- Route editor crosshair and mouse picking through the same output mapping, retaining the EFT 48982 Unity 6 ray adapter.
- Audit the 19 screen-projection consumers and optic texture / Canvas paths. Validate both client builds, projection and HUD regressions, and live DLSS Quality projection, output edges, UI scaling and pointer rays.
- Remove native exit-array queries from Assistant snapshots after a confirmed access violation in EligiblePoints(Profile).
- Fully remove corpse interaction shells after native world/inventory cleanup; share the lifecycle across deletion, revival and rollback paths. Render hover highlights with original renderers and restore material slots.

[Projection details / 投影说明](docs/release-output-coordinate-fix-20261130.md) · [Editor and crash details / 编辑器与崩溃修复](docs/release-editor-lifecycle-crash-20261130.md)

## 2.4 — Scale floating HUD windows and scene labels on high-resolution displays (2026-11-30)

- Apply the existing automatic/manual UI scale to floating status, performance, event and combat windows, ESP text, optic range/editor UI, native-screen annotations and editor context menus.
- Keep camera snapshots in physical pixels and convert projected anchors once at the GUI boundary. Preserve physical hit blockers, world-selection rays and floating-window capture bounds; share logical coordinates with the layout editor.
- Validate both client builds, 79 HUD checks per build, the existing 28/31 projection checks, 83 ammunition/storage/scaling checks and four native GUI/input/projection checks at 2560×1600. Document the current independent night-vision switches.

[Details / 更新说明](docs/release-floating-ui-scale-20261130.md)

## 2.4 — RenderStack ESP projection for temporal upscalers (2026-11-30)

- On EFT 48982, sample the current RenderStack camera constant buffer and its non-jittered view-projection matrix for screen overlays. Undo the GPU render-texture Y convention and map directly into physical output pixels, independent of DLSS / FSR input size and menu scaling.
- Reject previous-frame / previous-resolution captures. Keep the Unity camera path for EFT 48558 and detach both camera callbacks when reloading the module.
- Add projection geometry, frame/resolution freshness and compiled integration checks. Gameplay alignment with DLSS / FSR remains subject to the user's visual acceptance.

[Details / 更新说明](docs/release-dlss-projection-20261130.md)

## 2.4 — Clarify ammunition victim scopes (2026-11-30)

- Rename ammunition scopes to “When hitting a player” and “When hitting AI”, and state that the scope follows the victim regardless of the shooter.
- Add English captions and document the corrected local scope selection and native medium graphics operation. Keep user-specific configurations outside the release.
- Build both client targets; update live captions as data and defer the persistent core installation until the game exits.

[Details / 更新说明](docs/release-ammo-scope-labels-20261130.md)

## 2.4 — Victim-specific ammunition, SQLite profiles and raid-entry crash mitigation (2026-11-30)

- Change per-bullet player / AI scopes to select the character being hit, retaining global settings with their own independent switch. Preserve native travel, penetration and fragmentation attenuation when changing targets.
- Reuse the Windows SQLite component for multiple named configurations, working-copy recovery, atomic snapshot saves, switch persistence and legacy JSON migration. Keep full signed Int32 / Int64 input without artificial numeric bounds.
- Remove native EligiblePoints result-array hooks implicated in matching raid-entry access-violation stacks before and during this session. Preserve force-exit permissions through native entry lists and managed HUD merging. Install with the game closed; countdown-to-raid stability still requires an in-game retest.
- Validate both client builds, 83 ammo / storage / scaling checks, five live ammo / UI / SQLite checks, and nine compiled exfil safety / permission checks per client build. Preserve the crash evidence and disable the temporary review module.

[Details / 更新说明](docs/release-ammo-target-profiles-20261130.md)

## 2.4 — Per-bullet ammunition editor and high-resolution UI scaling (2026-11-29)

- Add Data → Bullets with caliber and penetration-grade filters; edit each individual round's damage, penetration and ricochet separately for all shooters, human players and AI.
- Apply overrides to native shot instances without changing shared templates. Preserve original numeric input, support full signed Int32 / Int64 values without artificial bounds, and convert only at the native float boundary.
- Automatically scale menus, pages, dropdowns and common dialogs for 2K / 4K displays; add manual scaling controls and preserve physical scene projection coordinates.
- Validate both client builds, 59 offline checks and four live client checks, including Int64 shot fields and scaled popup hit testing; hot-update the active 48982 client.

[Details / 更新说明](docs/release-ammo-editor-ui-scale-20261129.md)

## 2.4 — Restore extended optic zoom on EFT 48982 (2026-11-29)

- Use the active RenderStack optic updater instead of its null legacy interface, while preserving the 48558 path.
- Apply fixed-optic zoom through the native 48982 pipeline and wait for adjustable optics to finish initialization.
- Verify both client builds, native API contracts, and 41 legacy / 45 RenderStack optic regression checks; hot-reload the running 48982 client.

[Details / 更新说明](docs/release-optic-zoom-48982-20261129.md)

## 2.4 — Silence startup feature toggles and default kill effects off (2026-11-28)

- Subscribe to toggle notifications after startup config restoration, prevent duplicate listeners, and detach before module teardown.
- Default firearm kill effects and the center kill marker to off.
- Add real BepInEx configuration and compiled startup/default regression checks.

[Details / 更新说明](docs/release-startup-feature-toasts-20261128.md)


## 2.4 — Fix raid stash weapon stuck hands & add scope sticker custom color settings (2026-11-27)

- Add `RaidItemPoolGuard` to verify and load missing `ObjectsFactory` Raid asset bundles and object pools (`AllResources`, `Prefab`, `UsePrefab`) across the full item/attachment/magazine/ammo tree before `Player.Proceed` (`Weapon`, `ThrowWeap`, `KnifeComponent`, `Meds`, `FoodDrink`, `RecorderItem`, usable/quick items) removes the current hands controller.
- Pre-warm missing item pools on inventory hover/drag/context-menu, `RaidStash` close, and in-raid item/preset additions, refresh `PlayerBody.SlotView` models that missed initial creation, and recover orphaned local hands (`HandsController == null`, `ProcessStatus == Scheduled`) while releasing `_nextProcessLocked`.
- Add static custom color mode (`固定颜色` / Solid color), 8 quick preset swatches, live R/G/B sliders, RGB/HEX inputs, and mask/multiply tinting in both the in-scope sticker editor (`Ctrl+F10`) and the `镜头与画面 → 瞄准镜贴纸` settings page, plus one-click color sync across all saved scope profiles.

[Raid stash hands fix & scope sticker color / 修复战局仓库枪械卡手与瞄准镜贴纸颜色设置](docs/release-raid-stash-weapon-pool-guard-20261127.md)

## 2.4 — Fix online sale freezing before submission (2026-11-27)

- Stop the multi-item offer ancestry check at the native inventory owner. EFT roots have an address whose container returns the root itself; traversing until null previously locked the main thread even for a single item.
- Reject unexpected cycles and excessive nesting before submission, while retaining duplicate and parent/child selection validation.
- Add 11 ancestry regression checks, including native-style self-referencing roots and bounded failure cases.

[Details / 更新说明](docs/release-online-sale-freeze-20261127.md)

## 2.4 — Use synced flea prices for ESP valuation (2026-11-27)

- ESP now follows the existing flea price source and manual overrides, reading the shared PVE/PVP cache in the background every five seconds. Offline use retains cached prices, with per-item local fallback.
- Invalidate container estimates and raid loot scans when prices change, keeping totals, sorting, value filters and high-value highlighting current. Preserve the existing live Bitcoin price.
- Add 19 regression checks for refresh, mode changes, overrides, malformed/missing feeds, offline restart and fallback.

[Details / 更新说明](docs/release-esp-online-prices-20261127.md)

## 2.4 — Keep paused selection time visible after switching maps (2026-11-27)

- Include the selected map in the pre-raid clock display cache, so reused native labels are refreshed with the paused time after switching maps.

[Details / 更新说明](docs/release-selection-clock-map-switch-20261127.md)

## 2.4 — Preserve initialization dependencies during fast reload (2026-11-27)

- Execute lifecycle actions before enumerating dependent steps within a batch. This fixes the startup null reference caused by enumerating `plugin.LoadSteps()` before the action that constructs the plugin.
- Construct the persistent hook patcher with the plugin so the early player visual guard can install before regular feature initialization.
- Add regression coverage for dependent initialization, batch boundaries, iterator disposal and failure ordering; retain host rollback and persistent hook router checks.

[Details / 更新说明](docs/release-fast-reload-init-order-20261127.md)

## 2.4 — Sub-second client hot-reload & persistent Harmony hook router (2026-11-27)

- Replace per-generation IL2CPP `Harmony.Unpatch` / `Harmony.Patch` (`DobbyDetour`) cycles with a process-wide `PersistentHarmonyRouter` (`Local.Spt5.HookBridge`) that keeps native detours alive once and swaps managed delegates in `< 1 ms` across `PayloadContext` reloads (including atomic zero-gap swap for `PlayerVisualGuard`).
- Upgrade `Local.Spt5.ESP.dll` host (`1.7.0`) and `RuntimeModule` with `FileSystemWatcher` instant detection, time-budgeted multi-step frame execution (`25 ms/frame`), silent fast-swap mode (suppressing modal black-screen delay unless reload exceeds `150 ms` or hits safety pause), and immediate unpausing ahead of asynchronous `last-good.module` / `previous-good.module` backups.
- Add cross-generation `AppDomain` read-only caches for `items.json` (~35 MB), `esp5-names.json`, `esp5-prices.json`, `item-name-fallbacks.json` and `en*.json` catalogs, skip redundant `ConfigurationManager.BuildSettingList()` reflection rebuilds when the settings window is closed, and add `scripts/Deploy-HotReload.ps1` for atomic publishing.

[Sub-second client hot-reload / 毫秒级客户端热更新与持久化 Hook 路由](docs/release-fast-hotreload-20261127.md)

## 2.4 — Clear item actions before showing the empty-cell menu (2026-11-27)

- Release injected Edit, FIR and online-offer buttons from the shared native menu before opening empty-cell creation actions. Right-clicking an item and then an empty cell no longer carries the previous item's actions into the creation menu.

[Details / 更新说明](docs/release-grid-context-cleanup-20261127.md)

## 2.4 — Show empty-cell native context actions (2026-11-27)

- Use `BaseEmptyContextInteractions` for grid creation actions. The previous `EmptyContextInteractions` returns `HasInteractions=false` unconditionally, so EFT refused to show the menu even with dynamic actions attached. Report a failed menu show instead of silently doing nothing.

## 2.4 — Native inventory context menu, live item synchronization and multi-item online offers (2026-11-27)

- Complete native inventory add events and search-state updates so empty-cell additions can appear and become interactive during a raid; report failures and roll back failed placement batches before publishing events.
- Use EFT's native context menu for empty-cell catalog, JSON and clipboard additions. Add independent persistent controls for right-click creation, editing and FIR changes under Items → Inventory context menu.
- Label the existing grenade trajectory toggle explicitly as Show grenade trajectory while preserving saved settings.
- Allow native online-trading selection of multiple matching items/stacks, combine root quantities without counting attachments, and remove every selected item after a successful listing.

[Details and validation / 更新说明与验证](docs/release-inventory-context-online-multi-20261127.md)

## 2.4 — Unrestricted JSON editors, empty-cell item creation, BTR hostility reset, dynamic scope stickers & raid fixes (2026-11-27)

- Remove artificial limits, field locks, size caps and template/range blocks across the Item/Tree JSON Editor, Profile JSON Editor, Server JSON Editor and numeric/spawner/flea/backup/raid/hideout tools.
- Support right-clicking any empty inventory grid cell `(x, y)` to add items or weapon presets directly via catalog search or JSON (single object, flat tree, `{ "Items": [...] }` build or Base64) with live grid refresh and profile persistence.
- Add one-click BTR hostility clearing and a persistent Keep BTR Friendly toggle in `18. BTR`.
- Add dynamic color modes (Rainbow, Two-color gradient, Breathing pulse) and adjustable animation speed (`0.01`–`50x` slider + exact input) to `73. 倍镜贴纸`.
- Fix Infinite Injectors for both single-use and multi-use stimulators by zeroing `MedEffect` resource usage and blocking `MedEffectHelper.RemoveItem` consumption removal.
- Fix Grenade Trajectory preview lag, hand-bone skew and stamina random jitter by updating every `LateUpdate` along camera aim with native throw force and 3D `LineRenderer` rendering.

[Unrestricted JSON, grid add, BTR, scope sticker & raid fixes / 移除限制、空格添加物品、BTR 清仇恨、贴纸动态变色与战局修复](docs/release-unrestricted-json-btr-sticker-fixes-20261127.md)

## 2.4 — Updated GitHub release package (2026-11-27)

- Include the current changelog, flea pause fixes and linked release notes in both the offline installer and manual ZIP. Update the English and Chinese 2.4 notes for current offer state, unlimited-stock pause/resume and immediate list refresh.

## 2.4 — Refresh native offers immediately after editing (2026-11-27)

- Force the open native flea list to reload immediately after an offer is saved. Pausing or resuming replaces the native offer ID; the visible list now loads that replacement and applies the already updated state without waiting for the periodic metadata poll or a manual refresh.

[Immediate offer refresh / 报价状态立即刷新](docs/release-flea-immediate-refresh-20261127.md)

## 2.4 — Preserve paused offers with unlimited stock (2026-11-27)

- Preserve `RagfairOffer.ExtensionData` when projecting unlimited stock, paused expiry or Rouble-only requirements. SPT's record copy constructor drops that base dictionary; losing its pause marker made the editor report permanent lifetime and kept a permanent expiry when resuming temporary quotes.
- Remove the offer editor's bottom explanation paragraph and shorten its save confirmation.
- Reproduce the failure with unlimited stock, verify metadata survives each projection, and cover saved and temporary pause/resume flows. Repeat both flows through the running server: 1020 frozen seconds resume as 1019 remaining seconds with `paused=false` and `permanent=false`.

[Unlimited-stock pause fix / 无限库存报价暂停修复](docs/release-flea-pause-metadata-20261127.md)

## 2.4 — Read current flea offer state when editing (2026-11-27)

- Read the selected offer from the server whenever either editor entry opens, resolve saved and native IDs, and fill all fields from the current result. Show paused state explicitly and reject failed or missing reads before saving.
- Refresh native offer metadata while the market is visible, including when a previous metadata cache already exists. Read active saved offers from the live pool so pause markers, stock and other editable values reflect the current offer.
- Verify temporary/native offer lookup, stale-ID rejection, pause/resume state, current stock, inactive records and SQLite restoration across two processes.

[Offer editor state fix / 修改窗口报价状态修复](docs/release-flea-editor-state-20261127.md)

## 2.4 — Paused flea countdown display (2026-11-27)

- Project paused offer expiry as `now + pausedRemainingSeconds` in native ragfair responses and quote descriptions so paused quotes never expose `PermanentEndTime` (`9999-12-31`) as permanent lifetime while remaining protected from server expiration.
- Compute native offer expiry directly from `offer.EndTime - DateTimeExtensions.UtcNow` (fixing local timezone offset distortion in `UTC+8`), refresh visible `OfferView` rows immediately when quote metadata arrives, lock paused native countdown labels every frame, and prevent negative permanent minutes from silently overriding paused quotes.

[Paused countdown fix / 暂停报价剩余时间](docs/release-flea-paused-time-20261127.md)

## 2.4 — Main package and menu polish (2026-11-26)

- Keep uninstall/reimport support without deleting saved module data. Discover settings from module metadata, including legacy installed manifests, without compiling optional module identities into the core.
- Move the raid Map mode button to the end, add the supplied server page background and update installer preservation checks.
- Publish 2.4 from the current next source. Publish reviewed main-package documentation and a fresh source snapshot.

## 2.4 — Dedicated night vision page (2026-11-26)

- Add Visuals → Night vision for all full-screen and optic night vision controls, including hotkey, profiles, light suppression and custom rendering parameters. Remove duplicated night vision entries from Character display and the scope settings page.
- Rename Optics to Scope stickers, retaining sticker, zoom and rangefinder controls. Route search results and legacy scope page navigation to the appropriate page while preserving existing configuration keys and values.

[Night vision page / 夜视独立页面](docs/release-night-vision-page-20261126.md)

## 2.4 — Custom flea offer layout (2026-11-26)

- Place Add Offer, Show Edit and Show Withdraw in equal-sized toolbar cells. Use the same control height, spacing and alignment for search and status filters.
- Align each offer’s item, seller, price, stock, rating and status; use equal action buttons in a side column on wide panels and a bottom row on compact panels. Return to the top when changing the search.

[Custom flea offer layout / 自定义报价排版](docs/release-flea-layout-20261126.md)

## 2.4 — Fun module uninstall (2026-11-26)

- Add Delete / Confirm delete next to each installed fun module. Wait for the universal host to finish its existing busy-operation and shutdown lifecycle before removing installed releases.
- Keep module configuration and persistent state for later reimport. Persist pending removals across main-module hot reloads, reject stale host confirmations and protect paths outside the selected module.

[Fun module uninstall / 趣味模块卸载](docs/release-fun-uninstall-20261126.md)

## 2.4 — New repository baseline (2026-11-26)

- Start this repository from the current SPT Assistant source with one independent root commit. Prior Git commits, branches, tags and the old history directory are not imported. The previous repository is archived.
- Include native flea editing and withdrawal behind independent default-off switches, compact custom-offer management, SQLite persistence, complete item-tree restoration and pausable remaining time.
- Remove redundant source archives and legacy installers/packaging scripts; build current modules using the current source tree and CI.

[Withdrawal, cleanup and new repository / 下架、清理与新仓库](docs/release-flea-withdraw-new-repository-20261126.md)
[Flea editing and module separation / 报价编辑与功能拆分](docs/release-flea-edit-20261126.md)
