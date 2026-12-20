# Prop credits: scanned models and wear textures

The furniture and fittings below are real-world scans (CC0). The pipeline imports them from `ArtSource/Downloads` in
`ArtSource/Blender/build_props.py` (`scanned()`), and the wear maps feed the procedural finishes in `prop_textures.py`.
CC0 needs no attribution; it is listed here so the sources stay traceable.

| Asset | ID / source | Author | Link | License |
|---|---|---|---|---|
| Plastic Monobloc Chair 01 | plastic_monobloc_chair_01 | Kuutti Siitonen | https://polyhaven.com/a/plastic_monobloc_chair_01 | CC0 |
| School Chair 01 | SchoolChair_01 | Ethan Place | https://polyhaven.com/a/SchoolChair_01 | CC0 |
| Metal Office Desk | metal_office_desk | Ulan Cabanilla | https://polyhaven.com/a/metal_office_desk | CC0 |
| Wall Clock | wall_clock | PierreB3D | https://polyhaven.com/a/wall_clock | CC0 |
| Fire Alarm | fire_alarm | Slinc | https://polyhaven.com/a/fire_alarm | CC0 |
| Wet Floor Sign 01 | WetFloorSign_01 | Fran Calvente | https://polyhaven.com/a/WetFloorSign_01 | CC0 |
| Cardboard Box 01 | cardboard_box_01 | Rahul Chaudhary | https://polyhaven.com/a/cardboard_box_01 | CC0 |
| Plastic Crate 01 | plastic_crate_01 | PierreB3D | https://polyhaven.com/a/plastic_crate_01 | CC0 |
| Plastic Bottle Gallon | plastic_bottle_gallon | Rahul Chaudhary | https://polyhaven.com/a/plastic_bottle_gallon | CC0 |
| Trashbag | trashbag | Benny Weimer | https://polyhaven.com/a/trashbag | CC0 |
| Plastic Broom | plastic_broom | L | https://polyhaven.com/a/plastic_broom | CC0 |
| Clipboard | clipboard | ProgrammerOnCoffee | https://polyhaven.com/a/clipboard | CC0 |
| Office Notepads | office_notepads | Ulan Cabanilla | https://polyhaven.com/a/office_notepads | CC0 |
| Stationery Supplies | stationery_supplies | Mateusz Sadek | https://polyhaven.com/a/stationery_supplies | CC0 |
| Vintage Stapler | vintage_stapler | Mateusz Sadek | https://polyhaven.com/a/vintage_stapler | CC0 |
| Binder Notebook | binder_notebook | DaDrood | https://polyhaven.com/a/binder_notebook | CC0 |
| Worn Metal Rack | worn_metal_rack | Luca B | https://polyhaven.com/a/worn_metal_rack | CC0 |
| Potted Plant 02 | potted_plant_02 | Rico Cilliers | https://polyhaven.com/a/potted_plant_02 | CC0 |
| Multi Cleaner Bottle | multi_cleaner_bottle | James Ray Cock | https://polyhaven.com/a/multi_cleaner_bottle | CC0 |
| Bleach Bottle | bleach_bottle | James Ray Cock | https://polyhaven.com/a/bleach_bottle | CC0 |
| Projector Screen | projector_screen | PeterM | https://polyhaven.com/a/projector_screen | CC0 |
| Power Box 01 | power_box_01 | Rico Cilliers, Yann Kervran | https://polyhaven.com/a/power_box_01 | CC0 |
| Wood Table Worn | wood_table_worn | Dimitrios Savva, Rico Cilliers | https://polyhaven.com/a/wood_table_worn | CC0 |
| Plywood | plywood | Rob Tuytel | https://polyhaven.com/a/plywood | CC0 |
| PaintedMetal012 | ambientCG | Lennart Demes | https://ambientcg.com/a/PaintedMetal012 | CC0 |
| SurfaceImperfections003 | ambientCG | Lennart Demes | https://ambientcg.com/a/SurfaceImperfections003 | CC0 |
| Scratches005 | ambientCG | Lennart Demes | https://ambientcg.com/a/Scratches005 | CC0 |
| Fingerprints002 | ambientCG | Lennart Demes | https://ambientcg.com/a/Fingerprints002 | CC0 |
| Smear008 | ambientCG | Lennart Demes | https://ambientcg.com/a/Smear008 | CC0 |


## Meshy AI generations (owner's own account, Private licence)

Generated 2026-12-18 on meshy.ai by the project owner (Nano Banana Pro image, then Image to 3D with Meshy 7.5,
Ultra 2K, texture on). Private licence: the owner holds the rights; no attribution is required. Prompts described
generic, unbranded objects only. Raw downloads stay in `ArtSource/Downloads/Meshy/` (git-ignored); the reduced,
real-size copies are made by `ArtSource/Blender/meshy_prep.py` into `ArtSource/Meshy/<Name>/`.

| Model | Output | Raw tris -> game tris | Real size |
|---|---|---|---|
| Seated Buddha, Maravijaya, worn gilt | ArtSource/Meshy/BuddhaMeshy/BuddhaMeshy.glb | 1,117,628 -> 20,000 | 19 cm tall |
| Marigold and jasmine garland with rose tassel | ArtSource/Meshy/MarigoldGarland/MarigoldGarland.glb | 7,931,424 -> 20,000 | 42 cm long |
| Steel tray with bananas and oranges | ArtSource/Meshy/FruitOffering/FruitOffering.glb | 1,224,342 -> 15,000 | 30 cm across |

Generated 2026-12-20 on the same account and licence, from pictures made there from generic, unbranded prompts. These are rebuilt
light, with the colour, roughness and shape of the raw model baked on (`rebake` in `meshy_prep.py`).

| Model | Output | Raw tris -> game tris | Real size |
|---|---|---|---|
| Used canvas backpack (navy; grey made from it) | ArtSource/Meshy/StudentBackpack/StudentBackpack.glb | 2,016,346 -> 5,000 | 46 cm tall |
| Worn office swivel chair | ArtSource/Meshy/WornOfficeChair/WornOfficeChair.glb | 798,004 -> 7,000 | 98 cm tall |
| Neglected snake plant in a dirty pot | ArtSource/Meshy/NeglectedPlant/NeglectedPlant.glb | 1,069,512 -> 6,000 | 62 cm tall |
| Grimy mop bucket with wringer and mop | ArtSource/Meshy/GrimyMopBucket/GrimyMopBucket.glb | 1,594,502 -> 8,000 | 86 cm tall |
| Faded plastic stool (red; blue made from it) | ArtSource/Meshy/FadedStool/FadedStool.glb | 1,080,204 -> 3,000 | 45 cm tall |
| Waste bin with liner and rubbish | ArtSource/Meshy/FullWasteBin/FullWasteBin.glb | 1,822,014 -> 5,000 | 50 cm tall |
| Offering tray for the dead | ArtSource/Meshy/OfferingTray/OfferingTray.glb | 2,334,132 -> 8,000 | 42 cm across |
| Worn black leather shoes | ArtSource/Meshy/LeatherShoes/LeatherShoes.glb | 2,271,462 -> 5,000 | 30 cm long |

Generated 2026-12-20 the same way for the road in the ending (132 credits together):

| Model | File | Triangles | Real size |
|---|---|---|---|
| Old small motorcycle with basket (red; blue made from it) | ArtSource/Meshy/OldScooter/OldScooter.glb | 2,078,300 -> 14,000 | 102 cm tall |
| Weathered spirit house with garlands | ArtSource/Meshy/SpiritHouse/SpiritHouse.glb | 1,273,702 -> 8,000 | 215 cm tall |
| Street food cart under a tarpaulin | ArtSource/Meshy/FoodCart/FoodCart.glb | 2,798,788 -> 8,000 | 175 cm tall |

## Fonts (SIL Open Font License 1.1)

Fonts are used only to draw lettering into print images (`ArtSource/Blender/prints.py` and previews); no font file ships in the game, except Sarabun Regular and Bold: the puzzle screens use them (`Assets/_Game/Resources/Fonts`, licence text beside them).
Licence texts sit beside the fonts in `ArtSource/Fonts/OFL_*.txt`. Downloaded zips stay in `ArtSource/Downloads/notofonts/`.

| Font | Files in ArtSource/Fonts | Source | Licence |
|---|---|---|---|
| Sarabun | Sarabun-Regular, Sarabun-Bold | Cadson Demak, Google Fonts | OFL 1.1 |
| Kanit | Kanit-Bold | Cadson Demak, Google Fonts | OFL 1.1 |
| Sriracha, Mali | Sriracha-Regular, Mali-Regular | Cadson Demak, Google Fonts | OFL 1.1 |
| Noto Sans Thai v2.002 | NotoSansThai-{ExtraCondensedBlack, ExtraCondensedBold, CondensedBlack, CondensedBold, SemiCondensedBold} | The Noto Project Authors, https://github.com/notofonts/thai (downloaded 2026-12-18) | OFL 1.1 |
| Noto Sans Thai Looped v2.000 | NotoSansThaiLooped-{Condensed, CondensedBold, SemiCondensed, SemiCondensedBold} | The Noto Project Authors, https://github.com/notofonts/thai (downloaded 2026-12-18) | OFL 1.1 |

## Newspaper (F5)

- Front page: AI-generated picture supplied by the project owner (`ArtSource/Handmade/src/newspaper_reference.webp`), straightened and used as the page texture.
- Back page and 3D model: made for this project (Noto Thai fonts, see above).
