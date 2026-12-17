# Development status — 2026-11-22

## Evidence

- User reported PHASE 1 COMPLETE for the original vertical-slice critical path.
- Runtime and Editor C# compile against installed Unity 6000.6 assemblies with warnings treated as errors.
- Standalone rule suite passed 376 assertions: patch-panel combinations, access gates, checkpoint round trips and invalid data, room access and door-boundary geometry.
- No full-campaign scene-generation or Play Mode result is claimed. Editor IPC is blocked in the agent environment (socket error 10013).
- No Windows executable or visual/performance score is claimed. Those require the editor/build runtime.

## Phase matrix

| Phase | Implemented source / generation | Remaining verification |
|---|---|---|
| 1 | Original scene retained. Shared movement/AI gained safer collision, search, pause and capture handling. | Regression test original scene after shared-code changes. |
| 2 | Three floors, 102m main gallery, T branch, stair/lift landmarks, 32 rooms, 9 accessible rooms, traced door edges, per-floor saved NavMesh. | Run builder; inspect against sketches; validate routes. Stair transitions are temporary markers. |
| 3 | Phone model/flashlight pickup, key inventory, notes/journal, stage objectives, keyed and permanently closed doors. ScriptableObject documents and building layout. | Test interactions, sight reach and all lock gates in actual geometry. |
| 4 | H01–H10, one-shot event ledger, ambient cooldown, chair move, knocking range, slow light dip, silhouettes, office encounter and final hunt. | Play each event; verify framing and timing. Reflection is stylized, not ray-traced. |
| 5 | Local-only network puzzle: power, three unique patch leads, label clues, invalid/duplicate validation, Wi-Fi state and help message. | Test in runtime UI and restore from checkpoint before/after the puzzle. |
| 6 | Exit gate, fictional courtyard, false relief, silence, breathing, professor approach, fatal camera movement, blackout, phrase and credits. | Watch and replay full sequence. Replace placeholder motion/assets. |
| 7 | uGUI shell, pause, captions, persistent settings, optional calibrated microphone, synthesized spatial sound, chase tension, finite voice pool, floor rendering cull, procedural surfaces, safe checkpoint restore, restart, validation/build menus. | Visual review, collision/navmesh regression, mic device testing, player build, actual frame/memory profiling, balancing, final art/audio. |

## Architecture

- `CampaignDirector`: one owner of quest progress, screens and safe checkpoints. Stage/UI events notify presentation.
- `CampaignRules`: engine-independent gate, puzzle and save validation; tested in Tools/Tests.
- `BuildingLayout`: room and door data traced from supplied sketches. Accessibility is independent of red door marks.
- `SlicePlayer`: shared player input, controller, raycast interaction, hide/leave, flashlight.
- `SliceGhost`: Patrol → Detection → Chase → Search → Depart, with floor-aware vision/hearing and witnessed hiding.
- `SliceMicrophone`: opt-in RMS, calibration, sensitivity, sustained threshold, timeout and V fallback.
- `CampaignInteractable`: door, pickup, note, records, hide, transition, terminal and exit behavior.
- `ServerPuzzle`: panel state and validation.
- `HorrorEventManager` / `HorrorZone`: spatial triggers, framing conditions, one-shot ledger and presentation.
- `CampaignAudio`: synthesized mono cues, spatial sources, global gain and chase tension.
- `CampaignHUD`: uGUI menus/HUD with Input System event handling and aspect-ratio safe frame.
- `FloorVisibility`: culls other floors visually without unloading their collision/navigation.
- `FullGameBuilder`: uniquely named new scene, materials, reusable prop prefabs, data, navigation and build entry points.

## H01–H10 mapping

| ID | Trigger and result |
|---|---|
| H01 | Leave starting classroom: its lights switch off. |
| H02 | Pass corridor chairs: positional scrape; one chair moves. |
| H03 | Remain at 2.5–8m from locked classroom: knocking with 12s cooldown; stops retriggering close to the door. |
| H04 | Look toward men's-room silhouette on F5: slow light dip and disappearance. |
| H05 | Read research notice: duck ambience, invisible footfalls, light dip; once per run. |
| H06 | Look with flashlight toward classroom doorway: silhouette appears then disappears. |
| H07 | Read records and close note: warning, professor enters office, hide/search/leave. |
| H08 | Approach and look at lab monitor: screen wakes, goes dark, brief stylized reflected silhouette. |
| H09 | Inspect recovery terminal then close panel: temporary light dip and breath outside. |
| H10 | Leave server/lab after network restore: professor investigates, can detect/chase/search; survive to send help. |

## Checkpoints

`Application.persistentDataPath/afterhours-checkpoint-v1.json`

Checkpoint writes are atomic and limited to safe stages. No checkpoint is written during an active hunt, the pending office encounter or the ending. H07 death retries the safe state before records. Puzzle completion can be saved before H10. Stage, floor, item ownership, collected documents, event ledger, network state, chase outcome and position are restored together. Hidden-player saves use the entry position so restore does not spawn the controller inside a desk. Invalid versions, positions, missing keys, impossible gates and malformed item IDs are rejected.

Mic audio remains in memory; no audio file or network telemetry is created by these scripts. The server puzzle and phone messages are completely simulated.

## Acceptance checklist in Unity

- [ ] Build Full Game succeeds and reopening the saved scene retains all three NavMesh assets.
- [ ] Validate Open Campaign finds no missing scripts/references and complete H07/H10/stair routes.
- [ ] Start, pause, settings, phone, inventory, note, terminal, death, continue and credits screens fit 16:9 and a resized window.
- [ ] Phone/flashlight stay unavailable until pickup; doors can be reached from the side marked in the sketch.
- [ ] Only the nine specified rooms are accessible. Closed rooms cannot be entered through another edge.
- [ ] Walk/run/crouch collisions and desk exit are safe; pushing against a wall does not emit walking noise.
- [ ] F3 is inaccessible without its key and surviving H07; early exit and help-message attempts are refused.
- [ ] H01–H10 occur in order where required; optional scares cannot block progression; one-shot events do not repeat after restore.
- [ ] H07 ghost reaches the office, opens its door, searches and departs. Unseen hiding is safe.
- [ ] Being seen while hiding or making sustained noise exposes the hiding location; capture requires reaching it.
- [ ] H10 shows 1.5s detection delay; loss of sight routes to last known position and searches there for 8s.
- [ ] Mic off / no device / denied access / calibration / noise spikes / sustained noise / sensitivity / V fallback work.
- [ ] Puzzle rejects no power, duplicate sockets and wrong permutation; accepts only A→Router, B→Switch, C→Archive.
- [ ] Checkpoint before records, before H10, after H10 and after message reloads to a playable state.
- [ ] Corrupt or missing checkpoint falls back to title/new game without a crash.
- [ ] Outside sequence ends in death, blackout, You were never safe, credits; replay starts a clean run.
- [ ] Original Phase 1 still completes after AI/player updates.
- [ ] Windows build succeeds; fresh executable runs a complete campaign and quits/restarts correctly.
- [ ] Measure FPS/memory and duration before claiming performance or a 25–35 minute playtime.

## Placeholders / production gaps

Procedural professor, no final character rig/face/electrical wounds; simple gait instead of authored clips. Primitive furniture and phone, procedural material textures, synthesized audio and global gain instead of authored AudioMixer buses. Stair portals instead of a confirmed physical stairwell. Stylized monitor silhouette instead of a true mirror. English prototype text. Final art, sound, light bake/occlusion, device and performance profiling remain open.

These are prototype implementations across all phases, not a claim that Phase 7 production polish or the full game has passed runtime QA.
