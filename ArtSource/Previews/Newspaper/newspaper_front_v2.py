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
LM, RM = -PW / 2 + .009, PW / 2 - .009                 # text area: Thai dailies print almost to the trim
TOPY, BOTY = PH / 2 - .009, -PH / 2 + .009
NC, GUT = 8, .003                                      # eight narrow columns, tight gutters
CW = (RM - LM - (NC - 1) * GUT) / NC
def colx(i): return LM + i * (CW + GUT)
def spanw(n): return n * CW + (n - 1) * GUT


BLUE_M = (.04, .22, .58); RED_H = (.88, .07, .09); GREEN_H = (.0, .50, .26); NAVY_H = (.03, .16, .48)
YEL = (1, .84, 0); WHITE_ = (1, 1, 1); BLACK_ = (0, 0, 0); INK_ = (.06, .06, .07)
SCREENS = []                                           # (x, y, w, h, kind): picture and tint areas that print as dots
CUTS = []                                              # (x, y, w, h, rgba): cut-out photos, composited and screened in numpy
ANCH = {}                                              # positions the pen layer needs

# Faces of a real Thai daily (SIL OFL, ArtSource/Fonts): ultra-heavy extra-condensed sans for the screaming headlines,
# condensed weights for kickers and decks, looped (traditional) condensed text face for the tiny body copy.
_NF = ROOT / 'ArtSource/Fonts'
def _nf(n): return bpy.data.fonts.load(str(_NF / f'{n}.ttf'), check_existing=True)
HX = _nf('NotoSansThai-ExtraCondensedBlack'); HXB = _nf('NotoSansThai-ExtraCondensedBold')
HC = _nf('NotoSansThai-CondensedBlack'); HCB = _nf('NotoSansThai-CondensedBold'); HSB = _nf('NotoSansThai-SemiCondensedBold')
BR = _nf('NotoSansThaiLooped-Condensed'); BB = _nf('NotoSansThaiLooped-CondensedBold')
BSR = _nf('NotoSansThaiLooped-SemiCondensed'); BSB = _nf('NotoSansThaiLooped-SemiCondensedBold')
BS, BP = .0038, .0046                                  # body size and line pitch (about 1.2)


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
    font = font or BR; w0 = boxes[0][2]; lines = set_lines(text, w0, size, font, indent, lead)
    total = sum(b[3] for b in boxes); over = len(lines) > total; k = 0; yl = boxes[0][1]
    for bi, (x, ytop, w, n) in enumerate(boxes):
        for j in range(n):
            if k >= len(lines): return k, yl
            yl = ytop - j * pitch
            if over and jump and bi == len(boxes) - 1 and j == n - 1:
                p_text(jump, size, rgb, x + w, yl, None, 'RIGHT', font=BB); return k, yl
            s, end, ind, ld = lines[k]; draw_line(s, x, yl, w, size, font, rgb, not end, ind, ld); k += 1
    return k, yl


def fit_text(s, size, rgb, x, y, width, align='LEFT', font=None):
    return p_text(s, size, rgb, x, y, width, align, font=font)


def flow_bal(text, xs, ytop, jump=None, lead=None, maxn=None):
    """Body copy balanced across the given columns (same depth in each). Returns the y of the last line."""
    lines = set_lines(text, CW, BS, BR, 1.6, lead)
    n = -(-len(lines) // len(xs))
    if maxn: n = min(n, maxn)
    flow(text, [(x, ytop, CW, n) for x in xs], BS, BP, BR, INK_, lead=lead, jump=jump)
    return ytop - (n - 1) * BP


# ================================================================== display type
_GB = {}


def gb(s, font):
    """Real glyph bounds (x0, x1, y0, y1) of s at size 1, as p_text places it (align LEFT, centre)."""
    k = (s, font.name)
    if k not in _GB:
        cu = bpy.data.curves.new('m', 'FONT'); cu.body = s; cu.font = font; cu.size = 1; cu.align_x = 'LEFT'; cu.align_y = 'CENTER'
        o = bpy.data.objects.new('m', cu); PCOL.objects.link(o)
        ev = o.evaluated_get(bpy.context.evaluated_depsgraph_get()); me = ev.to_mesh()
        xs = [v.co.x for v in me.vertices]; ys = [v.co.y for v in me.vertices]; ev.to_mesh_clear()
        bpy.data.objects.remove(o); bpy.data.curves.remove(cu)
        _GB[k] = (min(xs), max(xs), min(ys), max(ys)) if xs else (0., 0., 0., 0.)
    return _GB[k]


def fitbox(s, font, rgb, x0, x1, ytop, hmax=None, stretch=1.0, align='LEFT', outline=None, ow=.0004, draw=True):
    """Headline set the way a sub-editor does it: scaled to fill the column width exactly (taller by 'stretch'),
    capped at hmax, its real glyph top on ytop so lines can be stacked with almost no gap. Returns the glyph bottom."""
    b0, b1, lo, hi = gb(s, font); gw, gh = b1 - b0, hi - lo
    sx = (x1 - x0) / gw; sy = sx * stretch
    if hmax and gh * sy > hmax: sy = hmax / gh; sx = sy / stretch
    wd = gw * sx; left = x0 if align == 'LEFT' else x1 - wd if align == 'RIGHT' else (x0 + x1 - wd) / 2
    lx, ly = left - b0 * sx, ytop - hi * sy
    if draw:
        if outline:                                                    # keyline round the letters
            for k in range(16):
                a = 2 * math.pi * k / 16
                o = p_text(s, 1, outline, lx + ow * math.cos(a), ly + ow * math.sin(a), None, 'LEFT', font=font); o.scale = (sx, sy, 1)
        o = p_text(s, 1, rgb, lx, ly, None, 'LEFT', font=font); o.scale = (sx, sy, 1)
    return ytop - gh * sy


def _xc(font):
    b = gb('กนบอ', font); return (b[2] + b[3]) / 2


def label(s, size, rgb, x, yc, width=None, align='LEFT', font=None):
    """One line of type whose x-height sits centred on yc."""
    font = font or BB; return p_text(s, size, rgb, x, yc - _xc(font) * size, width, align, font=font)


def bar(x0, x1, yc, h, rgb, s, trgb=(1, 1, 1), font=None, size=None, align='LEFT', pad=.0015):
    """Reverse bar: solid ink with type knocked out of it (captions, kickers, name strips)."""
    p_rect((x0 + x1) / 2, yc, x1 - x0, h, rgb)
    if s:
        size = size or h * .62
        xx = x0 + pad if align == 'LEFT' else x1 - pad if align == 'RIGHT' else (x0 + x1) / 2
        label(s, size, trgb, xx, yc, x1 - x0 - 2 * pad, align, font or BB)


def crop_px(a, x0, y0, x1, y1):
    """Crop in picture pixels measured from the top-left (the array is bottom-up)."""
    H = a.shape[0]; return a[H - y1:H - y0, x0:x1].copy()


def prepress(a, contrast=1.06, lift=.52):
    a = a.copy(); a[..., :3] = np.clip((a[..., :3] - .5) * contrast + lift, 0, 1); a[..., 3] = 1; return a


def resample(a, H2, W2):
    H, W = a.shape[:2]
    ys = np.clip((np.arange(H2) + .5) * H / H2 - .5, 0, H - 1); xs = np.clip((np.arange(W2) + .5) * W / W2 - .5, 0, W - 1)
    y0 = np.floor(ys).astype(int); x0 = np.floor(xs).astype(int); y1 = np.minimum(y0 + 1, H - 1); x1 = np.minimum(x0 + 1, W - 1)
    fy = (ys - y0)[:, None, None]; fx = (xs - x0)[None, :, None]
    return (a[y0][:, x0] * (1 - fx) + a[y0][:, x1] * fx) * (1 - fy) + (a[y1][:, x0] * (1 - fx) + a[y1][:, x1] * fx) * fy


def dilate(m, n):
    for _ in range(n):
        p = np.pad(m, 1); m = np.maximum.reduce([p[1:-1, 1:-1], p[:-2, 1:-1], p[2:, 1:-1], p[1:-1, :-2], p[1:-1, 2:]])
    return m


PREV_PORTRAITS = ROOT / 'ArtSource/Previews/Newspaper/Portraits'


def expert_photo():
    """The expert's file photo: our own MPFB render, given heavy-rimmed glasses, cropped tight to show collar and tie,
    then black and white."""
    a = load_rgba(PREV_PORTRAITS / 'Nattawut_expert.png'); H, W = a.shape[:2]
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32); yy = H - 1 - yy                   # measured from the top
    rim = np.zeros((H, W), bool)
    for ex in (265, 335):
        dx, dy = np.abs(xx - ex) / 29, np.abs(yy - 269) / 18
        d = (dx ** 3 + dy ** 3) ** (1 / 3)                                              # rounded-square lens
        rim |= (d > .89) & (d < 1.0) & ~((yy > 269) & (d < .96))                        # thinner along the bottom
        a[(d <= .89)] = a[(d <= .89)] * .95 + .03                                       # faint glare on the glass
    rim |= (np.abs(yy - 263) < 2) & (np.abs(xx - 300) < 7)                              # bridge
    a[rim, :3] = a[rim, :3] * .25 + .02
    a = crop_px(a, 80, 128, 520, 480)
    a[..., :3] = (a[..., 0] * .3 + a[..., 1] * .59 + a[..., 2] * .11)[..., None]
    return a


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
          'หลัง|พบ|ว่า|ถัง|ดับ|เพลิง|หลาย|จุด|หมด|อายุ|การ|ใช้|งาน|มา|นาน|แล้ว\n'
          'ดร.ณัฐวุฒิ|ยัง|ระบุ|อีก|ว่า จาก|การ|ลง|พื้น|ที่|ตรวจ|อาคาร|เรียน|เก่า|หลาย|แห่ง|ที่|ผ่าน|มา พบ|ว่า|ตู้|ควบ|คุม|ไฟฟ้า|ประจำ|ชั้น|หลาย|ตู้|ไม่|มี|ป้าย|ระบุ|วงจร '
          'บาง|ตู้|ถูก|ใช้|เป็น|ที่|เก็บ|ของ|และ|กล่อง|เอกสาร ขณะ|ที่|ประตู|หนี|ไฟ|ถูก|ล็อก|ด้วย|กุญแจ|โซ่|เพื่อ|กัน|ขโมย '
          'ซึ่ง|หาก|เกิด|เหตุ|ใน|เวลา|กลาง|คืน|จะ|ทำ|ให้|ผู้|ที่|อยู่|ใน|อาคาร|ไม่|มี|ทาง|ออก\n'
          '"ไม่|อยาก|ให้|มอง|ว่า|เป็น|เหตุ|สุด|วิสัย ทุก|ครั้ง|ที่|เกิด|เหตุ|แบบ|นี้ เรา|จะ|พบ|สาเหตุ|เดิม|ซ้ำ|ๆ คือ|ไม่|มี|ใคร|ดู|แล|ระบบ|อย่าง|จริง|จัง" '
          'ดร.ณัฐวุฒิ|กล่าว|ทิ้ง|ท้าย')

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
    p_text('การเมือง - ท้องถิ่น', .012, BLUE_M, -w / 2 + .011, top - .018, .15, 'LEFT', font=HC)
    p_text('สภาเทศบาลถกงบซ่อมถนนเดือด', .034, INK_, 0, top - .05, w - .03, font=HX)
    for c in range(6):
        x = colx(c)
        if c in (0, 1): picture(x + (spanw(2) / 2 if c == 0 else 0), top - .11, spanw(2), .09, bokeh_photo(240, 160, 9), 'k') if c == 0 else None
        y0 = top - (.165 if c < 2 else .075)
        n = int((y0 - (-.13)) / .0055)
        for k in range(n): p_rect(x + CW / 2 * (1 if k % 7 != 6 else .6), y0 - k * .0049, CW * (1 if k % 7 != 6 else .6), .0022, (.25, .25, .25))
    p_rect(0, -.2, w - .022, .12, (.55, .55, .55)); p_text('ลดล้างสต็อก', .04, WHITE_, 0, -.19, .3, font=HX)


# ================================================================== the front page
def front(w, h):
    L, R, T = LM, RM, TOPY
    # ---------------------------------------------------------------- masthead: a small boxed logo block, top left
    mw = spanw(2); mb = T - .037; TB = T - .050
    p_rect(L + mw / 2, (T + mb) / 2, mw, T - mb, NAVY_H)
    ex, ey_ = L + .0118, T - .0148                                     # emblem: a chedi over the old city wall
    p_circle(ex, ey_, .0094, WHITE_); p_circle(ex, ey_, .0081, RED_H)
    p_rect(ex, ey_ - .0046, .0122, .0016, WHITE_)
    for k in range(5): p_rect(ex - .0050 + k * .0025, ey_ - .0033, .0011, .0012, WHITE_)
    p_poly([(ex - .0036, ey_ - .0038), (ex + .0036, ey_ - .0038), (ex + .0013, ey_ + .0004), (ex - .0013, ey_ + .0004)], WHITE_)
    p_circle(ex, ey_ + .0012, .0017, WHITE_)
    p_poly([(ex - .0007, ey_ + .0024), (ex + .0007, ey_ + .0024), (ex, ey_ + .0074)], WHITE_)
    fitbox('นครข่าว', HX, WHITE_, L + .0228, L + mw - .0022, T - .0022, hmax=.0262, stretch=1.12)
    bar(L, L + mw, mb + .0037, .0074, RED_H, 'หนังสือพิมพ์รายวัน · ข่าวถึงมือคนท้องถิ่น', WHITE_, HCB, size=.0044, align='CENTER')
    # Edition box under the logo, with the bar code.
    p_box(L + mw / 2, (mb - .0007 + TB) / 2, mw - .0005, mb - .0007 - TB, .0004, INK_)
    label('วันพฤหัสบดีที่ 12 ธันวาคม 2567', .0037, INK_, L + .0014, mb - .0040, mw - .024, 'LEFT', BB)
    label('ปีที่ 38 ฉบับที่ 13,412  ราคา 10 บาท', .0032, INK_, L + .0014, mb - .0085, mw - .024, 'LEFT', BR)
    rng = random.Random(1212); bx0, bx1 = L + mw - .0195, L + mw - .0015; xx = bx0
    while xx < bx1:
        bw = rng.choice((.00022, .00022, .00044, .00066)); p_rect(xx + bw / 2, mb - .0055, bw, .0072, INK_); xx += bw + rng.choice((.00022, .00044))
    label('8 851234 567012', .0016, INK_, (bx0 + bx1) / 2, TB + .0012, bx1 - bx0, 'CENTER', BR)
    # ---------------------------------------------------------------- teasers: three solid panels butting the logo
    x0, x1 = colx(2), colx(2) + spanw(2)                                # 1: black, picture on top, type under it
    p_rect((x0 + x1) / 2, (T + TB) / 2, x1 - x0, T - TB, BLACK_)
    picture((x0 + x1) / 2, T - .0142, x1 - x0 - .002, .0264, bokeh_photo(330, 200, 31), frame=False)
    y = fitbox('ปิด 5 ถนนคืนข้ามปี', HX, WHITE_, x0 + .0015, x1 - .0015, T - .0292, hmax=.0105)
    fitbox('เลี่ยงด่วน! เคานต์ดาวน์', HC, YEL, x0 + .0015, x1 - .0125, y - .0010, hmax=.0062)
    bar(x1 - .0105, x1 - .0008, TB + .0040, .0058, RED_H, 'หน้า 9', WHITE_, HCB, align='CENTER')
    x0, x1 = colx(4), colx(4) + spanw(2)                                # 2: yellow, sport
    p_rect((x0 + x1) / 2, (T + TB) / 2, x1 - x0, T - TB, YEL)
    p_rect(x0 + .0185, (T + TB) / 2, .034, T - TB - .003, GREEN_H)                 # the score as a graphic, no photo
    yy = fitbox('ไทย', HC, WHITE_, x0 + .004, x0 + .033, T - .0035, hmax=.0080, align='CENTER')
    yy = fitbox('2-1', HX, YEL, x0 + .0035, x0 + .0335, yy - .0015, hmax=.0270, align='CENTER')
    fitbox('มาเลเซีย', HC, WHITE_, x0 + .004, x0 + .033, yy - .0015, hmax=.0070, align='CENTER')
    y = fitbox('บอลไทยเฮ!', HX, RED_H, x0 + .037, x1 - .0015, T - .0025, hmax=.0175)
    y = fitbox('บุกชนะ 2-1', HX, INK_, x0 + .037, x1 - .0015, y - .0012, hmax=.0150)
    label('ลุ้นเข้ารอบรองฯ  หน้า 18', .0036, INK_, x0 + .037, y - .0042, x1 - x0 - .039, 'LEFT', BB)
    x0, x1 = colx(6), colx(6) + spanw(2)                                # 3: red, money
    p_rect((x0 + x1) / 2, (T + TB) / 2, x1 - x0, T - TB, RED_H)
    label('ร้านทองแห่ซื้อรับปีใหม่', .0042, YEL, x0 + .0018, T - .0050, x1 - x0 - .004, 'LEFT', HCB)
    y = fitbox('‘ทองพุ่ง’', HX, WHITE_, x0 + .0018, x1 - .0018, T - .0090, hmax=.0225, stretch=1.1)
    y = fitbox('บาทละ 42,750', HC, YEL, x0 + .0018, x1 - .0018, y - .0012, hmax=.0085)
    label('หน้า 7', .0036, WHITE_, x1 - .0018, TB + .0030, None, 'RIGHT', BB)
    # ---------------------------------------------------------------- lead: kicker, the screaming headline on black
    PWD = spanw(6); PR = L + PWD; K0 = TB - .0022; kh = .0094
    bar(L, PR, K0 - kh / 2, kh, RED_H, 'สลด! เพลิงลุกห้องแล็บไฟฟ้ากำลังชั้น 4 กลางดึก  ตร.คาดไฟฟ้าลัดวงจร  คณะฯ สั่งปิดชั้น 4 ไม่มีกำหนด',
        YEL, HCB, size=.0060)
    ht = K0 - kh - .0006; hx1 = PR - .014
    H1, H2 = 'ไฟไหม้ ‘แล็บ’ ตึกวิศวฯ', 'อาจารย์ดับคาห้อง นศ. 4 คนหนีรอด'
    y1 = fitbox(H1, HX, WHITE_, L + .0035, hx1, ht - .0035, hmax=.080, stretch=1.45, draw=False)
    y2 = fitbox(H2, HC, YEL, L + .0035, hx1, y1 - .0028, hmax=.034, stretch=1.05, draw=False)
    pb = y2 - .0035
    p_rect((L + PR) / 2, (ht + pb) / 2, PWD, ht - pb, BLACK_)
    fitbox(H1, HX, WHITE_, L + .0035, hx1, ht - .0035, hmax=.080, stretch=1.45)
    fitbox(H2, HC, YEL, L + .0035, hx1, y1 - .0028, hmax=.034, stretch=1.05)
    # ---------------------------------------------------------------- the press photo, caption straight under it
    ptop = pb - .0015; ph_ = PWD / 1.55; pbot = ptop - ph_
    picture(L + PWD / 2, ptop - ph_ / 2, PWD, ph_, press_photo(1.55), frame=False)
    ANCH.update(ptop=ptop, pbot=pbot, ph=ph_)
    cs = .0046; c1 = pbot - .0040; c2 = c1 - cs * 1.22
    tag = 'ระทึก!'; tgw = tw(tag, HCB, cs) + .0024
    bar(L, L + tgw, c1, cs * 1.15, RED_H, tag, WHITE_, HCB, size=cs, align='CENTER', pad=.0004)
    CAP1 = ('เจ้าหน้าที่|ดับ|เพลิง|ใช้|รถ|บันได|ฉีด|น้ำ|สกัด|เพลิง|ที่|ลุก|ไหม้|ห้อง|ปฏิบัติ|การ|ไฟฟ้า|กำลัง ชั้น 4 อาคาร|ภาค|วิชา|วิศวกรรม|ไฟฟ้า '
            'เมื่อ|ค่ำ|วันที่ 11 ธ.ค. ขณะ|นัก|ศึกษา|และ|ประชาชน|ยืน|มุง|ดู|อยู่|ด้าน|ล่าง')
    xs_ = L + tgw + .0012; s1 = set_lines(CAP1, PR - xs_, cs, BB, 0)[0][0]
    draw_line(s1, xs_, c1 - _xc(BB) * cs, PR - xs_, cs, BB, INK_, True)
    rest = CAP1.replace('|', '')[len(s1):].strip()
    x = L; yb = c2 - _xc(BB) * cs
    for s, f in ((rest + ' เพลิงลุกโชนออกทางหน้าต่างห้อง ', BB), ('EE-417', BB), (' ก่อนควบคุมได้ (ภาพ: ทีมข่าวนครข่าว)', BR)):
        o = p_text(s, cs, INK_, x, yb, None, 'LEFT', font=f)
        if s == 'EE-417':
            b = gb(s, f); ANCH['EE417'] = (x + b[0] * cs, x + b[1] * cs, yb + (b[2] + b[3]) / 2 * cs, (b[3] - b[2]) * cs)
        x += tw(s, f, cs)
    ANCH.update(cap2_end=x, cap2_y=c2, caption_end=c2 - cs * .75)
    RY = c2 - .0112; ANCH['RY'] = RY
    p_rect(0, RY, R - L, .0009, INK_)
    # ---------------------------------------------------------------- right of the headline: the lecturer cut out of his ID photo
    x6, w2 = colx(6), spanw(2); nb_t = pb + .0142
    p_rect(x6 + w2 / 2, (nb_t + pb) / 2, w2, nb_t - pb, RED_H)
    label('ผศ.ดร.ประเสริฐ ศรีวงศ์ชัย', .0056, WHITE_, x6 + .0015, nb_t - .0040, w2 - .003, 'LEFT', HCB)
    label('อาจารย์ประจำภาควิชา วัย 58 ปี ผู้เสียชีวิต', .0036, YEL, x6 + .0015, pb + .0036, w2 - .003, 'LEFT', BB)
    cut = crop_px(load_rgba(PREV_PORTRAITS / 'Prasert_cutout.png'), 62, 112, 538, 700)
    cut[..., :3] = np.clip((cut[..., :3] - .5) * 1.06 + .5, 0, 1)
    chh = K0 + .003 - nb_t; cww = chh * cut.shape[1] / cut.shape[0]; cl = PR - .011
    CUTS.append((cl + cww / 2, nb_t + chh / 2, cww, chh, cut))
    qx0 = cl + cww + .001
    for j, (s, f, c) in enumerate((('“อาจารย์', HC, RED_H), ('อยู่ดึก', HC, RED_H), ('ทุกคืน”', HC, RED_H))):
        fitbox(s, f, c, qx0, R, nb_t + .038 - j * .0105, hmax=.0092, align='RIGHT')
    label('- รปภ.อาคาร', .0034, INK_, R, nb_t + .0035, None, 'RIGHT', BB)
    # Lead story in two narrow columns, then two more pictures from the scene with reverse caption bars.
    cb = .0066; pbh, pah = .043, .054
    pb_bot = ANCH['caption_end']; pb_top = pb_bot + cb + pbh; pa_bot = pb_top + .0022; pa_top = pa_bot + cb + pah
    st = pb - .0038; n = int((st - pa_top - .002) / BP) + 1
    flow(LEAD, [(x6, st, CW, n), (colx(7), st, CW, n)], BS, BP, BR, INK_, lead=('นครข่าว – ', BB), jump='(อ่านต่อหน้า 12)')
    raw = load_rgba(ROOT / 'ArtSource/Blender/PressPhotos/Fire_EE417.png')
    picture(x6 + w2 / 2, pa_top - pah / 2, w2, pah, prepress(crop_px(raw, 690, 248, 1180, 570), 1.08), frame=False)
    bar(x6, x6 + w2, pa_bot + cb / 2, cb, BLACK_, 'เพลิงโหมห้องแล็บชั้น 4 ก่อนรถบันไดเข้าถึง', WHITE_, BB, size=.0036)
    picture(x6 + w2 / 2, pb_top - pbh / 2, w2, pbh, prepress(crop_px(raw, 236, 868, 690, 1120), 1.1, .55), frame=False)
    bar(x6, x6 + w2, pb_bot + cb / 2, cb, BLACK_, 'นศ.-ชาวบ้านมุงดูเหตุการณ์ด้านล่าง', WHITE_, BB, size=.0036)
    # ---------------------------------------------------------------- second row of stories
    SBT = RY - .0022; ab_t = BOTY + .046; SBB = ab_t + .0035
    for c in (3, 6): p_rect(colx(c) - GUT / 2, (SBT + SBB) / 2, .0003, SBT - SBB, INK_)
    # Expert warning, cols 0-2: white and yellow on a blue panel, picture, short teaser.
    w3 = spanw(3)
    y = fitbox('‘ตึกเก่า สายไฟเสื่อม’', HX, WHITE_, L + .0025, L + w3 - .0025, SBT - .0112, hmax=.026, stretch=1.15, draw=False)
    y_ = fitbox('เสี่ยงซ้ำรอยไฟไหม้!', HC, YEL, L + .0025, L + w3 - .0025, y - .0016, hmax=.0125, draw=False)
    pb2 = y_ - .0028
    p_rect(L + w3 / 2, (SBT + pb2) / 2, w3, SBT - pb2, NAVY_H)
    bar(L, L + .036, SBT - .0047, .0084, YEL, 'นักวิชาการเตือน', INK_, HCB, size=.0054)
    fitbox('‘ตึกเก่า สายไฟเสื่อม’', HX, WHITE_, L + .0025, L + w3 - .0025, SBT - .0112, hmax=.026, stretch=1.15)
    fitbox('เสี่ยงซ้ำรอยไฟไหม้!', HC, YEL, L + .0025, L + w3 - .0025, y - .0016, hmax=.0125)
    w2_ = spanw(2); nph = w2_ / 1.25; nt = pb2 - .0018
    nat = expert_photo()
    x1_ = colx(1)
    picture(x1_ + w2_ / 2, nt - nph / 2, w2_, nph, prepress(nat, 1.18, .5), 'k', frame=False)
    bar(x1_, x1_ + w2_, nt - nph - .0033, .0066, BLACK_, 'ดร.ณัฐวุฒิ แสงทอง นักวิชาการด้านความปลอดภัยระบบไฟฟ้า', WHITE_, BB, size=.0035)
    e0 = nt - nph - .0066 - .0038; et = pb2 - .0038
    ne = int((e0 - SBB) / BP) + 1
    flow(EXPERT, [(L, et, CW, int((et - SBB) / BP) + 1), (x1_, e0, CW, ne), (colx(2), e0, CW, ne)], BS, BP, BR, INK_, jump='(อ่านต่อหน้า 4)')
    # Truck crash, cols 3-5: red letters with a black keyline, black kicker bar.
    x3 = colx(3)
    bar(x3, x3 + w3, SBT - .0047, .0084, BLACK_, 'สยองเชิงสะพานขาออกเมือง', WHITE_, HCB, size=.0054)
    y = fitbox('รถพ่วงเบรกแตก', HX, RED_H, x3 + .0008, x3 + w3 - .0008, SBT - .0112, hmax=.027, stretch=1.15, outline=BLACK_, ow=.00032)
    y = fitbox('ชนท้ายรถเมล์ เจ็บระนาว 9', HC, INK_, x3, x3 + w3, y - .0016, hmax=.0125)
    ct = y - .0040
    cy_ = flow_bal(CRASH, [colx(3 + k) for k in range(3)], ct, jump='(อ่านต่อหน้า 10)', maxn=9)
    wy = cy_ - .0040
    p_rect(x3 + w3 / 2, wy - .0065, w3, .013, GREEN_H)
    fitbox('ลมหนาวมาแล้ว!', HX, WHITE_, x3 + .002, x3 + .07, wy - .0013, hmax=.0104)
    label('อุณหภูมิลด 3-5 องศา', .0042, YEL, x3 + w3 - .0105, wy - .0065, .05, 'RIGHT', HCB)
    i_snow(x3 + w3 - .0052, wy - .0065, .0085, WHITE_)
    wt = wy - .013 - .0036
    wb = flow_bal(WEATHER, [colx(3 + k) for k in range(3)], wt)
    # A small display ad fills the foot of the column block, the way the ad desk sells every leftover inch.
    at_, ab_ = wb - .0040, SBB - .0010
    if at_ - ab_ > .018:
        acx = x3 + w3 / 2; ahh = at_ - ab_
        p_rect(acx, (at_ + ab_) / 2, w3, ahh, BLACK_); p_rect(acx, (at_ + ab_) / 2, w3 - .0016, ahh - .0016, WHITE_)
        p_rect(x3 + .021, (at_ + ab_) / 2, .040, ahh - .0016, NAVY_H)
        yy = fitbox('ติวเข้ม!', HX, YEL, x3 + .003, x3 + .039, at_ - .003, hmax=min(.016, ahh * .42), align='CENTER')
        label('ม.4-ม.6 / TCAS', .0040, WHITE_, x3 + .021, yy - .0040, .036, 'CENTER', HCB)
        br = min(.0125, (yy - .009 - ab_) / 2 - .001)
        if br > .007:
            bcy = ab_ + .0015 + br
            p_poly([(x3 + .021 + (br if k % 2 == 0 else br * .8) * math.cos(2 * math.pi * k / 24), bcy + (br if k % 2 == 0 else br * .8) * math.sin(2 * math.pi * k / 24)) for k in range(24)], YEL)
            yb_ = fitbox('ลด', HC, RED_H, x3 + .014, x3 + .028, bcy + br * .55, hmax=br * .45, align='CENTER')
            fitbox('20%', HX, RED_H, x3 + .012, x3 + .030, yb_ - .0006, hmax=br * .62, align='CENTER')
        yy = fitbox('สถาบันกวดวิชาเก่งไว', HC, NAVY_H, x3 + .044, x3 + w3 - .003, at_ - .003, hmax=.0095)
        yy = fitbox('คณิต · ฟิสิกส์ · เคมี · อังกฤษ', HCB, RED_H, x3 + .044, x3 + w3 - .003, yy - .0022, hmax=.0060)
        for j, s in enumerate(('• คอร์สเข้มปิดเทอม เริ่ม 16 ธ.ค. นี้', '• สอนโดยครูประสบการณ์กว่า 15 ปี', '• รับจำนวนจำกัด ห้องละ 25 คน',
                               '• สมัคร 2 วิชา ลดทันที 20%', '• ชั้น 2 ตึกแถวตรงข้ามตลาดเก่า')):
            if yy - .0050 - j * .0056 < ab_ + .0092: break
            label(s, .0044, INK_, x3 + .045, yy - .0050 - j * .0056, w3 - .048, 'LEFT', BB)
        bar(x3 + .041, x3 + w3 - .0008, ab_ + .0043, .0070, RED_H, 'โทร. 09-4826-2580', WHITE_, HCB, size=.0048, align='CENTER')
    # Lottery, cols 6-7: heavy red box.
    lx0, lx1 = x6, R; lcx = (lx0 + lx1) / 2; lt = SBT; lb = lt - .073
    p_rect(lcx, (lt + lb) / 2, lx1 - lx0, lt - lb, RED_H); p_rect(lcx, (lt + lb) / 2 - .0055, lx1 - lx0 - .0022, lt - lb - .0122, WHITE_)
    fitbox('ตรวจหวย', HX, WHITE_, lx0 + .0016, lx0 + .04, lt - .0016, hmax=.0078)
    label('งวด 1 ธ.ค. 67', .0036, YEL, lx1 - .0016, lt - .0056, None, 'RIGHT', BB)
    label('รางวัลที่ 1', .0042, INK_, lcx, lt - .0152, None, 'CENTER', BB)
    y = fitbox('714052', HX, RED_H, lx0 + .010, lx1 - .010, lt - .0185, hmax=.0175, align='CENTER')
    for j, (lab, num) in enumerate((('เลขหน้า 3 ตัว', '538  106'), ('เลขท้าย 3 ตัว', '271  949'))):
        xx = lx0 + (lx1 - lx0) * (.25 + .5 * j)
        label(lab, .0034, INK_, xx, y - .0045, (lx1 - lx0) / 2 - .003, 'CENTER', BB)
        fitbox(num, HC, INK_, xx - .017, xx + .017, y - .0068, hmax=.0068, align='CENTER')
    p_rect(lcx, y - .0172, lx1 - lx0 - .008, .0003, (.5, .5, .5))
    label('เลขท้าย 2 ตัว', .0040, INK_, lx0 + .0035, lb + .0078, None, 'LEFT', BB)
    fitbox('86', HX, RED_H, lcx + .006, lx1 - .004, lb + .0158, hmax=.0128, align='CENTER')
    # Index.
    iy = lb - .0045
    bar(lx0, lx1, iy - .0042, .0084, BLACK_, 'ภายในฉบับ', WHITE_, HCB, size=.0056)
    items = (('การเมือง', '2'), ('เศรษฐกิจ', '7'), ('อาชญากรรม', '10'), ('การศึกษา', '11'), ('บันเทิง', '13'), ('ดวงชะตา', '15'), ('กีฬา', '18-20'))
    for j, (a, b) in enumerate(items):
        yy = iy - .0122 - j * .0052
        if yy < SBB: break
        label(a, .0040, INK_, lx0 + .0012, yy, None, 'LEFT', BB); label(b, .0040, RED_H, lx1 - .0012, yy, None, 'RIGHT', HCB)
        p_rect(lcx, yy - .0026, lx1 - lx0, .00025, (.45, .45, .45))
    # Pump prices and the QR code to the paper's website fill the foot of the column.
    fy = yy - .0068
    if fy - SBB > .026:
        bar(lx0, lx1, fy - .0040, .0080, NAVY_H, 'ราคาน้ำมันวันนี้ (บาท/ลิตร)', WHITE_, HCB, size=.0048)
        for j, (a, b) in enumerate((('แก๊สโซฮอล์ 95', '37.95'), ('แก๊สโซฮอล์ 91', '37.58'), ('ดีเซล B7', '32.94'))):
            yy = fy - .0122 - j * .0052
            label(a, .0040, INK_, lx0 + .0012, yy, None, 'LEFT', BB); label(b, .0042, INK_, lx1 - .0012, yy, None, 'RIGHT', HCB)
            p_rect(lcx, yy - .0026, lx1 - lx0, .00025, (.45, .45, .45))
        qs = min(.024, yy - .006 - SBB)
        if qs > .014:
            p_qr(lx0 + qs / 2 + .001, SBB + qs / 2 + .0005, qs, seed=1212, rgb=INK_)
            label('สแกนอ่านข่าว', .0050, RED_H, lx0 + qs + .004, SBB + qs * .68, None, 'LEFT', HCB)
            label('ทันเหตุการณ์ ทุกวัน', .0038, INK_, lx0 + qs + .004, SBB + qs * .32, None, 'LEFT', BB)
    # ---------------------------------------------------------------- the ad band along the foot
    ah = ab_t - BOTY; acy = (ab_t + BOTY) / 2; st_h = .0066
    p_rect(0, ab_t + .0016, R - L, .0009, INK_)
    p_rect(0, acy, R - L, ah, YEL)
    rw = .105; p_rect(L + rw / 2, acy, rw, ah, RED_H); c2_ = acy + st_h / 2
    y = fitbox('นครเย็นแอร์', HX, WHITE_, L + .004, L + rw - .004, ab_t - .0022, hmax=.0135, align='CENTER')
    label('ขายส่ง-ปลีก ติดตั้ง ซ่อม ล้าง', .0044, YEL, L + rw / 2, y - .0030, rw - .01, 'CENTER', HCB)
    for k in range(2):                                                     # product drawings: split-type wall units
        ax_, ay_ = L + .027 + k * .051, BOTY + st_h + .0070
        p_rect(ax_ + .0011, ay_ - .0011, .044, .0112, (.45, .03, .05))
        p_rect(ax_, ay_, .044, .0112, WHITE_); p_rect(ax_, ay_ + .0036, .042, .0009, (.86, .86, .88))
        p_rect(ax_, ay_ - .0031, .038, .0020, (.55, .58, .62)); p_rect(ax_, ay_ - .0041, .036, .0005, (.3, .32, .35))
        p_circle(ax_ + .016, ay_ + .001, .0006, (.1, .7, .3)); label('INVERTER', .0021, (.4, .42, .45), ax_ - .012, ay_ + .001, None, 'CENTER', HSB)
    mx0, mx1 = L + rw + .004, R - .062
    y = fitbox('ลดกระหน่ำส่งท้ายปี!', HX, RED_H, mx0, mx1, ab_t - .0025, hmax=.0155, align='CENTER')
    label('แอร์ติดผนัง 12,000 BTU เริ่มต้นเพียง', .0052, INK_, (mx0 + mx1) / 2, y - .0036, mx1 - mx0, 'CENTER', HCB)
    y = fitbox('9,990.-', HX, NAVY_H, mx0 + .03, mx1 - .03, y - .0068, hmax=.0145, align='CENTER')
    pts = [(R - .032 + (.0225 if k % 2 == 0 else .0175) * math.cos(2 * math.pi * k / 28 + .1), c2_ + (.0205 if k % 2 == 0 else .016) * math.sin(2 * math.pi * k / 28 + .1)) for k in range(28)]
    p_poly(pts, RED_H)
    y = fitbox('ผ่อน 0%', HX, WHITE_, R - .049, R - .015, c2_ + .0085, hmax=.0095, align='CENTER')
    fitbox('นาน 10 เดือน', HC, YEL, R - .046, R - .018, y - .001, hmax=.0060, align='CENTER')
    bar(L, R, BOTY + st_h / 2, st_h, BLACK_, 'สาขา ตลาดเก่า · ถนนเลี่ยงเมือง · ตรงข้ามมหาวิทยาลัย   โทร. 08-6173-2245   ติดตั้งฟรี! รับประกันคอมเพรสเซอร์ 5 ปี',
        WHITE_, HCB, size=.0040, align='CENTER')


# ================================================================== the reader's ballpoint
def pen_layer(w, h):
    x0, x1, yc, gh = ANCH['EE417']; cx = (x0 + x1) / 2; rx = (x1 - x0) / 2 + .0027; ry = gh / 2 + .0021
    rng = random.Random(417); pts = []
    for k in range(76):                                                     # a little more than one loop, then away
        t = k / 60 * 2 * math.pi + 2.3; drift = 1 + .06 * math.sin(t * .7) + k * .0009
        pts.append((cx + rx * drift * math.cos(t) + rng.uniform(-.00012, .00012), yc + ry * drift * math.sin(t) + rng.uniform(-.00012, .00012)))
    for a, b in zip(pts, pts[1:]): p_line([a, b], .0005 * rng.uniform(.85, 1.1), PEN)
    for k in range(18):                                                     # second, harder pass over the bottom
        t = 3.6 + k * .1; p_line([(cx + rx * 1.04 * math.cos(t), yc + ry * 1.05 * math.sin(t)), (cx + rx * 1.04 * math.cos(t + .1), yc + ry * 1.05 * math.sin(t + .1))], .00045, PEN)
    # "417" squeezed under the ring, over the rule, underlined twice.
    nx, ny = cx + .001, yc - ry - .0068
    o = p_hand('417', .0108, PEN, nx, ny, .022, 'CENTER', font=M, seed=811, slant=.08, wobble=.9); o.rotation_euler.z = .06
    p_hline([(nx - .009, ny - .0015), (nx + .010, ny - .0008)], .0005, PEN, seed=5, jitter=.00022)
    p_hline([(nx - .007, ny - .0028), (nx + .008, ny - .0022)], .00045, PEN, seed=7, jitter=.00022)
    # The sentence in the light space at the end of the caption, pressed hard, drifting up.
    sx = ANCH['cap2_end'] + .005; sw = LM + spanw(6) - .002 - sx
    o = p_hand('เราปิดประตูตามหลัง', .0128, PEN, sx, ANCH['cap2_y'] - .0052, sw, 'LEFT', font=FONT_H, seed=812, slant=.12, wobble=1.3)
    o.rotation_euler.z = .03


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
    # ---------------------------------------------------------------- cut-out photos pasted over the layout, thin white keyline
    cutmasks = []
    for (x, y, w_, h_, a) in CUTS:
        c0 = int(round((x - w_ / 2 + PW / 2) * s)); r0 = int(round((y - h_ / 2 + PH / 2) * s))
        cw_ = min(W - c0, int(round(w_ * s))); ch_ = min(H - r0, int(round(h_ * s)))
        pm = a.copy(); pm[..., :3] *= pm[..., 3:4]                                      # premultiply: no dark fringe
        im = resample(pm, ch_, cw_); al = np.clip(im[..., 3], 0, 1)
        col = im[..., :3] / np.maximum(al, 1e-4)[..., None]
        al = np.clip((al - .5) * 3 + .5, 0, 1)                                          # a scalpel edge, not a soft matte
        key = np.clip(dilate((al > .3).astype(np.float32), 3), 0, 1); key = .6 * key + .4 * _blur(key, 1)
        sl = (slice(r0, r0 + ch_), slice(c0, c0 + cw_))
        reg = rgb[sl] * (1 - key[..., None]) + key[..., None]
        rgb[sl] = reg * (1 - al[..., None]) + np.clip(col, 0, 1) * al[..., None]
        cutmasks.append((sl, r0, c0, al))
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
    for sl, r0, c0, al in cutmasks:                                         # the cut-out prints as a colour halftone
        rc = 1 - rgb[sl]; kk = rc.min(axis=2) * .72; dd = np.maximum(1 - kk, 1e-4)
        plates = [np.clip((rc[..., i] - kk) / dd, 0, 1) for i in range(3)] + [kk]
        for P, out, ang in zip(plates, (C, Mg, Y, K), (15, 75, 0, 45)):
            P = P + .12 * 4 * P * (1 - P) * .5
            out[sl] = np.where(al > .5, am_screen(np.clip(P, 0, 1), r0, c0, ang, CELL), out[sl])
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
    r1 = int((ANCH['pbot'] + .075 + PH / 2) * s); r0 = int((ANCH['RY'] - .03 + PH / 2) * s)
    c0 = int((LM - .004 + PW / 2) * s); c1 = int((colx(6) + .035 + PW / 2) * s)
    save_png(final[r0:r1, c0:c1], PRINTS / 'NewspaperFront_detail.png')
    print('NEWSPAPER FINISHED', PRINTS / 'NewspaperFront.png', final.shape)


make_print('NewspaperBack', PW, PH, (1, 1, 1), back_page, ppm=3000)
SCREENS.clear()
make_print('NewspaperFront_flat', PW, PH, (1, 1, 1), front, ppm=99999)
make_print('NewspaperPen', PW, PH, None, pen_layer, ppm=99999, transparent=True)
finish_page()
