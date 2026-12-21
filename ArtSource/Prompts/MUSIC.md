# พรอมต์ทำเพลงประกอบ

ใช้กับเครื่องมือทำเพลงที่รับพรอมต์ภาษาอังกฤษ (เช่น Suno, Udio, Stable Audio) เปิดโหมด **Instrumental** ทุกเพลง แล้ววางข้อความในกรอบทั้งก้อน

**ก่อนใช้**
- เช็กว่าแพ็กเกจที่ใช้อนุญาตให้เอาเพลงไปใส่เกมที่ขายได้ หลายเจ้าให้เฉพาะแบบจ่ายเงิน
- ถ้ามีช่อง Exclude / Negative ให้ใส่: `vocals, singing, lyrics, choir words, drums beat, EDM, trap, epic trailer, happy, upbeat, jazz`
- ทำเพลงละ 2–4 แบบแล้วเลือกอันที่เงียบและน่าอึดอัดที่สุด เพลงที่ฟังแล้ว "เพราะ" มักจะไม่น่ากลัว

**ส่งไฟล์กลับมา**: WAV (หรือ MP3 คุณภาพสูงสุด) ตั้งชื่อตามหัวข้อ วางใน `ArtSource/AudioSource/Music/` ไม่ต้องตัดต่อหรือทำให้วนเอง

| ไฟล์ | ใช้ตอนไหน | ความยาว |
|---|---|---|
| `music_title` | หน้าแรก | 2–3 นาที วน |
| `music_explore` | เดินสำรวจตึก | 3–4 นาที วน |
| `music_near` | เขาอยู่ในชั้นเดียวกันแต่ยังไม่เห็นเรา | 1–2 นาที วน |
| `music_chase` | โดนไล่ | 1–1.5 นาที วน |
| `music_hide` | แอบใต้โต๊ะ | 1–2 นาที วน |
| `music_caught` | หน้าจอหลังโดนจับ | 20–40 วินาที |
| `music_ending` | ฉากจบกับเครดิต | 2–3 นาที |

## 1. music_title

```
Instrumental dark ambient horror theme, very slow, no beat. A lonely old upright piano, slightly out of tune, plays a sad four-note phrase with long silences between the notes, recorded in a large empty concrete hallway. Under it a low electrical hum and a faint bowed metal drone. A single Thai ranat ek (wooden xylophone) note answers from very far away, once in a while. Cold, abandoned, midnight, grief more than danger. Lo-fi tape texture, wide reverb, quiet mix, no climax, no percussion, steady level from start to end so it can loop. 55 BPM feel, D minor.
```

## 2. music_explore

```
Instrumental minimal dark ambient for exploring an empty building at night. Almost no melody. Deep sub drone that slowly breathes in and out, distant air-duct rumble, soft metallic resonances, a very quiet high string harmonic that appears and disappears. Long gaps where nearly nothing happens. Uneasy, patient, as if someone is listening. No rhythm, no drums, no piano melody, no sudden loud sounds, no build-up. Very low dynamic range, constant quiet level, seamless loop.
```

## 3. music_near

```
Instrumental psychological horror tension, slow and suffocating. Low cello and double bass bowed very close to the bridge, scratchy and trembling, holding two notes that clash. A dull heartbeat-like low thump, irregular, not a drum beat. Prepared piano strings scraped slowly. The pressure rises a little and never releases. Dry and close, as if heard inside your own head. No melody, no drums, no jump scare hits, no loud ending. Constant tension, seamless loop.
```

## 4. music_chase

```
Instrumental horror chase, panic and breathlessness, 140 BPM. Fast, uneven low string ostinato played harshly on cellos, pounding deep hand drums and struck sheet metal, screeching high violin clusters sliding upward, distorted bowed bass. Raw and acoustic, not electronic, not heroic, not an action trailer. Starts at full intensity from the first second with no intro, stays relentless, no breakdown, no ending, seamless loop.
```

## 5. music_hide

```
Instrumental extremely quiet horror ambience for holding your breath in the dark. A single thin high string tone, barely audible, wavering slightly out of tune. Very low muffled drone like sound heard through a wooden desk. Occasional slow creak of bowed wood. Almost silence, claustrophobic, waiting. No rhythm, no melody, no loud moments, constant level, seamless loop.
```

## 6. music_caught

```
Short instrumental horror aftermath, 30 seconds. Begins on the fading tail of a huge low piano cluster, then only a hollow drone and one broken, detuned piano note repeating slower and slower until it stops. Cold, final, empty. No drums, no hit at the start, long natural fade out into silence.
```

## 7. music_ending

```
Instrumental melancholic horror ending, slow, 60 BPM. Solo Thai saw u (low two-string fiddle) plays a simple mourning melody with long bends, over soft felt piano and a warm but uneasy low string pad. It sounds like relief at first, then in the last third one wrong note stays in the harmony and never resolves. Intimate, dusty, recorded in a small room before dawn. No drums, no choir, no big climax, ends on the unresolved note fading out.
```

## ถ้าเพลงออกมาไม่ใช่
- ดนตรีเยอะไป: เติม `extremely sparse, mostly silence, only two instruments`
- ฟังเหมือนตัวอย่างหนัง: เติม `no cinematic trailer sound, no braams, no risers`
- ฟังเหมือนเครื่องสังเคราะห์: เติม `real acoustic instruments, imperfect, room noise, microphone close to the strings`
