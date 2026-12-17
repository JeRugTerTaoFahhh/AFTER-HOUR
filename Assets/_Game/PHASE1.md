# AFTER HOURS — Phase 1

## Open and play

1. Wait for Unity to finish compiling.
2. Select AFTER HOURS > Build Phase 1 Vertical Slice.
3. Save any existing scene when prompted. The builder creates a new uniquely named scene and navigation asset; existing scenes are retained.
4. Press Play. Approach the office doorway and press E to open it.
5. Read the white paper on the desk with E. After four seconds the professor enters.
6. Aim at the desk and press E to hide before the professor sees you.
7. Wait for the departure message, leave hiding with E, then interact with the green exit at the left end of the corridor.

Controls: WASD, mouse, Shift run, Ctrl crouch, E interact, F flashlight, Esc release cursor/freeze movement, R retry after capture/completion.

Microphone is OFF by default. M starts a three-second quiet calibration. M again releases the microphone. Adjust sensitivity using the slider with the cursor released. V is an alternate noise input. Audio samples are read locally and never written or transmitted by these scripts.

## Implemented source

- SlicePlayer: CharacterController, input system, raycast interaction, hiding, flashlight.
- SliceInteractable: rotating door, document, hiding and completion interactions.
- SliceGhost: NavMesh patrol, 90-degree vision, 1.5-second detection, chase, last-known-position search and scripted departure.
- SliceMicrophone: RMS level, calibration, adjustable sensitivity, sustained noise threshold and alternate input.
- SliceSession: H07 encounter, instructions, capture and restart/completion.
- PhaseOneBuilder: modular greybox, lights, dynamic-door carving, baked navigation and scene saving.

## Placeholders and limits

This is a concept greybox with a 30m corridor and a 16 x 6.3m office, not a reproduction of the supplied architectural floor plans. Professor is a capsule; no authored animation, footsteps, breathing, phone mesh or recorded audio yet. Lighting uses simple point lights and flashlight. HUD is English IMGUI for the initial test. No checkpoint persistence or full inventory yet. Microphone permission/device failures require testing on the target PC.

## Verification status

Source files created. Runtime and Editor projects compiled successfully with dotnet build (zero errors/warnings). Editor connection from the agent is blocked by socket permissions (10013). Scene generation and gameplay have NOT been verified in Play Mode.

## Manual acceptance checklist

- Builder completes with no Console errors and saved scene reopens with valid NavMesh.
- Movement respects floors, walls and desk; crouching cannot stand through desk.
- Door opens and closes; agent routes through the doorway.
- Record triggers only once; professor arrives after warning.
- Hiding unseen avoids visual detection; hiding in sight does not erase detection.
- Sprinting attracts professor; crouching is quiet.
- Detection delay allows reaction; loss of sight causes last-position search.
- Microphone calibration ignores baseline noise; sustained loudness/V attracts professor.
- No-device and microphone-off play works.
- Professor leaves; corridor exit completes the slice; capture/completion R restarts.

Next: validate this checklist in Unity, then add positional encounter audio and replace placeholder visuals before expanding the building.
