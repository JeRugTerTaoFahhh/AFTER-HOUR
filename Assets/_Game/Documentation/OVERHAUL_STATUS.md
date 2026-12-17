# AFTER HOURS — improvement prompt implementation

Date: 2026-11-22. Scope: existing game, Phases A–H from the latest prompt.

## Apply to the current scene

1. Open the existing Full Game scene and stop Play Mode.
2. Wait for Unity compilation, then select **AFTER HOURS → Apply Overhaul To Open Campaign**.
3. The tool saves a scene backup under Backups, modifies the open scene in place, retains room/furniture/horror placements, adds physical stairs and bakes continuous navigation.
4. Select **AFTER HOURS → Validate Open Campaign**, then test the acceptance list below.

Do not rebuild the whole game to apply this upgrade. The older full-scene generator is still available for initial prototyping; it is not the upgrade workflow.

## Implemented changes

| Phase | Source changes | Verification / remaining work |
|---|---|---|
| A: inspection/backup | Read the latest prompt, inspected current AI/puzzle/scene code, archived Assets/_Game and Tools before changes. | Source archive exists in Backups. Original scene has not been rewritten by the agent. |
| B: AI audit | Confirmed real NavMesh FSM, vision, sound, microphone, detection delay, pursuit, search and conditional hiding already exist. Added dynamic patrol mode and retained scripted encounter behavior. | C# compilation passed; actual navigation/capture needs Play Mode. |
| C: encounter frequency | Same ghost, 90–180s interval, minimum quiet 40s, configurable patrol duration. Enabled after H07. Candidate spawns require matching floor elevation, unseen viewpoint, distance and complete path. Active patrol redirects through physical navigation rather than warping floors. Scripted H07/H10 own quest callbacks. | Spawn timing, cross-floor pursuit and gates need runtime testing. Inspector shows floor/state/last-known position. |
| D: physical stairs | In-place scene tool adds switchback flights, half-landings, railings, lights and glass landing doors for F2–F5. F3 requires its key and original story gate; F4 entry is always locked. Existing portal objects are removed; legacy Travel no longer teleports. | Run the menu. Test collisions, head clearance, route completeness and transitions. No full runtime success claimed. |
| E: puzzle | Diagnose misleading/causal logs; role-based patch leads; management segment, supervisor identity and isolation policy. Dependent stages, corrections/reset, progressive hints, mouse and keyboard input, snapshot migration. Existing network/phone/ending callbacks preserved. | Logic tests pass. UI/playthrough and a 5–10-minute difficulty target require playtest. |
| F: audio | Verified-audio catalog, cue replacement, category volume controls, 3D cues, stair footsteps, server ventilation and state-dependent breathing. Guarded mixer-authoring adapter and fallback source gains. | Real download blocked. Real audio processing/listening and native mixer authoring/routing not verified. See AUDIO_CREDITS.md. |
| G: elevators | In-place tool removes lift markers/signs, replaces their openings with temporary wall caps and updates the old lift clue wording. Future initial-builder output uses a wall cap. | Scene tool must be executed. Check the capped locations beside the stair lobby on all three floors. |
| H: regression | Runtime/Editor C# compilation; standalone legacy and redesigned-puzzle rule checks; updated NavMesh route validator accepts continuous stairs. | Physics, GPU/audio, scene mutation and Windows build cannot be validated by the agent while Editor IPC is denied. |

## Controls and configuration

Puzzle: 1–4 choose diagnosis; Space backup power; Up/Down select lead/config row; Left/Right cycle choice; Enter validate/advance; H progressive hint; R reset unfinished puzzle; Esc close. All stages also have mouse controls.

Stair dimensions: `StairwellSettings.asset`, generated when applying the upgrade. Floor height 3.6m; target riser .15–.18m, tread .28–.30m, clear width 1.2–1.6m. Actual riser is adjusted so each two-flight interval reaches exactly 3.6m. Settings affect construction; existing generated stairs are retained on reapply to protect edits.

FloorRegistry checks floor footprints and landing volumes. On intermediate flights it retains the last floor instead of rounding Y. Inspector includes CurrentPlayerFloor, CurrentGhostFloor, CurrentGhostState and LastKnownPlayerPosition. Stair render/collision stays loaded while other floor renderers are culled.

Save format retains version 1 compatibility. Old completed-network saves remain completed. New `recovery` data stores diagnostics, power, wiring, config, hints and stage; invalid panel snapshots reset to an editable state. Checkpoint safety rules still avoid saving active combat.

## Actual checks

`Tools/CompileGame.ps1` compiles every gameplay/editor source against this installation's Unity assemblies with warnings treated as errors. `dotnet run --project Tools/Tests/CampaignRules.Tests.csproj` passed **437 assertions**, including the legacy 376 plus diagnosis, all topology/config combinations, stage dependencies, corruption and panel snapshot round trips.

Editor connection failed with socket access denied (10013). Scene upgrade, NavMesh bake, actual mixer creation, in-game audio audition and full playthrough have NOT been performed by the agent. No real audio files were downloaded.

## Play Mode acceptance

- [ ] Apply in-place upgrade succeeds without changing existing room/furniture/scare positions; scene reload retains navigation and mixer assets.
- [ ] Walk/run from 2 through 3/4 landings to 5 and return without a warp, falling or severe camera bumps.
- [ ] F3 door blocks early access, unlocks after key/story gate; F4 door stays locked while stairs continue upward.
- [ ] Validate complete paths from F2 landing to F5 landing and from H07 spawn to office/departure.
- [ ] After H07, observe dynamic patrols on 2, 3 and 5 after the quiet period; no on-camera spawn or mid-chase relocation.
- [ ] Ghost navigates unlocked landing doors and stairs, respects locked doors, retains detection delay and last-known-position search.
- [ ] Unseen quiet hiding is safe; witnessed/noisy hiding can be captured after the ghost reaches its location.
- [ ] Existing H01–H10 and their framing still occur. Dynamic hunts defer to H10 until that encounter is resolved.
- [ ] Puzzle cannot skip stages, has corrective feedback/hints/reset, accepts mouse/keyboard and resumes from safe checkpoints.
- [ ] Puzzle completion restores simulated Wi-Fi; sending help and the original false escape/credits/replay work.
- [ ] Real-audio catalog overrides only explicitly verified clips; category volumes and Master work; imported loops and spatial direction are auditioned.
- [ ] Read AudioIntegrationStatus, inspect mixer groups and check Console for native adapter errors.
- [ ] Test microphone calibration, no-device/denied-device behavior, short spikes and sustained noise.
- [ ] Verify legacy checkpoints, new checkpoints, inventory, flashlight, pause, restart and original Phase 1.

## Still incomplete

Runtime QA above; downloading/processing actual licensed recordings; visual/physical stair fit and NavMesh agent smoothness; native mixer adapter verification; first-time puzzle timing/balance. Final environment/furniture models remain the developer's responsibility per the prompt.

## Level repair update — 2026-11-22

Source changes and Editor repair/validation tools are ready. Runtime (24 sources) and Editor (5 sources) compile with warnings treated as errors; 457 pure rule/checkpoint assertions pass.

The saved campaign scene has NOT been repaired in this pass: read-only snapshot confirms 60 cumulative-height stair blocks, minimum center headroom 1.8m, three 2cm half-landing seams, six coplanar lobby/office slab overlaps, and 53/53 ceiling fixtures enabled. Scene hash is unchanged. Unity CLI cannot read the Editor discovery descriptor (`STATUS_DESCRIPTOR_UNREADABLE` / sandbox permission denied), so Play Mode and native Console checks remain unexecuted.

Use **AFTER HOURS > Level Repair > 1**, then **2**, then **3** on the existing campaign scene. These commands repair in place, save a backup, rebake continuous navigation and write `Assets/_Game/Documentation/LevelRepairResults.json`; they do not rebuild the game. Full findings, modified files, pending scene work and the acceptance checklist are in `Assets/_Game/Documentation/LEVEL_REPAIR_REPORT.md`. Snapshot evidence is in `LevelSnapshotAudit.json` in the same folder.

Key prompt/use now require the actual research-note ledger flag. Local night-light failures yield to story events, support Reduced Flashing, and H01-off state survives floor visibility changes. Key placement, clue edits, clean slab splitting and night-light selection in the saved scene still require the Editor repair command above.
