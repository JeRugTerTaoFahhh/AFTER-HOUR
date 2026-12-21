# AFTER HOURS audio provenance — 2026-11-22

## Actual imported third-party files

**None downloaded or imported during this change.** The attempted Kenney archive download failed with DNS/network access unavailable. No claim of trimming, normalizing, de-noising, repairing, looping or listening to real recordings is made.

At that time the runtime fallback clips were synthesized in code. **That code was removed on 2026-12-20:** every sound in the game is now a recording, and a cue without one is silent.

## Researched candidates — NOT shipped audio

| Candidate filename/title | Source URL | Author | License evidence | Attribution | Modification performed | Status |
|---|---|---|---|---|---|---|
| kenney_impact-sounds.zip (pack, not an imported clip) | https://kenney.nl/assets/impact-sounds | Kenney | Official asset-page search result states Creative Commons CC0. Recheck the included license when obtaining bytes. | CC0 does not require attribution; credit is welcome. | None | Download attempt failed; no files selected, auditioned or processed. |
| Breathing (male), sound 346932 | https://freesound.org/people/dav0r/sounds/346932/ | dav0r | Individual sound page displays Creative Commons 0 and permits commercial copying/modification. | No mandatory attribution under CC0; credit is welcome. | None | Candidate only; full download requires Freesound login. |

Do not treat this candidate table as a list of bundled assets or license verification for other files by those authors.

## 2026-12-14: first real recordings imported

69 clips are in the game, all from CC0 sources. Each source's license field was checked on its download page, and Kenney's packs were also checked in their bundled License.txt.
Sources: Kenney (Impact Sounds, RPG Audio, Interface Sounds), plus these OpenGameArt authors: qubodup, Fantozzi, rubberduck, StarNinjas, CleytonKauffman, Kresiek The Furry, mikeask, Independent.nu, Wolfgang_ and pauliuw.
Originals are kept in `ArtSource/AudioSource/Downloads/`. `ArtSource/AudioSource/process_sounds.py` (run in Blender) does the processing: trim, mono for 3D, peak/RMS normalise, low-pass for distance or glass, and equal-power loop crossfades.
The script writes the WAVs and the generated block of `sounds.csv`. The per-file list is in `AUDIO_CREDITS_IMPORTED.md`.
Clips were chosen by measurements (level, spectral centroid, noise floor, clipping), not by listening, so audition them in the Editor.
`sting` (jumpscare) is now two layered hits, `scare_hit_1/2`. Each is built in process_sounds.py from Kenney Impact Sounds (metal/plate slam pitched down, punch, bell) plus rubberduck's wood squeaks pitched up a near-semitone apart, then saturated to -0.5 dBFS. They play through `CampaignAudio.PlayScare` at full volume, and ambience and chase music duck for 2.5 s under them. `bed_rain` is processed but off, because December nights are dry; remove the `#` in sounds.csv to use it. `distant_gecko` is missing: Wikimedia refused the download (HTTP 429).

## 2026-12-19: new jump-scare sounds and locked-door sound

The scares (cue `sting`: `scare_scream_1..4`, cue `impact`: `scare_impact_1..2`) replace `scare_hit_1/2`. `process_sounds.py` layers them from the downloads below. All four are CC0, as stated on their OpenGameArt pages on 2026-12-19. They were judged by measurement (attack, level), not by listening.

| Folder in `ArtSource/AudioSource/Downloads/` | File | Author | Page |
|---|---|---|---|
| oga_horrorhit | horror_hit_soundpack_1.zip | psychhead_ | https://opengameart.org/content/horror-hit-soundpack-1 |
| oga_jumpscare | jumpscare.wav | Orcblood Finegold | https://opengameart.org/content/jumpscare-sound |
| oga_horrorsfx | horror_sfx.zip | TinyWorlds | https://opengameart.org/content/horror-sfx |
| oga_creature | 80-CC0-creature-SFX_0.zip | rubberduck | https://opengameart.org/content/80-cc0-creature-sfx |

`door_locked_rattle` (cue `door_locked`) is made from `lock_door.mp3`, a file the owner supplied. **Its origin and licence are not known. Confirm them before the game is released.**

## 2026-12-20: being seen, the kill and the ending

Five files downloaded from OpenGameArt with the owner's approval. All are CC0.

| Folder in `ArtSource/AudioSource/Downloads/` | File | Author | Page |
|---|---|---|---|
| oga_vinrax | scream_horror1_0.mp3 | Vinrax | https://opengameart.org/content/horror-scream1 |
| oga_ghostmoans | qubodup-GhostMoans.zip | qubodup | https://opengameart.org/content/ghost-monster-voice-moaning-growling |
| oga_bones | deep_breaks.zip | Zane Little Music | https://opengameart.org/content/deep-bone-crackbreak-sfx |
| oga_heartbeat | heartbeat_fast_0.wav | bart | https://opengameart.org/content/heartbeat-sounds |
| oga_car | car1.wav | Yaroslav_Novikov | https://opengameart.org/content/car-1-1 |

The sounds were chosen by measurement (length, loudness, spectrum), not by ear.

## 2026-12-20: falling things, and no more synthesized sound

The owner asked for recordings only. Eleven WAV files were downloaded from BigSoundBank (LaSonothèque) with the owner's approval. Each download page states CC0. They replace the last three synthesized sounds (`phone_buzz`, `car_idle` and the scrape in `chair_drag`) and give each falling thing and the slamming door its own sound. `process_sounds.py` cuts, pitches and layers them and adds a corridor reverb. They were judged by measurement, not by ear.

| Folder in `ArtSource/AudioSource/Downloads/` | Title | Author | Page | Cue |
|---|---|---|---|---|
| bsb_phone | Mobile phone vibrator #2 | Joseph Sardin | https://bigsoundbank.com/mobile-phone-vibrator-2-s0023.html | phone_buzz |
| bsb_diesel | Big diesel engine | Joseph Sardin | https://bigsoundbank.com/big-diesel-engine-s0967.html | car_idle |
| bsb_chair | Chair | Joseph Sardin | https://bigsoundbank.com/chair-s0666.html | chair_drag |
| bsb_steelbars | Fall 2 sheet steel bars #3 | Joseph Sardin | https://bigsoundbank.com/fall-2-sheet-steel-bars-3-s1778.html | fan_crash |
| bsb_metalgrind | Small metal grinding #1 | DavidGreck | https://bigsoundbank.com/small-metal-grinding-1-s0322.html | fan_creak |
| bsb_metalbin | Metal trash can | Joseph Sardin | https://bigsoundbank.com/metal-trash-can-s1266.html | bin_fall |
| bsb_plasticcup | Plastic cup falling | Joseph Sardin | https://bigsoundbank.com/plastic-cup-falling-s0630.html | bottle_fall |
| bsb_plastictube | Plastic tube | cecilegatina | https://bigsoundbank.com/plastic-tube-s0628.html | bottle_fall, clock_fall |
| bsb_canvasbag | Canvas bag on floor | Joseph Sardin | https://bigsoundbank.com/canvas-bag-on-floor-s0576.html | carton_fall |
| bsb_doorslam4 | Door Slamming #4 | Joseph Sardin | https://bigsoundbank.com/door-slamming-4-s1501.html | door_slam |
| bsb_doorslam3 | Door Slamming #3 | Joseph Sardin | https://bigsoundbank.com/door-slamming-3-s1339.html | door_slam |

## 2026-12-21: knocking

The owner asked for a frightening knock on a door of floor 2. Three WAV files were downloaded from BigSoundBank (LaSonothèque) with the owner's approval. Each download page states CC0. They also replace the knocks that had been put together from single Kenney impacts. They were judged by measurement, not by ear.

| Folder in `ArtSource/AudioSource/Downloads/` | Title | Author | Page | Cue |
|---|---|---|---|---|
| bsb_knock_light_door | Knock on a light door | Joseph Sardin | https://bigsoundbank.com/knock-on-a-light-door-s0374.html | knock, knock_slow, knock_once, door_hammer |
| bsb_knock_glass_french | Striking at a Glass Door | Joseph Sardin | https://bigsoundbank.com/striking-at-a-glass-door-s0198.html | door_hammer |
| bsb_knock_glass_2 | Knock on a Glass Door #2 | DavidGreck | https://bigsoundbank.com/knock-on-the-glass-door-2-s0320.html | glass_tap |

## 2026-12-21: music

Two pieces supplied by the owner, made with a music generator from the prompts in `ArtSource/Prompts/MUSIC.md`: `music_title.mp3` (cue `music_title`, the title, looped) and `music_ending.mp3` (cue `music_ending`, the end and the credits, played once). The originals are in `ArtSource/AudioSource/Music/`. **Which generator and which plan are not recorded. Confirm that the plan allows use in a game that is sold before the game is released.** Levels and the loop were set by measurement, not by ear.

## Integration

2026-12-14: the steps below are now automated. List each file in `Assets/_Game/Audio/Imported/sounds.csv` and run
**AFTER HOURS > Audio > Import Sounds From sounds.csv** (see `SOUND_GUIDE_TH.md`). Credits for used files are written to
`AUDIO_CREDITS_IMPORTED.md`. Several files may share a cue (random variants); `bed_*` cues loop as extra ambience and
`distant_*` cues play occasionally from outside the building. Licenses marked non-commercial are refused.

Manual steps (still valid):

1. Obtain an audio file and verify its own license, including commercial use and attribution.
2. Place it under `Assets/_Game/Audio/Imported/`.
3. Open `Assets/_Game/Resources/HorrorAudioLibrary.asset` (created by Apply Overhaul).
4. Add an Entry with cue, AudioClip, source URL, author, exact license and `licenseVerified=true` only after checking that file.
5. Audition, inspect waveform/clipping, trim, normalize conservatively and prepare seamless loops where needed before replacing the fallback.
6. Update this document with actual filenames and actual processing performed.

Cue hooks: `hum`, `fan`, `breath`, `step`, `stairs`, `knock`, `chair`, `door`, `sting`, `pickup`, `milestone`, `click`. These preserve existing horror-event calls. Imported breathing and footsteps remain positional. A finite voice pool limits simultaneous emitters.

The library also accepts an AudioMixer and SFX / Ambience / Ghost groups. Apply Overhaul attempts native mixer authoring through guarded Unity 6000.6 editor signatures checked in the installed UnityEditor assembly. Inspect `Logs/AudioIntegrationStatus.txt` after running the menu. Asset creation/routing still requires Editor verification. If the adapter is unavailable, source-category gains remain operational and a mixer may be assigned manually.

Master, SFX, Ambience and Ghost sliders are independent. Default category volume uses source gains; enable `useExposedMixerParameters` only when the assigned mixer exposes SFXVol / AmbienceVol / GhostVol, to avoid applying category attenuation twice.

2026-11-22 follow-up: workstation network access to Kenney failed (socket permission denied). No new recordings were acquired or processed. The fan is positioned at the recovery terminal.
Additional verified clip slots consumed at runtime: night_ambience, chase_tension, door_open, door_close, ghost_heavy_breath, ghost_patrol_breath, ghost_run, ghost_distant_step and ghost_close_step. Unassigned slots use a similar recording, or stay silent.

## 2026-12-21: menus, keys and paper

Nine WAV files were downloaded from BigSoundBank (LaSonothèque) with the owner's approval. Each download page states CC0. They give the menus, the lock, the server keypad, the phone and the papers their own recorded sounds, and replace Kenney's designed `confirmation_004` (cue `milestone`). `process_sounds.py` cuts, pitches and filters them. They were judged by measurement, not by ear.

| Folder in `ArtSource/AudioSource/Downloads/` | Title | Author | Page | Cue |
|---|---|---|---|---|
| bsb_switch5 | Switch #5 | DavidGreck | https://bigsoundbank.com/switch-5-s0321.html | ui_move |
| bsb_oldswitch | Old switch | Joseph Sardin | https://bigsoundbank.com/old-switch-s0540.html | ui_press |
| bsb_desklamp | Switch, desk lamp | Joseph Sardin | https://bigsoundbank.com/switch-desk-lamp-s0036.html | ui_back, ui_toggle |
| bsb_rotary | Rotary dial #1 | Joseph Sardin | https://bigsoundbank.com/rotary-dial-1-s3306.html | ui_slide, lock_wheel |
| bsb_biglock | Lock and big key | Joseph Sardin | https://bigsoundbank.com/lock-and-big-key-s0378.html | ui_start |
| bsb_cassette | Cassette player, play | Joseph Sardin | https://bigsoundbank.com/cassette-player-play-s0565.html | panel_start |
| bsb_paper | Paper | Joseph Sardin | https://bigsoundbank.com/paper-s0785.html | paper |
| bsb_mobilekey | Mobile key | Joseph Sardin | https://bigsoundbank.com/mobile-key-s0176.html | key_press |
| bsb_bronzebell | Bronze bell #1 | Pierre SIBANARCO | https://bigsoundbank.com/bronze-bell-1-s2703.html | milestone |
