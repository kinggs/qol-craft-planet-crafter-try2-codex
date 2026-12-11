Profile: direct

| When | Command | What it checks |
| --- | --- | --- |
| After an edit | `make verify-and-fix` | Formats the C# projects, runs NUnit, and builds the plugin with warnings as errors. |
| Before marking work complete | `make verify` | Checks formatting, runs NUnit, builds Release, and packages the candidate. |

Use .NET SDK 10 and a local game installation with BepInEx 5 for both gates. See the [README](README.md) for the game path override.

## Project boundaries

- Keep game-independent inventory policy, peer state, and wire encoding in `src/Logic/`. Exercise these through `tests/PolicyTests.cs` with `make test`.
- Guests request actions. The host validates requests, applies host limits, moves items, and persists per-save locks. Preserve these checks when changing the co-op protocol or transfers.
- Keep local game and BepInEx assemblies as build references. Package only the plugin and its version stamp.
- Use [the game inspection guide](skills/planet-crafter/SKILL.md) when changing game integration. Record which host and guest scenarios were exercised and which still need a live session in [Testing](docs/Testing.md).
