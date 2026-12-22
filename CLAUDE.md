# AFTER HOURS — project guide for Claude and its agents

AFTER HOURS is a first-person Thai-university horror game. It is set at night in an electrical engineering building (five floors, F1–F5) and is aiming for the grounded realism of Thai horror such as Home Sweet Home.
- Engine: Unity 6000.6.0f1, URP.
- Art: generated from Blender 5.3 Python scripts. The scene is never hand-edited: it is regenerated from code.

The owner writes in Thai. Reply in Thai unless asked otherwise.

## Hard rules (never break these)

1. **Never close, kill or take over the owner's Unity Editor.**
   - Batch mode cannot run while the Editor has the project open.
   - Check with `Get-Process Unity -ErrorAction SilentlyContinue`. If it is running, stop and ask the owner to close it.
   - Only stop processes you started yourself, by their PID.
2. **Ask before downloading anything** (models, textures, sounds, fonts). State the file, the source, the licence and the size.
   - Use only CC0 or similarly free licences. Credit every download in `Assets/_Game/Documentation/*_CREDITS.md`.
   - Keep downloads under `ArtSource/Downloads/<site>/<id>/`.
   - **Never open downloaded `.blend` files.** Use glTF/FBX/images only.
3. **No typed text in the game world.**
   - No TextMesh, 3D text or floating labels.
   - Every sign, notice, poster or board is an image drawn by `ArtSource/Blender/prints.py`, placed on a blank sign model with `UniversityProps.Print`.
   - HUD/UI text is fine.
4. **Keep the approved night look.**
   - Brightness and grade were signed off on 2026-12-15, in `UniversityEnvironmentPass.FinishLighting` and `CampaignLevelRepair.ConfigureLighting`.
   - Do not brighten, flatten or regrade without asking.
5. **Original content only.** Characters, logos and institutions must be invented: no real university names, crests or people.
6. **Never log in to websites or type credentials** for the owner.

## Layout

| Path | What |
|---|---|
| `Assets/_Game/Scripts/{AI,Audio,Campaign,Core,HorrorEvents,Interaction,Player,Puzzles,UI}` | Runtime code (namespace `AfterHours`) |
| `Assets/_Game/Scripts/Editor/` | Builders and checks (namespace `AfterHours.Editor`, except `UniversityWalkCheck`, which is global) |
| `Assets/_Game/Scripts/Editor/FullGameBuilder.cs` | The whole map: rooms, corridors, furniture placement, fixtures (CRLF line endings) |
| `Assets/_Game/Scripts/Editor/UniversityProps.cs` | Imports prop FBX files and maps materials to `AHP_*` finishes |
| `Assets/_Game/Scenes/Campaign/AfterHours_FullGame.unity` | The shipped scene (overwritten by Stage3Promote) |
| `Assets/_Game/Scenes/Environment/AfterHours_FullGame_EnvironmentPass.unity` | Work scene built by Stage2, tested before promotion |
| `ArtSource/Blender/build_props.py` | All furniture and fixtures (~94 props) → `Assets/_Game/Art/Props/*.fbx`, previews in `ArtSource/Blender/Props/` |
| `ArtSource/Blender/prop_textures.py` | Procedural PBR finishes plus real ambientCG wear maps (`load_real`) |
| `ArtSource/Blender/prints.py` | All in-world lettering as images → `Art/Props/Prints`. Fonts in `ArtSource/Fonts` (Sarabun, Kanit, Sriracha/Mali; use `FONT_H` for handwriting) |
| `ArtSource/Blender/puzzle_plates.py` | Rendered pictures for the lock and the UPS breaker panel (`PuzzleScreens`; rules in `RecoveryRules`) → `Assets/_Game/Resources/Puzzle` |
| `ArtSource/Blender/night_sky.py` | The sky of the ending → `Art/Environment/NightSky.png` |
| `Assets/_Game/Scripts/Editor/StoryTexts.cs` | Titles and Thai descriptions of everything readable |
| `ArtSource/Prompts/STORY_PAPERS.md`, `ArtSource/Papers/` | Image prompts for the story papers, and the owner's finished pictures. `owner_paper()` in `prints.py` trims them to size and re-sets lines the generator misspelled |
| `ArtSource/Blender/build_professor.py` | The ghost professor (MPFB). `burn()` paints the burnt half, the eyes and the singed hair after `repaint()`; clips Idle, Walk, Run, Grab, Strangle, Peer, Crawl, Write. Walk and Run are recorded people (`mocap.py` reads `ArtSource/Downloads/cmu_mocap/*.bvh`: a limping man, a runner), put on his bones; when they change, copy the printed `RECORDED` lengths into `ProfessorMotion.Gait`, which keeps his feet from sliding. Needs `$env:BLENDER_USER_RESOURCES = ArtSource/CharacterSource/BlenderUser`, and must run **without** `--factory-startup` |
| `ArtSource/UniversityPass/` | Logs from stages: `LayoutV2.txt`, `PlayWalk.txt`, `Regression.txt` |
| `Logs/` | Unity batch logs, `SpotProbe_*.png`, `SpotProps_*.png` |
| `Docs/History/` | Old notes from the prototype, out of date |
| `Backups/` | Zips and scene copies taken before big changes |

## Reference board

`ArtSource/Reference/REFERENCE_BOARD.md` lists real-world sizes, with links to their sources, and the typical Thai details for each prop. It also lists prioritised gaps between the game and reality.

Web photos are reference only. Assets are always built fresh: never copied, traced or edited from someone else's photo. This is hard rule 5 applied to images.

## Handmade models (`ArtSource/Handmade/`)

Organic or one-off shapes that scripts do badly go here as `<Name>.glb`: statues, garlands, cloth, plants. They can be sculpted by hand, made live over Blender MCP, or built by a script in `ArtSource/Handmade/src/`.

`build_props.py` pulls them in with `handmade_part('<Name>', at=(x, y, z), yaw=0, scale=1)`. That call returns False when the file is missing, so a scripted fallback still builds.

Rules for each file:
- The origin is the base centre and the front faces +Y. Units are metres, at real size.
- Every material is **named after a PALETTE finish** in `build_props.py` (for example `Gilt` or `WoodRed`). Any other name stops the build with a clear error.
- About 20k tris at most.

Example: `src/buddha_seated.py` builds `BuddhaSeated.glb`, a Maravijaya statue about 19 cm tall, placed by `shrine_shelf()`. Re-run that script, then `build_props.py`.

Example: `src/newspaper_stack.py` builds `NewspaperStack.glb` from the owner's picture `src/newspaper_reference.webp`. Its materials are named after two prints (`Print_Newspaper`, `Print_NewspaperBack`), which `prints.py` copies in with `picture_print`. The back page is typeset by `ArtSource/Previews/Newspaper/newspaper_back.py`.

## Meshy models (`ArtSource/Meshy/`)

Organic, worn or one-off things made on the owner's Meshy account (Private licence; ask before spending credits or downloading). Raw files go to `ArtSource/Downloads/Meshy/<Name>/`; `ArtSource/Blender/meshy_prep.py` (`$env:AH_MESHY_ONLY="Name,..."`) rebuilds each one light with everything baked on and renders `ArtSource/Meshy/Compare_Props.png`; `build_props.py` places it with `meshy_part('<Name>')`. Same origin, front and size rules as handmade models. Credit each in `PROP_CREDITS.md`.

## How to build and check

Unity is `C:\Program Files\Unity\Hub\Editor\6000.6.0f1\Editor\Unity.exe`. Blender is `C:\Program Files\Blender Foundation\Blender 5.3\blender.exe`.

**Compile check** (fast, no Unity needed; warnings are errors):
```powershell
powershell -ExecutionPolicy Bypass -File Tools\CompileGame.ps1
```

**Full regeneration** (after any change to the map, props, prints or lighting; Unity must be closed; takes about 15–25 min):
```powershell
powershell -ExecutionPolicy Bypass -File Tools\Regenerate.ps1            # everything
powershell -ExecutionPolicy Bypass -File Tools\Regenerate.ps1 -SkipBlender   # C# changes only
powershell -ExecutionPolicy Bypass -File Tools\Regenerate.ps1 -DryRun    # print the steps
```
The steps, in order:
1. Blender `build_props.py`: prints `DONE <n>`.
2. `AfterHours.Editor.CampaignLayoutRebuild.Stage1Campaign` (`-quit`): `LayoutV2.txt` must say `Validation errors: 0`.
3. `...Stage2Environment` (`-quit`).
4. `UniversityWalkCheck.Batch`: run **without** `-quit`. It plays the whole game with a real CharacterController and exits 0 only on `CREDITS PASS` in `PlayWalk.txt`.
5. `...Stage3Promote` (`-quit`): only after a fresh `CREDITS PASS`.

Never promote after a failed or stale walk.

**The build for players**: `AfterHours.Editor.ReleaseBuild.Batch` (**without** `-quit`; also the menu AFTER HOURS > Build Windows Release) → `Builds/AfterHours_<version>` (not in git; about ten minutes). One scene, no development tools, packed. Raise `Version` there for each release; company, icon (`Tools/MakeIcon.ps1`) and scene list are set there too, never by hand. The company name is part of the path of the saves: never change it after the game is out. A build rewrites a few files in `Assets/Settings` and `ProjectSettings`; `UnityConnectSettings.asset` must not be committed switched on.

**The built game is not the Editor**: things load in another order there (the ghost before the floors he walks on: `SliceGhost.Stand`). Before a release run `Tools\CheckBuild.ps1`: it builds a development copy with `BuildCheck` in it, which plays itself in a small window (new game by the Enter key, papers, screens, scares, the hunt, the killing, the ending) → `Logs/Build/BuildCheck.txt` and pictures. About four minutes; it puts the save and the settings back. The checks that jump about in the story set `CampaignDirector.KeepSave`, so that they write no checkpoint.

**Prints are stored as powers of two** (`UniversityProps`, `ToLarger`): Unity leaves other sizes with mipmaps uncompressed. So never take the shape of a print from its texture; `Phone_*` are the exception.

**Visual checks** (Unity closed, `-quit`):
- `AfterHours.Editor.SpotProbe.Props`: in-game close-ups of key props → `Logs/SpotProps_<name>.png`.
- `AfterHours.Editor.SpotProbe.Batch`: renders the box set in `SpotProbe` Views/Min/Max → `Logs/SpotProbe_*.png`, plus a renderer/collider list in `Logs/SpotProbe.txt`. Use it for holes or bugs the owner reports.
- `AfterHours.Editor.DoorSwingCheck.Batch`: every door must push away from the opener (`Logs/DoorSwingCheck.txt`).

**Reading UI**: everything readable is held up and turned by the player (`DocumentInspector`), and its body is the description, opened with E: the model goes away and the prose of `StoryTexts` (Thai in `All`, English in `English`: every text needs both) fills the screen (lines break at spaces and at `|`). `Readable` (story papers) and `Look` (only the three wall sheets that matter: the missing person poster (in one place only, the floor 2 corridor; its other copies are dressing), the handwritten warning and the UPS chart; prompts in the `Papers` table. The owner asked that ordinary posters and notices stay plain dressing) save a copy of the placed prop to `Prefabs/Held/<id>.prefab` for this. The office key and the phone without a signal use the same view. A description must fit the screen (about 14 lines) and says only what is written or seen on the thing: no added hints, no advice, no remarks (the owner's wish). After changing `StoryTexts` alone, `AfterHours.Editor.StoryTexts.Apply` (`-quit`) updates the documents without a map rebuild. `AfterHours.Editor.DocumentInspectCheck.Batch` (**without** `-quit`) tests it in play mode → `Logs/Inspect_*.png` and `Logs/DocumentInspect.txt`. It also proves that the player's eye ray reaches every paper, key cabinet and terminal, and tests the lock and server screens (`Logs/Puzzle_*.png`).

**Things that move at run time** (the thrown chair, door leaves) must have every static flag cleared in the builder: a statically batched mesh stays where it was built while its transform moves.

**The ghost in rooms**: `AfterHours.Editor.GhostRoomCheck.Batch` (**without** `-quit`) proves that the floor 3 key works while he is still about, that he can walk through every door that opens, and that the last chase and the patrols take him into rooms → `Logs/GhostRooms.txt`. Run it after touching `SliceGhost`, `RoomSweep`, `GhostEncounterDirector`, doors or room furniture. It works on the existing scene.

**The ending**: `AfterHours.Editor.SpotProbe.Ending` (`-quit`) → `Logs/Ending_*.png`, through the player's own camera. The road outside is `FullGameBuilder.Courtyard`, switched on by `EndingScenery`; it is built for that one view (the player is walked about nine metres along it; `Ending_2_where_he_stops.png` is the end of the walk). Things left by the road (motorcycles, food cart, spirit house) are Meshy models; leaves and grass are `Cut_*` prints, which `UniversityProps` imports with alpha clipping. The last picture, the corridor by day with a new missing notice, is `FullGameBuilder.Morning`. `SpotProbe.EndingDraft` renders both without a rebuild.

**The title** (`TitleScreen`): the owner's lettering (`ArtSource/Papers/UI/UI_Logo.jpeg`, cut out by `ArtSource/Blender/title_logo.py`) and a Thai menu over two photographs taken in the game, the exit corridor of floor 2 without and with him (the owner wanted real pictures from the game). `AfterHours.Editor.TitlePicture.Make` (`-quit`) takes them again after that corridor has changed; `TitlePicture.CheckBatch` (**without** `-quit`) plays the title -> `Logs/Title_*.png`, `Logs/TitleCheck.txt`.

**The two hidden codes** (`HiddenCodes`, drawn anew for each game and kept in the checkpoint): nothing in the game writes them down.
- Key cabinet (floor 5): three burnt demonstration resistors, one colour band left on each, on floors 2 and 5 (two places for each). The colour chart hangs in a floor 2 classroom.
- Server cabinet (floor 3): three digits blinked in Morse by a red lamp at the dead end of the corridor on floors 2, 3 and 5 (`MorseLamp`). The Morse chart hangs in the computer lab.
- The "417" in blue pen on the newspaper is the *old* key code and is deliberately wrong.

**The ghost outside the chases** (`GhostSightings`): when the player comes from the stairs to the corner where the floor 5 lobby opens into the side corridor, he walks past its far end, along the main corridor, from left to right, behind the corner and into a locked classroom (H15; the first time he is seen). The owner drew this path. It is about 20 m away, beyond the torch, and the owner wants no light on him: a tube round the corner comes on for those seconds and he is a silhouette against the wall, and now and then a face behind the glass of a locked room that slips away. **Nobody hunts before the player has been on floor 5** (stage `ResearchNotice`; the owner wants floor 2 free to explore at the start). `GhostEncounterDirector` paces the patrols by story stage: he begins far off (26 m or more, 17 m if the floor has no better place) on the player's floor, and a patrol without a sign of the player for `dynamicDuration` ends with `SliceGhost.Vanish` out of their sight; later he comes back somewhere else. **There is only one of him**: the hunter, a scare's figure and a sighting never overlap (`CampaignDirector.ScareAllowed`, `HeIsShown`, `SinceShown`); ask these before showing him anywhere. A shout from under a desk gives the desk away (`SliceGhost.Betrayed`), and calls him if he is not there. `SliceGhost` hears (footsteps, doors, the microphone), remembers, searches and looks under desks, so almost every desk is a hiding place (`Hideable` in the builder).

**Sounds are recordings, never synthesized** (the owner's wish). `ArtSource/AudioSource/process_sounds.py` cuts and layers the downloads (`blender -b --factory-startup --python`), then `AfterHours.Editor.SoundFolderImporter.Batch` (`-quit`) brings them in. A new cue goes into `KnownCues` there; a cue without a recording falls back to a similar one in `CampaignAudio` or stays silent. Credit every source in `AUDIO_CREDITS.md`.

**Music** (`MusicVoice`, `CampaignAudio.UpdateMusic`): the owner's own pieces, originals in `ArtSource/AudioSource/Music/`. `music_title` loops on the title and in the settings opened from it; `music_ending` plays once, from the black after the killing in the ending through the credits. None in the building yet. It follows the screen, not calls from elsewhere, fades out over three seconds and survives a scene load. Prompts for further pieces: `ArtSource/Prompts/MUSIC.md`.

**The microphone** (`SliceMicrophone`): opens every microphone in the machine and uses the loudest; each `Ear` learns the noise of the room. It is switched in the settings (`MenuScreen`), not by a key; `Act.Noise` (V) is the noise key without one. `DocumentInspectCheck` tests the ear with made-up sound and the aim assist (`SlicePlayer.Aim`, `SliceInteractable.Small`).

**Scenes through the player's eyes** (`StoryScenes`): waking up (only from the menu's NEW GAME, `CampaignDirector.BeginNew`; the checks call `StartNew`, which skips it), being killed (screen `Caught`, then `Dead`) and the ending. They move only the camera, can be skipped with Space, and put back everything they moved (`undo`). His clips `Grab` and `Strangle` come from `build_professor.py` (stage `kill` renders them from the victim's eyes). **The torch never goes out by itself**: not in the hunt, not in a scare, not in the kill or the ending (the owner had every blink taken out). Ceiling tubes may. `ghost_spotted` sounds the moment he sees the player. `AfterHours.Editor.StoryCheck.Batch` (**without** `-quit`) plays them all → `Logs/StoryCheck.txt`, `Logs/Story_*.png`. Run it after touching `StoryScenes`, `EndingScenery`, `HandheldBeam`, `ProfessorMotion` or the professor's clips.

**Photographing him in play mode**: batch mode has no screen, so the player's camera must be given a `targetTexture` for the whole check and pictures taken at the end of `LateUpdate` (`Photographer` in `ScareCheck` and `StoryCheck`). A lone `cam.Render()` shows an old pose. His renderers share one large `localBounds` (`ProfessorModel.Create`), because the imported ones are those of the pose the FBX was saved in and made his head vanish at arm's length.

**His hands must not shake**: `claw` in `body_pose` bends the whole burnt arm, so never add a tremor to it. His arms hang at his sides in Idle, Walk and Run (the owner's wish); only `Grab` and `Strangle` reach out. `AfterHours.Editor.ProfessorModel.Tremor` (`-quit`) measures every clip and blend → `Logs/ProfessorTremor.txt`. Run it after changing a clip.

**Jump scares**: most of them are without him: the owner wants to see him seldom, and nothing that cannot be seen in the dark. He is only in H06 (glass), H08 (monitor), H15 (lobby), H16 (crawls across the lab aisle) and H18 (feet at the hiding place), and he always leaves through something instead of blinking out. H02 thrown chair, H03 pounded door, H14 the tubes die and footsteps go past: nobody there. Everything else falls by itself (`FallingThing`, placed in `FullGameBuilder.Things`): H04 cartons off the lockers, H11 bottle down the stairs, H13 chair behind the newspaper reader, H17 ceiling fan in the resistor classroom, T01–T05 small ones; it waits until it is in view and in range, and blocks nobody afterwards. A door left open may slam (`restlessDoors`). (Pacing the owner asked for: the start on floor 2 is light. The thrown chair H02 is on floor 5 on the way back from the notice, and the knocking door H03 on floor 2 only answers from stage `OfficeKey`. The one fright of the first minutes is H19, which the owner asked for: the classroom next to the start knocks slowly, and hammers when the player is beside its door; the room is open and empty.) `AfterHours.Editor.ScareCheck.Batch` (**without** `-quit`) plays every scare, measures how near it comes and how long it is seen, and that the torch stays on → `Logs/ScareCheck.txt`, `Logs/Scare_*.png`. Run it after touching `HorrorEventManager`, `ProfessorGaze`, `HandheldBeam` or a scare zone.

Look at the PNGs with the Read tool before claiming something looks right.

**Two languages** (`Lang`): every line of the screens is written in both where it is used, `Lang.T("ไทย", "English")`; the player chooses in the settings (Thai at first). Things in the world (papers, signs, the breaker panel, the phone's lock screen) stay Thai pictures; in English their description, or small labels under the breakers, tell what they say. The checks fail when a Thai letter is left on an English page.

**Nothing is told in words while playing** (the owner's wish): no subtitles, no objective, no list of controls, no "locked" or "picked up". What happens is told by sound and picture. Left are the dot, the ring on a thing that can be used, the name of the key beside it for the first three uses (and once under a desk), the bar of the microphone, and `CampaignDirector.Warn` for real faults such as a save that cannot be written. The Tab page says what to do in the vaguest words (`CampaignDirector.Task`: "หาทางออก", "ซ่อมเครื่อง server"), never where or how.

**Keys** (`Keys`, `Act`): chosen on the page Controls in the settings (beside it the page Display: window, resolution, frame rate, `ScreenSettings`, which does nothing in the Editor), kept in the player's preferences; a key in use changes places. Ask `Keys.Pressed(Act.…)`, never the keyboard, and show `Keys.Name`. Fixed: Esc, Enter, Space (skip), arrows, digits of the locks, R on the caught screen.

**Menus** (`MenuScreen`; the title is `TitleScreen`): paused, settings, controls, the Tab page, caught and the credits share one look: a big word, plain lines, no boxes, no yellow or orange. The settings open from the title and from the pause menu and lead back to where they came from (`CampaignDirector.OpenSettings`, `SettingsFrom`).

**Fonts of the screens** (`UiFonts`): iannnnn-OWL for text and menus, iannnnn-BAT for the big words, Sarabun only on machines inside the game (the phone's messages, the network cabinet's display). Unity's Text does not place Thai marks, so `ArtSource/Fonts/font_marks.py` reads the places from each font's GPOS table into `Resources/Fonts/<font>_marks.txt` and `ThaiText` applies them. Run it after adding a font, and use `ThaiText` for anything with Thai in it.

**Sounds of the screens**: cues `ui_move`, `ui_press`, `ui_back`, `ui_toggle`, `ui_slide`, `ui_start`, `lock_wheel`, `key_press`, `panel_start`, `paper`, `milestone` through `CampaignAudio.PlayUI` (`PlayAcross` for a button that reloads the scene). `ClosePanel` plays the sound of closing itself.

**The belief leaflets** (`FullGameBuilder.Leaflets`): three real Thai beliefs on old creased paper, one each on floors 2, 3 and 5, from the owner's pictures `ArtSource/Papers/Belief_*.jpeg` (`belief_leaflet()` in `prints.py`, `old_leaflet()` in `build_props.py`).

## Conventions and known traps

**Prop orientation**
- Blender +Y is the prop's front, which becomes Unity local −Z.
- Wall items have their back at y=0.
- The review renders can mislead you about which way a prop faces. Verify facing numerically, for example by comparing the y of the backrest and the seat.

**Scanned (CC0) props**
- `scanned()` imports glTF. Set `rotation_mode='XYZ'` before `rotation_euler`, because the glTF importer uses quaternions.
- Default yaw is 180.
- Re-importing the same scan creates `.001` materials. `scan_finish` reuses the existing `AHP_Scan_*` material.

**Materials and naming**
- Every FBX material must map to an `AHP_*` finish in `PropMaterials.json`, or Stage1 throws "unmapped finish".
- Prop mesh names must not contain `wall`, `ceiling` or `floor`. The level validator treats those as structure without colliders.

**Colliders and the walk route**
- New props with colliders can block the walk route. Keep obstacles out of the corridor walking line (z 1.5–2.1) and away from doorways.
- If the walk fails, read the last lines of `PlayWalk.txt` to see where it got stuck.
- If `UniversityWalkCheck` throws "Previous checkpoint backup present", restore the save as follows:
  1. Copy `Library/UniversityWalkCheckpoint.bak` over the checkpoint save in the persistent data path.
  2. Delete the `.bak` file.

**Editing and placement**
- `FullGameBuilder.cs` uses CRLF. Multi-line PowerShell replacements must normalise newlines first. Prefer the Edit tool.
- Random dressing uses a seeded RNG, so some optional props may not appear in a given build.

**Coordinates**
- Corridor walking line: z 1.5–2.1. Room fronts: z 3.52. Lobby south wall: z −21.92.
- F5 office: x −14.5…16, z −30…−16.4.

## Git

The project is a git repo on branch `main`. Its remote `origin` is the owner's private GitHub repo; push only when the owner asks, never with force. In a fresh clone the play-mode checks hang until `UserSettings/Search.settings` and `Search.index` exist (Unity's search throws and swallows their start): copy them from a working copy.

`git` is not on PATH. Use the copy that ships with Visual Studio:
```powershell
& "C:\Program Files\Microsoft Visual Studio\18\Community\Common7\IDE\CommonExtensions\Microsoft\TeamFoundation\Team Explorer\Git\cmd\git.exe" status
```

**Committing**
- Commit after each change that is verified: compile PASS, plus `REGENERATE PASS` if the map was rebuilt.
- Write a message that says what changed and how it was checked.
- Never commit a half-done or failing state.

**Undoing**
- Undo with `git restore <file>` or `git revert`.
- Never use `reset --hard` or force anything without asking.

**What is not tracked** (see `.gitignore`)
- Library, Temp, Logs, UserSettings, Backups, `*.csproj`.
- Everything the scripts write for review and nothing reads: `.blend` files and renders in `ArtSource/Blender`, the pictures and tables in `ArtSource/UniversityPass` (its three result files are tracked).
- Local tools: `.mcp.json`, the Blender MCP add-on, `.codex-skills`, `.vscode`.
- The MakeHuman/MPFB kits in `ArtSource/CharacterSource/{Downloads,BlenderUser}`. They stay on disk.

Generated outputs (FBX, textures, scenes) **are** tracked. So after a regeneration, commit the source change and its outputs together.

## Agents

`.claude/agents/` holds specialists:
- `prop-artist`: Blender models and textures.
- `image-artist`: photoreal pictures and prints (press photos, ID photos, newspapers, notices, phone screen). Renders previews to `ArtSource/Previews/` first; puts images in the game only when asked.
- `level-builder`: map, placement, regeneration.
- `qa-tester`: read-only checks and reports.

The main session plans the work and hands pieces to them.

Each agent preloads a few skills from `.claude/skills/` and can call others with the Skill tool. Those skills are generic Blender guides, written for live Blender work over MCP.

**Take their art and realism advice, but this file wins on everything else.**
- Pipeline: headless scripts, not live MCP edits.
- Naming.
- Orientation.
- Hard rules.
- The approved night look.

A model made by hand in live Blender is lost at the next `build_props.py` run.

Only one agent may run Unity or Blender batch jobs at a time: they lock the project.
