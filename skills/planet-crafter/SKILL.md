---
name: planet-crafter-storage
description: Reinspect and maintain this attempt's inventory, lock and NGO adapters when the game updates.
---

Read the build and live matrix in `docs/Testing.md`. Inspect the Steam manifest and managed assemblies read-only, with decompiler output under a private directory in /tmp.

- Trace `PlayersManager.GetOwnedPlayerController` and the server branch of player setup to the authoritative backpack. Requests carry preferences and an operation sequence. Derive the player, position and inventory from the NGO sender.
- Check `InventoriesHandler.TransferItemServerRpc` for mutation order. Check `DirtyInventory`, watcher refcounts, and `DirtyInventoryClientRpc` for snapshot recipients and display refresh. Keep operations on the game thread. Reinspect the native close/watch path before changing busy rules.
- Check `InventoryAssociated.SetInventory` to distinguish output generators from seed, converter and destructor input. Cache group classification. Exclude scene loot and death canisters. Quality comes from the live item group's usable type and restore value.
- `InventoryDisplayer.OnImageClicked` runs the normal slot action. Consume Alt-left-click there only for the local backpack. `InventoryBlock.SetDisplay` invokes Start and Unity may run Start again after activation. Keep the gold badge independent of the vanilla lock indicator.
- `SavedDataHandler.SaveWorldData` may defer or decline a request. Inspect its coroutine through `JSONExport.SaveToJson` to the platform write and use the actual destination filename. Reload the book on world initialization, including reloading the same save after quitting.
- `OptionsPanel` indexes buttons and contents together. Preserve their ordering. Filter dropdown template toggles, remove vanilla setting binders and update numeric value labels when cloning controls.
