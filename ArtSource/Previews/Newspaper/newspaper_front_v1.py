"""AFTER HOURS - preview of the 'นครข่าว' front page of 12 Dec 2567 (fictional daily), kept since the fire.

Runs inside the print stage (run_preview.py or build_props.py via AH_PRINT_EXTRA), so make_print, p_*, photo(),
bokeh_photo(), _fbm/_lowfreq/_blur and the fonts SR/SB/K/M/FONT_H are already defined.

Three renders, then a print simulation in numpy:
  NewspaperBack        page 2 (reverse side), only used for show-through
  NewspaperFront_flat  the page as artwork: flat colour on white, photos continuous-tone
  NewspaperPen         the reader's blue ballpoint marks, transparent
  NewspaperFront       the finished page: CMYK separation, AM halftone (rosette on colour photos, one 45-degree screen
                       on the black-and-white one and the tints), plates misregistered against black, dot gain, uneven
                       ink film on grey-beige newsprint, show-through of page 2, two years of yellowing, the fold across
                       the middle with ink rubbed off the crease, wrinkles, then the ballpoint on top.
  NewspaperFront_detail.png  1:1 crop of the photo, caption and pen marks.
Everything is invented: the paper, its staff, the stories, the shop in the ad, the lottery numbers.
"""
import numpy as np, math, random, bpy
from pathlib import Path

PW, PH = .38, .56                                     # broadsheet front page, metres
LM, RM = -PW / 2 + .011, PW / 2 - .011                 # text area
TOPY, BOTY = PH / 2 - .010, -PH / 2 + .012
NC, GUT = 6, .0045
CW = (RM - LM - (NC - 1) * GUT) / NC
def colx(i): return LM + i * (CW + GUT)
def spanw(n): return n * CW + (n - 1) * GUT


BLUE_M = (.04, .22, .58); RED_H = (.86, .08, .10); GREEN_H = (.0, .48, .30); NAVY_H = (.05, .17, .45)
WHITE_ = (1, 1, 1); BLACK_ = (0, 0, 0); INK_ = (.06, .06, .07)
SCREENS = []                                           # (x, y, w, h, kind): picture and tint areas that print as dots
ANCH = {}                                              # positions the pen layer needs


# ================================================================== typesetting
_ADV = {}


def _span(s, font):
    cu = bpy.data.curves.new('m', 'FONT'); cu.body = s; cu.font = font; cu.size = 1
    o = bpy.data.objects.new('m', cu); PCOL.objects.link(o)
    ev = o.evaluated_get(bpy.context.evaluated_depsgraph_get()); me = ev.to_mesh()
    xs = [v.co.x for v in me.vertices]; ev.to_mesh_clear(); bpy.data.objects.remove(o); bpy.data.curves.remove(cu)
    return (max(xs) - min(xs)) if xs else 0.


def tw(s, font, size):
    """Advance width of s (metres): per-character advances measured once from the font itself."""
    w = 0.
    for c in s:
        k = (c, font.name)
        if k not in _ADV: _ADV[k] = (_span('H' + c * 8 + 'H', font) - _span('HH', font)) / 8
        w += _ADV[k]
    return w * size


def tokens(text):
    """'|' marks a word break with no space, ' ' a break that keeps its space."""
    out, cur = [], ''
    for ch in text:
        if ch == '|': out.append(cur); cur = ''
        elif ch == ' ': out.append(cur + ' '); cur = ''
        else: cur += ch
    out.append(cur)
    return [t for t in out if t]


def set_lines(text, w, size, font, indent=1.6, first_lead=None):
    """Greedy Thai line breaking at word boundaries. Returns [(string, last_of_paragraph, indent_metres, lead)]."""
    lines = []
    for pi, para in enumerate(text.split('\n')):
        toks = tokens(para); i = 0; first = True
        while i < len(toks):
            lead = first_lead if (pi == 0 and first) else None
            ind = (0 if lead else indent * size) if first else 0.
            avail = w - ind - (tw(lead[0], lead[1], size) if lead else 0)
            cur = ''
            while i < len(toks):
                cand = cur + toks[i]
                if tw(cand.rstrip(' '), font, size) <= avail or not cur: cur = cand; i += 1
                else: break
            lines.append((cur.strip(' '), i >= len(toks), ind, lead)); first = False
    return lines


def draw_line(s, x, y, w, size, font, rgb, justify, ind=0., lead=None):
    xx = x + ind
    if lead:
        p_text(lead[0], size, rgb, xx, y, None, 'LEFT', font=lead[1]); xx += tw(lead[0], lead[1], size)
    if not s: return None
    o = p_text(s, size, rgb, xx, y, None, 'LEFT', font=font)
    # Justify on the real glyph extent (the advance table can be off by a character), never let a line overrun.
    ev = o.evaluated_get(bpy.context.evaluated_depsgraph_get()); me = ev.to_mesh(); xs = [v.co.x for v in me.vertices]; ev.to_mesh_clear()
    if xs:
        span = max(xs) - min(0., min(xs)); target = x + w - xx
        if justify and .80 < target / span < 1.16: o.scale.x = target / span
        elif span > target: o.scale.x = target / span
    return o


def flow(text, boxes, size, pitch, font=None, rgb=INK_, lead=None, jump=None, indent=1.6):
    """Set text into column boxes [(x, ytop, w, nlines)] like a newspaper: justified, paragraph indents, the last
    line of the last box replaced by a jump line if the story does not fit. Returns (lines used, y of last line)."""
    font = font or SR; w0 = boxes[0][2]; lines = set_lines(text, w0, size, font, indent, lead)
    total = sum(b[3] for b in boxes); over = len(lines) > total; k = 0; yl = boxes[0][1]
    for bi, (x, ytop, w, n) in enumerate(boxes):
        for j in range(n):
            if k >= len(lines): return k, yl
            yl = ytop - j * pitch
            if over and jump and bi == len(boxes) - 1 and j == n - 1:
                p_text(jump, size, rgb, x + w, yl, None, 'RIGHT', font=SB); return k, yl
            s, end, ind, ld = lines[k]; draw_line(s, x, yl, w, size, font, rgb, not end, ind, ld); k += 1
    return k, yl


def fit_text(s, size, rgb, x, y, width, align='LEFT', font=None):
    return p_text(s, size, rgb, x, y, width, align, font=font)


# ================================================================== pictures (rows bottom-up, sRGB)
def load_rgba(path):
    img = bpy.data.images.load(str(path), check_existing=False); W, H = img.size
    a = np.empty(W * H * 4, np.float32); img.pixels.foreach_get(a); bpy.data.images.remove(img)
    return a.reshape(H, W, 4).copy()


def crop_aspect(a, aspect, fx=.5, fy=.5):
    H, W = a.shape[:2]
    if W / H > aspect: cw = int(H * aspect); x0 = int((W - cw) * fx); return a[:, x0:x0 + cw]
    ch = int(W / aspect); y0 = int((H - ch) * fy); return a[y0:y0 + ch]


def press_photo(aspect):
    path = ROOT / 'ArtSource/Blender/PressPhotos/Fire_EE417.png'
    a = crop_aspect(load_rgba(path), aspect, .5, .45)
    rgb = a[..., :3]; rgb = np.clip((rgb - .5) * 1.06 + .52, 0, 1)            # prepress: a touch more contrast for newsprint
    a[..., :3] = rgb; a[..., 3] = 1; return a


def pitch_photo(W, H, seed=3):
    """Teaser picture: a floodlit football pitch at night, players in two colours, soft and grainy."""
    rng = np.random.default_rng(seed); yy, xx = np.mgrid[0:H, 0:W].astype(np.float32); t = yy / H
    img = np.zeros((H, W, 3), np.float32) + np.array([.10, .34, .12]) * (1.1 - .4 * t)[..., None]
    img *= (1 + .08 * (np.sin(xx / W * 40 + t * 9) > 0))[..., None]
    img[(abs(yy - H * .28) < 1.2)] = [.8, .85, .8]
    stand = t > .72; img[stand] = (np.array([.06, .06, .08]) + .12 * rng.random((stand.sum(), 1)) * np.array([1, .9, .7]))
    for k in range(9):
        cx, cy, r = rng.random() * W, H * (.18 + .4 * rng.random()), H * (.04 + .03 * rng.random())
        col = np.array([.85, .12, .12]) if k % 2 else np.array([.92, .92, .9])
        body = ((xx - cx) / (r * .45)) ** 2 + ((yy - cy - r) / r) ** 2 < 1
        img[body] = col; img[((xx - cx) / (r * .3)) ** 2 + ((yy - cy - r * 2.1) / (r * .32)) ** 2 < 1] = [.25, .16, .1]
    for k in range(3): img = (img + np.roll(img, 1, 0) + np.roll(img, 1, 1)) / 3
    img += rng.normal(0, .035, img.shape)
    out = np.ones((H, W, 4), np.float32); out[..., :3] = np.clip(img, 0, 1); return out


def picture(x, y, w, h, rgba, kind='cmyk', frame=True):
    """A photo placed by its centre; it is screened later as a halftone."""
    p_image(x, y, w, h, rgba); SCREENS.append((x, y, w, h, kind))
    if frame: p_box(x, y, w, h, .00035, INK_)


def tint(x, y, w, h, rgb):
    p_rect(x, y, w, h, rgb); SCREENS.append((x, y, w, h, 'tint'))


# ================================================================== the stories (fictional)
LEAD = ('เกิด|เหตุ|เพลิง|ไหม้|ห้อง|ปฏิบัติ|การ|ไฟฟ้า|กำลัง EE-417 ชั้น 4 อาคาร|ภาค|วิชา|วิศวกรรม|ไฟฟ้า ภายใน|มหาวิทยาลัย|แห่ง|หนึ่ง '
        'เมื่อ|ช่วง|ค่ำ|วันที่ 11 ธ.ค. ที่|ผ่าน|มา เป็น|เหตุ|ให้ ผศ.ดร.ประเสริฐ ศรีวงศ์ชัย อายุ 58 ปี อาจารย์|ประจำ|ภาค|วิชา เสีย|ชีวิต|คา|ห้อง '
        'ขณะ|ที่|นัก|ศึกษา|ชั้น|ปี|ที่ 3 จำนวน 4 คน ซึ่ง|อยู่|ใน|ห้อง|ขณะ|เกิด|เหตุ หนี|ออก|มา|ได้|ทาง|หน้าต่าง\n'
        'พ.ต.ท.ธีรวัฒน์ บุญประคอง สารวัตร|เวร|สถานี|ตำรวจ|ท้อง|ที่ รับ|แจ้ง|เหตุ|เมื่อ|เวลา|ประมาณ 21.40 น. จึง|ประสาน|รถ|ดับ|เพลิง '
        'จำนวน 4 คัน|พร้อม|อาสา|สมัคร|กู้|ภัย|เข้า|ระงับ|เหตุ ใช้|เวลา|กว่า 40 นาที จึง|ควบ|คุม|เพลิง|ไว้|ได้ เมื่อ|เจ้า|หน้าที่|เข้า|ตรวจ|สอบ '
        'พบ|ร่าง|ผู้|เสีย|ชีวิต|อยู่|ภายใน|ห้อง|ปฏิบัติ|การ|ดัง|กล่าว\n'
        'เบื้อง|ต้น|คาด|ว่า|เกิด|จาก|ไฟฟ้า|ลัด|วงจร|บริเวณ|ตู้|ควบ|คุม|ไฟฟ้า|ภายใน|ห้อง ทั้ง|นี้ เจ้า|หน้าที่|พิสูจน์|หลัก|ฐาน|จะ|เข้า|ตรวจ|สอบ '
        'ที่|เกิด|เหตุ|อย่าง|ละเอียด|อีก|ครั้ง|ใน|วัน|นี้ (12 ธ.ค.)\n'
        'นาย|สมชาย (สงวน|นาม|สกุล) อายุ 61 ปี พนักงาน|รักษา|ความ|ปลอดภัย|ประจำ|อาคาร เปิด|เผย|ว่า ขณะ|เดิน|ตรวจ|ชั้น 1 '
        'ได้|ยิน|เสียง|คล้าย|ระเบิด|ดัง|ขึ้น|จาก|ชั้น|บน ก่อน|ที่|ไฟ|ใน|อาคาร|จะ|ดับ|ลง|ทั้ง|ชั้น และ|เห็น|ควัน|ดำ|พวย|พุ่ง|ออก|มา|จาก|หน้าต่าง '
        'จึง|รีบ|โทร|แจ้ง|เจ้า|หน้าที่\n'
        'ด้าน|นัก|ศึกษา|ทั้ง 4 ราย ได้|รับ|บาด|เจ็บ|เล็ก|น้อย|จาก|การ|ปีน|หนี|ออก|ทาง|หน้าต่าง|และ|ไต่|ลง|ตาม|กันสาด แพทย์|ให้|กลับ|บ้าน|ได้|ใน|คืน|เดียว|กัน '
        'โดย|ทั้ง|หมด|ปฏิเสธ|ที่|จะ|ให้|สัมภาษณ์|กับ|ผู้|สื่อ|ข่าว\n'
        'ขณะ|ที่|ผู้|บริหาร|คณะ|ได้|สั่ง|ปิด|อาคาร|ชั้น 4 ไม่|มี|กำหนด และ|งด|การ|เรียน|การ|สอน|ภาค|ปฏิบัติ จน|กว่า|จะ|ตรวจ|สอบ|ระบบ|ไฟฟ้า|ทั้ง|อาคาร|แล้ว|เสร็จ '
        'พร้อม|ตั้ง|คณะ|กรรม|การ|สอบ|ข้อ|เท็จ|จริง|ให้|แล้ว|เสร็จ|ภายใน 7 วัน\n'
        'สำหรับ|ห้อง|ปฏิบัติ|การ|ดัง|กล่าว|ใช้|ทดลอง|เครื่อง|จักร|ไฟฟ้า|และ|หม้อ|แปลง|ของ|นัก|ศึกษา|ชั้น|ปี|ที่ 3 โดย|ใน|คืน|เกิด|เหตุ '
        'มี|การ|ขอ|ใช้|ห้อง|เพื่อ|ทำ|โครง|งาน|นอก|เวลา|ราชการ ซึ่ง|ผู้|ตาย|เป็น|อาจารย์|ผู้|ควบ|คุม|การ|ทดลอง\n'
        'เพื่อน|ร่วม|งาน|ต่าง|กล่าว|ถึง|ผู้|ตาย|ว่า|เป็น|อาจารย์|ที่|เข้ม|งวด ทุ่ม|เท|ให้|กับ|งาน|สอน และ|มัก|อยู่|ทำ|งาน|ใน|อาคาร|จน|ดึก|เป็น|ประจำ '
        'ญาติ|ของ|ผู้|เสีย|ชีวิต|เดิน|ทาง|มา|รับ|ศพ|เมื่อ|ช่วง|เช้า เพื่อ|นำ|ไป|ประกอบ|พิธี|ทาง|ศาสนา|ที่|บ้าน|เกิด|ต่อ|ไป\n'
        'ผู้|สื่อ|ข่าว|รายงาน|ว่า|ใน|ช่วง|เช้า|วัน|นี้ ยัง|มี|กลิ่น|ไหม้|ลอย|ไป|ทั่ว|บริเวณ|อาคาร เจ้า|หน้าที่|ได้|ขึง|แถบ|กั้น|ห้าม|บุคคล|ภาย|นอก|เข้า|พื้นที่|ชั้น 4 '
        'และ|ตัด|กระแส|ไฟฟ้า|ทั้ง|ชั้น|เพื่อ|ความ|ปลอดภัย ขณะ|ที่|นัก|ศึกษา|จำนวน|หนึ่ง|นำ|ดอกไม้|และ|พวง|มาลัย|มา|วาง|ไว้|ที่|หน้า|อาคาร|เพื่อ|ไว้|อาลัย\n'
        'ทั้ง|นี้ ทาง|มหาวิทยาลัย|ได้|ออก|แถลง|การณ์|แสดง|ความ|เสีย|ใจ|ต่อ|ครอบ|ครัว|ผู้|เสีย|ชีวิต และ|ยืน|ยัน|จะ|ให้|ความ|ร่วม|มือ|กับ|เจ้า|หน้าที่|ตำรวจ|อย่าง|เต็ม|ที่ '
        'พร้อม|ขอ|ความ|ร่วม|มือ|สื่อ|มวล|ชน|งด|เผย|แพร่|ภาพ|และ|ชื่อ|ของ|นัก|ศึกษา|ทั้ง 4 ราย')

EXPERT = ('ดร.ณัฐวุฒิ แสงทอง นัก|วิชา|การ|ด้าน|ความ|ปลอดภัย|ระบบ|ไฟฟ้า ให้|ความ|เห็น|กรณี|เพลิง|ไหม้|ห้อง|ปฏิบัติ|การ|ว่า อาคาร|เรียน|ใน|สถาน|ศึกษา|หลาย|แห่ง '
          'สร้าง|มา|นาน|กว่า 30 ปี ระบบ|สาย|ไฟ|และ|ตู้|ควบ|คุม|ส่วน|ใหญ่|ยัง|เป็น|ของ|เดิม ขณะ|ที่|ห้อง|ปฏิบัติ|การ|มี|การ|ติด|ตั้ง|เครื่อง|มือ|เพิ่ม|ขึ้น|ทุก|ปี '
          'ทำ|ให้|ระบบ|รับ|โหลด|เกิน|กำลัง|โดย|ไม่|มี|ใคร|รู้|ตัว\n'
          '"สาย|ไฟ|ที่|เดิน|ใน|ราง|มา 30 ปี ฉนวน|จะ|กรอบ|และ|แตก พอ|มี|ความ|ร้อน|สะสม|ใน|ตู้|ที่|ปิด|ทึบ|ก็|ลุก|ได้|ทันที โดย|เฉพาะ|ห้อง|ที่|มี|สาร|เคมี|หรือ|กระดาษ|มาก" '
          'ดร.ณัฐวุฒิ|กล่าว\n'
          'ทั้ง|นี้|แนะ|นำ|ให้|ผู้|บริหาร|เร่ง|ตรวจ|สอบ|เบรก|เกอร์ สาย|ดิน|และ|ทาง|หนี|ไฟ|โดย|เร็ว|ที่|สุด จัด|ให้|มี|ถัง|ดับ|เพลิง|ชนิด|ที่|ใช้|กับ|ไฟฟ้า|ได้|ทุก|ห้อง '
          'ติด|ตั้ง|ระบบ|แจ้ง|เหตุ|เพลิง|ไหม้|ที่|ใช้|งาน|ได้|จริง และ|ห้าม|ทำ|การ|ทดลอง|ไฟฟ้า|แรง|สูง|ตาม|ลำพัง|ใน|เวลา|กลาง|คืน '
          'พร้อม|ระบุ|ว่า|ประตู|ห้อง|ปฏิบัติ|การ|ควร|เปิด|ออก|ด้าน|นอก|และ|ไม่|ควร|ล็อก|จาก|ภายใน|ระหว่าง|มี|คน|ทำ|งาน\n'
          'ด้าน|ตัว|แทน|นัก|ศึกษา|หลาย|คณะ|เตรียม|ยื่น|หนังสือ|ขอ|ให้|มี|การ|ตรวจ|สอบ|อาคาร|เรียน|ทั้ง|หมด|ก่อน|เปิด|ภาค|เรียน|หน้า '
          'หลัง|พบ|ว่า|ถัง|ดับ|เพลิง|หลาย|จุด|หมด|อายุ|การ|ใช้|งาน|มา|นาน|แล้ว')

CRASH = ('เมื่อ|เวลา|ประมาณ 06.30 น. วันที่ 11 ธ.ค. เกิด|อุบัติ|เหตุ|รถ|บรรทุก|พ่วง|บรรทุก|ดิน|เบรก|แตก พุ่ง|ชน|ท้าย|รถ|โดยสาร|ประจำ|ทาง|ที่|จอด|รับ|ผู้|โดยสาร '
         'บริเวณ|เชิง|สะพาน|ขา|ออก|เมือง ทำ|ให้|มี|ผู้|บาด|เจ็บ 9 ราย ส่วน|ใหญ่|เป็น|นัก|เรียน|และ|พนักงาน|โรง|งาน|ที่|กำลัง|เดิน|ทาง|ไป|ทำ|งาน '
         'เจ้า|หน้าที่|กู้|ภัย|นำ|ตัว|ส่ง|โรง|พยาบาล|ใกล้|เคียง มี|อาการ|สาหัส 1 ราย\n'
         'ด้าน|คน|ขับ|รถ|พ่วง อายุ 45 ปี ให้|การ|ว่า ขับ|ลง|เนิน|สะพาน|แล้ว|เหยียบ|เบรก|ไม่|อยู่ จึง|พยายาม|หัก|หลบ|แต่|ไม่|พ้น '
         'ตำรวจ|ได้|ควบ|คุม|ตัว|ไว้|เพื่อ|ดำเนิน|คดี|และ|ตรวจ|หา|สาร|เสพ|ติด ขณะ|ที่|การ|จราจร|บน|สะพาน|ติด|ขัด|ยาว|กว่า 3 ก.ม. '
         'จน|ถึง|ช่วง|สาย|จึง|กลับ|มา|เป็น|ปกติ\n'
         'ผู้|โดยสาร|ราย|หนึ่ง|เล่า|ว่า ขณะ|ที่|รถ|เมล์|จอด|รับ|คน|อยู่ ได้|ยิน|เสียง|แตร|ดัง|ยาว|จาก|ด้าน|หลัง ก่อน|ที่|จะ|ถูก|ชน|อย่าง|แรง|จน|รถ|ไถล|ไป|ข้าง|หน้า|หลาย|เมตร '
         'ด้าน|ชาว|บ้าน|ใน|ละแวก|นั้น|ระบุ|ว่า|บริเวณ|เชิง|สะพาน|ดัง|กล่าว|เกิด|อุบัติ|เหตุ|บ่อย|ครั้ง และ|เคย|ร้อง|เรียน|ให้|ติด|ตั้ง|ป้าย|เตือน|มา|แล้ว')

WEATHER = ('ศูนย์|พยากรณ์|อากาศ|ประกาศ|ว่า มวล|อากาศ|เย็น|ระลอก|ใหม่|จะ|แผ่|ลง|มา|ปก|คลุม|ภาค|เหนือ|และ|ภาค|อีสาน ตั้ง|แต่|วันที่ 13-16 ธ.ค. '
           'ทำ|ให้|อุณหภูมิ|ลด|ลง 3-5 องศา ยอด|ดอย|มี|น้ำ|ค้าง|แข็ง|บาง|แห่ง ส่วน|ภาค|กลาง|และ|ปริมณฑล|อากาศ|เย็น|ใน|ตอน|เช้า '
           'อุณหภูมิ|ต่ำ|สุด 19-21 องศา\n'
           'ขอ|ให้|ประชาชน|ดูแล|สุข|ภาพ|และ|ระวัง|อัคคี|ภัย|จาก|การ|ใช้|เครื่อง|ทำ|ความ|อบอุ่น|และ|การ|เผา|ใน|ที่|โล่ง '
           'ซึ่ง|มัก|เกิด|บ่อย|ใน|ช่วง|อากาศ|แห้ง|ปลาย|ปี\n'
           'สำหรับ|กรุงเทพฯ|วัน|นี้|ท้อง|ฟ้า|โปร่ง|มี|หมอก|ใน|ตอน|เช้า อุณหภูมิ|ต่ำ|สุด 21 องศา สูง|สุด 31 องศา ลม|ตะวัน|ออก|เฉียง|เหนือ|พัด|แรง 10-20 ก.ม./ชม.')

BACK = ('การ|เมือง|ท้อง|ถิ่น|เดือด สภา|เทศบาล|ถก|งบ|ซ่อม|ถนน|ยืด|เยื้อ|ถึง|ค่ำ สมาชิก|หลาย|ราย|ตั้ง|ข้อ|สังเกต|ราคา|กลาง|สูง|เกิน|จริง '
        'ขณะ|ที่|ฝ่าย|บริหาร|ยืน|ยัน|ทุก|อย่าง|เป็น|ไป|ตาม|ระเบียบ|และ|พร้อม|ให้|ตรวจ|สอบ ')


# ================================================================== page 2 (seen through the paper)
def back_page(w, h):
    top = h / 2 - .012
    p_rect(0, top - .006, w - .022, .0012, INK_)
    p_text('การเมือง - ท้องถิ่น', .012, BLUE_M, -w / 2 + .011, top - .018, .15, 'LEFT', font=K)
    p_text('สภาเทศบาลถกงบซ่อมถนนเดือด', .024, INK_, 0, top - .05, w - .03, font=K)
    for c in range(6):
        x = colx(c)
        if c in (0, 1): picture(x + (spanw(2) / 2 if c == 0 else 0), top - .11, spanw(2), .09, bokeh_photo(240, 160, 9), 'k') if c == 0 else None
        y0 = top - (.165 if c < 2 else .075)
        n = int((y0 - (-.13)) / .0055)
        for k in range(n): p_rect(x + CW / 2 * (1 if k % 7 != 6 else .6), y0 - k * .0049, CW * (1 if k % 7 != 6 else .6), .0022, (.25, .25, .25))
    p_rect(0, -.2, w - .022, .12, (.55, .55, .55)); p_text('ลดล้างสต็อก', .03, WHITE_, 0, -.19, .3, font=K)


# ================================================================== the front page
def front(w, h):
    L, R, T = LM, RM, TOPY
    # ---------------------------------------------------------------- masthead block
    mw = spanw(4)
    o = fit_text('นครข่าว', .075, BLUE_M, L - .002, T - .030, mw * .80, 'LEFT', K)
    p_rect(L + mw * .40, T - .061, mw * .80, .0085, RED_H)
    fit_text('หนังสือพิมพ์รายวัน  ·  ข่าวจริง ทันเหตุการณ์ ถึงมือคนท้องถิ่น', .0052, WHITE_, L + mw * .40, T - .0612, mw * .76, 'CENTER', SB)
    # Price box and bar code at the right end of the masthead.
    bx = L + mw - .016
    p_box(bx, T - .022, .026, .03, .0004, INK_)
    rng = random.Random(1212); xx = bx - .0105
    while xx < bx + .0105:
        bw = rng.choice((.00025, .00025, .0005, .00075)); p_rect(xx + bw / 2, T - .0175, bw, .015, INK_); xx += bw + rng.choice((.00025, .0005))
    p_text('8 851234 567012', .0024, INK_, bx, T - .0268, .022, font=SR)
    p_text('10 บาท', .0058, INK_, bx, T - .0322, .024, font=SB)
    fit_text('24 หน้า', .0036, INK_, bx, T - .0040, .02, 'CENTER', SR)
    # Teasers, top right: picture, coloured headline, page number.
    tx0 = colx(4); twd = spanw(2)
    for k, (h1, h2, pg, col, bg, pic) in enumerate((
            ('เคานต์ดาวน์ปีใหม่', 'ปิดถนน 5 สาย เลี่ยงด่วน', 'หน้า 9', NAVY_H, (1, .95, .72), bokeh_photo(300, 210, 31)),
            ('บอลไทยเฮ! บุกชนะ 2-1', 'ลุ้นเข้ารอบรองฯ', 'หน้า 18', RED_H, (.82, .93, 1), pitch_photo(300, 210)))):
        ty = T - .015 - k * .033
        tint(tx0 + twd / 2, ty, twd, .03, bg)
        picture(tx0 + .022, ty, .04, .026, pic)
        fit_text(h1, .0066, col, tx0 + .045, ty + .0065, twd - .048, 'LEFT', K)
        fit_text(h2, .0054, INK_, tx0 + .045, ty - .0025, twd - .048, 'LEFT', SB)
        p_rect(tx0 + twd - .011, ty - .0105, .02, .0055, col); p_text(pg, .0038, WHITE_, tx0 + twd - .011, ty - .0105, .018, font=SB)
    # ---------------------------------------------------------------- edition line between rules
    ey = T - .0715
    p_rect(0, ey + .0052, R - L, .0009, INK_); p_rect(0, ey - .0048, R - L, .0004, INK_)
    p_text('ปีที่ 38 ฉบับที่ 13,412', .0041, INK_, L, ey, .08, 'LEFT', font=SB)
    p_text('วันพฤหัสบดีที่ 12 ธันวาคม พ.ศ. 2567  ·  ขึ้น 12 ค่ำ เดือนอ้าย ปีมะโรง', .0041, INK_, -.012, ey, .2, 'CENTER', font=SR)
    p_text('24 หน้า  ราคา 10 บาท', .0041, INK_, R, ey, .08, 'RIGHT', font=SB)
    # ---------------------------------------------------------------- headline, deck, sub-deck
    hy = ey - .036
    fit_text('ไฟไหม้แล็บตึกวิศวฯ', .062, RED_H, 0, hy, R - L, 'CENTER', K)
    fit_text('อาจารย์ดับคาห้อง นศ. 4 คนหนีรอด', .025, INK_, 0, hy - .0385, R - L - .02, 'CENTER', K)
    fit_text('สลด! เพลิงลุกห้องแล็บไฟฟ้ากำลังชั้น 4 กลางดึก  ตร.คาดไฟฟ้าลัดวงจร  คณะฯ สั่งปิดชั้น 4 ไม่มีกำหนด', .0068, NAVY_H, 0, hy - .0585, R - L, 'CENTER', SB)
    # ---------------------------------------------------------------- the press photo with the lecturer inset
    ptop = hy - .0625; pw_ = spanw(4); ph_ = pw_ / 1.5; pcx = L + pw_ / 2; pcy = ptop - ph_ / 2
    picture(pcx, pcy, pw_, ph_, press_photo(1.5)); ANCH['ptop'] = ptop
    iw, ih = .034, .042; ix, iy = L + .004 + iw / 2, ptop - .004 - ih / 2
    p_rect(ix, iy - .0048, iw + .0024, ih + .0122, WHITE_)
    picture(ix, iy, iw, ih, photo('Prasert', iw / ih, contrast=1.08, grain=.02, seed=12), 'cmyk', frame=False)
    p_rect(ix, iy - ih / 2 - .0048, iw, .0088, INK_); SCREENS.append((ix, iy - ih / 2 - .0048, iw, .0088, 'solid'))   # type prints solid
    fit_text('ผศ.ดร.ประเสริฐ', .0042, WHITE_, ix, iy - ih / 2 - .0029, iw - .002, 'CENTER', SB)
    fit_text('ศรีวงศ์ชัย (ผู้เสียชีวิต)', .0034, (.98, .88, .3), ix, iy - ih / 2 - .0068, iw - .002, 'CENTER', SB)
    # Caption: bold lead-in, room number placed so the pen ring can find it (measured from the real glyphs).
    cy0 = ptop - ph_ - .0058; cs, cp = .0049, .0058
    x = L; parts = (('ระทึกกลางดึก – ', K), ('เจ้าหน้าที่ใช้รถบันไดฉีดน้ำสกัดเพลิงห้องปฏิบัติการไฟฟ้ากำลัง ', SB), ('EE-417', SB), (' ชั้น 4', SB))
    for s, f in parts:
        o = p_text(s, cs, INK_, x, cy0, None, 'LEFT', font=f); ww = tw(s, f, cs)
        if s == 'EE-417':
            ev = o.evaluated_get(bpy.context.evaluated_depsgraph_get()); me = ev.to_mesh(); xs = [v.co.x for v in me.vertices]; ev.to_mesh_clear()
            ANCH['EE417'] = (x + min(xs), x + max(xs), cy0)
        x += ww
    cap = ('อาคาร|ภาค|วิชา|วิศวกรรม|ไฟฟ้า เมื่อ|ค่ำ|วันที่ 11 ธ.ค. ขณะ|ที่|นัก|ศึกษา|และ|ประชาชน|จำนวน|มาก|ยืน|มุง|ดู|อยู่|ด้าน|ล่าง '
           'เพลิง|ลุก|โชน|ออก|ทาง|หน้าต่าง|ชั้น 4 ก่อน|ควบ|คุม|ได้ (ภาพ: ทีมข่าวนครข่าว)')
    rest = set_lines(cap, pw_, cs, SB, 0)
    for j, (s, end, ind, ld) in enumerate(rest[:2]): draw_line(s, L, cy0 - (j + 1) * cp, pw_, cs, SB, INK_, not end and j < 1)
    ANCH['caption_end'] = cy0 - 2 * cp
    # ---------------------------------------------------------------- lead story, cols 4-5, beside the photo
    sx = colx(4); stop = ptop - .0015; qtop = -.034
    n = int((stop - qtop) / .0055)
    flow(LEAD, [(sx, stop, CW, n), (colx(5), stop, CW, n)], .0047, .0055, SR, INK_, lead=('นครข่าว – ', SB), jump='(อ่านต่อหน้า 12)')
    # Pull quote under the story.
    tint(sx + spanw(2) / 2, qtop - .0215, spanw(2), .036, (1, .93, .86))
    p_text('“', .03, RED_H, sx + .003, qtop - .012, None, 'LEFT', font=K)
    for j, s in enumerate(('อาจารย์อยู่ทำงานดึกแทบทุกคืน', 'คืนนั้นไฟห้องแล็บยังเปิดอยู่', 'ตอนผมเดินตรวจ')):
        fit_text(s, .0062, INK_, sx + spanw(2) / 2 + .004, qtop - .0095 - j * .0074, spanw(2) - .02, 'CENTER', SB)
    fit_text('- รปภ. ประจำอาคาร', .0042, RED_H, sx + spanw(2) - .004, qtop - .0335, .06, 'RIGHT', SB)
    # ---------------------------------------------------------------- secondary stories
    gy = ANCH['caption_end'] - .0135                                  # the band under the caption carries the pen note
    p_rect((L + colx(4) - GUT) / 2, gy + .0025, pw_, .0005, INK_)
    sy = gy - .006
    # Expert warning, cols 0-1, with his photo (black and white, one screen).
    fit_text('นักวิชาการชี้ ตึกเรียนเก่า', .0088, NAVY_H, L, sy, spanw(2), 'LEFT', K)
    fit_text('สายไฟเสื่อม เสี่ยงซ้ำรอย', .0088, NAVY_H, L, sy - .0105, spanw(2), 'LEFT', K)
    py_ = sy - .0175; phh = .046
    picture(L + CW / 2, py_ - phh / 2, CW, phh, photo('Nattawut', CW / phh, bw=True, contrast=1.15, grain=.025, seed=4), 'k')
    fit_text('ดร.ณัฐวุฒิ แสงทอง', .0038, INK_, L + CW / 2, py_ - phh - .0035, CW, 'CENTER', SB)
    bot = -.2015
    n0 = int((py_ - phh - .0085 - bot) / .0055); n1 = int((py_ - bot) / .0055)
    flow(EXPERT, [(L, py_ - phh - .0085, CW, n0), (colx(1), py_, CW, n1)], .0047, .0055, SR, INK_, jump='(อ่านต่อหน้า 4)')
    p_rect(colx(2) - GUT / 2, (sy + bot) / 2, .0003, sy - bot + .004, (.4, .4, .4))
    # Truck crash, cols 2-3.
    x2 = colx(2)
    fit_text('รถพ่วงเบรกแตก ชนท้ายรถเมล์', .0082, RED_H, x2, sy, spanw(2), 'LEFT', K)
    fit_text('นร.-พนักงานเจ็บระนาว 9 ราย', .0066, INK_, x2, sy - .0098, spanw(2), 'LEFT', SB)
    cb = sy - .0165; n = 8
    flow(CRASH, [(x2, cb, CW, n), (colx(3), cb, CW, n)], .0047, .0055, SR, INK_, jump='(อ่านต่อหน้า 10)')
    # Weather, cols 2-3, lower.
    wy = cb - n * .0055 - .004
    p_rect(x2 + spanw(2) / 2, wy + .002, spanw(2), .0005, INK_)
    tint(x2 + .012, wy - .011, .022, .016, (.80, .92, 1)); i_snow(x2 + .012, wy - .011, .011, (.05, .35, .7))
    fit_text('ลมหนาวมาแล้ว!', .0088, GREEN_H, x2 + .026, wy - .007, spanw(2) - .028, 'LEFT', K)
    fit_text('อุณหภูมิลด 3-5 องศา ยอดดอยน้ำค้างแข็ง', .0052, INK_, x2 + .026, wy - .0158, spanw(2) - .028, 'LEFT', SB)
    wb = wy - .023; n = int((wb - bot) / .0055)
    flow(WEATHER, [(x2, wb, CW, n), (colx(3), wb, CW, n)], .0047, .0055, SR, INK_)
    p_rect(colx(4) - GUT / 2, (sy + bot) / 2, .0003, sy - bot + .004, (.4, .4, .4))
    # Lottery results box, cols 4-5.
    lx = colx(4) + spanw(2) / 2; lw = spanw(2); ly = sy + .002
    tint(lx, ly - .039, lw, .078, (1, .93, .93)); p_box(lx, ly - .039, lw, .078, .0006, RED_H)
    p_rect(lx, ly - .0055, lw, .011, RED_H)
    fit_text('ตรวจหวย', .0078, WHITE_, colx(4) + .004, ly - .0055, .05, 'LEFT', K)
    fit_text('งวดวันที่ 1 ธันวาคม 2567', .0044, WHITE_, colx(4) + lw - .004, ly - .0052, .06, 'RIGHT', SB)
    fit_text('รางวัลที่ 1', .0056, INK_, lx, ly - .0165, lw, 'CENTER', SB)
    fit_text('7 1 4 0 5 2', .0145, RED_H, lx, ly - .0285, lw - .01, 'CENTER', K)
    for j, (lab, num) in enumerate((('เลขหน้า 3 ตัว', '538   106'), ('เลขท้าย 3 ตัว', '271   949'))):
        xx = colx(4) + lw * (.25 + .5 * j)
        fit_text(lab, .0050, INK_, xx, ly - .0400, lw / 2 - .004, 'CENTER', SB)
        fit_text(num, .0082, INK_, xx, ly - .0475, lw / 2 - .004, 'CENTER', K)
    fit_text('เลขท้าย 2 ตัว', .0052, INK_, lx - .016, ly - .059, .04, 'CENTER', SB)
    fit_text('86', .0165, RED_H, lx + .022, ly - .0605, .03, 'CENTER', K)
    fit_text('โปรดตรวจสอบกับใบตรวจผลสลากฯ อย่างเป็นทางการอีกครั้ง', .0031, GREY, lx, ly - .0725, lw - .006, 'CENTER', SR)
    # Gold price box.
    gy2 = ly - .084
    tint(lx, gy2 - .0135, lw, .027, (1, .95, .78)); p_box(lx, gy2 - .0135, lw, .027, .0005, (.6, .45, .05))
    fit_text('ราคาทองคำวันนี้ (บาทละ)', .0052, (.55, .38, .02), lx, gy2 - .0045, lw - .006, 'CENTER', K)
    for j, (lab, buy, sell) in enumerate((('ทองคำแท่ง', 'รับซื้อ 42,650', 'ขายออก 42,750'), ('ทองรูปพรรณ', 'รับซื้อ 41,870', 'ขายออก 43,250'))):
        yy = gy2 - .0125 - j * .0062
        p_text(lab, .0046, INK_, colx(4) + .003, yy, None, 'LEFT', font=SB)
        p_text(buy, .0046, INK_, colx(4) + .041, yy, None, 'LEFT', font=SR); p_text(sell, .0046, RED_H, colx(4) + lw - .003, yy, None, 'RIGHT', font=SB)
    # Index.
    iy0 = gy2 - .032
    p_rect(lx, iy0, lw, .0068, INK_); fit_text('ภายในฉบับ', .0046, WHITE_, colx(4) + .003, iy0, .04, 'LEFT', K)
    for j, (a, b) in enumerate((('การเมือง', '2'), ('เศรษฐกิจ', '7'), ('อาชญากรรม', '10'), ('บันเทิง', '13'), ('ดวงชะตา', '15'), ('กีฬา', '18-20'))):
        xx = colx(4) + (j % 2) * lw / 2; yy = iy0 - .0075 - (j // 2) * .0058
        p_text(a, .0040, INK_, xx + .003, yy, None, 'LEFT', font=SR); p_text(b, .0040, RED_H, xx + lw / 2 - .005, yy, None, 'RIGHT', font=SB)
    # ---------------------------------------------------------------- the ad band
    ab_t, ab_b = -.2065, BOTY; ah = ab_t - ab_b; acy = (ab_t + ab_b) / 2
    p_rect(0, ab_t + .003, R - L, .0009, INK_)
    p_rect(0, acy, R - L, ah, (1, .87, .05))
    p_rect(L + .055, acy, .11, ah, RED_H); c2 = (ab_t + ab_b + .007) / 2      # centre of the ad above the address strip
    fit_text('นครเย็นแอร์', .0175, WHITE_, L + .055, c2 + .0155, .1, 'CENTER', K)
    fit_text('ขายส่ง-ปลีก ติดตั้ง ซ่อม ล้าง', .0048, (1, .9, .5), L + .055, c2 + .0035, .1, 'CENTER', SB)
    for k in range(2):                                                     # product drawings: split-type wall units
        ax_, ay_ = L + .03 + k * .05, c2 - .0125 - k * .002
        p_round(ax_ + .0012, ay_ - .0012, .044, .015, .004, (.45, .03, .05))
        p_round(ax_, ay_, .044, .015, .004, WHITE_); p_rect(ax_, ay_ + .0045, .042, .0012, (.88, .88, .9))
        p_rect(ax_, ay_ - .0042, .038, .0026, (.55, .58, .62)); p_rect(ax_, ay_ - .0053, .036, .0006, (.3, .32, .35))
        p_circle(ax_ + .016, ay_ + .001, .0007, (.1, .7, .3)); p_text('INVERTER', .0022, (.4, .42, .45), ax_ - .012, ay_ + .001, None, 'CENTER', font=SB)
    fit_text('ลดกระหน่ำส่งท้ายปี!', .0175, RED_H, .005, c2 + .0165, .15, 'CENTER', K)
    fit_text('แอร์ติดผนัง 12,000 BTU เริ่มต้นเพียง', .0062, INK_, .005, c2 + .0045, .15, 'CENTER', SB)
    fit_text('9,990.-', .021, NAVY_H, .005, c2 - .0085, .12, 'CENTER', K)
    pts = [(R - .045 + (.026 if k % 2 == 0 else .02) * math.cos(2 * math.pi * k / 28 + .1), c2 + (.026 if k % 2 == 0 else .02) * math.sin(2 * math.pi * k / 28 + .1)) for k in range(28)]
    p_poly(pts, RED_H)
    fit_text('ผ่อน 0%', .0095, WHITE_, R - .045, c2 + .0045, .034, 'CENTER', K)
    fit_text('นาน 10 เดือน', .0062, (1, .9, .3), R - .045, c2 - .0065, .032, 'CENTER', K)
    fit_text('ติดตั้งฟรี! รับประกันคอมเพรสเซอร์ 5 ปี', .0045, INK_, .005, c2 - .0215, .15, 'CENTER', SB)
    p_rect(0, ab_b + .0035, R - L, .007, INK_)
    fit_text('สาขา ตลาดเก่า · ถนนเลี่ยงเมือง · ตรงข้ามมหาวิทยาลัย   โทร. 08-6173-2245', .0040, WHITE_, 0, ab_b + .0035, R - L - .01, 'CENTER', SB)


# ================================================================== the reader's ballpoint
def pen_layer(w, h):
    x0, x1, yc = ANCH['EE417']; cx = (x0 + x1) / 2; rx = (x1 - x0) / 2 + .0028; ry = .0042
    rng = random.Random(417); pts = []
    for k in range(76):                                                     # a little more than one loop, then away
        t = k / 60 * 2 * math.pi + 2.3; drift = 1 + .06 * math.sin(t * .7) + k * .0009
        pts.append((cx + rx * drift * math.cos(t) + rng.uniform(-.00012, .00012), yc + .0003 + ry * drift * math.sin(t) + rng.uniform(-.00012, .00012)))
    for a, b in zip(pts, pts[1:]): p_line([a, b], .0005 * rng.uniform(.85, 1.1), PEN)
    # Second, harder pass over the bottom of the ring.
    for k in range(18):
        t = 3.6 + k * .1; p_line([(cx + rx * 1.04 * math.cos(t), yc + ry * 1.05 * math.sin(t)), (cx + rx * 1.04 * math.cos(t + .1), yc + ry * 1.05 * math.sin(t + .1))], .00045, PEN)
    # "417" written just under the caption, underlined twice.
    nx, ny = x0 - .004, ANCH['caption_end'] - .0088
    o = p_hand('417', .0135, PEN, nx, ny, .03, 'CENTER', font=M, seed=811, slant=.08, wobble=.9); o.rotation_euler.z = .06
    p_hline([(nx - .010, ny - .0016), (nx + .011, ny - .0008)], .0005, PEN, seed=5, jitter=.00025)
    p_hline([(nx - .008, ny - .0030), (nx + .009, ny - .0023)], .00045, PEN, seed=7, jitter=.00025)
    # The sentence, pressed hard, slanting up across the band under the caption.
    o = p_hand('เราปิดประตูตามหลัง', .0158, PEN, nx + .028, ny - .001, .135, 'LEFT', font=FONT_H, seed=812, slant=.12, wobble=1.3); o.rotation_euler.z = .035


# ================================================================== print simulation
def _lin(c):
    c = np.asarray(c, np.float32); return np.where(c <= .04045, c / 12.92, ((c + .055) / 1.055) ** 2.4)


def _srgb(c):
    c = np.clip(c, 0, 1); return np.where(c <= .0031308, c * 12.92, 1.055 * c ** (1 / 2.4) - .055)


_S = np.sort(((np.cos(2 * np.pi * np.linspace(0, 1, 181)[:, None]) + np.cos(2 * np.pi * np.linspace(0, 1, 181)[None, :])) * .25 + .5).ravel())


def am_screen(cov, r0, c0, ang, cell, ss=3):
    """Amplitude-modulated halftone of a coverage map (rows bottom-up) in page pixel space, supersampled ss x ss.
    The threshold comes from the sorted spot function, so printed area follows coverage linearly."""
    h, w = cov.shape; out = np.empty_like(cov); t = math.radians(ang); ct, st = math.cos(t), math.sin(t)
    for a in range(0, h, 200):
        b = min(h, a + 200); up = np.repeat(np.repeat(cov[a:b], ss, 0), ss, 1)
        yy, xx = np.mgrid[0:(b - a) * ss, 0:w * ss].astype(np.float32)
        yy = yy / ss + r0 + a + .5 / ss; xx = xx / ss + c0 + .5 / ss
        u = (xx * ct + yy * st) / cell; v = (-xx * st + yy * ct) / cell
        s = (np.cos(2 * np.pi * u) + np.cos(2 * np.pi * v)) * .25 + .5
        th = _S[np.clip(((1 - up) * (_S.size - 1)).astype(int), 0, _S.size - 1)]
        ink = np.clip((s - th) * 14 + .5, 0, 1)
        out[a:b] = ink.reshape(b - a, ss, w, ss).mean(axis=(1, 3))
    return out


def gblur(m, r):
    for _ in range(2): m = _blur(m, max(1, r))
    return m


def shift(m, dx, dy):
    """Sub-pixel plate shift (bilinear)."""
    ix, iy = int(math.floor(dx)), int(math.floor(dy)); fx_, fy_ = dx - ix, dy - iy
    a = np.roll(np.roll(m, iy, 0), ix, 1); b = np.roll(a, 1, 1); c = np.roll(a, 1, 0); d = np.roll(b, 1, 0)
    return a * (1 - fx_) * (1 - fy_) + b * fx_ * (1 - fy_) + c * (1 - fx_) * fy_ + d * fx_ * fy_


def save_png(arr, path):
    H, W = arr.shape[:2]; img = bpy.data.images.new(Path(path).stem, W, H, alpha=False)
    a = np.ones((H, W, 4), np.float32); a[..., :3] = np.clip(arr, 0, 1)
    img.pixels.foreach_set(a.ravel()); img.filepath_raw = str(path); img.file_format = 'PNG'; img.save()
    bpy.data.images.remove(img)


def finish_page():
    flat = load_rgba(PRINTS / 'NewspaperFront_flat.png'); H, W = flat.shape[:2]; s = H / PH; rgb = flat[..., :3]
    rng = np.random.default_rng(1212)
    # ---------------------------------------------------------------- separation: neutral print is black-only
    cmy = 1 - rgb; k_full = cmy.min(axis=2); chroma = rgb.max(axis=2) - rgb.min(axis=2)
    K = k_full.copy(); den = np.maximum(1 - K, 1e-4)
    C, Mg, Y = [(cmy[..., i] - K) / den for i in range(3)]
    neutral = chroma < .04
    lum = rgb @ np.array([.30, .59, .11], np.float32)
    for P in (C, Mg, Y): P[neutral] = 0
    K[neutral] = (1 - lum)[neutral]
    # ---------------------------------------------------------------- screens: photos (rosette), b/w photo and tints (45 deg)
    CELL = 3.4; CONT = [P.copy() for P in (C, Mg, Y, K)]
    for (x, y, w_, h_, kind) in SCREENS:
        c0 = max(0, int((x - w_ / 2 + PW / 2) * s)); c1 = min(W, int((x + w_ / 2 + PW / 2) * s) + 1)
        r0 = max(0, int((y - h_ / 2 + PH / 2) * s)); r1 = min(H, int((y + h_ / 2 + PH / 2) * s) + 1)
        sl = (slice(r0, r1), slice(c0, c1)); reg = rgb[sl]; rc = 1 - reg
        if kind == 'solid':
            for P, P0 in zip((C, Mg, Y, K), CONT): P[sl] = P0[sl]
            continue
        if kind == 'k':
            l_ = reg @ np.array([.30, .59, .11], np.float32); kk = np.clip(1 - l_, 0, 1); kk = kk + .12 * 4 * kk * (1 - kk) * .5
            K[sl] = am_screen(np.clip(kk, 0, 1), r0, c0, 45, CELL); C[sl] = Mg[sl] = Y[sl] = 0; continue
        gcr = .72 if kind == 'cmyk' else 1.0
        kk = rc.min(axis=2) * gcr; dd = np.maximum(1 - kk, 1e-4)
        plates = [np.clip((rc[..., i] - kk) / dd, 0, 1) for i in range(3)] + [kk]
        if kind == 'tint':                                                  # type and rules over a tint print solid
            bgc = np.median(reg.reshape(-1, 3), axis=0); solid = np.abs(reg - bgc).max(axis=2) > .04
            solid = np.maximum.reduce([solid, np.roll(solid, 1, 0), np.roll(solid, -1, 0), np.roll(solid, 1, 1), np.roll(solid, -1, 1)])
        for P, out, ang in zip(plates, (C, Mg, Y, K), (15, 75, 0, 45)):
            if kind == 'cmyk': P = P + .12 * 4 * P * (1 - P) * .5          # dot gain on newsprint
            scr = am_screen(np.clip(P, 0, 1), r0, c0, ang, CELL)
            out[sl] = np.where(solid, out[sl], scr) if kind == 'tint' else scr
    # ---------------------------------------------------------------- press: misregistration, ink spread, uneven film
    C = shift(C, 1.6, -.9); Mg = shift(Mg, -1.1, 1.2); Y = shift(Y, .9, 1.8)
    def spread(P): return .78 * P + .22 * _blur(P, 1)
    film = lambda seed: (.90 + .16 * _fbm(H, W, seed, 30, 3)) * (.95 + .08 * _lowfreq(H, W, 3, seed + 50))
    PAPERC = _lin((.865, .848, .79))
    inks = ((C, _lin((.20, .60, .84)), 11), (Mg, _lin((.82, .17, .46)), 12), (Y, _lin((.98, .88, .24)), 13), (K, _lin((.19, .185, .195)), 14))
    out = np.ones((H, W, 3), np.float32) * PAPERC
    for P, Tn, seed in inks:
        cov = np.clip(spread(P), 0, 1) * film(seed)
        out *= 1 - np.clip(cov, 0, 1)[..., None] * (1 - Tn)
    # ---------------------------------------------------------------- newsprint: fibres, mottling, show-through of page 2
    fib = rng.normal(0, 1, (H, W)).astype(np.float32); fib = _blur(np.repeat(_blur(fib[:, ::3], 1), 3, 1)[:, :W], 1)
    paper_t = 1 + .035 * fib / (fib.std() + 1e-6) * .5 + .05 * (_fbm(H, W, 77, 12, 4) - .5)
    out *= paper_t[..., None]
    back = load_rgba(PRINTS / 'NewspaperBack.png')[..., :3].mean(axis=2)
    bh, bw_ = back.shape; ry = (np.arange(H) * bh / H).astype(int); rx = (np.arange(W) * bw_ / W).astype(int)
    back = back[ry][:, rx][:, ::-1]                                                    # seen through: mirrored
    out *= (1 - .085 * gblur(1 - back, 3))[..., None]
    # ---------------------------------------------------------------- two years in a drawer: yellowing, darker at the edges
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    edge = np.minimum(np.minimum(yy, H - 1 - yy), np.minimum(xx, W - 1 - xx)) / s           # metres from the nearest edge
    ylw = np.clip(1 - edge / .05, 0, 1) ** 1.6 * (.55 + .9 * _fbm(H, W, 31, 5, 3))
    out *= (np.array([1, .975, .90], np.float32) * (1 - .03 * _fbm(H, W, 32, 3, 2))[..., None])
    out *= 1 - ylw[..., None] * np.array([.04, .09, .24], np.float32)
    # ---------------------------------------------------------------- the reader's ballpoint, on top of the print
    pen = load_rgba(PRINTS / 'NewspaperPen.png')[..., 3]
    thin = np.minimum.reduce([pen, np.roll(pen, 1, 0), np.roll(pen, -1, 0), np.roll(pen, 1, 1), np.roll(pen, -1, 1)])
    a = .35 * thin + .65 * pen
    press = .5 + .5 * _fbm(H, W, 41, 70, 3)                                                  # pressure changes along the stroke
    skip = np.clip(1.35 - .5 * (fib / (fib.std() + 1e-6) * .5 + .5), .3, 1)                # ball skipping on fibres
    a = np.clip(a * (.72 + .4 * press) * skip, 0, 1)
    blobs = (rng.random((H, W)) < .0009) & (pen > .5); a[blobs] = 1; a = .7 * a + .3 * _blur(a, 1)
    out *= 1 - a[..., None] * (1 - _lin((.07, .11, .44)))
    # ---------------------------------------------------------------- fold across the middle, ink rubbed off the crease, wrinkles
    y0 = H / 2 + 3 * np.sin(xx / W * math.pi * 1.3) + 1.5 * (_lowfreq(H, W, 6, 5) - .5) * 4
    d = yy - y0
    shade = 1 + .055 * np.exp(-np.clip(d, 0, None) / (.018 * s)) * (d > 0) - .06 * np.exp(np.clip(d, None, 0) / (.018 * s)) * (d <= 0)
    shade += -.16 * np.exp(-(d / 1.3) ** 2) + .07 * np.exp(-((d - 2.6) / 1.2) ** 2)
    wear = np.exp(-(d / 2.2) ** 2) * (.35 + .5 * _fbm(H, W, 61, 80, 2))
    out = out + (PAPERC * 1.02 - out) * np.clip(wear, 0, .8)[..., None]
    hf = _fbm(H, W, 71, 3, 3); gy_ = np.gradient(hf, axis=0) * H; gx_ = np.gradient(hf, axis=1) * W
    shade += .012 * (gy_ * .8 - gx_ * .4) / (np.abs(gy_).mean() + 1e-6)
    for k in range(4):                                                                     # small handling creases
        r_ = random.Random(900 + k); cxk, cyk = r_.uniform(.1, .9) * W, r_.choice((r_.uniform(.05, .3), r_.uniform(.7, .95))) * H
        ang = r_.uniform(-.5, .5); ln = r_.uniform(.06, .14) * s
        u = (xx - cxk) * math.cos(ang) + (yy - cyk) * math.sin(ang); v = -(xx - cxk) * math.sin(ang) + (yy - cyk) * math.cos(ang)
        fade = np.clip(1 - np.abs(u) / ln, 0, 1) ** .7
        shade += fade * (-.05 * np.exp(-(v / 1.2) ** 2) + .03 * np.exp(-((v - 2) / 1.5) ** 2) + .02 * np.tanh(v / 20) * np.exp(-np.abs(v) / 40))
    out *= shade[..., None]
    out += rng.normal(0, .004, (H, W, 1)).astype(np.float32)
    final = _srgb(out).astype(np.float32)
    save_png(final, PRINTS / 'NewspaperFront.png')
    # 1:1 detail: the photo's lower half, caption and pen marks.
    x0, x1, yc = ANCH['EE417']
    r1 = int((ANCH['ptop'] + .004 + PH / 2) * s); r0 = int((ANCH['caption_end'] - .03 + PH / 2) * s)
    c0 = int((LM - .004 + PW / 2) * s); c1 = int((colx(4) + .02 + PW / 2) * s)
    save_png(final[r0:r1, c0:c1], PRINTS / 'NewspaperFront_detail.png')
    print('NEWSPAPER FINISHED', PRINTS / 'NewspaperFront.png', final.shape)


make_print('NewspaperBack', PW, PH, (1, 1, 1), back_page, ppm=3000)
SCREENS.clear()
make_print('NewspaperFront_flat', PW, PH, (1, 1, 1), front, ppm=99999)
make_print('NewspaperPen', PW, PH, None, pen_layer, ppm=99999, transparent=True)
finish_page()
