# พรอมต์ UI ของเกม

คัดลอกทีละกล่องไปวางในโปรแกรมสร้างภาพได้เลย แต่ละกล่องครบในตัวเอง

## แนวคิด: UI คือของบนโต๊ะอาจารย์ที่ยังเช็คชื่ออยู่

ทุกหน้าจอเป็นของจริงที่ถูกไฟฉายส่องในความมืด ไม่ใช่กรอบสี่เหลี่ยมกับปุ่มแบบเว็บ

- เมนูหลักคือตึกตอนกลางคืน
- หน้าหยุดเกมคือคลิปบอร์ด
- หน้าตายคือใบเช็คชื่อที่ชื่อคุณถูกติ๊กแล้ว

## วิธีใช้

1. **ภาพต้องไม่มีตัวหนังสือ** (ยกเว้นข้อ 2 โลโก้) ผมจะใส่ตัวหนังสือในเกมให้ เพราะปุ่มกับตัวเลขต้องเปลี่ยนได้ และภาษาไทยจะไม่สะกดผิด
2. **ทำข้อ 1 ก่อน** ถ้าชอบ ให้แนบภาพนั้นไปกับข้อต่อๆ ไป แล้วเติมว่า `Match the lighting, colour and grain of the attached image` ทั้งชุดจะเข้ากัน
3. ภาพเต็มจอใช้ 16:9 ขนาดใหญ่สุด อย่างน้อย 1920 x 1080
4. ข้อ 8 ถึง 12 ต้องเป็น**พื้นดำสนิท** ผมจะตัดพื้นออกให้ ถ้าโปรแกรมทำพื้นโปร่งใสได้ก็ใช้แบบนั้นได้
5. วางไฟล์ไว้ใน `ArtSource/Papers/UI/`

## รายการทั้งหมด

| ข้อ | ไฟล์ | หน้าจอ | สัดส่วน |
|---|---|---|---|
| 1 | `UI_Title.png` | เมนูหลัก | 16:9 |
| 2 | `UI_Logo.png` | ชื่อเกม | 3:1 หรือ 16:9 |
| 3 | `UI_Pause.png` | หยุดเกม และตั้งค่า | 16:9 |
| 4 | `UI_Inventory.png` | กระเป๋า และเอกสารที่เก็บ | 16:9 |
| 5 | `UI_Dead.png` | โดนเจอตัว | 16:9 |
| 6 | `UI_Description.png` | หน้าคำอธิบายตอนกด E | 16:9 |
| 7 | `UI_Credits.png` | เครดิตจบเกม | 16:9 |
| 8 | `UI_Buttons.png` | แถบปุ่ม ปกติ / ชี้ / กดไม่ได้ | 16:9 |
| 9 | `UI_Controls.png` | ตัวเลื่อนเสียง และช่องติ๊ก | 16:9 |
| 10 | `UI_Keycaps.png` | ปุ่มคีย์บอร์ดบอกวิธีกด | 16:9 |
| 11 | `UI_Icons.png` | ไอคอนระหว่างเล่น | 4:3 |
| 12 | `UI_Mic.png` | มาตรวัดเสียงไมค์ | 16:9 |
| 13 | `UI_PhoneWallpaper.png` | พื้นหลังโทรศัพท์ | 9:19.5 หรือ 9:16 |
| 14 | `UI_PhoneMessages.png` | หน้าข้อความ | 9:19.5 หรือ 9:16 |

**ไม่ได้รวมหน้าล็อกตู้กุญแจกับแผงเบรกเกอร์** สองหน้านี้มีล้อตัวเลข เข็ม และสวิตช์ที่ขยับทีละเฟรมจากโมเดล 3 มิติ ภาพนิ่งแทนไม่ได้ ส่วนจุดเล็งกลางจอกับแสงมืดขอบจอเป็นโค้ด ไม่ต้องใช้ภาพ

## 1. เมนูหลัก

- ชื่อไฟล์: `UI_Title.png`
- เมนูกับชื่อเกมจะอยู่ฝั่งซ้าย จึงต้องมืดและโล่ง

```text
Create a photorealistic night photograph for the title screen of a grounded Thai horror game, landscape 16:9.

Scene: an ordinary five-storey Thai university engineering building from the 1980s, seen from its empty car park at about three in the morning, after rain. Bare concrete with water stains, long open corridors with plain railings, rusty window grilles, old air-conditioner units, tangled cables. Every window is dark except one on the fourth floor, where a weak, greenish fluorescent tube is burning. In that window stands a barely visible, still, dark human silhouette, small enough to be missed at first glance.
Foreground: wet cracked concrete with a faint reflection of the lit window, one parked old motorcycle at the far right edge.

Composition: the building stands in the right half of the picture. The left 45 percent is almost black, empty night with a trace of tree shapes, and must stay free of detail because the menu goes there.
Camera: handheld phone or cheap compact camera at eye level, slight sensor noise, no wide-angle drama, no fog, no moon, no lightning, no blood.

Look: a real photograph, not concept art. Very dark, natural and slightly underexposed, muted cold green-grey colours, deep blacks, real sensor grain, real dirt and wear. No colour grading glow, no film-poster drama, no perfectly clean surfaces.
No real place, person, logo or brand. No watermark. Highest resolution available.
```

## 2. ชื่อเกม

- ชื่อไฟล์: `UI_Logo.png`
- ข้อเดียวที่มีตัวหนังสือ

```text
Create a game title as white lettering on a perfectly flat pure black (#000000) background, landscape.

Text, on one line, exactly: "AFTER HOURS"
Style: plain, tall, condensed sans-serif capitals like the lettering on an old office sign, wide even spacing. It looks as if it had been photocopied many times: slightly uneven edges, tiny specks missing from the strokes, one faint horizontal streak where the toner ran out. The last letter S is a little more worn than the others.
Strictly front-on, centred, filling about 80 percent of the width.
No other words, no icon, no frame, no glow, no 3D effect, no blood, no drips, no scratches made to look scary, no gradient, no colour. No watermark. Highest resolution available.
```

## 3. หยุดเกม และตั้งค่า

- ชื่อไฟล์: `UI_Pause.png`
- กระดาษกลางภาพต้องว่าง เพราะต้องใส่ปุ่ม 3 ปุ่ม ช่องติ๊ก 2 ช่อง และตัวเลื่อน 6 ตัว

```text
Create a photorealistic top-down photograph for the pause screen of a grounded Thai horror game, landscape 16:9.

Scene: an old brown hardboard clipboard with a worn steel clip, lying on a scratched grey steel office desk in a dark room, lit only by a hand torch from the upper left. On it is one completely blank sheet of slightly yellowed office paper with soft creases and a faint coffee ring near one corner.
Around it, at the edges of the picture and half lost in the dark: a red ballpoint pen, a rubber band, a few staples, the corner of a ring binder.

Composition: camera exactly straight down, no perspective. The clipboard is centred and upright. The blank sheet is wide, covering the middle 60 percent of the picture width and 90 percent of its height, evenly lit so that dark text on it will be easy to read. The outer edges fall off to near black.

Look: a real photograph, not concept art. Very dark, natural and slightly underexposed, muted cold green-grey colours, deep blacks, real sensor grain, real dirt and wear. No colour grading glow, no film-poster drama, no perfectly clean surfaces.
No real place, person, logo or brand. No watermark. Highest resolution available.
Absolutely no text anywhere: no letters, no numbers, no Thai or English words, no signature, no marks that look like writing.
```

## 4. กระเป๋า และเอกสารที่เก็บ

- ชื่อไฟล์: `UI_Inventory.png`
- ซ้ายวางของ ขวาวางรายชื่อเอกสาร

```text
Create a photorealistic top-down photograph for the inventory screen of a grounded Thai horror game, landscape 16:9.

Scene: the open inside of a student's worn black canvas backpack laid flat on a dark terrazzo floor, lit only by a hand torch.
Left third: an empty shallow area of dark canvas, clear of objects, with room for four small items.
Right two thirds: one open, empty, buff-coloured cardboard file folder with bent corners and a metal paper fastener, its inside completely blank.
At the far edges, half lost in the dark: a zip, a loose shoulder strap, a coiled charging cable.

Composition: camera exactly straight down, no perspective, everything square to the frame. The empty areas are evenly lit and free of detail. The outer edges fall off to near black.

Look: a real photograph, not concept art. Very dark, natural and slightly underexposed, muted cold green-grey colours, deep blacks, real sensor grain, real dirt and wear. No colour grading glow, no film-poster drama, no perfectly clean surfaces.
No real place, person, logo or brand. No watermark. Highest resolution available.
Absolutely no text anywhere: no letters, no numbers, no Thai or English words, no signature, no marks that look like writing.
```

## 5. โดนเจอตัว

- ชื่อไฟล์: `UI_Dead.png`
- ผมจะใส่รายชื่อและคำว่า "มาเรียน" ในตารางให้ ผู้เล่นคือแถวที่เพิ่งถูกติ๊กแดง

```text
Create a photorealistic close photograph for the death screen of a grounded Thai horror game, landscape 16:9.

Scene: a class attendance sheet lying on a lecturer's old wooden desk in complete darkness, lit by one weak torch from the right. The sheet is a plain ruled table: seven rows and four columns drawn with thin black lines, every cell empty. The paper is scorched brown along its left edge and has a light dusting of black soot.
In the last column of the fifth row there is one fresh tick mark in wet red ink. The first four rows have older, dried, dark red ticks in the same column. The last two rows have none.
A red fountain pen lies beside the sheet with a small red ink drop under its nib. The very tips of two burnt, blackened fingers rest on the lower right edge of the sheet, almost lost in the shadow.

Composition: camera straight down, no perspective, the sheet square to the frame and filling the left 65 percent of the picture. The right 30 percent is nearly black and empty, because the buttons go there.
The mood is quiet and cold. No blood, no gore, no face.

Look: a real photograph, not concept art. Very dark, natural and slightly underexposed, muted cold green-grey colours, deep blacks, real sensor grain, real dirt and wear. No colour grading glow, no film-poster drama, no perfectly clean surfaces.
No real place, person, logo or brand. No watermark. Highest resolution available.
Absolutely no text anywhere: no letters, no numbers, no Thai or English words, no signature, no marks that look like writing.
```

## 6. หน้าคำอธิบายตอนกด E

- ชื่อไฟล์: `UI_Description.png`
- ต้องเรียบที่สุดในชุด เพราะมีตัวหนังสือสีอ่อนเต็มหน้า ประมาณ 14 บรรทัด

```text
Create a photorealistic flat texture photograph for the reading screen of a grounded Thai horror game, landscape 16:9.

Scene: an old dark green classroom blackboard, seen exactly front-on and filling the whole picture. It has been wiped with a dry cloth many times: only very faint, wide, cloudy smears of chalk dust remain. No writing and no ghost of writing can be made out.

Tone: very dark, close to black-green, about 5 percent brightness in the middle and darker towards the edges. Contrast is extremely low, so that pale text over the whole area is comfortable to read. No bright spot, no frame, no chalk, no hands.

Real camera grain, no illustration, no digital gradient.
Absolutely no text anywhere: no letters, no numbers, no Thai or English words, no signature, no marks that look like writing.
```

## 7. เครดิตจบเกม

- ชื่อไฟล์: `UI_Credits.png`

```text
Create a photorealistic photograph for the credits screen of a grounded Thai horror game, landscape 16:9.

Scene: a plain corridor in an ordinary old Thai university building just before sunrise, empty, cold blue light coming in along the open side. Cream wall with a blue painted lower half, terrazzo floor, closed brown wooden doors. On the wall hangs one cork notice board, almost empty: four rectangles of paler cork show where sheets of paper have been taken down, and a few drawing pins are left.
At the far end of the corridor one door stands slightly open onto complete darkness.

Composition: the notice board and the door are in the right half. The left 55 percent is a dim, plain stretch of wall without detail, because the credits text goes there. No people, no figure, no fog.

Look: a real photograph, not concept art. Very dark, natural and slightly underexposed, muted cold green-grey colours, deep blacks, real sensor grain, real dirt and wear. No colour grading glow, no film-poster drama, no perfectly clean surfaces.
No real place, person, logo or brand. No watermark. Highest resolution available.
Absolutely no text anywhere: no letters, no numbers, no Thai or English words, no signature, no marks that look like writing.
```

## 8. แถบปุ่ม 3 สถานะ

- ชื่อไฟล์: `UI_Buttons.png`
- ปุ่มตอนเมาส์ชี้ใช้ขีดปากกาแดง ไม่ใช้สีเหลือง

```text
Create a sheet of three user-interface parts for a grounded Thai horror game: three horizontal strips of old paper label, photographed exactly front-on on a perfectly flat pure black (#000000) background, landscape 16:9.

All three strips have exactly the same size and shape, about 18 times wider than they are tall, stacked one above the other with wide black gaps, centred and perfectly horizontal.
Top strip (normal): dull grey-buff paper label, slightly dirty, cleanly cut, blank.
Middle strip (selected): the same label, a little paler and cleaner, with one single uneven red ballpoint line drawn under its whole length, still inside the strip.
Bottom strip (disabled): the same label, dark, water-stained and worn almost through, clearly dimmer.

Each strip is evenly lit and has a calm, empty surface so that text can be put on it. No tape, no shadow on the background, no glow, no yellow, no orange.
Absolutely no text anywhere: no letters, no numbers, no Thai or English words, no signature, no marks that look like writing.
Photorealistic paper, not an illustration. Highest resolution available.
```

## 9. ตัวเลื่อนเสียง และช่องติ๊ก

- ชื่อไฟล์: `UI_Controls.png`

```text
Create a sheet of four separate user-interface parts for a grounded Thai horror game, photographed exactly front-on on a perfectly flat pure black (#000000) background, landscape 16:9, with wide black gaps between the parts so that each can be cut out.

1. Across the top: a long, thin, straight slot of worn grey steel, like the track of a fader on an old amplifier, about 30 times wider than it is tall, perfectly horizontal, with tiny plain tick marks along its lower edge.
2. Below it on the left: one small rectangular fader knob of scuffed black plastic with a single white line down its middle, seen from directly above.
3. Below it in the middle: an empty square checkbox drawn on a small piece of buff paper.
4. Below it on the right: the same piece of paper and the same checkbox, now with one tick mark in red ballpoint pen.
Parts 3 and 4 have exactly the same size and position within their paper.

Even light, no shadow on the background, no glow.
Absolutely no text anywhere: no letters, no numbers, no Thai or English words, no signature, no marks that look like writing.
Photorealistic, not an illustration. Highest resolution available.
```

## 10. ปุ่มคีย์บอร์ดบอกวิธีกด

- ชื่อไฟล์: `UI_Keycaps.png`
- ปุ่มต้องว่าง ผมจะใส่ E, Esc, W A S D ให้

```text
Create a sheet of three blank computer keyboard keycaps for the user interface of a grounded Thai horror game, photographed from directly above on a perfectly flat pure black (#000000) background, landscape 16:9, in one row with wide black gaps.

Left: a square key (1 to 1). Middle: a key twice as wide as it is tall. Right: a key four times as wide as it is tall. All three have the same height.
They come from a cheap old office keyboard: dark charcoal plastic, the middle of each key polished shiny by years of use, a thin line of grime around the edge, slightly paler upper rim so that the shape stays readable when it is shown very small.

The key tops are completely blank. Even light, no shadow on the background, no glow, no coloured light, no perspective.
Absolutely no text anywhere: no letters, no numbers, no Thai or English words, no signature, no marks that look like writing.
Photorealistic, not an illustration. Highest resolution available.
```

## 11. ไอคอนระหว่างเล่น

- ชื่อไฟล์: `UI_Icons.png`
- เรียงจากซ้ายไปขวา: ไฟฉาย โทรศัพท์ กระเป๋า ไมค์เปิด / ไมค์ปิด ย่อตัว มือหยิบ ประตู / ซ่อน กุญแจ กระดาษ เสียงฝีเท้า

```text
Create a set of 12 small user-interface icons for a grounded Thai horror game, plain white on a perfectly flat pure black (#000000) background, landscape 4:3, arranged in a strict grid of 4 columns and 3 rows, one icon centred in each cell, all the same visual size, with wide empty space around each.

Row 1: a hand torch; a smartphone; a backpack; a microphone.
Row 2: a microphone with a diagonal line through it; a crouching person; an open hand reaching; a door standing half open.
Row 3: a person hiding under a desk; a door key; a sheet of paper with a folded corner; a pair of footprints.

Style: solid simple silhouettes like the pictograms on Thai public-building safety signs, as if stencilled with white paint: slightly uneven edges and tiny missing specks, the same amount of wear on every icon. They must stay readable at 32 pixels.
Only pure white and pure black: no grey fill, no outline, no circle or box around the icons, no grid lines, no shadow, no 3D.
Absolutely no text anywhere: no letters, no numbers, no Thai or English words, no signature, no marks that look like writing.
Highest resolution available.
```

## 12. มาตรวัดเสียงไมค์

- ชื่อไฟล์: `UI_Mic.png`
- หน้าปัดว่าง ไม่มีเข็ม ผมจะใส่เข็มที่ขยับตามเสียงจริงให้ เลยเขตแดงคือเขาได้ยิน

```text
Create one user-interface part for a grounded Thai horror game: the face of a small old analogue sound-level meter from a 1980s tape recorder, photographed exactly front-on on a perfectly flat pure black (#000000) background, landscape 16:9, centred, filling 70 percent of the width.

A wide, low rectangular window with rounded corners in a thin, scuffed black plastic frame. Inside: an aged cream dial, dimly lit from behind. A curved scale runs from left to right: plain black tick marks for the first 70 percent, then a thick dark red arc for the last 30 percent.
There is no needle at all: leave the dial empty and leave a clean, small pivot dot at the bottom centre.
A little dust and one hairline scratch on the glass, no strong reflection.

The scale has tick marks only: no numbers, no units.
Absolutely no text anywhere: no letters, no numbers, no Thai or English words, no signature, no marks that look like writing.
Photorealistic, not an illustration. Highest resolution available.
```

## 13. พื้นหลังโทรศัพท์

- ชื่อไฟล์: `UI_PhoneWallpaper.png`
- เวลา แบตเตอรี่ และการแจ้งเตือน ผมใส่ให้เหมือนของเดิม

```text
Create a photorealistic phone wallpaper, portrait 9:19.5, as if it were an ordinary snapshot a Thai engineering student had taken: a group of four friends seen from behind, sitting on the steps of a university building in the early evening, white uniform shirts, backpacks beside them, warm lamps coming on in the distance. Nobody's face is visible.

It is slightly blurred and tilted, like a real careless phone photo, with ordinary phone-camera noise.
The upper third is calm dark blue sky and the lower half is dim, so that a clock and white notifications will be easy to read over it.
No phone frame, no clock, no icons, no notifications, no status bar.
Absolutely no text anywhere: no letters, no numbers, no Thai or English words, no signature, no marks that look like writing.
No real university, uniform badge, person or brand. No watermark. Highest resolution available.
```

## 14. หน้าข้อความ

- ชื่อไฟล์: `UI_PhoneMessages.png`
- ฟองข้อความจะใส่ในเกม เพราะเปลี่ยนไปตามเนื้อเรื่อง

```text
Create the empty background of an invented messages app in dark mode, portrait 9:19.5, as a sharp, flat screenshot.

Top 12 percent: a slightly lighter charcoal bar with one plain round grey placeholder picture of a person at the left and a thin divider line under it.
Middle: an empty, very dark grey conversation area.
Bottom 9 percent: a slightly lighter charcoal bar with an empty, rounded, darker text field and one plain round blue button at its right end, without a symbol on it.

Restrained and ordinary, like a real cheap phone in 2026. It must not copy the look of a real app or brand. No message bubbles, no phone frame, no hand, no status bar, no reflections, no cracks.
Absolutely no text anywhere: no letters, no numbers, no Thai or English words, no signature, no marks that look like writing.
No watermark. Highest resolution available.
```
