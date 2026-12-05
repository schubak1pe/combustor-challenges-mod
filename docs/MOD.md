# Player mod

`CombustorChallenges.dll` — MelonLoader mod for Combustor (internal
`EngineSimulator`). It adds a **COMBUSTOR CHALLENGES** panel and a FINISH flow.
It never enforces rules, never blocks construction and never touches
`MissionRunner`.

## Install

1. Close Combustor.
2. Copy `CombustorChallenges.dll` to
   `...\steamapps\common\EngineSimulator\Mods\`.
3. Start the game once. `MelonLoader\Latest.log` must contain
   `[Challenges] ready (...)`.

Requirements: MelonLoader 0.7.x, .NET 6 runtime bundled with MelonLoader, the
`Il2CppAssemblies` generated for the installed game build.

## Configure

`...\EngineSimulator\UserData\MelonPreferences.cfg`:

```ini
[CombustorChallenges]
BackendUrl = "https://challenges.example.com"
DisplayName = "YourName"
PollSeconds = 30
UploadCatalog = true
Verbose = false
ToggleKey = "F7"
```

- `BackendUrl` must be reachable from the player PC (HTTPS recommended).
- `DisplayName` is cosmetic; empty uses the Windows user name.
- The first refresh registers the install and stores a player token in
  `UserData\CombustorChallenges\player.json`. Deleting that file creates a new
  device identity (attempt history is server-side and stays with the old id).

## Use

- **F7**, the bottom-right `CHALLENGES [F7]` chip, or the pause menu →
  **Challenges (F7)** opens the panel.
- The panel shows the active challenge, server countdown, rules, objectives,
  live warnings and engine metrics.
- `FINISH / SUBMIT` asks for confirmation, captures a screenshot, builds the
  report and uploads everything. The button is disabled after approval or when
  the week has ended.
- `Refresh` re-reads the campaign; `Catalog` re-uploads the game catalog.

The panel claims mouse input only while the pointer is over it, using the same
`BlocksPointer` / `OverPanel` / `GasSimInput.Update` integration as Probe Charts.
Nothing in the simulation is modified.

## Warning-only behaviour

Forbidden or non-allowed tools, materials and gases produce a warning per group
and are recorded with the affected component. Required quantities, numeric limits
and objectives are evaluated too. A warning **never**:

- prevents placing/removing a part,
- deletes or moves anything,
- disables a tool,
- pauses or alters the simulation.

Warnings are attached to the submission report and reviewed by a human.

## Build

```powershell
cd game-mod
dotnet build -c Release -p:GameDir="C:\Program Files (x86)\Steam\steamapps\common\EngineSimulator"
```

Output: `bin\Release\net6.0\CombustorChallenges.dll`, copied to `dist\`.

Offline rule tests (no game required):

```powershell
dotnet run --project Tests\RuleTests.csproj -c Release
```

`build\install.ps1` copies the DLL to the game and refuses to run while the game
process is open.

## How it works

| File | Responsibility |
|---|---|
| `Core/ChallengesMod.cs` | MelonMod lifecycle, Harmony patches, polling, FINISH orchestration |
| `Core/Config.cs` | MelonPreferences |
| `Core/ApiClient.cs` | REST client, retries on 5xx/network, multipart upload |
| `Core/PlayerIdentity.cs` | install id + player token on disk |
| `Core/Models.cs` | DTOs matching `shared/schemas` |
| `Campaign/CampaignService.cs` | campaign cache, server-time offset, payload builder, submit |
| `Rules/*` | pure snapshot model and warning-only evaluator |
| `Telemetry/SnapshotBuilder.cs` | reads `GasGrid` lists, walls, settings, `EngineProbe` |
| `Telemetry/CatalogBuilder.cs` | exports tools, materials, gases, reactions, components, metrics |
| `Submission/Screenshot.cs` | full-screen capture, downscale, fallback |
| `UI/ChallengesUI.cs` | IMGUI panel/chip, puzzle-free confirmation dialog |

### Time

The backend returns `server_time` with every campaign response. The mod stores
`server_time + Stopwatch` and computes the countdown from that. The PC clock is
never used to decide whether the challenge is open; the server rejects late
submissions anyway.

### Screenshot

Two Unity paths are implemented:

1. `WaitForEndOfFrame` → `Texture2D.ReadPixels` → `ImageConversion.EncodeToPNG`,
   halving the resolution up to four times until the PNG is ≤ 7 MiB.
2. Fallback `ScreenCapture.CaptureScreenshot` to
   `UserData\CombustorChallenges\captures\submission.png`, then read the file.

The panel hides itself for the captured frame. These are the same Unity APIs the
installed Probe Charts mod uses; **the capture was not executed inside the game
during this build session**. If it ever fails, the mod reports
`Screenshot failed: ...` and does not submit (the backend requires an image by
default).

There is a dedicated self-test build and script for this:
`python game-mod/tests/run_ingame_test.py` (see
[docs/INGAME_TEST.md](../docs/INGAME_TEST.md)). It needs an active, unlocked
Windows desktop; Unity does not run frames while the session is disconnected.

### Catalog

Exported once per session after the first successful refresh (and on demand):

- tools from the `Tool` enum (with a verified fallback list of 12),
- materials from `SimDefaults.Walls()`,
- gases and reactions from `SimDefaults.Species()/Reactions()`,
- component property schemas from the audited types
  (`Generator`, `Valve`, `Piston`, `Filter`, `Turbine`, `OneWay`, `Igniter`,
  `BlackHole`, `Wall`),
- metrics from `EngineProbe`,
- `Application.version`, `Application.unityVersion` and a SHA-256 of
  `GameAssembly.dll`.

## Privacy / security

- The mod never contains administrator credentials.
- The player token only allows campaign reads, catalog upload and submissions.
- The install id is a random GUID created on first launch; it is not a hardware
  fingerprint.
- Submissions include a screenshot and a structured snapshot; both are sent to
  the configured backend only.

## Troubleshooting

| Symptom | Cause / fix |
|---|---|
| `[Challenges] could not patch the HUD` | game build changed; recompile against new `Il2CppAssemblies` |
| Panel says `OFFLINE` | wrong `BackendUrl`, server down, firewall or TLS problem |
| `401` after a long time | token expired; the mod re-registers automatically |
| `Challenge has ended` on FINISH | server clock passed the Monday boundary |
| Catalog says `NO GAME CATALOG` in the console | mod has not uploaded yet; open the panel and press Catalog |
| Upload fails with 413 | screenshot too large; lower game resolution or raise `MAX_SCREENSHOT_BYTES` |

## Known limitations

- Compiled against the current game build; a Steam update can break any IL2CPP
  mod until recompiled.
- The screenshot is visual evidence, not proof against tampering; the structured
  snapshot is also client-provided and is reviewed by humans.
- No automatic update mechanism; distribute the DLL/zip manually.
- The panel is IMGUI, matching the game, not a native Unity UI.
