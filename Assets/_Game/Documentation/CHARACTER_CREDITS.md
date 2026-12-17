# Character credits: the professor

The professor is an original character: a fictional older Thai lecturer. He is built from these sources.

| Part | Source | License |
|---|---|---|
| Body base mesh, eyes, eyebrows, eyelashes, teeth, hair `short02`, clothes `male_casualsuit01`, shoes `shoes04`, rig `game_engine` | MakeHuman system assets, https://static.makehumancommunity.org/assets/assetpacks/makehuman_system_assets.html | CC0 |
| Skin base `onlytheghosts_old_eurasian_male` | MakeHuman Skins 02 pack, https://static.makehumancommunity.org/assets/assetpacks/skins02.html | CC0 |
| Character tool | MPFB 2.0.18, https://github.com/makehumancommunity/mpfb2 | GPL-3.0 (tool only; nothing from it ships in the game) |

All the horror touches are our own work, made in `ArtSource/Blender/build_professor.py`:
- the repainting: pallor, sunken eye sockets, clouded eyes, grey lips, tear tracks, dried blood, the shirt recoloured off-white and stained, charcoal slacks, grey hair
- the Idle, Walk and Run animations

## Rebuilding

1. Downloads are kept in `ArtSource/CharacterSource/Downloads/`. MPFB and the asset packs live in a project-local Blender user folder, `ArtSource/CharacterSource/BlenderUser`, so the normal Blender install is not touched.
2. Run:
   ```
   $env:BLENDER_USER_RESOURCES="<project>\ArtSource\CharacterSource\BlenderUser"
   & "C:\Program Files\Blender Foundation\Blender 5.3\blender.exe" -b --python ArtSource/Blender/build_professor.py -- all
   ```
   The stages are `look` (stills only), `anim` (adds motion strips) and `all` (also exports `Assets/_Game/Art/Characters/Professor/Professor.fbx`).
3. In Unity, `AfterHours.Editor.ProfessorModel` sets up the import, materials and Animator. `AfterHours.Editor.ProfessorModel.Check` renders test shots to `Logs/ProfessorCheck_*.png`. Then regenerate the campaign (Stage1 → Stage2 → walk check → Stage3).
