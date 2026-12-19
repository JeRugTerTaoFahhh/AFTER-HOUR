# Reference board — Thai university objects

Purpose: real-world sizes and looks for the props in AFTER HOURS, so models are built from facts rather than guesses.

**Copyright rule.** These are links and notes only.
- Use the photos behind the links to understand an object. Do not copy, trace, edit or import them into the game.
- Build every asset fresh: script, Handmade slot, or CC0 scans.
- No real brand names, logos or institution marks may appear on any asset.

## How to read this file

**Sources**
- Dimensions come from Thai retail spec sheets (linked).
- "Typical look" lines without a link are general knowledge of Thai campuses. Confirm them against photos before modelling details.

**Game sizes**
- Measured on 2026-12-17 from `Assets/_Game/Art/Props/*.fbx`.
- W = across the front, D = depth, H = height, in cm.
- Overall bounds include hanging parts.

**Priority**
- **H** = visibly wrong now.
- **M** = would add Thai authenticity.
- **L** = fine; polish only.

## Summary

| # | Object (Thai) | Real size (cm) | Game size (cm) | Verdict | Prio |
|---|---|---|---|---|---|
| 1 | Steel office desk (โต๊ะทำงานเหล็ก 5 ฟุต) | 159 × 79 × 74 | `SteelDesk` 158 × 79 × 74 | **Fixed 2026-12-18** (was 200 × 95 × 79; drawers rendered as glass) | done |
| 2 | Wall air conditioner (แอร์ติดผนัง 12,000 BTU) | 77–89 × 20–23 × 29–35 | `WallAC` body 82 × 21.5 × 30, plus duct | **Fixed 2026-12-18** (was 92 wide, concrete-like finish) | done |
| 3 | Classroom door leaf (ประตูห้องเรียน) | single leaf 90 × 200, 3.2–3.5 thick | `ClassDoor` leaf 119 × 219 × 4.5 | Leaf is oversized for one leaf; verify against photos | M |
| 4 | Ceiling fans (พัดลมเพดาน / พัดลมโคจร) | orbit fan 16″ (40.6 blade) | `CeilingFan` 125 span, 3 blades; `WallFan` 40 | Orbit fans are missing and very common in Thai rooms | M |
| 5 | Building shell (ทางเดิน อาคารเรียน) | — | — | Breeze blocks and glass louvre windows are missing | M |
| 6 | Notice board (บอร์ดประชาสัมพันธ์) | 90 × 120 common; larger exist | `NoticeBoard` 183 × 103 × 3.3 | Fine; felt colour and frame to check | L |
| 7 | 4-drawer filing cabinet (ตู้เอกสารเหล็ก 4 ลิ้นชัก) | 46.6–47 × 60–61.4 × 132–132.5 | `FilingCabinet` 47 × 65 × 132 | Matches (depth +4) | L |
| 8 | Teacher desk (โต๊ะอาจารย์) | 150–159 × 75–79 × 74–75 | `TeacherDesk` 160 × 80 × 76 | Matches | L |
| 9 | Lecture chair with tablet (เก้าอี้เลคเชอร์) | seat 40–46 W, 42–63 D; overall 76–100 H | `LectureChair` 55 × 68 × 88 | Matches | L |
| 10 | Whiteboard (ไวท์บอร์ด) | 120 × 240 panels | `Whiteboard480/400` 483/403 × 125 | Matches (two panels joined) | L |
| 11 | Wall shrine shelf (หิ้งพระติดผนัง) | 60 × 30 × 8 shelf | `ShrineShelf` 60 × 34 (shelf) | Matches; statue replaced 2026-12-17 | L |
| 12 | Drinking-water station (ตู้ทำน้ำเย็นสแตนเลส / ที่ดื่มน้ำ) | no spec found | `WaterCooler` 166 × 50 × 123 | Unverified; preview render is broken (camera inside the model) | M |
| 13 | Toilets (ห้องน้ำ) | — | rooms are locked, no interior | Only matters if the toilets ever open | — |

## Details

### 1. Steel office desk — **H**
- **Real:**
  - Lucky World DX-52-33: 159.2 × 79.2 × 74 cm. [HomePro: steel desk listing](https://www.homepro.co.th/p/121715)
  - Comparable 150 cm wooden desks: 150 × 75 × 75. [HomePro NT-150D](https://www.homepro.co.th/p/888184000155)
- **Typical look:**
  - Grey or cream baked-enamel steel.
  - Pedestal of 3 drawers on one or both sides, with a lock on the top drawer.
  - Laminate or glass top, often with a sheet of glass over papers and photos.
  - Chrome strip handles.
- **Game:**
  - `SteelDesk` uses the Poly Haven `metal_office_desk` scan at scale 1.0, which gives 200 × 95 × 79.
  - It sits in the F5 office (FullGameBuilder `DepartmentOffice`).
- **Done (2026-12-18):**
  - `scanned()` takes a per-axis scale; the desk uses `(.79, .835, .94)` → 158 × 79 × 74.
  - FullGameBuilder collider is now 1.58 × .74 × .79, and the items on the desk sit at y .741.
  - Found on the way: `scan_finish()` turned every mesh after the first of a scan into glass (the desk drawers, the broom
    bristles, pens, stapler, notepads, breaker switches, plant parts). Fixed; only the wall clock's real glass cover is left.
    The pens are now stood in their cup (`pens_in_cup`) and the stapler's loose staple strip is dropped.

### 2. Wall air conditioner — **H**
- **Real (12,000 BTU indoor units):**
  - Carrier 42TVDA013B: 77 × 22.5 × 28.8 cm. [HomePro](https://www.homepro.co.th/p/1285138)
  - Samsung AR80F12: 82 × 21.5 × 34.5. [HomePro](https://www.homepro.co.th/p/1284052)
  - AUX ASW-13: 82.7 × 20 × 29.9. [HomePro](https://www.homepro.co.th/p/1322032)
  - Samsung AR70H12: 88.9 × 23 × 29.9. [HomePro](https://www.homepro.co.th/p/1312303)
- **Typical look:**
  - Glossy off-white ABS body with fine intake slots across the top.
  - A flat front panel and a small display window (unlit or with a blue/green LED).
  - A swing flap underneath.
  - A white PVC drain pipe and an insulated copper line running down the wall in a white trunking duct.
  - Yellowed with age, and dust streaks under the outlet.
- **Game:**
  - `WallAC` is 92 wide.
  - The `PlasticWhite` finish renders blotchy grey, like concrete (see `ArtSource/Blender/Props/Prop_WallAC.png`).
- **Done (2026-12-18):**
  - Body 82 × 21.5 × 30, with top intake slats, a panel seam and a short PVC trunking duct into the wall beside it.
  - Pale plastics (`PlasticWhite`, `Ceramic`) in `prop_textures.py` lost the mid-size blotches. They now have a broad
    yellow cast and faint smears. This changes every white-plastic prop slightly (switches, conduit, fans, signs).
  - `Gilt` (shrine statue, lotus, incense pot) now has its own `gilt` kind: one even warm gold with tiny leaf flecks.
    It has no brush streaks or smear patches, and fingerprints show only in the shine.

### 3. Classroom door — M
- **Real:**
  - Retail single leaves are 90 × 200 cm, 3.2–3.5 cm thick. [HomePro 90×200 doors](https://www.homepro.co.th/p/1229166), [N999 NARA-02](https://www.homepro.co.th/p/1282028)
  - These listings do not cover classroom doors with louvres or glass.
- **Typical look (verify):**
  - Thai classroom doors are often either a pair of leaves, or a wide single leaf with a vision panel.
  - Older buildings use timber doors with louvres (บานเกล็ด) or a glass panel, painted or varnished.
  - Kick marks at the bottom, a sliding bolt, and a padlock hasp.
- **Game:**
  - `ClassDoor` is a single 119 × 219 leaf with a 36 × 62 vision panel.
- **Action:**
  - Decide from photos: either a pair of 0.6 m leaves, or a 1.0 m leaf plus a fixed side panel.
  - Consider louvres in the lower panel.
  - Before changing anything, run `DoorSwingCheck` and the walk check, because door width affects AI navigation and the walk route.

### 4. Fans — M
- **Real:**
  - Ceiling-mounted orbit fans with 16″ blades and a rotating cage, 50–53 W. [Mitsubishi CY16-GA](https://www.homepro.co.th/p/1166363), [Accord AC16-40CS](https://www.homepro.co.th/p/888113000098), [Lovestar 1671 "Orbit Fan"](https://www.homepro.co.th/p/888153700010)
- **Typical look:**
  - Classrooms without air conditioning have 2–4 orbit fans on the ceiling, or wall fans on the side walls.
  - A wall speed switch sits by the door.
  - The grilles are dusty.
- **Game:** `CeilingFan` (3-blade, about 49″) and `WallFan` already exist.
- **Action:**
  - Model an `OrbitFan` with a motor head, a round cage about 45 cm across, a mounting plate and a short rod.
  - Mix it into non-air-conditioned rooms.
  - Its slow rotation is a cheap, eerie motion at night.

### 5. Building shell (corridors, stairs) — M
- **Sources:**
  - Breeze-block (อิฐช่องลม) history and use for ventilation and light in Thai buildings. [TCI journal article](https://so02.tci-thaijo.org/index.php/Jadc/article/download/261399/179829/1113764)
  - There is no specific source for university corridors; this needs photos.
- **Typical look (verify):**
  - Open-air or semi-open corridors.
  - Concrete breeze-block screens at stair landings and corridor ends.
  - Glass louvre windows (หน้าต่างบานเกล็ดกระจก) with aluminium frames, some slats missing or cracked.
  - Terrazzo floors (already in the game) and a painted dado (already in the game).
  - Exposed electrical conduit along the walls.
  - T8 fluorescent fittings.
- **Action:**
  - Breeze-block panels at stair landings: they cast patterned shadows, which suits horror.
  - Glass-louvre windows on the corridor side of classrooms.
  - Surface conduit runs.
  - These are architecture changes in `FullGameBuilder` and the static surfaces, so they need a full regeneration and walk check.

### 6. Notice board — L
- **Real:**
  - 90 × 120 cork or felt boards with aluminium frames. [MEDILA cork 120×90](https://www.homepro.co.th/p/888125100473), [Robin cork 90×120, aluminium frame](https://www.central.co.th/en/robin-cork-board-90x120-cm-mkp1001853)
  - Felt boards with aluminium frames (overseas listings). [Bi-Office felt 120×90](https://www.paperstone.co.uk/meeting-presentation/notice-boards-accessories/notice-boards/bi-office-felt-noticeboard-120x90cm-aluminium-frame-grey-fa0542170/p-225120)
- **Typical look:**
  - Department corridors often have felt boards (dark blue, green or red) with aluminium frames.
  - Some have a lockable glass front.
  - Layered A4 notices, held with pins and tape.
- **Game:** `NoticeBoard` is 183 × 103. That is fine as a large department board.

### 7. Filing cabinet — L
- **Real:**
  - DECENT D-A4: 47 × 60 × 132 cm, 0.6 mm steel, key lock. [HomePro](https://www.homepro.co.th/p/888184000043)
  - Lucky World KCDX-4: 46.6 × 61.4 × 132.5. [HomePro](https://www.homepro.co.th/p/121845)
- **Game:** `FilingCabinet` is 47 × 65 × 132 and matches.

### 8. Teacher desk — L
- **Real:** 150 × 75 × 75 class. [HomePro NT-150D/75](https://www.homepro.co.th/p/888184000153)
- **Game:** `TeacherDesk` is 160 × 80 × 76 and matches.

### 9. Lecture chair — L
- **Real:**
  - DECENT C-114: overall 43 × 52 × 76; seat 40 × 42; back 43 × 24. [HomePro](https://www.homepro.co.th/p/888184000373)
  - MEDILA CH0229 (with tablet): seat 46 × 43, back 38. [HomePro](https://www.homepro.co.th/p/888125100476)
- **Game:**
  - `LectureChair` is 55 × 68 × 88: a blue PP shell, a black tube frame, a right-hand tablet and a wire book rack.
  - It matches the common Thai type (see `Prop_LectureChair.png`).

### 10. Whiteboard — L
- **Real:**
  - 120 × 240 cm is the standard panel. [Supplier catalogue](https://www.yellowpages.co.th/lp/sibplastic/catalog/keyword/กระดานไวท์บอร์ด)
  - Aluminium frame, ABS corners, pen tray. [Deli 120×180](https://www.homepro.co.th/p/888257600099)
- **Game:** `Whiteboard480/400` match two joined panels.

### 11. Wall shrine shelf — L
- **Real:** FASTTECT ST1-3060: 60 × 30 × 8 cm MDF shelf. [HomePro](https://www.homepro.co.th/p/1221870)
- **Game:**
  - `ShrineShelf` is 60 wide.
  - The statue is now the handmade `BuddhaSeated.glb` (Maravijaya, about 19 cm).

### 12. Drinking-water station — M
- **Real:**
  - No dimensioned spec was found. Listings for stainless 2-tap units exist but give no size. [LINE shop listing](https://page.line.me/edi3132e/showcase/1439167255815448)
- **Typical look (verify):**
  - Schools and faculties use a stainless-steel trough station with 3–6 push taps on a counter about 80–90 cm high, with a drip trough and a filter housing beside it.
  - Offices use a bottle-top cooler instead.
- **Game:**
  - `WaterCooler` is 166 × 50 × 123.
  - Its preview camera sits inside the model (`Prop_WaterCooler.png` is a flat grey image).
- **Action:**
  - Fix the preview camera.
  - Check the tap height (about 85–95 cm) against photos.

### 13. Toilets — not in scope
- **General:** wall urinals, with or without dividers. [Wikipedia: public toilet](https://en.wikipedia.com/wiki/Rest_room)
- **Thai-specific details (verify):** a hose bidet (สายฉีดชำระ) at every WC, floor drains, wall tiles to about 1.5–2 m, a plastic dipper and a water tank in older blocks.
- **Game:** toilets are locked rooms with no interior. Revisit only if the design opens them.

### 14. Thai daily newspaper front page (หน้า 1 หนังสือพิมพ์รายวัน) — print reference
General knowledge of Thai mass-market dailies; confirm details against real front pages before copying any convention. Never reuse a real masthead, slogan, layout or photo.
- **Size:** broadsheet, about 38 × 56 cm per page, folded once across the middle for sale ("above the fold" carries masthead and headline).
- **Top block (owner review, Dec 2026):** the masthead is *small*: a compact boxed logo (wordmark plus emblem) at top left, about a quarter of the width, with the edition line and bar code in a tight box under it. Teasers sit beside it as solid colour panels (black, yellow, red) that butt together.
- **Edition line:** ปีที่ / ฉบับที่ (volume, issue with thousands separator), the full Thai date with the weekday, and the price (10 บาท for a mass daily in 2024).
- **Headlines dominate:** two or three stories each get a massive, ultra-heavy, very condensed headline that fills the column width, with lines stacked almost touching, often in single quotes ‘like this’. Typical treatments: white or yellow on a solid black, blue, red or green panel; red letters with a thin black keyline; a smaller condensed-bold kicker in a bar above. Sizes vary a lot between stories. Faces: Noto Sans Thai ExtraCondensed/Condensed Black for heads, Noto Sans Thai Looped Condensed for body (not Kanit or Sarabun).
- **Photos:** many of them. The lead photo is big, with smaller stacked photos beside it, and a person *cut out* of his ID photo (white keyline) overlapping a panel edge. Captions are short, often in reverse (white on black) bars.
- **Body:** very little of it. Short teasers in 6–8 narrow justified columns, tiny looped type, leading about 1.2, ending in a jump "(อ่านต่อหน้า 12)". There is no quiet pull-quote box and almost no white space: thin column rules, heavy box borders, flat solid colour (no pale tints, no rounded corners).
- **Fillers:** lottery results box (รางวัลที่ 1, เลขหน้า 3 ตัว, เลขท้าย 3 ตัว, เลขท้าย 2 ตัว) on draw weeks, gold price box (ทองคำแท่ง / ทองรูปพรรณ, รับซื้อ / ขายออก), a ภายในฉบับ index.
- **Bottom:** a full-width ad band in loud yellow and red (appliances, medicine, property) with prices like 9,990.- and "ผ่อน 0%".
- **Print look:** grey-beige newsprint, black text a dark grey, colour photos as a CMYK rosette (about 85–100 lpi; coarsened in the game so it survives downscaling), black-and-white photos and tint boxes as a single 45° screen, colour plates out of register by a fraction of a millimetre, heavy dot gain that plugs the shadows, show-through of the reverse page, yellowing from the edges within a year or two, ink rubbed off along the fold.
- **Game version:** preview in `ArtSource/Previews/Newspaper/` (script `newspaper_front.py`, run by `run_preview.py`).

## Suggested work order

1. SteelDesk scale (minutes).
2. WallAC size and finish, together with the Gilt/white-plastic finish clean-up.
3. OrbitFan prop.
4. Breeze blocks and glass louvres in the building shell. This needs regeneration.
5. Door leaf decision, after photos are checked.
6. WaterCooler preview fix and tap height.
