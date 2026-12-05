# Combustor Challenges — Player Mod

Weekly challenge campaign for **Combustor** (Steam app 5047230), implemented as a
MelonLoader mod. It adds a **CHALLENGES** panel, warning-only rule checks and a
FINISH flow that uploads a screenshot, the engine snapshot and a validation
report for administrator review.

- Administrator platform (backend + console):
  https://github.com/schubak1pe/combustor-challenges-admin
- Download: see **Releases** on this repository.

> This repository contains **only the player mod**. The backend and administrator
> console are in the admin repository.

## Features

- Shows the active weekly challenge, server countdown, rules, objectives and
  available engine metrics.
- **Warning only:** forbidden components/materials/gases, required quantities and
  numeric limits are detected and shown, but **nothing is blocked, deleted or
  altered**. The simulation is never modified.
- `FINISH` captures a screenshot, builds the report and uploads everything to
  the configured backend.
- Game catalog export (tools, materials, gases, reactions, components, metrics)
  with stable identifiers and game build hash.
- Uses the backend's `server_time` for the countdown; the PC clock never decides
  whether a challenge is open.

## Install

Requirements: Combustor, MelonLoader 0.7.x, .NET 6 runtime bundled with
MelonLoader.

1. Close the game.
2. Download the release zip and copy `CombustorChallenges.dll` to
   `...\steamapps\common\EngineSimulator\Mods\`.
3. Edit `...\EngineSimulator\UserData\MelonPreferences.cfg`:

```ini
[CombustorChallenges]
BackendUrl = "https://your-backend.example.com"
DisplayName = "YourName"
PollSeconds = 30
UploadCatalog = true
Verbose = false
ToggleKey = "F7"
```

4. Start the game. `MelonLoader\Latest.log` must contain
   `[Challenges] ready`.
5. Press **F7**, use the chip in the corner or the pause menu to open the panel.

The first launch stores a random install id and a player-scoped token in
`UserData\CombustorChallenges\player.json`.

## Build

```powershell
dotnet build -c Release -p:GameDir="C:\Program Files (x86)\Steam\steamapps\common\EngineSimulator"
```

The build references the game's generated `Il2CppAssemblies`, so it must run
against the installed game build. Output: `dist\CombustorChallenges.dll`.

Offline rule-engine tests (no game required):

```powershell
dotnet run --project Tests\RuleTests.csproj -c Release
```

## Layout

```
Core/         MelonMod, config, HTTP client, DTOs, identity
Campaign/     polling, server-time offset, payload builder, submission
Rules/        pure snapshot model + warning-only rule engine
Telemetry/    game snapshot, catalog exporter, game hash
Submission/   screenshot capture and downscale
UI/           IMGUI panel, chip, pause-menu entry
Tests/        offline rule assertions
```

## Notes and limits

- Compiled against the current game build; a Steam update may require a rebuild.
- The screenshot and engine snapshot are client-produced evidence; an
  administrator reviews every submission.
- The UI is IMGUI, matching the game's own HUD.
- No automatic updater; download new releases manually.

See [docs/MOD.md](docs/MOD.md) for internals, configuration and troubleshooting.

## License

MIT — see [LICENSE](LICENSE).
