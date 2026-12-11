# Verification ledger · try2-codex

2026-12-11. Inspected the local Steam manifest (app 1284190, build 27285103) and player metadata (2.208, Unity 6000.3.27f2). Built for Mono netstandard2.1 against the local game and BepInEx 5 assemblies.

| Evidence | What was checked |
| --- | --- |
| Static inspection | Host backpack assignment, native add/remove and modification notifications, watcher refcounts and dirty snapshots, NGO named-message lookup, producer components, UI event order, delayed save and platform writer |
| Linked NUnit | The baseline suite had 35 passing cases covering storage matching and saturation, locked reserves, quality and producer ordering, rejected mutations, shortfalls, save/rollback/clone isolation, packet round trips and malformed input, guest preferences, ordered replay and two requests for one simulated slot. Round 2 adds coverage for short HUD text, localized partial fits, long summaries and empty outcomes. |
| Release gate | `make verify` checks formatting, compiles with warnings as errors, executes NUnit, compares the archived DLL byte-for-byte with the Release build and verifies the exact contents of the two-entry POSIX zip, including the run label and DisplayVersion in `QoL-Craft/version.txt`. The zip name identifies the stamped build used for live scoring. |

## QolTest-1 coordinator observations

The coordinator tested `0.2.0+b1.0291ab7` on game 2.208, Steam build 27285103. On first boot, Options → QoL-Craft showed the correct STATUS stamp, working toggles and live sliders with water/food/oxygen/purify targets of 1/1/1/0. The coordinator reported zero Harmony errors. Deposit, restock, output-only Water Collector pulls, Beans priority, private exclusion, in-memory Alt+Click lock staging and shortfall feedback without Purify spam passed the exercised cases.

Two feedback issues appeared during that session. A zero-transfer summary overflowed the HUD frame, and a partial fit displayed `Vegetable3Growable`. Round 2 omits zero-count clauses and resolves full-storage item names with the game's display-name lookup. The reported oxygen case now produces `Low: Oxygen ×1 · No match: 2`. Long outcomes keep the full detail in the log. Visual fit and item labels on the new build await a coordinator rerun.

## Coordinator matrix

Use [the pinned live-testing guide](../../qol-craft/playbook/live-testing-guide.md) with the same backed-up, distinctly named test clone for each candidate. Confirm BepInEx's Unity 6 prerequisite `HideManagerGameObject = true` and the Proton Doorstop launch setting before the interactive launch. Extract one candidate at a time. Record the exact DisplayVersion, OS, loader and logs from each participating machine.

| Stage | Status | Evidence to collect |
| --- | --- | --- |
| A · Interactive boot and Options | **Baseline observations above** | Check scrolling, settings persistence and host/guest parity. |
| B · Solo behavior | **Baseline observations above; round-2 HUD pending** | G in world/backpack/container and blocked modals, 7/10 partial fit, private labels, around-corner reach, warm stopwatch samples, mixed food tiers, output-only water collection, full-pack ordering, shortfalls, lock badge after frame one, save/reload and unsaved rollback |
| C · Vanilla save safety | **Pending coordinator testing** | Disable the loader and load the same clone. Compare object counts across each backpack and container and review the load log. |
| D · Live co-op | **Pending coordinator testing** | Matching and mixed mod/vanilla pairs, sender-specific locks and targets, busy locker, close/immediate reopen, native refresh, disconnect after commit and reconnect. Race two guests for the final slot and final unit and compare all three peers. |

The linked contention case exercises sequential server decisions against a shared inventory model. Live NGO ordering, round-2 HUD layout, solo timing and vanilla save compatibility await coordinator observations.

## Grounding friction

The field notes describe game 2.206 and the desired save-hook behavior, but do not identify the completed write. In 2.208, `SavedDataHandler.SaveWorldData` can return early or start a waiting coroutine. The plugin hooks the return from `JSONExport.SaveToJson`, using its actual filename for forced save destinations. Another version-sensitive detail is the death canister's runtime `InventoryDestroyWhenEmpty` component, which a prefab-only classifier can miss.
