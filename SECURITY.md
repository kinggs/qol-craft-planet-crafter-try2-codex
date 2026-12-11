# Security policy

## Private reports

Once private reporting is enabled, use the [GitHub private vulnerability report form](https://github.com/kinggs/qol-craft-planet-crafter-try2-codex/security/advisories/new) as the sole reporting channel. Keep vulnerability details out of public issues. Include the plugin DisplayVersion, game build, host or guest role, and what you observed.

## Scope and trust boundary

Report flaws in QoL-Craft that let a guest change another player's inventory or locks, bypass host transfer restrictions, or disrupt the host with malformed mod messages.

The host controls inventory transfers, lock persistence, and access to storage. Guest requests cross that boundary. The plugin trusts the host, the game, and other code loaded into the host process. A host operator can edit local saves and sidecars. Bugs confined to The Planet Crafter, BepInEx, or another mod belong with the corresponding project.

## Supported versions

The maintainer accepts security fixes for the current `main` branch. There are no supported release branches.
