# QoL-Craft for The Planet Crafter

**Attempt #2 · try2-codex** is a Vanilla+ BepInEx 5 plugin for co-op base storage. The grounding repository is `../qol-craft` at `0ef7ef00e8db212bd35176218c8355bb45f4f51d`. This build targets the locally inspected Steam build **27285103**, game **2.208**, Unity **6000.3.27f2**.

Press **G** in the world, backpack, or container screen. QoL-Craft deposits extras in nearby player storage already holding the same item. It then fills personal water, food, and oxygen targets, each initially one. Purify starts at zero. Locked items count toward their category. Within a category, the highest restore values get priority, with finished producer outputs preferred over lockers at equal quality. A summary reports transfers, full storage, and unfilled targets.

- **Alt + left-click** a backpack item to toggle its gold lock badge. The lock follows that item instance in the backpack. The host writes pending locks to a per-save sidecar at the vanilla save hook. The sidecar lives under `BepInEx/config/QoL-Craft/locks/`.
- Name a locker **[private]** or include **private** as a whole word to exclude it in both directions. The scan also skips inventories watched by another peer. Growers, shredders, and recipe-input machines are excluded.
- Open **Options → QoL-Craft** for stock targets, producer pulling, restock, line of sight, reach, debug timing, and the live build/session status. Default reach is 20 metres, adjustable to 100. Set `QuickDepositKey` in the BepInEx plugin config to rebind G.
- In co-op the guest chooses personal targets. The host caps reach and can disable restock or producer access, or require line of sight. Guests need a matching host build for mod actions. All inventory changes execute on the host.

## Build and coordinator handoff

Run `make verify-and-fix` while editing and `make verify` for Release verification and packaging. Use .NET SDK 10 and a local game install with BepInEx 5. The default reference path is the standard Linux Steam library. Override it with `GameDir="/path/to/The Planet Crafter" make verify` for another library. The NUnit suite (`make test`) runs independently of that installation.

The coordinator can extract the candidate zip matching the intended DisplayVersion into `BepInEx/plugins/`. The zip contains `QoL-Craft/QolCraft.dll` and `QoL-Craft/version.txt` with the run label and stamped DisplayVersion. The startup log, Options status and zip filename share a commit-count and short-SHA DisplayVersion. See [Testing](docs/Testing.md) for evidence and the pending live matrix.
