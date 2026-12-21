"""AFTER HOURS - printed graphics (executed inside build_props.py, which provides make_print and the p_* drawing helpers).

Every piece of lettering in the game is one of these pictures, designed like the real thing on a Thai engineering
campus: faculty announcements on letterhead in Sarabun with Thai numerals, a signature and a stamp; PR-style posters
with Kanit headlines, icons, QR codes and tear-off strips; ISO-style safety signs; a you-are-here floor plan; real
handwriting on chalk and marker boards. The faculty and people are fictional: no real university's name or seal.
Coordinates are metres on the sheet, origin at its centre, +y up. Colours are sRGB.
"""
import numpy as np

WHITE = (.97, .97, .95); PAPER = (.96, .95, .92); INK = (.09, .09, .11); GREY = (.45, .46, .48); PALE = (.86, .86, .84)
MAROON = (.47, .07, .11); MAROON_D = (.30, .04, .07); GOLD = (.87, .66, .16); NAVY = (.06, .14, .33); BLUE = (.12, .36, .74)
RED = (.80, .10, .10); GREEN = (.0, .52, .27); LIME = (.55, .78, .25); YELLOW = (.99, .80, .05)
ORANGE = (.96, .47, .09); PURPLE = (.36, .15, .50); PINK = (.93, .40, .55); PEN = (.10, .20, .62)
CHALK = (.88, .89, .84); CHALK_Y = (.95, .87, .45); CHALK_P = (.95, .62, .72); SLATE = (.12, .22, .17)
SR, SB, K, H, M = FONT_SR, FONT_SB, FONT_K, FONT_H, FONT_M


# ================================================================== picture finishing (numpy, sRGB, rows bottom-up)
def _lowfreq(h, w, cells, seed):
    g = np.random.default_rng(seed).random((cells + 2, cells + 2))
    ys, xs = np.linspace(0, cells, h), np.linspace(0, cells, w)
    y0, x0 = ys.astype(int), xs.astype(int)
    fy, fx = (ys - y0)[:, None], (xs - x0)[None, :]
    fy, fx = fy * fy * (3 - 2 * fy), fx * fx * (3 - 2 * fx)
    a, b, c, d = g[y0][:, x0], g[y0][:, x0 + 1], g[y0 + 1][:, x0], g[y0 + 1][:, x0 + 1]
    return (a * (1 - fx) + b * fx) * (1 - fy) + (c * (1 - fx) + d * fx) * fy


def _fbm(h, w, seed, base=4, octaves=4):
    return sum(_lowfreq(h, w, base * 2 ** i, seed + i) * .5 ** i for i in range(octaves)) / sum(.5 ** i for i in range(octaves))


def _blur(m, r):
    for axis in (0, 1):
        pad = [(r + 1, r) if k == axis else (0, 0) for k in range(2)]
        c = np.cumsum(np.pad(m, pad, mode='edge'), axis=axis); n = m.shape[axis]
        m = (np.take(c, range(2 * r + 1, 2 * r + 1 + n), axis) - np.take(c, range(0, n), axis)) / (2 * r + 1)
    return m


def paper(age=.0, seed=0, grain=.018):
    """Printed paper: grain, ink a little faded, yellowing, blotches and darker edges with age."""
    def f(a):
        h, w = a.shape[:2]; rgb = a[..., :3]
        n = _fbm(h, w, seed, 3, 4)[..., None]
        rgb = rgb * (1 - .16 * age) + .16 * age * np.array(PAPER)
        rgb = rgb * (1 - age * np.array([0, .03, .13])) * (1 - .2 * age * (n - .5))
        yy, xx = np.mgrid[0:h, 0:w]; edge = np.maximum(abs(yy / h - .5), abs(xx / w - .5)) * 2
        rgb = rgb * (1 - age * .16 * np.clip((edge - .82) / .18, 0, 1))[..., None]
        a[..., :3] = rgb + np.random.default_rng(seed).normal(0, grain, (h, w))[..., None]; return a
    return f


def copier(seed=0, strength=1.0, folds=(), skew=.35):
    """Office photocopy / laser print on top of paper(): toner spreads a little and goes slightly grey and uneven, the
    sheet sits a fraction of a degree crooked on the glass, the lid leaves a grey edge band, the drum drops a faint
    streak and a scatter of toner specks; fold creases catch the light. Folds are fractions of the height (0 = bottom)."""
    def f(a):
        h, w = a.shape[:2]; rng = np.random.default_rng(seed); rgb = a[..., :3]
        # Skew: resample the whole page by a tiny rotation about its centre (nearest pixel, a real copier is no better).
        ang = np.radians(skew * (rng.random() * 2 - 1)); yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
        cy, cx = h / 2, w / 2; sy = (yy - cy) * np.cos(ang) - (xx - cx) * np.sin(ang) + cy; sx = (yy - cy) * np.sin(ang) + (xx - cx) * np.cos(ang) + cx
        inside = (sy >= 0) & (sy < h) & (sx >= 0) & (sx < w)
        src = rgb[np.clip(sy.astype(int), 0, h - 1), np.clip(sx.astype(int), 0, w - 1)]
        rgb = np.where(inside[..., None], src, rgb[0, 0])
        # Toner: dark strokes thicken by a pixel and print a little short of black, patchily.
        lum = rgb.mean(axis=2); dark = np.clip((.6 - lum) / .6, 0, 1)
        spread = 1 - _blur(dark, 1) * .55 * strength
        rgb = np.minimum(rgb, spread[..., None] * rgb.max(axis=2, keepdims=True) + (1 - spread[..., None]) * .1)
        rgb = rgb + (dark * .09 * strength * (_fbm(h, w, seed + 3, 6, 3) - .3))[..., None]
        # Lid band and drum streak.
        edge = np.clip(1 - xx / (w * .025), 0, 1) ** 2 * .22 * strength
        streak = np.exp(-((xx - w * (.2 + .6 * rng.random())) / 1.6) ** 2) * .05 * strength
        rgb = rgb * (1 - (edge + streak)[..., None])
        # Toner specks: a few hundred single dots and some 2-3 px clusters.
        for _ in range(int(h * w * 1.2e-5 * strength) + 20):
            y0, x0, r = rng.integers(0, h), rng.integers(0, w), rng.integers(1, 3)
            rgb[max(0, y0 - r):y0 + r, max(0, x0 - r):x0 + r] *= .25 + .3 * rng.random()
        # Fold creases: a thin bright ridge with a soft shadow on one side.
        for k, fy in enumerate(folds):
            d = (yy - fy * h) / max(1, h * .004)
            rgb = rgb * (1 + (.06 * np.exp(-d * d) - .07 * np.exp(-((d - 2.2) / 1.6) ** 2) * (1 if k % 2 == 0 else -1)))[..., None]
        a[..., :3] = rgb; return a
    return f


def chain(*fx):
    def f(a):
        for g in fx: a = g(a)
        return a
    return f


PORTRAITS = ROOT / 'ArtSource/Blender/Portraits'


def photo(name, aspect, bw=False, contrast=1.0, grain=.02, seed=0):
    """An ID photo rendered by build_portraits.py (rows bottom-up, sRGB), cropped to width/height = aspect.
    Falls back to the drawn placeholder if the portraits have not been rendered."""
    path = PORTRAITS / f'{name}.png'
    if not path.exists(): print('PORTRAIT MISSING', path); return portrait(seed)
    img = bpy.data.images.load(str(path), check_existing=True); W, H = img.size
    a = np.empty(W * H * 4, np.float32); img.pixels.foreach_get(a); a = a.reshape(H, W, 4).copy()
    cw, ch = (W, int(W / aspect)) if W / H < aspect else (int(H * aspect), H)
    x0, y0 = (W - cw) // 2, H - ch  # keep the top of the head
    a = a[y0:y0 + ch, x0:x0 + cw]
    if bw: a[..., :3] = (a[..., 0] * .3 + a[..., 1] * .59 + a[..., 2] * .11)[..., None]
    a[..., :3] = np.clip((a[..., :3] - .5) * contrast + .5, 0, 1) + np.random.default_rng(seed).normal(0, grain, a[..., :1].shape)
    a[..., 3] = 1
    return np.clip(a, 0, 1)


# Plausible Thai body copy for columns and paragraphs too small to read in the world (fictional, no real names).
FILLER = ('ด้านเจ้าหน้าที่ตำรวจสถานีตำรวจภูธรท้องที่ได้รับแจ้งเหตุเมื่อเวลาประมาณ 21.40 น. จึงประสานรถดับเพลิง '
          'จำนวน 4 คันเข้าระงับเหตุ ใช้เวลากว่า 40 นาทีจึงสามารถควบคุมเพลิงไว้ได้ เบื้องต้นคาดว่าเกิดจากไฟฟ้าลัดวงจร '
          'บริเวณตู้ควบคุมไฟฟ้าภายในห้องปฏิบัติการ ทั้งนี้เจ้าหน้าที่พิสูจน์หลักฐานจะเข้าตรวจสอบที่เกิดเหตุอย่างละเอียดอีกครั้ง '
          'ในวันรุ่งขึ้น ขณะที่ผู้บริหารคณะฯ ได้สั่งปิดอาคารชั้น 4 ไม่มีกำหนด และงดการเรียนการสอนภาคปฏิบัติ '
          'จนกว่าจะตรวจสอบระบบไฟฟ้าทั้งอาคารแล้วเสร็จ ด้านนักศึกษาทั้ง 4 รายได้รับบาดเจ็บเล็กน้อยจากการหนีออกทางหน้าต่าง '
          'แพทย์ให้กลับบ้านได้ในคืนเดียวกัน ญาติของผู้เสียชีวิตเดินทางมารับศพเมื่อช่วงเช้า โดยจะประกอบพิธีทางศาสนา '
          'ที่วัดใกล้บ้านเกิด เพื่อนร่วมงานต่างกล่าวถึงผู้ตายว่าเป็นอาจารย์ที่เข้มงวด ทุ่มเทให้กับงานสอน และมักอยู่ทำงาน '
          'ในอาคารจนดึกเป็นประจำ ')


_MARKS = set(range(0x0E31, 0x0E32)) | set(range(0x0E33, 0x0E3B)) | set(range(0x0E47, 0x0E4F)) | {0x0E30, 0x0E32, 0x0E45}
_LEADING = set(range(0x0E40, 0x0E45))


def _thai_break(text, start, chars):
    """End index for a line of about `chars` characters: at a phrase space if one is near, otherwise never between a
    consonant and its vowel / tone marks (a line must not start with a floating mark or end on a leading vowel)."""
    end = start + chars; sp = text.rfind(' ', start + int(chars * .6), end)
    if sp > 0: return sp + 1
    for _ in range(4):
        if ord(text[end]) in _MARKS or ord(text[end - 1]) in _LEADING: end += 1
        else: break
    return end


def body_text(x, y, w, n, pitch, size, rgb=INK, seed=0, last=.6, font=None):
    """Real running text (Thai filler) set in lines of width w: reads as print up close, unlike grey blocks."""
    font = font or SR; per = max(8, int(w / (size * .43))); text = FILLER * 4
    start = _thai_break(text, (seed * 97) % len(FILLER), 1)
    for k in range(n):
        chars = per if k < n - 1 else max(4, int(per * last))
        end = _thai_break(text, start, chars); line = text[start:end].strip(); start = end
        p_text(line, size, rgb, x, y - k * pitch, w if k < n - 1 else w * last, 'LEFT', bold=False, font=font)


def acrylic(seed=0):
    def f(a):
        h, w = a.shape[:2]
        a[..., :3] = a[..., :3] * (1 - .05 * _fbm(h, w, seed, 2, 3)[..., None]) + np.random.default_rng(seed).normal(0, .006, (h, w))[..., None]
        return a
    return f


def chalk_fx(bg, seed=0):
    """Chalk on a slate board: broken grainy strokes, dust haze around writing, eraser smears, mottled board."""
    bgv = np.array(bg)
    def f(a):
        h, w = a.shape[:2]; rgb = a[..., :3]; rng = np.random.default_rng(seed)
        m = np.clip(np.linalg.norm(rgb - bgv, axis=2) / .45, 0, 1)
        stroke = m * np.clip(.25 + .95 * rng.random((h, w)), 0, 1) * (.6 + .4 * _fbm(h, w, seed, 60, 2))
        board = bgv * (.88 + .2 * _fbm(h, w, seed + 5, 5, 4))[..., None]
        smear = np.clip(_lowfreq(h, w // 3 + 1, 4, seed + 9)[:, np.linspace(0, w // 3, w).astype(int)] * 1.7 - .85, 0, 1)
        board = board + (np.array(CHALK) - board) * (smear * .16 + _blur(m, 6) * .18)[..., None]
        a[..., :3] = board * (1 - stroke[..., None]) + rgb * stroke[..., None]; return a
    return f


def marker_ink(fade=1.0, seed=0):
    """Whiteboard marker: streaky ink on a transparent sheet."""
    def f(a):
        h, w = a.shape[:2]
        a[..., 3] = a[..., 3] * fade * (.7 + .3 * _fbm(h, w, seed, 40, 2)) * (.85 + .15 * np.random.default_rng(seed).random((h, w)))
        return a
    return f


def portrait(seed=0, shirt=(.9, .9, .88), bg0=(.30, .33, .38), bg1=(.55, .58, .62), hair=(.07, .06, .06), skin=(.55, .42, .33), n=160):
    """A low-quality printed photo of a student in uniform; blurred, no real likeness."""
    yy, xx = np.mgrid[0:n, 0:n] / n
    img = np.ones((n, n, 4))
    for k in range(3): img[..., k] = bg0[k] + (bg1[k] - bg0[k]) * yy
    def soft(d, r=.02): return np.clip(.5 - d / r, 0, 1)
    body = soft(np.sqrt(((xx - .5) / .44) ** 2 + ((yy - .02) / .34) ** 2) - 1, .05)
    neck = soft(np.maximum(abs(xx - .5) - .07, abs(yy - .36) - .08), .03)
    head = soft(np.sqrt(((xx - .5) / .15) ** 2 + ((yy - .58) / .19) ** 2) - 1, .06)
    hairm = soft(np.sqrt(((xx - .5) / .165) ** 2 + ((yy - .64) / .17) ** 2) - 1, .05) * (yy > .6)
    for mask, col in ((body, shirt), (neck, skin), (head, skin), (hairm, hair)):
        for k in range(3): img[..., k] = img[..., k] * (1 - mask) + col[k] * mask
    for k in range(3): img[..., k] = _blur(img[..., k], 2)
    img[..., :3] += np.random.default_rng(seed).normal(0, .045, (n, n, 1))
    return np.clip(img, 0, 1)


# ================================================================== icons (centred at x, y; s = size)
def p_ellipse(x, y, rx, ry, rgb, seg=40):
    return p_poly([(x + rx * math.cos(2 * math.pi * i / seg), y + ry * math.sin(2 * math.pi * i / seg)) for i in range(seg)], rgb)


def gear(x, y, r, rgb, teeth=10, hole=None):
    pts = []
    for i in range(teeth * 4):
        a = 2 * math.pi * i / (teeth * 4); rr = r if (i // 2) % 2 == 0 else r * .8
        pts.append((x + rr * math.cos(a), y + rr * math.sin(a)))
    p_poly(pts, rgb)
    if hole: p_circle(x, y, r * .34, hole)


def bolt(x, y, s, rgb):
    p_poly([(x + a * s, y + b * s) for a, b in ((-.12, .5), (.25, .5), (.04, .08), (.25, .08), (-.18, -.5), (-.01, -.06), (-.2, -.06))], rgb)


def emblem(x, y, r, ring=GOLD, field=MAROON):
    """Generic faculty emblem: gear ring and lightning bolt (not any real university's seal)."""
    gear(x, y, r, ring, 14); p_circle(x, y, r * .74, field); p_circle(x, y, r * .62, ring, 40, r * .56); bolt(x, y, r, ring)


def i_clock(x, y, s, c):
    p_circle(x, y, s * .45, c, 40, s * .37); p_line([(x, y + s * .25), (x, y), (x + s * .17, y - s * .08)], s * .07, c)


def i_pin(x, y, s, c, hole=WHITE):
    p_circle(x, y + s * .12, s * .3, c); p_poly([(x - s * .26, y + s * .02), (x + s * .26, y + s * .02), (x, y - s * .45)], c); p_circle(x, y + s * .12, s * .12, hole)


def i_cal(x, y, s, c, sheet=WHITE):
    p_round(x, y - s * .04, s * .84, s * .76, s * .08, c); p_rect(x, y - s * .12, s * .7, s * .48, sheet)
    for dx in (-.22, .22): p_rect(x + dx * s, y + s * .38, s * .08, s * .16, c)
    for i in range(3):
        for j in range(2): p_rect(x + (i - 1) * s * .2, y - s * .02 - j * s * .2, s * .12, s * .12, c)


def i_phone(x, y, s, c, screen=WHITE):
    p_round(x, y, s * .5, s * .9, s * .08, c); p_rect(x, y + s * .02, s * .4, s * .66, screen); p_circle(x, y - s * .37, s * .035, screen)


def i_user(x, y, s, c):
    p_circle(x, y + s * .2, s * .2, c)
    p_poly([(x + s * .38 * math.cos(math.pi * i / 16), y - s * .42 + s * .42 * math.sin(math.pi * i / 16)) for i in range(17)], c)


def i_users(x, y, s, c):
    i_user(x - s * .28, y - s * .02, s * .7, c); i_user(x + s * .28, y - s * .02, s * .7, c); i_user(x, y + s * .02, s * .85, c)


def i_bulb(x, y, s, c):
    p_circle(x, y + s * .12, s * .3, c)
    p_poly([(x - s * .17, y - s * .1), (x + s * .17, y - s * .1), (x + s * .12, y - s * .24), (x - s * .12, y - s * .24)], c)
    for k in range(2): p_rect(x, y - s * (.3 + k * .09), s * .22, s * .05, c)
    for a in range(-2, 3):
        t = a * .55; p_line([(x + s * .4 * math.sin(t), y + s * .12 + s * .4 * math.cos(t)), (x + s * .5 * math.sin(t), y + s * .12 + s * .5 * math.cos(t))], s * .05, c)


def i_snow(x, y, s, c):
    for k in range(3):
        a = math.pi * k / 3; dx, dy = math.cos(a) * s * .45, math.sin(a) * s * .45
        p_line([(x - dx, y - dy), (x + dx, y + dy)], s * .07, c)
        for sg in (-1, 1):
            bx, by = x + sg * dx * .65, y + sg * dy * .65
            for t in (-1, 1): p_line([(bx, by), (bx + sg * dx * .25 + t * dy * .25, by + sg * dy * .25 - t * dx * .25)], s * .05, c)


def i_ac(x, y, s, c, bg=WHITE):
    p_round(x, y + s * .1, s * .95, s * .45, s * .08, c); p_rect(x, y + s * .02, s * .75, s * .05, bg)
    for k in range(3): p_line([(x + (k - 1) * s * .25, y - s * .2), (x + (k - 1) * s * .3, y - s * .42)], s * .05, c)


def i_burger(x, y, s, c, gap=WHITE):
    p_poly([(x + s * .42 * math.cos(math.pi * i / 16), y + s * .05 + s * .32 * math.sin(math.pi * i / 16)) for i in range(17)], c)
    p_rect(x, y - s * .02, s * .9, s * .06, gap); p_rect(x, y - s * .1, s * .86, s * .1, c); p_round(x, y - s * .28, s * .82, s * .14, s * .05, c)


def i_cup(x, y, s, c):
    p_poly([(x - s * .25, y + s * .3), (x + s * .25, y + s * .3), (x + s * .18, y - s * .45), (x - s * .18, y - s * .45)], c)
    p_rect(x, y + s * .34, s * .6, s * .08, c); p_line([(x + s * .05, y + s * .38), (x + s * .15, y + s * .55)], s * .05, c)


def i_door(x, y, s, c, bg=WHITE):
    p_rect(x, y, s * .5, s * .86, c); p_rect(x - s * .01, y, s * .4, s * .76, bg); p_circle(x + s * .12, y, s * .04, c)


def i_warn(x, y, s, c=INK, fill=YELLOW, mark=True):
    p_poly([(x - s * .5, y - s * .42), (x + s * .5, y - s * .42), (x, y + s * .46)], c)
    p_poly([(x - s * .38, y - s * .35), (x + s * .38, y - s * .35), (x, y + s * .32)], fill)
    if mark: p_rect(x, y - s * .02, s * .08, s * .3, c); p_circle(x, y - s * .25, s * .05, c)


def i_prohibit(x, y, r):
    p_circle(x, y, r, RED, 48, r * .82); p_line([(x - r * .62, y + r * .62), (x + r * .62, y - r * .62)], r * .18, RED)


def i_cctv(x, y, s, c):
    p_poly([(x - s * .45, y + s * .05), (x + s * .3, y + s * .25), (x + s * .38, y + s * .02), (x - s * .38, y - s * .18)], c)
    p_rect(x + s * .25, y - s * .25, s * .07, s * .35, c); p_rect(x + s * .25, y - s * .42, s * .3, s * .06, c)


def i_monitor(x, y, s, c, screen=WHITE):
    p_round(x, y + s * .1, s * .9, s * .6, s * .04, c); p_rect(x, y + s * .12, s * .78, s * .46, screen)
    p_rect(x, y - s * .27, s * .1, s * .15, c); p_rect(x, y - s * .36, s * .4, s * .05, c)


def i_db(x, y, s, c, line=WHITE):
    p_rect(x, y - s * .05, s * .6, s * .7, c); p_ellipse(x, y + s * .3, s * .3, s * .1, c); p_ellipse(x, y - s * .4, s * .3, s * .1, c)
    for dy in (.12, -.12): p_line([(x - s * .3, y + dy * s), (x + s * .3, y + dy * s)], s * .03, line)


def i_rack(x, y, s, c, slot=WHITE):
    p_rect(x, y, s * .6, s * .9, c)
    for k in range(5): p_rect(x - s * .04, y + s * (.32 - k * .16), s * .38, s * .05, slot); p_circle(x + s * .2, y + s * (.32 - k * .16), s * .025, LIME)


def i_check(x, y, s, c): p_line([(x - s * .35, y), (x - s * .1, y - s * .28), (x + s * .38, y + s * .3)], s * .14, c)


def i_idcard(x, y, s, c, bg=WHITE):
    p_round(x, y, s * .9, s * .6, s * .06, c); p_rect(x - s * .22, y, s * .3, s * .38, bg)
    for k in range(3): p_rect(x + s * .2, y + s * (.12 - k * .12), s * .3, s * .05, bg)


def _rot(x, y, s, deg):
    a = math.radians(deg); ux, uy = math.cos(a), math.sin(a)
    return lambda u, v: (x + (u * ux - v * uy) * s, y + (u * uy + v * ux) * s)


def i_pencil(x, y, s, c):
    P = _rot(x, y, s, 45)
    p_poly([P(-.38, -.08), P(.25, -.08), P(.25, .08), P(-.38, .08)], c); p_poly([P(.25, -.08), P(.42, 0), P(.25, .08)], c)


def i_tools(x, y, s, c, bg=WHITE):
    P = _rot(x, y, s, -45)
    p_poly([P(-.4, -.06), P(.2, -.06), P(.2, .06), P(-.4, .06)], c); p_circle(*P(.28, 0), s * .17, c); p_circle(*P(.33, 0), s * .08, bg)


def i_cap(x, y, s, c):
    p_poly([(x - s * .5, y + s * .1), (x, y + s * .32), (x + s * .5, y + s * .1), (x, y - s * .1)], c)
    p_poly([(x - s * .28, y - s * .02), (x + s * .28, y - s * .02), (x + s * .28, y - s * .3), (x - s * .28, y - s * .3)], c)
    p_line([(x + s * .42, y + s * .12), (x + s * .42, y - s * .22)], s * .04, c)


def i_tent(x, y, s, c, door=WHITE):
    p_poly([(x - s * .5, y - s * .35), (x + s * .5, y - s * .35), (x, y + s * .4)], c); p_poly([(x - s * .14, y - s * .35), (x + s * .14, y - s * .35), (x, y + s * .02)], door)


def i_fire(x, y, s, c, core=YELLOW):
    def flame(k, cy, col):
        base = [(x + k * s * .34 * math.cos(math.pi + math.pi * i / 16), y + cy + k * s * .26 * math.sin(math.pi + math.pi * i / 16)) for i in range(17)]
        tips = [(x + k * s * .34, y + cy), (x + k * s * .3, y + cy + k * s * .3), (x + k * s * .16, y + cy + k * s * .16), (x + k * s * .05, y + cy + k * s * .62),
                (x - k * s * .12, y + cy + k * s * .2), (x - k * s * .26, y + cy + k * s * .38), (x - k * s * .34, y + cy)]
        p_poly(base + tips[1:-1], col)
    flame(1, -s * .15, c); flame(.5, -s * .28, core)


def i_note(x, y, s, c):
    p_ellipse(x - s * .12, y - s * .3, s * .15, s * .11, c); p_rect(x + s * .02, y + s * .05, s * .05, s * .7, c)
    p_poly([(x + s * .02, y + s * .4), (x + s * .3, y + s * .25), (x + s * .3, y + s * .12), (x + s * .02, y + s * .26)], c)


def i_guitar(x, y, s, c, hole=WHITE):
    p_circle(x - s * .1, y - s * .22, s * .25, c); p_circle(x + s * .02, y, s * .18, c); p_circle(x - s * .06, y - s * .14, s * .07, hole)
    p_poly([(x + s * .05, y + s * .1), (x + s * .38, y + s * .5), (x + s * .44, y + s * .45), (x + s * .11, y + s * .05)], c)


def i_solar(x, y, s, c, line=WHITE):
    p_poly([(x - s * .5, y - s * .25), (x + s * .3, y - s * .25), (x + s * .5, y + s * .25), (x - s * .3, y + s * .25)], c)
    for k in range(1, 4): t = k / 4; p_line([(x - s * .5 + s * .8 * t, y - s * .25), (x - s * .3 + s * .8 * t, y + s * .25)], s * .025, line)
    p_line([(x - s * .4, y), (x + s * .4, y)], s * .025, line); p_rect(x, y - s * .38, s * .05, s * .22, c)


def i_turbine(x, y, s, c):
    p_poly([(x - s * .04, y - s * .5), (x + s * .04, y - s * .5), (x + s * .015, y + s * .15), (x - s * .015, y + s * .15)], c)
    for k in range(3):
        a = math.radians(105 + 120 * k)
        p_poly([(x, y + s * .15), (x + s * .45 * math.cos(a) - s * .04 * math.sin(a), y + s * .15 + s * .45 * math.sin(a) + s * .04 * math.cos(a)), (x + s * .45 * math.cos(a), y + s * .15 + s * .45 * math.sin(a))], c)
    p_circle(x, y + s * .15, s * .05, c)


def i_stairs(x, y, s, c):
    pts = [(x - s * .45, y - s * .4)]
    for k in range(4): pts += [(x - s * .45 + k * s * .225, y - s * .4 + (k + 1) * s * .2), (x - s * .45 + (k + 1) * s * .225, y - s * .4 + (k + 1) * s * .2)]
    p_poly(pts + [(x + s * .45, y - s * .4)], c)


def i_battery(x, y, s, c, bg=WHITE):
    p_round(x, y, s * .8, s * .45, s * .05, c); p_rect(x + s * .44, y, s * .08, s * .2, c); p_rect(x - s * .1, y, s * .5, s * .3, bg); p_rect(x - s * .22, y, s * .25, s * .3, LIME)


def person(x, y, s, rgb, dress=False):
    p_circle(x, y + s * .38, s * .1, rgb)
    if dress: p_poly([(x - s * .2, y - s * .1), (x + s * .2, y - s * .1), (x + s * .1, y + s * .25), (x - s * .1, y + s * .25)], rgb)
    else: p_rect(x, y + s * .08, s * .22, s * .32, rgb)
    for dx in (-.055, .055): p_rect(x + dx * s, y - s * .3, s * .075, s * .4, rgb)
    for dx in (-.15, .15): p_rect(x + dx * s, y + s * .1, s * .06, s * .3, rgb)


def i_wc(x, y, s, c):
    person(x - s * .22, y, s * .9, c); person(x + s * .22, y, s * .9, c, dress=True); p_rect(x, y, s * .03, s * .9, c)


def runner(x, y, s, rgb):
    p_circle(x + s * .12, y + s * .36, s * .09, rgb)
    p_line([(x + s * .06, y + s * .22), (x - s * .06, y - s * .02)], s * .14, rgb)
    p_line([(x - s * .06, y - s * .02), (x + s * .1, y - s * .2), (x + s * .04, y - s * .42)], s * .08, rgb)
    p_line([(x - s * .06, y - s * .02), (x - s * .2, y - s * .2), (x - s * .36, y - s * .26)], s * .08, rgb)
    p_line([(x + s * .04, y + s * .18), (x + s * .2, y + s * .08), (x + s * .3, y + s * .16)], s * .065, rgb)
    p_line([(x + s * .02, y + s * .16), (x - s * .14, y + s * .1), (x - s * .24, y + s * .2)], s * .065, rgb)


def arrow(x, y, s, rgb, d='right'):
    c, sn = {'right': (1, 0), 'left': (-1, 0), 'up': (0, 1), 'down': (0, -1)}[d]
    pts = [(-.5, .12), (.1, .12), (.1, .4), (.5, 0), (.1, -.4), (.1, -.12), (-.5, -.12)]
    p_poly([(x + (a * c - b * sn) * s, y + (a * sn + b * c) * s) for a, b in pts], rgb)


def i_class(x, y, s, c):
    p_rect(x, y + s * .25, s * .8, s * .36, c); p_rect(x, y + s * .25, s * .68, s * .26, WHITE)
    for k in range(3): p_rect(x + (k - 1) * s * .3, y - s * .3, s * .2, s * .12, c); p_rect(x + (k - 1) * s * .3, y - s * .4, s * .04, s * .1, c)


def i_meeting(x, y, s, c):
    p_ellipse(x, y - s * .05, s * .32, s * .14, c)
    for a in range(6): t = 2 * math.pi * a / 6; p_circle(x + s * .44 * math.cos(t), y - s * .05 + s * .3 * math.sin(t), s * .07, c)


def i_docs(x, y, s, c, bg=WHITE):
    p_rect(x + s * .08, y + s * .06, s * .5, s * .66, c); p_rect(x - s * .06, y - s * .06, s * .5, s * .66, bg); p_box(x - s * .06, y - s * .06, s * .5, s * .66, s * .05, c)
    for k in range(4): p_rect(x - s * .06, y + s * (.14 - k * .1), s * .3, s * .03, c)


def i_desk(x, y, s, c):
    p_rect(x, y - s * .05, s * .9, s * .07, c); p_rect(x - s * .38, y - s * .28, s * .06, s * .4, c); p_rect(x + s * .38, y - s * .28, s * .06, s * .4, c)
    i_user(x, y + s * .25, s * .45, c)


def i_bolt_off(x, y, s, c): bolt(x, y, s, c); i_prohibit(x, y, s * .45)


def stamp(body, x, y, s, angle, rgb=RED):
    """Rubber stamp: double frame and lettering, at an angle."""
    w, h = s * (len(body) * .38 + .6), s * 1.3; ca, sa = math.cos(angle), math.sin(angle)
    def R(px, py): return (x + px * ca - py * sa, y + px * sa + py * ca)
    for k, t in ((0, s * .09), (s * .14, s * .04)):
        hw, hh = w / 2 - k, h / 2 - k
        p_line([R(-hw, -hh), R(hw, -hh), R(hw, hh), R(-hw, hh), R(-hw, -hh)], t, rgb)
    o = p_text(body, s * .82, rgb, x, y, w * .86, font=SB); o.rotation_euler.z = angle


def signature(x, y, s, seed=0):
    """A pen scrawl (not anyone's real signature)."""
    rng = random.Random(seed); pts = []
    for i in range(34):
        t = i / 33
        pts.append((x - s * .5 + s * t + s * .06 * math.sin(t * 25 + rng.random()), y + s * .12 * math.sin(t * 17) * (1 - t * .6) + s * .05 * rng.uniform(-1, 1)))
    p_hline(pts, s * .018, PEN, seed, 0)
    p_hline([(x - s * .45, y - s * .16), (x + s * .3, y - s * .12)], s * .014, PEN, seed + 1, .002)


def tear_strips(w, h, label, n=8, rgb=INK):
    """Tear-off phone strips along the bottom of a flyer; some already taken (cork shows through)."""
    sw = w / n; rng = random.Random(len(label) * 7 + n)
    for k in range(n):
        x = -w / 2 + sw * (k + .5)
        if rng.random() < .3: p_rect(x, -h / 2 + .03, sw - .001, .062, (.55, .45, .34)); continue
        p_rect(x, -h / 2 + .031, sw - .0008, .062, WHITE)
        p_line([(x - sw / 2, -h / 2), (x - sw / 2, -h / 2 + .06)], .0006, GREY)
        o = p_text(label, .0075, rgb, x, -h / 2 + .03, .055, font=SR); o.rotation_euler.z = math.pi / 2
    p_line([(-w / 2, -h / 2 + .062), (w / 2, -h / 2 + .062)], .0007, GREY)


def faculty_header(w, top, h, title, sub, bg=MAROON):
    p_rect(0, top - h / 2, w, h, bg); emblem(-w / 2 + h * .62, top - h / 2, h * .38)
    p_text(title, h * .34, WHITE, -w / 2 + h * 1.15, top - h * .36, w - h * 1.4, 'LEFT', font=SB)
    p_text(sub, h * .22, GOLD, -w / 2 + h * 1.15, top - h * .72, w - h * 1.4, 'LEFT', font=SR)


def facts(rows, x, y, pitch, s, size, icol, tcol, width):
    for k, (icon, text) in enumerate(rows):
        icon(x, y - k * pitch, s, icol); p_text(text, size, tcol, x + s * .9, y - k * pitch, width, 'LEFT', font=SB)


def hazard_band(w, y, hh=.018):
    p_rect(0, y, w, hh, YELLOW)
    for k in range(int(w / .022) + 2):
        x = -w / 2 + k * .022 - .011
        p_poly([(x, y + hh / 2), (x + .011, y + hh / 2), (x + .011 + hh * .6, y - hh / 2), (x + hh * .6, y - hh / 2)], INK)


# ================================================================== content
make_print('Blank', .2, .2, WHITE, lambda w, h: None, ppm=80)

ROOM_INFO = {}
for f in (2, 3, 5):
    for i, c in enumerate('abc' if f == 3 else 'abcdef'):
        ROOM_INFO[(f, 'class_' + c)] = ('ห้องเรียน', 'CLASSROOM', f'EE-{f}0{i + 1}', i_class)
    if f == 3:
        ROOM_INFO[(3, 'computer')] = ('ห้องปฏิบัติการคอมพิวเตอร์', 'COMPUTER LABORATORY', 'EE-304', i_monitor)
        ROOM_INFO[(3, 'server')] = ('ห้องควบคุมระบบเครือข่าย', 'NETWORK CONTROL ROOM', 'EE-305', i_rack)
    ROOM_INFO[(f, 'east_hall')] = {2: ('ห้องเรียนรวม', 'LECTURE HALL', 'EE-207', i_class), 3: ('ห้องปฏิบัติการคอมพิวเตอร์ 2', 'COMPUTER LAB 2', 'EE-306', i_monitor),
                                   5: ('ห้องประชุมภาควิชา', 'MEETING ROOM', 'EE-507', i_meeting)}[f]
    ROOM_INFO[(f, 'women')] = ('ห้องน้ำหญิง', 'LADIES', None, 'women')
    ROOM_INFO[(f, 'men')] = ('ห้องน้ำชาย', 'GENTS', None, 'men')
    ROOM_INFO[(f, 'small_office')] = ('ห้องธุรการ', 'ADMINISTRATION', f'EE-{f}08', i_docs)
    ROOM_INFO[(f, 'large_office')] = ('ห้องพักอาจารย์' if f != 5 else 'ห้องพักอาจารย์ภาควิชาฯ', "LECTURERS' OFFICE" if f != 5 else 'ELECTRICAL ENGINEERING STAFF', f'EE-{f}09', i_desk)

# ------------------------------------------------------------------ door plates: brushed acrylic, maroon floor strip, room pictogram
for n_, ((f, rid), (thai, english, number, icon)) in enumerate(ROOM_INFO.items()):
    def draw(w, h, f=f, thai=thai, english=english, number=number, icon=icon):
        p_rect(-w / 2 + .025, 0, .05, h, MAROON); emblem(-w / 2 + .025, h / 2 - .028, .017)
        p_text(str(f), .034, GOLD, -w / 2 + .025, -h / 2 + .05, font=K); p_text('ชั้น', .0095, WHITE, -w / 2 + .025, -h / 2 + .02, font=SB)
        if icon in ('women', 'men'):
            p_circle(w / 2 - .055, 0, .048, MAROON if icon == 'men' else (.72, .12, .32))
            person(w / 2 - .055, -.004, .075, WHITE, dress=icon == 'women')
            p_text(thai, .03, INK, -.035, .015, .2, font=SB); p_text(english, .014, GREY, -.035, -.025, .2, font=SR)
        else:
            p_round(w / 2 - .045, 0, .064, .064, .008, MAROON); icon(w / 2 - .045, 0, .046, WHITE)
            p_text(number, .044, INK, -w / 2 + .065, .03, .2, 'LEFT', font=K)
            p_rect(-w / 2 + .165, .0, .2, .0018, GOLD)
            p_text(thai, .018, INK, -w / 2 + .065, -.022, .21, 'LEFT', font=SB)
            p_text(english, .0095, GREY, -w / 2 + .065, -.048, .21, 'LEFT', font=SR)
    make_print(f'Plate_{f}_{rid}', .36, .15, WHITE, draw, rough=.25, post=acrylic(n_))

# ------------------------------------------------------------------ floor signs: big floor number and a you-are-here plan
# The sign hangs on the lobby's south side facing north, so the reader faces -Z: up on the plan is -Z, right is -X.
WING = {2: [('women', -51, -45), ('class_a', -45, -35.4), ('class_b', -35.4, -25.8), ('class_c', -25.8, -16.2), ('class_d', -16.2, -6.6),
            ('class_e', -6.6, 3), ('class_f', 3, 12.6), ('men', 12.6, 18.6), ('east_hall', 18.6, 51)]}
WING[5] = WING[2]; WING[3] = WING[2][:4] + [('computer', -16.2, 3), ('server', 3, 12.6)] + WING[2][7:]


def floor_map(f, cx, cy, w, h):
    s = min(w / 104, h / 45)
    def P(x, z): return (cx - x * s, cy - (z + 8.5) * s)
    def box(x0, x1, z0, z1, col):
        (a, b), (c, d) = P(x0, z0), P(x1, z1); p_rect((a + c) / 2, (b + d) / 2, abs(a - c), abs(b - d), col)
    def lab(x, z, text, size, col=INK): px, py = P(x, z); p_text(text, size, col, px, py, .06, font=K)
    wall = (.30, .30, .32)
    box(-51.4, 51.4, -.4, 13.4, wall); box(-28.1, -17.1, -16.8, 0, wall); box(-41.4, -14.1, -22.4, -15, wall); box(-33.4, -27, -25.7, -20.7, wall)
    box(-20.9 if f != 5 else -14.7, -4.8 if f != 5 else 16.2, -25.7 if f != 5 else -30.2, -18.8 if f != 5 else -16.2, wall)
    box(-51, 51, 0, 3.6, (.97, .96, .9)); box(-27.7, -17.5, -16.4, 0, (.97, .96, .9)); box(-34, -14.5, -22, -16.4, (.97, .96, .9))
    box(-41, -34, -22, -15.4, (.9, .9, .88)); i_stairs(*P(-37.5, -18.7), .02, GREY)
    for rid, x0, x1 in WING[f]:
        thai, eng, num, icon = ROOM_INFO[(f, rid)]
        col = (.80, .88, .96) if rid.startswith('class') or rid == 'east_hall' else (.78, .92, .90) if icon in ('women', 'men') else (.95, .90, .80)
        box(x0 + .25, x1 - .25, 3.85, 12.75, col)
        if icon in ('women', 'men'): person(*P((x0 + x1) / 2, 8.3), .022, NAVY if icon == 'men' else (.72, .12, .32), dress=icon == 'women')
        else: lab((x0 + x1) / 2, 8.3, num[3:], .011)
    box(-33, -27.4, -25.3, -21.1, (.95, .90, .80)); lab(-30.2, -23.2, f'{f}08', .009)
    if f == 5: box(-14.3, 15.8, -29.8, -16.6, (.98, .86, .78)); lab(.75, -23.2, '509', .013, MAROON)
    else: box(-20.5, -5.2, -25.3, -19.2, (.95, .90, .80)); lab(-12.8, -22.2, f'{f}09', .011)
    runner(*P(49.5, 1.8), .02, GREEN)
    px, py = P(-24.5, -20.6); p_circle(px, py, .009, RED); p_circle(px, py, .016, RED, 32, .013)
    p_round(px + .055, py, .075, .02, .004, RED); p_text('คุณอยู่ที่นี่', .0105, WHITE, px + .055, py, .07, font=SB)


for f in (2, 3, 5):
    def draw(w, h, f=f):
        p_rect(0, h / 2 - .06, w, .12, MAROON); emblem(-w / 2 + .06, h / 2 - .06, .042)
        p_text('ชั้น ' + str(f), .062, WHITE, -w / 2 + .115, h / 2 - .042, .2, 'LEFT', font=K)
        p_text({2: '2ND FLOOR', 3: '3RD FLOOR', 5: '5TH FLOOR'}[f] + '  ·  อาคารวิศวกรรมไฟฟ้า', .016, GOLD, -w / 2 + .117, h / 2 - .095, .32, 'LEFT', font=SB)
        p_circle(w / 2 - .065, h / 2 - .06, .048, GOLD); p_text(str(f), .07, MAROON, w / 2 - .065, h / 2 - .063, font=K)
        floor_map(f, 0, -.012, w - .04, .25)
        y = -h / 2 + .025
        for k, (icon, label, col) in enumerate(((i_class, 'ห้องเรียน', MAROON), (i_monitor, 'ปฏิบัติการ', MAROON), (i_wc, 'ห้องน้ำ', MAROON), (i_stairs, 'บันได', MAROON), (runner, 'ทางหนีไฟ', GREEN))):
            x = -w / 2 + .035 + k * .115; icon(x, y, .022, col); p_text(label, .0115, INK, x + .02, y, .085, 'LEFT', font=SR)
    make_print(f'Level_{f}', .6, .45, WHITE, draw, rough=.3, post=acrylic(f))


def directory(w, h):
    faculty_header(w, h / 2, .12, 'สารบัญอาคาร  อาคารวิศวกรรมไฟฟ้า', 'BUILDING DIRECTORY  ·  คณะวิศวกรรมศาสตร์')
    rows = [(5, 'ภาควิชาวิศวกรรมไฟฟ้า', 'ห้องพักอาจารย์ EE-509  ·  ห้องประชุม EE-507  ·  ห้องเรียน EE-501–506', (i_desk, i_meeting, i_class), MAROON),
            (4, 'ปิดปรับปรุง  งดใช้พื้นที่ทั้งชั้น', 'CLOSED FOR RENOVATION  ·  ห้ามบุคคลภายนอกเข้า', (i_tools, i_warn), RED),
            (3, 'ห้องปฏิบัติการคอมพิวเตอร์', 'EE-304  ·  ห้องควบคุมระบบเครือข่าย EE-305  ·  ห้องเรียน EE-301–303', (i_monitor, i_rack, i_class), NAVY),
            (2, 'ห้องเรียนและห้องเรียนรวม', 'ห้องเรียน EE-201–206  ·  ห้องเรียนรวม EE-207  ·  ห้องธุรการ EE-208', (i_class, i_docs), NAVY),
            (1, 'สำนักงานคณะ  ·  โรงอาหาร', 'งานทะเบียน  ·  ประชาสัมพันธ์  ·  ทางออกหลัก', (i_users, i_cup, runner), NAVY)]
    top = h / 2 - .15
    for k, (n, title, sub, icons, col) in enumerate(rows):
        y = top - k * .092
        p_round(0, y - .035, w - .05, .082, .012, (.99, .92, .92) if n == 4 else (.94, .94, .93))
        p_circle(-w / 2 + .07, y - .035, .03, col); p_text(str(n), .038, WHITE, -w / 2 + .07, y - .037, font=K)
        p_text(title, .025, col if n == 4 else INK, -w / 2 + .12, y - .018, .5, 'LEFT', font=SB)
        p_text(sub, .014, GREY, -w / 2 + .12, y - .052, .52, 'LEFT', font=SR)
        for j, icon in enumerate(icons): icon(w / 2 - .06 - j * .065, y - .035, .045, col)
    y = -h / 2 + .045
    p_rect(0, y, w, .09, (.93, .93, .92)); i_phone(-w / 2 + .05, y, .05, RED)
    p_text('เหตุฉุกเฉิน 1669   ·   รปภ. อาคาร โทร 2222', .02, INK, -w / 2 + .085, y + .012, .5, 'LEFT', font=SB)
    p_text('ขึ้น-ลงแต่ละชั้น ใช้บันไดหลักข้างโถง', .015, GREY, -w / 2 + .085, y - .02, .4, 'LEFT', font=SR)
    i_stairs(w / 2 - .06, y, .05, MAROON)
make_print('Directory', .9, .7, WHITE, directory, rough=.3, post=acrylic(11))


def dept(w, h):
    p_grad(0, 0, w, h, MAROON_D, MAROON)
    emblem(-w / 2 + .18, 0, .13)
    p_text('ภาควิชาวิศวกรรมไฟฟ้า', .115, WHITE, .1, .04, w - .45, font=SB)
    p_rect(.1, -.035, w - .46, .005, GOLD)
    p_text('DEPARTMENT OF ELECTRICAL ENGINEERING  ·  FACULTY OF ENGINEERING', .036, GOLD, .1, -.09, w - .5, font=SB)
    for x in (-w / 2 + .02, w / 2 - .02):
        for y in (-h / 2 + .02, h / 2 - .02): p_circle(x, y, .008, (.75, .72, .65))
make_print('Dept', 1.5, .36, MAROON, dept, ppm=1200, rough=.35)


def nameplate(w, h):
    p_rect(-w / 2 + .01, 0, .02, h, MAROON)
    p_text('หัวหน้าภาควิชาวิศวกรรมไฟฟ้า', .016, INK, .01, .012, w - .04, font=SB)
    p_rect(.01, -.006, w - .06, .0015, GOLD)
    p_text('HEAD OF DEPARTMENT', .008, GREY, .01, -.019, w - .05, font=SR)
make_print('Nameplate', .24, .07, WHITE, nameplate, ppm=2400, rough=.2, post=acrylic(3))


def patch_chart(w, h):
    """What hangs on the server room's UPS: one bar per breaker, as long as the amps it takes (RecoveryRules.Amps)."""
    p_rect(0, h / 2 - .035, w, .07, RED); i_warn(-w / 2 + .04, h / 2 - .035, .045)
    p_text('วงจรไฟสำรอง ห้องเครือข่าย ชั้น 3', .026, WHITE, .02, h / 2 - .035, w - .14, font=SB)
    rows = (('ไฟห้องนี้', 3, 0), ('สายไฟเบอร์', 2, 1), ('แอร์', 5, 0), ('เราเตอร์', 3, 1), ('กล้องวงจรปิด', 2, 0), ('พัดลมตู้', 2, 1), ('แฟ้มนักศึกษา', 4, 0), ('สวิตช์หลัก', 3, 1))
    for k, (name, amp, net) in enumerate(rows):
        y = h / 2 - .092 - k * .0285; col = GREEN if net else GREY
        p_text(str(k + 1), .019, GREY, -w / 2 + .03, y, .03, font=SB); p_text(name, .0215, INK, -w / 2 + .05, y, .148, 'LEFT', font=SB if net else SR)
        p_rect(-w / 2 + .2 + amp * .025, y, amp * .05, .017, col); p_text(f'{amp} A', .02, INK, -w / 2 + .213 + amp * .05, y, .06, 'LEFT', font=SB)
    p_rect(.185, -h / 2 + .042, .016, .012, GREEN); p_text('ระบบเน็ต', .017, INK, .2, -h / 2 + .042, .1, 'LEFT', font=SR)
    i_battery(-w / 2 + .05, -h / 2 + .045, .05, GREEN)
    p_text('เครื่องสำรองไฟจ่ายรวมกันได้ไม่เกิน 10 แอมป์', .02, RED, -w / 2 + .09, -h / 2 + .055, .33, 'LEFT', font=SB)
    p_text('เกินเมื่อไร เบรกเกอร์ตัวล่าสุดจะเด้งกลับ', .0165, INK, -w / 2 + .09, -h / 2 + .03, .33, 'LEFT', font=SR)
make_print('PatchChart', .6, .42, WHITE, patch_chart, rough=.25, post=paper(.25, 8))

# ------------------------------------------------------------------ safety signs (ISO-style pictograms)
def exit_sign(w, h):
    p_round(-w / 2 + .07, 0, .12, .125, .01, WHITE); runner(-w / 2 + .07, -.004, .11, GREEN)
    p_text('ทางออก', .046, WHITE, .045, .022, .16, font=K); p_text('EXIT', .03, WHITE, .045, -.035, .16, font=SB)
    arrow(w / 2 - .045, 0, .06, WHITE)
make_print('Exit', .36, .15, GREEN, exit_sign, rough=.3, emission=1.6)


def fire_sign(w, h):
    p_rect(0, .055, .17, .17, RED)
    p_round(-.03, .035, .045, .095, .018, WHITE); p_rect(-.03, .095, .016, .02, WHITE); p_line([(-.02, .1), (.015, .1), (.02, .065)], .006, WHITE)
    i_fire(.04, .02, .055, WHITE, RED)
    p_text('ถังดับเพลิง', .026, RED, 0, -.06, w - .02, font=K); p_text('FIRE EXTINGUISHER', .0105, INK, 0, -.09, w - .02, font=SB)
    p_text('ดึงสลัก · ปลดสาย · บีบ · ส่าย', .0085, GREY, 0, -.115, w - .02, font=SR)
make_print('FireSign', .2, .28, WHITE, fire_sign, rough=.3, post=acrylic(5))


def no_smoking(w, h):
    p_rect(-.005, .055, .1, .02, INK); p_rect(.05, .055, .012, .02, ORANGE); p_line([(.058, .068), (.07, .09), (.06, .115)], .004, GREY)
    i_prohibit(0, .055, .08)
    p_text('ห้ามสูบบุหรี่', .026, RED, 0, -.06, w - .02, font=K); p_text('NO SMOKING', .013, INK, 0, -.09, w - .02, font=SB)
    p_text('เขตปลอดบุหรี่ ฝ่าฝืนปรับไม่เกิน 5,000 บาท', .0078, GREY, 0, -.115, w - .02, font=SR)
make_print('NoSmoking', .2, .28, WHITE, no_smoking, rough=.3, post=acrylic(6))


def wet_floor(w, h):
    i_warn(0, .19, .2, mark=False)
    P = _rot(-.005, .17, .07, -25); person(*P(0, 0), .07, INK); p_line([(-.06, .118), (.06, .118)], .006, INK)
    p_text('ระวัง', .075, INK, 0, .02, w - .03, font=K); p_text('พื้นลื่น', .06, INK, 0, -.07, w - .03, font=K)
    p_rect(0, -.13, w - .05, .004, INK)
    p_text('CAUTION', .034, INK, 0, -.175, w - .05, font=SB); p_text('WET FLOOR', .028, INK, 0, -.22, w - .05, font=SB)
make_print('WetFloor', .3, .62, YELLOW, wet_floor, rough=.35)

# ------------------------------------------------------------------ laminated A4 notices: big pictures, few words
def notice_lights(w, h):
    p_grad(0, h / 2 - .045, w, .09, (.0, .45, .25), (.35, .7, .3))
    p_text('ช่วยกันประหยัดพลังงาน', .02, WHITE, 0, h / 2 - .035, w - .02, font=K); p_text('SAVE ENERGY', .011, (.9, 1, .85), 0, h / 2 - .062, w - .02, font=SB)
    i_bulb(-.045, .008, .07, ORANGE); i_ac(.05, .012, .065, NAVY)
    p_round(0, -.055, w - .03, .065, .01, (.92, .97, .9))
    p_text('ออกจากห้องเป็นคนสุดท้าย', .014, INK, 0, -.04, w - .05, font=SB); p_text('ปิดไฟ ปิดแอร์ ปิดพัดลม', .017, GREEN, 0, -.068, w - .05, font=K)
    for k, (icon, col) in enumerate(((i_bulb, ORANGE), (i_snow, BLUE), (i_check, GREEN))): icon(-.06 + k * .06, -.115, .035, col)
    p_text('งานอาคารสถานที่ คณะวิศวกรรมศาสตร์', .0075, GREY, 0, -h / 2 + .012, w, font=SR)
make_print('Notice_Lights', .21, .297, WHITE, notice_lights, post=paper(.15, 21))


def notice_food(w, h):
    p_rect(0, h / 2 - .045, w, .09, RED)
    p_text('ห้ามนำอาหารและเครื่องดื่ม', .016, WHITE, 0, h / 2 - .032, w - .02, font=K); p_text('เข้าห้องปฏิบัติการ', .015, WHITE, 0, h / 2 - .062, w - .02, font=K)
    for k, icon in enumerate((i_burger, i_cup)):
        x = -.045 + k * .09; icon(x, .005, .05, (.35, .3, .28)); i_prohibit(x, .005, .035)
    p_round(0, -.06, w - .03, .07, .01, (.99, .93, .9))
    p_text('NO FOOD OR DRINK', .014, RED, 0, -.04, w - .05, font=SB)
    p_text('ฝ่าฝืนหักคะแนนจิตพิสัย 5 คะแนน', .011, INK, 0, -.065, w - .05, font=SB); p_text('ยกเว้นน้ำดื่มขวดมีฝาปิด', .009, GREY, 0, -.084, w - .05, font=SR)
    i_monitor(-.055, -.12, .035, NAVY); i_check(-.015, -.12, .03, GREEN); p_text('ช่วยกันรักษาเครื่อง', .009, INK, .045, -.12, .1, font=SR)
make_print('Notice_NoFood', .21, .297, WHITE, notice_food, post=paper(.2, 22))


def notice_door(w, h):
    p_grad(0, 0, w, h, WHITE, (.85, .93, 1))
    i_snow(0, .085, .065, BLUE); i_door(-.04, .005, .07, NAVY, (.9, .95, 1)); arrow(.035, .005, .045, NAVY, 'left')
    p_text('ห้องนี้ติดเครื่องปรับอากาศ', .016, NAVY, 0, -.055, w - .02, font=K)
    p_text('กรุณาปิดประตูทุกครั้ง', .02, BLUE, 0, -.085, w - .02, font=K)
    p_text('PLEASE KEEP THE DOOR CLOSED', .0085, GREY, 0, -.108, w - .02, font=SB)
    p_hand('ขอบคุณค่ะ :)', .013, PEN, 0, -.13, .1, 'CENTER', font=M, seed=7)
make_print('Notice_Door', .21, .297, WHITE, notice_door, post=paper(.1, 23))

# ------------------------------------------------------------------ notice board sheets
OFFICIAL_BODY = ['ตามที่คณะฯ ได้เปิดให้นักศึกษาใช้อาคารเรียนเพื่อศึกษาค้นคว้า', 'นอกเวลาราชการ นั้น เพื่อความปลอดภัยของนักศึกษา',
                 'และทรัพย์สินของทางราชการ จึงกำหนดแนวปฏิบัติ ดังนี้']
OFFICIAL_ITEMS = ['๑. อาคารเปิดให้ใช้ถึงเวลา ๒๐.๐๐ น. เท่านั้น', '๒. ห้ามนักศึกษาอยู่ในอาคารหลังเวลาดังกล่าวโดยเด็ดขาด',
                  '๓. ชั้น ๔ ปิดปรับปรุง ห้ามผู้ไม่เกี่ยวข้องเข้าพื้นที่', '๔. หากพบเหตุผิดปกติ ให้แจ้งเจ้าหน้าที่รักษาความปลอดภัย']


def official(w, h, title, body, items, date, seed):
    """Faculty announcement on letterhead: emblem, title, Sarabun body with Thai numerals, signature, stamp."""
    top = h / 2; emblem(0, top - .028, .018)
    p_text('ประกาศคณะวิศวกรรมศาสตร์', .0125, INK, 0, top - .058, w, font=SB)
    p_text(title, .0105, INK, 0, top - .074, w - .03, font=SB)
    p_line([(-.035, top - .084), (.035, top - .084)], .0006, INK)
    p_para(body, .0078, INK, -w / 2 + .02, top - .098, w - .04, .0128, font=SR)
    y = top - .098 - len(body) * .0128 - .004
    p_para(items, .0078, INK, -w / 2 + .03, y, w - .05, .0128, font=SR)
    y -= len(items) * .0128 + .008
    p_text('ทั้งนี้ ตั้งแต่บัดนี้เป็นต้นไป', .0078, INK, -w / 2 + .035, y, w, 'LEFT', font=SR)
    p_text(date, .0078, INK, .02, y - .02, w, font=SR)
    signature(.02, y - .045, .07, seed)
    p_text('(รองศาสตราจารย์ ดร.กิตติพัฒน์ อรุณรังสี)', .0072, INK, .02, y - .066, w, font=SR)
    p_text('คณบดีคณะวิศวกรรมศาสตร์', .0072, INK, .02, y - .079, w, font=SR)
    stamp('ด่วนที่สุด', w / 2 - .042, top - .024, .016, .12)


def board(i, w, h):
    rng = random.Random(40 + i); top = h / 2
    if i == 0:
        official(w, h, 'เรื่อง แนวปฏิบัติการใช้อาคารเรียนนอกเวลาราชการ', OFFICIAL_BODY, OFFICIAL_ITEMS, 'ประกาศ ณ วันที่ ๑ ธันวาคม พ.ศ. ๒๕๖๙', 3)
        for k, s in enumerate(('ใครอยู่ชั้น 4', 'ตอนกลางคืน??')):
            o = p_hand(s, .0105, (.75, .08, .08), -w / 2 + .012, -.1 - k * .014, .07, font=M, seed=31 + k); o.rotation_euler.z = .1
    elif i == 1:
        p_rect(0, top - .022, w, .044, MAROON); p_text('ตารางสอบปลายภาค  ภาคการศึกษาที่ 2/2569', .012, WHITE, 0, top - .016, w - .02, font=SB)
        p_text('ภาควิชาวิศวกรรมไฟฟ้า', .008, GOLD, 0, top - .034, w, font=SR)
        cols = (-w / 2 + .012, -.045, .02, .068); y = top - .06
        p_rect(0, y, w - .016, .014, (.92, .88, .88))
        for x, t in zip(cols, ('รหัสวิชา', 'วันสอบ', 'เวลา', 'ห้อง')): p_text(t, .0075, MAROON, x, y, .06, 'LEFT', font=SB)
        for r in range(9):
            yy = y - .017 - r * .0145
            if r % 2: p_rect(0, yy, w - .016, .0145, (.94, .94, .94))
            for x, t in zip(cols, (f'EE{rng.randint(201, 499)}', f'{rng.randint(15, 26)} ธ.ค. 69', rng.choice(('09.00–12.00', '13.00–16.00')), f'EE-{rng.choice((201, 202, 203, 207, 304))}')):
                p_text(t, .0072, INK, x, yy, .06, 'LEFT', font=SR)
        y = -h / 2 + .04; p_text('สิ่งที่ต้องรู้ก่อนเข้าห้องสอบ', .0085, MAROON, 0, y + .026, w, font=SB)
        for k, (icon, label, bad) in enumerate(((i_idcard, 'บัตรนักศึกษา', False), (i_pencil, 'ดินสอ 2B', False), (i_phone, 'โทรศัพท์', True), (i_clock, 'มาก่อน 15 นาที', False))):
            x = -w / 2 + .03 + k * .05; icon(x, y, .022, NAVY)
            if bad: i_prohibit(x, y, .015)
            p_text(label, .0055, INK, x, y - .02, .048, font=SR)
    elif i == 2:
        p_grad(0, 0, w, h, (.05, .25, .6), (.2, .6, .9))
        p_text('รับสมัคร', .022, WHITE, -w / 2 + .015, top - .03, .12, 'LEFT', font=K); p_text('ผู้ช่วยสอน (TA)', .02, YELLOW, -w / 2 + .015, top - .058, .15, 'LEFT', font=K)
        p_text('วิชาปฏิบัติการวงจรไฟฟ้า ภาคเรียนที่ 2/2569', .0068, WHITE, -w / 2 + .015, top - .078, .17, 'LEFT', font=SR)
        p_circle(.06, top - .055, .04, (.3, .7, 1)); i_monitor(.06, top - .06, .045, WHITE, (.05, .25, .6)); i_user(.078, top - .04, .025, YELLOW)
        p_round(0, .0, w - .025, .085, .01, WHITE)
        for k, t in enumerate(('ค่าตอบแทน 150 บาท/ชั่วโมง', 'เกรดวิชาวงจร B+ ขึ้นไป', 'ว่างวันอังคารหรือพฤหัส บ่าย', 'ได้ชั่วโมงกิจกรรม')):
            i_check(-w / 2 + .025, .028 - k * .018, .012, GREEN); p_text(t, .0078, INK, -w / 2 + .037, .028 - k * .018, .15, 'LEFT', font=SB)
        p_round(-.04, -.058, .11, .028, .014, YELLOW); p_text('ปิดรับ 18 ธ.ค. 69', .0085, NAVY, -.04, -.058, .1, font=K)
        p_rect(.065, -.052, .05, .05, WHITE); p_qr(.065, -.052, .042, 2); p_text('สแกนสมัคร', .006, WHITE, .065, -.082, font=SB)
        tear_strips(w, h, 'TA EE 08x-xxx-xxxx', 8, NAVY)
    elif i == 3:
        hazard_band(w, top - .009)
        i_warn(-w / 2 + .05, .02, .08, mark=False); bolt(-w / 2 + .05, .01, .035, INK)
        p_text('งดใช้ห้อง EE-306', .026, RED, .035, .058, .19, font=K)
        p_text('ปรับปรุงระบบไฟฟ้าและเครือข่าย', .011, INK, .035, .033, .19, font=SB)
        facts(((lambda x, y, s, c: i_cal(x, y, s, c), '1 – 31 ธันวาคม 2569'), (i_pin, 'ย้ายไปเรียนที่ห้อง EE-207 ชั้น 2'), (i_tools, 'ขออภัยในความไม่สะดวก')),
              -.03, .005, .026, .02, .0095, MAROON, INK, .14)
        hazard_band(w, -h / 2 + .009)
        p_text('งานอาคารสถานที่', .0075, GREY, w / 2 - .015, -h / 2 + .03, .1, 'RIGHT', font=SR)
    elif i == 4:
        p_grad(0, 0, w, h, WHITE, (.98, .93, .7)); p_rect(0, top - .045, w, .09, GREEN)
        p_text('ทุนการศึกษา', .026, WHITE, -.02, top - .035, .14, font=K); p_text('ประจำปีการศึกษา 2569', .0095, YELLOW, -.02, top - .065, .14, font=SB)
        i_cap(.07, top - .045, .06, YELLOW)
        p_text('ทุนละ', .012, INK, -.07, .045, .05, font=SB); p_text('20,000', .04, GREEN, .01, .05, .12, font=K); p_text('บาท', .012, INK, .08, .045, .03, font=SB)
        p_line([(-.065, -.03), (.065, -.03)], .003, GREEN)
        for k, (n, label, date) in enumerate((('1', 'ยื่นใบสมัคร', '1–15 ธ.ค.'), ('2', 'สัมภาษณ์', '20 ธ.ค.'), ('3', 'ประกาศผล', '27 ธ.ค.'))):
            x = -.065 + k * .065; p_circle(x, -.03, .014, GREEN); p_text(n, .012, WHITE, x, -.031, font=K)
            p_text(label, .0075, INK, x, -.055, .06, font=SB); p_text(date, .0068, GREY, x, -.068, .06, font=SR)
        p_rect(-.06, -.11, .045, .045, WHITE); p_qr(-.06, -.11, .04, 4)
        p_para(['เอกสาร: ใบสมัคร ทรานสคริปต์', 'หนังสือรับรองรายได้ผู้ปกครอง'], .0068, INK, -.03, -.1, .13, .012, font=SR)
    elif i == 5:
        emblem(0, top - .02, .012); p_text('ประกาศผลสอบกลางภาค', .012, INK, 0, top - .042, w, font=SB)
        p_text('วิชา EE301 วงจรไฟฟ้า 2  ตอนเรียน 01', .008, INK, 0, top - .057, w, font=SR)
        p_rect(0, top - .072, w - .02, .012, (.9, .9, .9))
        for c in range(2):
            for k, t in enumerate(('ที่', 'รหัสนักศึกษา', 'คะแนน')): p_text(t, .0058, INK, -w / 2 + .015 + c * .1 + (0, .014, .07)[k], top - .072, .05, 'LEFT', font=SB)
        for r in range(15):
            for c in range(2):
                x = -w / 2 + .015 + c * .1; y = top - .087 - r * .0105
                p_text(str(r + 1 + c * 15), .0058, INK, x, y, .02, 'LEFT', font=SR)
                p_text(f'6501{rng.randint(1000, 9999)}xx', .0058, INK, x + .014, y, .05, 'LEFT', font=SR)
                p_text(str(rng.randint(8, 48)), .0058, RED if rng.random() < .15 else INK, x + .07, y, .02, 'LEFT', font=SR)
        p_text('คะแนนเต็ม 50  ·  ขอดูกระดาษคำตอบได้ที่ห้อง EE-509', .0058, GREY, 0, -h / 2 + .03, w - .02, font=SR)
        signature(.06, -h / 2 + .045, .04, 9)
    elif i == 6:
        p_grad(0, 0, w, h, (.98, .5, .15), (.15, .1, .35))
        for k in range(18): p_circle(rng.uniform(-w / 2, w / 2), rng.uniform(.03, h / 2), rng.uniform(.0008, .0018), WHITE)
        p_poly([(-w / 2, -h / 2), (-w / 2, -.03), (-.08, .0), (.03, -.04), (w / 2, -.01), (w / 2, -h / 2)], (.08, .2, .12))
        i_tent(-.09, -.045, .06, ORANGE, (.1, .1, .1)); i_tent(-.035, -.05, .045, YELLOW, (.1, .1, .1)); i_fire(.02, -.055, .035, ORANGE)
        p_text('EE CAMP 2569', .03, YELLOW, .055, .065, .16, font=K); p_text('ค่ายวิศวกรรมไฟฟ้าสัญจร', .012, WHITE, .055, .038, .16, font=SB)
        i_cal(-.005, .008, .016, WHITE, ORANGE); p_text('20–21 ธ.ค. 69', .0085, WHITE, .008, .008, .06, 'LEFT', font=SB)
        i_pin(.075, .008, .016, WHITE, ORANGE); p_text('ค่ายลูกเสือ เขาใหญ่', .0085, WHITE, .087, .008, .06, 'LEFT', font=SB)
        p_round(.05, -.07, .09, .028, .014, YELLOW); p_text('ค่าสมัคร 450 บาท', .0085, (.3, .1, .1), .05, -.07, .08, font=K)
        p_rect(w / 2 - .028, -h / 2 + .028, .042, .042, WHITE); p_qr(w / 2 - .028, -h / 2 + .028, .036, 6)
    elif i == 7:
        p_text('ประกาศตามหา', .026, RED, 0, top - .028, w - .02, font=K)
        p_image(0, .058, .072, .085, photo('Phuri', .072 / .085, bw=True, contrast=1.3, grain=.035, seed=17)); p_box(0, .058, .072, .085, .0015, INK)
        p_para(['นาย ภูริ (ไม่ทราบนามสกุล)', 'นักศึกษาชั้นปีที่ 3 วิศวกรรมไฟฟ้า', 'สวมชุดนักศึกษา เสื้อเชิ้ตขาว', 'พบเห็นครั้งสุดท้าย ชั้น 5 หลัง 18.00 น.'], .0082, INK, 0, .002, w - .03, .0145, 'CENTER', font=SB)
        p_round(0, -.066, w - .04, .02, .006, RED); p_text('หากพบเห็นโปรดแจ้ง รปภ. โทร 2222', .0082, WHITE, 0, -.066, w - .05, font=SB)
        o = p_hand('เขายังอยู่ในตึก', .011, (.12, .12, .14), .068, .03, .07, 'CENTER', font=M, seed=13); o.rotation_euler.z = .25
        tear_strips(w, h, 'แจ้ง รปภ. 2222', 7, RED)
    elif i == 8:
        for k in range(22): p_rect(0, top - .03 - k * .0115, w, .0006, (.62, .75, .9))
        p_rect(-w / 2 + .025, 0, .0008, h, (.9, .5, .5))
        p_hand('ของหาย!!', .02, RED, -w / 2 + .035, top - .02, .1, font=M, seed=21, slant=.05)
        lines = ['พบกุญแจรถมอเตอร์ไซค์ 1 ดอก', 'พวงกุญแจรูปหมีสีชมพู', 'ตกอยู่หน้าห้อง EE-204', 'วันพฤหัสที่ 10 ธ.ค. ตอนเย็นๆ', '', 'มารับได้ที่ห้องธุรการ ชั้น 2', 'หรือทักเพจภาควิชาฯ นะคะ']
        for k, line in enumerate(lines):
            if line: p_hand(line, .0095, PEN, -w / 2 + .032, top - .0465 - k * .0115, w - .05, font=M, seed=60 + k, slant=.05, wobble=.6)
        p_hand('- พี่ฝน ธุรการ', .009, PEN, .0, -.07, .1, font=M, seed=88, slant=.05, wobble=.6)


for i in range(9):
    W, H = (.297, .21) if i in (3, 6) else (.21, .297)
    make_print(f'Board_{i}', W, H, PAPER, lambda w, h, i=i: board(i, w, h), ppm=2400,
               post=paper((.15, .3, .05, .2, .1, .35, .05, .45, .1)[i], 70 + i))


# ------------------------------------------------------------------ posters (campus PR style)
def eng_day(w, h):
    p_grad(0, 0, w, h, MAROON_D, (.7, .12, .16))
    gear(.11, .15, .07, (.6, .1, .14), 12, (.62, .12, .15)); gear(.05, .1, .04, (.6, .1, .14), 9, (.62, .12, .15))
    for k in range(7): y = -.06 + k * .03; p_line([(-w / 2, y), (-.05, y), (-.02, y + .02), (.04, y + .02)], .0015, (.75, .3, .3)); p_circle(.04, y + .02, .003, GOLD)
    p_text('งานวันวิศวะ', .042, WHITE, -.02, .13, .25, font=K); p_text('ENGINEERING DAY 2026', .014, GOLD, -.02, .095, .25, font=SB)
    p_rect(0, .045, w, .04, GOLD); p_text('นิทรรศการ · แข่งหุ่นยนต์ · Open Lab · ดนตรี', .011, MAROON_D, 0, .045, w - .02, font=K)
    facts(((i_cal, '15–16 ธันวาคม 2569'), (i_clock, '09.00 – 20.00 น.'), (i_pin, 'ลานกิจกรรม อาคารวิศวกรรมไฟฟ้า')), -w / 2 + .03, -.01, .03, .02, .0115, GOLD, WHITE, .2)
    p_rect(0, -h / 2 + .045, w, .09, WHITE)
    for k in range(4): x = -w / 2 + .035 + k * .045; p_round(x, -h / 2 + .06, .038, .018, .004, (.84, .84, .84)); p_text('SPONSOR', .0045, GREY, x, -h / 2 + .06, .03, font=SB)
    p_text('ลงทะเบียนเข้าชมฟรี', .0075, INK, -.04, -h / 2 + .025, .15, font=SB)
    p_qr(w / 2 - .04, -h / 2 + .045, .06, 12)
make_print('Poster_EngDay', .297, .42, MAROON, eng_day, post=paper(.2, 41))


def seminar(w, h):
    p_grad(0, h / 4, w, h / 2, WHITE, (.85, .93, 1)); p_rect(0, h / 2 - .02, w, .04, BLUE)
    p_text('สัมมนาวิชาการ  ภาควิชาวิศวกรรมไฟฟ้า', .011, WHITE, 0, h / 2 - .02, w - .02, font=SB)
    p_text('พลังงานทดแทน', .034, NAVY, -.035, .135, .2, font=K); p_text('กับระบบไฟฟ้ากำลังไทย', .019, BLUE, -.035, .1, .2, font=K)
    i_solar(.09, .085, .07, BLUE); i_turbine(.11, .15, .06, NAVY)
    p_image(-.075, .0, .08, .09, photo('Nattawut', .08 / .09, seed=5)); p_box(-.075, .0, .08, .09, .002, BLUE)
    p_text('วิทยากรรับเชิญ', .009, BLUE, .045, .03, .14, font=SB); p_text('ดร.ณัฐวุฒิ แสงทอง', .013, INK, .045, .01, .14, font=SB)
    p_text('ผู้เชี่ยวชาญระบบโซลาร์ฟาร์ม', .0085, GREY, .045, -.008, .14, font=SR)
    facts(((i_cal, 'วันพุธที่ 17 ธันวาคม 2569'), (i_clock, '13.00 – 16.00 น.'), (i_pin, 'ห้องประชุม EE-507 ชั้น 5')), -w / 2 + .03, -.065, .028, .019, .011, BLUE, INK, .16)
    p_rect(w / 2 - .045, -.095, .065, .065, WHITE); p_qr(w / 2 - .045, -.095, .058, 9); p_text('สแกนลงทะเบียน', .0065, BLUE, w / 2 - .045, -.135, font=SB)
    p_rect(0, -h / 2 + .022, w, .044, NAVY); p_text('ฟรี!  นับชั่วโมงกิจกรรมได้ 3 ชั่วโมง', .012, YELLOW, 0, -h / 2 + .022, w - .03, font=K)
make_print('Poster_Seminar', .297, .42, WHITE, seminar, post=paper(.15, 42))


def safety(w, h):
    p_rect(0, h / 2 - .04, w, .08, YELLOW); hazard_band(w, h / 2 - .088, .016)
    i_warn(-w / 2 + .04, h / 2 - .04, .06, mark=False); bolt(-w / 2 + .04, h / 2 - .046, .026, INK)
    p_text('ความปลอดภัยทางไฟฟ้า', .022, INK, .025, h / 2 - .03, .22, font=K); p_text('4 ข้อที่ต้องจำในห้องปฏิบัติการ', .011, INK, .025, h / 2 - .058, .22, font=SB)
    steps = ((i_snow, 'ห้ามจับอุปกรณ์ขณะมือเปียก', BLUE), (i_bolt_off, 'ตัดไฟก่อนต่อวงจรทุกครั้ง', RED), (i_battery, 'ห้ามต่อปลั๊กพ่วงซ้อนกัน', ORANGE), (i_tools, 'สายชำรุด แจ้งช่างทันที', GREEN))
    for k, (icon, text, col) in enumerate(steps):
        y = .065 - k * .065; p_round(0, y, w - .03, .056, .01, (.95, .95, .93))
        p_circle(-w / 2 + .035, y, .02, col); p_text(str(k + 1), .02, WHITE, -w / 2 + .035, y - .001, font=K)
        icon(-w / 2 + .085, y, .04, col); p_text(text, .0125, INK, -w / 2 + .115, y, .16, 'LEFT', font=SB)
    p_rect(0, -h / 2 + .03, w, .06, INK); i_phone(-w / 2 + .03, -h / 2 + .03, .035, YELLOW, INK)
    p_text('ไฟดูด / ไฟช็อต  โทร 1669 และ รปภ. 2222', .0115, YELLOW, .02, -h / 2 + .03, .22, font=K)
make_print('Poster_Safety', .297, .42, WHITE, safety, post=paper(.3, 43))


RESISTOR = ((.03, .03, .03), (.33, .17, .07), (.78, .06, .06), (.95, .42, .04), (.97, .83, .08), (.05, .50, .18), (.06, .22, .70), (.42, .10, .58), (.50, .50, .51), (.97, .97, .95))
def resistor_chart(w, h):
    """The colour-code sheet every electronics lab has on its wall, for five-band parts: three digits, multiplier, tolerance."""
    p_rect(0, h / 2 - .033, w, .066, NAVY); p_text('รหัสสีตัวต้านทาน', .026, WHITE, 0, h / 2 - .024, w - .03, font=K); p_text('RESISTOR COLOUR CODE  (5 แถบ)', .0105, YELLOW, 0, h / 2 - .051, w - .03, font=SB)
    y = .098; p_rect(0, y, .26, .003, GREY); p_round(0, y, .19, .044, .012, (.80, .70, .50))
    for x in (-.083, .083): p_round(x, y, .034, .054, .014, (.80, .70, .50))
    tags = (('หลักที่ 1', RESISTOR[1]), ('หลักที่ 2', RESISTOR[0]), ('หลักที่ 3', RESISTOR[0]), ('ตัวคูณ', RESISTOR[2]), ('ความคลาดเคลื่อน', GOLD))
    for k, (text, col) in enumerate(tags):
        x = (-.084, -.048, -.018, .012, .084)[k]; p_rect(x, y, .011, .054 if k in (0, 4) else .044, col); tx = (-.112, -.066, -.018, .030, .098)[k]
        p_line([(x, y - .029), (tx, y - .042)], .0006, INK); p_text(text, .0082, INK, tx, y - .049, .075, font=SB)
    names = ('ดำ', 'น้ำตาล', 'แดง', 'ส้ม', 'เหลือง', 'เขียว', 'น้ำเงิน', 'ม่วง', 'เทา', 'ขาว')
    for k, name in enumerate(names):
        yy = .020 - k * .0196; p_rect(-.060, yy, .118, .0172, RESISTOR[k]); p_box(-.060, yy, .118, .0172, .0005, GREY)
        p_text(name, .0115, INK if k in (3, 4, 8, 9) else WHITE, -.060, yy, .1, font=K); p_text(str(k), .0155, INK, .030, yy, .04, font=K); p_text('x 10', .0085, GREY, .082, yy - .001, .04, font=SB); p_text(str(k), .0062, GREY, .098, yy + .004, .02, font=SB)
    p_text('เลข', .0085, GREY, .030, .0345, .05, font=SB); p_text('ตัวคูณ', .0085, GREY, .086, .0345, .06, font=SB)
    p_text('ถือแถบทองไว้ทางขวา แล้วอ่านจากซ้าย', .0105, RED, 0, -h / 2 + .026, w - .03, font=SB); p_text('ห้องปฏิบัติการวงจรไฟฟ้า ภาควิชาวิศวกรรมไฟฟ้า', .0075, GREY, 0, -h / 2 + .011, w - .03, font=SR)
make_print('ResistorChart', .297, .42, WHITE, resistor_chart, post=chain(copier(71, .3), paper(.45, 72)))


def morse_chart(w, h):
    p_text('รหัสมอร์ส ตัวเลข 0 - 9', .022, INK, 0, h / 2 - .024, w - .04, font=K); p_rect(0, h / 2 - .042, w - .04, .0012, INK)
    for k, d in enumerate((1, 2, 3, 4, 5, 6, 7, 8, 9, 0)):
        x0 = -w / 2 + (.03 if k < 5 else .225); y = .072 - (k % 5) * .036
        p_text(str(d), .022, MAROON, x0, y, .03, font=K); x = x0 + .022
        for i in range(5):
            dash = d == 0 or (i >= d if d <= 5 else i < d - 5)
            if dash: p_round(x + .0105, y, .021, .0078, .0025, INK); x += .0275
            else: p_circle(x + .0042, y, .0042, INK); x += .0148
    p_rect(0, -h / 2 + .042, w - .04, .0008, GREY); p_text('จุด = สัญญาณสั้น     ขีด = สัญญาณยาว', .0125, INK, 0, -h / 2 + .027, w - .04, font=SB)
    p_text('วิชาระบบสื่อสารเบื้องต้น', .008, GREY, 0, -h / 2 + .011, w - .04, font=SR)
make_print('MorseChart', .42, .297, WHITE, morse_chart, post=chain(copier(73, .4), paper(.5, 74)))


def missing(w, h):
    p_text('ประกาศตามหา', .042, RED, 0, h / 2 - .035, w - .02, font=K); p_text('MISSING', .016, INK, 0, h / 2 - .066, w, font=SB)
    p_image(0, .065, .11, .13, photo('Phuri', .11 / .13, contrast=1.1, grain=.03, seed=23)); p_box(0, .065, .11, .13, .002, INK)
    p_para(['นาย ภูริ (ไม่ทราบนามสกุล)  อายุ 21 ปี', 'นักศึกษาชั้นปีที่ 3 สาขาวิศวกรรมไฟฟ้า', 'สูงประมาณ 172 ซม. สวมชุดนักศึกษา', 'พบเห็นครั้งสุดท้าย ชั้น 5 วันที่ 12 พ.ย. 2569'], .0112, INK, 0, -.02, w - .03, .018, 'CENTER', font=SB)
    p_round(0, -.1, w - .04, .03, .008, RED); p_text('หากพบเห็น โปรดแจ้ง รปภ. 2222 ทันที', .0115, WHITE, 0, -.1, w - .05, font=K)
    p_hand('อย่าอยู่หลัง 2 ทุ่ม', .016, (.1, .1, .12), .02, -.128, .2, 'CENTER', font=M, seed=19)
    tear_strips(w, h, 'แจ้ง รปภ. 2222', 9, RED)
make_print('Poster_Missing', .297, .42, WHITE, missing, post=chain(copier(44, .7), paper(.5, 44)))


def cctv(seed=51):
    """The last frame of the corridor camera: the game's own floor 2 corridor, and a student walking away from us. Rows bottom-up."""
    img = bpy.data.images.load(str(PORTRAITS / 'CCTV_Corridor.png'), check_existing=True); W, H = img.size
    a = np.empty(W * H * 4, np.float32); img.pixels.foreach_get(a); a = a.reshape(H, W, 4)[..., :3].copy()
    a = a.mean(2) * .55 + .02; yy, xx = np.mgrid[0:H, 0:W].astype(np.float32); cx, feet, tall = W * .52, H * .1, H * .56
    u, v = (xx - cx) / tall, (yy - feet) / tall                                              # body units: 0 at the feet, 1 at the crown
    def soft(d, r=.02): return np.clip(.5 - d / r, 0, 1)
    def oval(x, y, rx, ry): return soft(np.sqrt(((u - x) / rx) ** 2 + ((v - y) / ry) ** 2) - 1, .25)
    def limb(x0, y0, x1, y1, r):
        dx, dy = x1 - x0, y1 - y0; t = np.clip(((u - x0) * dx + (v - y0) * dy) / (dx * dx + dy * dy), 0, 1); return soft(np.hypot(u - x0 - dx * t, v - y0 - dy * t) - r)
    a *= 1 - .5 * oval(.02, 0, .2, .035)                                                     # shadow at the feet
    for m, c in ((limb(-.045, .5, -.06, .06, .05), .07), (limb(.045, .5, .07, .1, .048), .06), (limb(-.065, .03, -.075, .02, .035), .03), (limb(.075, .07, .085, .055, .035), .03),
                 (limb(-.135, .78, -.165, .5, .034), .46), (limb(.135, .78, .16, .52, .034), .5), (limb(-.168, .48, -.17, .45, .024), .3), (limb(.162, .5, .165, .46, .024), .32),
                 (np.maximum(limb(-.07, .77, -.06, .52, .085), limb(.07, .77, .06, .52, .085)), .56), (limb(-.02, .72, -.02, .56, .085), .14), (limb(0, .86, 0, .82, .035), .3), (oval(0, .93, .058, .075), .05)):
        a = a * (1 - m) + c * m
    k = 3; a = a[:H // k * k, :W // k * k].reshape(H // k, k, W // k, k).mean((1, 3))        # a cheap sensor
    rng = np.random.default_rng(seed); a = a + rng.normal(0, .03, a.shape) + np.where(np.arange(a.shape[0]) % 2, .012, -.012)[:, None]
    a = np.repeat(np.repeat(a, 4, 0), 4, 1); h2, w2 = a.shape; y2, x2 = np.mgrid[0:h2, 0:w2] / max(h2, w2)
    a = _blur(a, 2) * (1 - .55 * ((x2 - .5) ** 2 + (y2 - .375) ** 2) * 2.4)
    out = np.ones((h2, w2, 4), np.float32); out[..., :3] = np.clip(a[..., None] * np.array([.9, 1.02, .94]), 0, 1); return out


def missing_new(w, h):
    """The last picture of the game: the player's own notice, put up beside Phuri's. No name: nobody knows yet who it was."""
    p_text('ประกาศตามหา', .042, RED, 0, h / 2 - .035, w - .02, font=K); p_text('MISSING', .016, INK, 0, h / 2 - .066, w, font=SB)
    p_image(0, .055, .2, .15, cctv()); p_box(0, .055, .2, .15, .0012, INK)
    p_text('CAM 02-03   14-12-2569  23:41:07', .0062, WHITE, -.094, -.012, .12, 'LEFT', font=SB)
    p_para(['นักศึกษาในภาพ (ยังไม่ทราบชื่อ)', 'ภาพสุดท้ายจากกล้องวงจรปิด ทางเดินชั้น 2', 'คืนวันจันทร์ที่ 14 ธันวาคม 2569', 'พบโทรศัพท์ตกอยู่ที่ประตูทางออกทิศตะวันออก'], .0116, INK, 0, -.042, w - .03, .0185, 'CENTER', font=SB)
    p_round(0, -.124, w - .04, .03, .008, RED); p_text('หากพบเห็น โปรดแจ้ง รปภ. 2222 ทันที', .0115, WHITE, 0, -.124, w - .05, font=K)
    tear_strips(w, h, 'แจ้ง รปภ. 2222', 9, RED)
make_print('Poster_MissingNew', .297, .42, WHITE, missing_new, post=chain(copier(61, .4), paper(.06, 62)))


def club(w, h):
    p_grad(0, 0, w, h, (.15, .05, .3), (.6, .2, .55))
    for k in range(9): r = random.Random(k); p_circle(r.uniform(-w / 2, w / 2), r.uniform(-h / 2, h / 2), r.uniform(.01, .05), (.45, .2, .55))
    i_guitar(-.05, .08, .17, (.98, .75, .3), (.3, .1, .35)); i_note(.08, .13, .06, WHITE); i_note(.11, .07, .04, PINK)
    p_text('ชมรมดนตรีสากล', .03, WHITE, 0, -.03, w - .03, font=K); p_text('รับสมัครสมาชิกใหม่ ทุกชั้นปี', .015, YELLOW, 0, -.06, w - .03, font=SB)
    facts(((i_cal, 'ซ้อมทุกวันพุธ 17.00 น.'), (i_pin, 'ห้องเรียนรวม EE-207'), (i_users, 'ไม่ต้องมีพื้นฐาน มีเครื่องให้ยืม')), -w / 2 + .04, -.1, .028, .02, .011, PINK, WHITE, .17)
    p_rect(w / 2 - .04, -h / 2 + .04, .055, .055, WHITE); p_qr(w / 2 - .04, -h / 2 + .04, .048, 15)
make_print('Poster_Club', .297, .42, PURPLE, club, post=paper(.2, 45))


def timetable(w, h):
    faculty_header(w, h / 2, .045, 'ตารางการใช้ห้องเรียน  ภาคการศึกษาที่ 2/2569', 'งานบริการการศึกษา  ·  คณะวิศวกรรมศาสตร์')
    rng = random.Random(77); x0, y0 = -w / 2 + .05, h / 2 - .062; cw, rh = (w - .07) / 9, .036
    for c in range(9): p_text(f'{8 + c:02d}.00', .0075, INK, x0 + cw * (c + .5), y0, cw, font=SB)
    colours = ((.75, .85, .97), (.98, .86, .7), (.82, .94, .8), (.94, .8, .9))
    for r, d in enumerate(('จันทร์', 'อังคาร', 'พุธ', 'พฤหัสบดี', 'ศุกร์')):
        y = y0 - .028 - r * rh; p_rect(-w / 2 + .026, y, .045, rh - .004, MAROON); p_text(d, .0085, WHITE, -w / 2 + .026, y, .04, font=SB)
        c = 0
        while c < 9:
            if c == 4: c += 1; continue
            span = rng.choice((2, 3, 3))
            if rng.random() < .7 and c + span <= 9 and not (c < 4 < c + span):
                p_round(x0 + cw * (c + span / 2), y, cw * span - .004, rh - .006, .004, rng.choice(colours))
                p_text(f'EE{rng.randint(201, 499)}', .0085, INK, x0 + cw * (c + span / 2), y + .006, cw * span, font=SB)
                p_text(rng.choice(('อ.สมพร', 'อ.ธนา', 'ผศ.ปิยะ', 'อ.วรรณ')), .0065, GREY, x0 + cw * (c + span / 2), y - .008, cw * span, font=SR)
            c += span
        p_text('พักเที่ยง', .006, GREY, x0 + cw * 4.5, y, cw, font=SR)
    p_hand('ศุกร์ 18 ธ.ค. งดเรียน (สอบ)', .011, RED, -w / 2 + .05, -h / 2 + .018, .25, font=M, seed=5)
make_print('Timetable', .42, .297, WHITE, timetable, post=paper(.15, 46))

# ------------------------------------------------------------------ board writing: real handwriting, hand-drawn diagrams, chalk dust
def hw(s, size, col, x, y, seed, width=None, align='LEFT', slant=.1):
    return p_hand(s, size, col, x, y, width, align, FONT_H, seed, slant)


def chalk_board(n):
    def draw(w, h):
        L = -w / 2 + .2
        hw('วันที่ 11 ธ.ค. 69', .12, CHALK, w / 2 - .95, .45, 3, .8)
        if n == 1:
            hw('บทที่ 4  วงจรไฟฟ้ากระแสสลับ', .2, CHALK, L, .36, 11, 2.2)
            p_hline([(L, .23), (L + 2.1, .22)], .016, CHALK, 1, .008)
            for k, s in enumerate(('V = I × R', 'P = V × I × PF', 'Z = R + jX')): hw(s, .15, CHALK, L + .05, .06 - k * .2, 20 + k, 1.2)
            src = [(-.32, -.12), (-.2, -.12), (-.17, -.04), (-.11, -.2), (-.05, -.04), (.01, -.2), (.07, -.04), (.1, -.12), (.32, -.12), (.32, -.34), (-.32, -.34), (-.32, -.12)]
            p_hline([(x * 1.6, (y + .23) * 1.6 - .16) for x, y in src], .018, CHALK, 5, .008)
            p_circle(-.512, -.16, .09, SLATE); p_circle(-.512, -.16, .09, CHALK, 32, .074); hw('~', .13, CHALK, -.512, -.18, 8, None, 'CENTER')
            hw('R = 10 โอห์ม', .1, CHALK_Y, -.22, -.47, 9); hw('I = ?', .12, CHALK_P, .6, -.08, 10)
            p_hline([(1.0, .3), (2.25, .29), (2.26, -.36), (1.0, -.35), (1.0, .3)], .018, CHALK_Y, 6, .01)
            hw('สอบกลางภาค!!', .17, CHALK_Y, 1.63, .06, 12, 1.1, 'CENTER'); hw('20 ธ.ค. 9 โมง', .13, CHALK_Y, 1.63, -.2, 13, 1.0, 'CENTER')
        else:
            hw('การบ้าน  ส่งวันศุกร์', .2, CHALK, L, .36, 31, 2)
            p_hline([(L, .23), (L + 1.6, .23)], .016, CHALK, 2, .008)
            for k, s in enumerate(('1. หาค่ากระแสในวงจร รูปที่ 3.12', '2. คำนวณกำลังไฟฟ้าที่ R2', '3. วาดเฟสเซอร์ไดอะแกรม')):
                hw(s, .13, CHALK, L + .05, .06 - k * .2, 40 + k, 2.1)
            hw('เวรทำความสะอาด', .13, CHALK_P, .5, .3, 50, 1.1)
            for k, s in enumerate(('จ.  ต้น  ฝน', 'อ.  บอส  มายด์', 'พ.  เจมส์  แพรว')): hw(s, .11, CHALK_P, .55, .1 - k * .17, 51 + k, 1.0)
            p_hline([(1.68, -.08), (2.3, -.09), (2.31, -.45), (1.67, -.44), (1.68, -.08)], .016, CHALK, 7, .01)
            hw('ห้ามลบ!!', .15, CHALK, 1.99, -.27, 55, .55, 'CENTER')
            hw('ลบไม่ออก...', .08, (.45, .55, .48), L, -.5, 56)
    make_print(f'Chalk_{n}', 4.8, 1.2, SLATE, draw, rough=.9, post=chalk_fx(SLATE, 200 + n))


def marker_board(n):
    def draw(w, h):
        L = -w / 2 + .1
        if n == 1:
            hw('Lab 3 : Op-Amp', .18, BLUE, L, .32, 61, 1.4, slant=.08)
            hw('Vout = -(Rf / Rin) × Vin', .13, BLUE, L, .08, 62, 1.5, slant=.08)
            p_hline([(.5, .3), (.5, -.2), (1.0, .05), (.5, .3)], .014, BLUE, 3, .005)
            p_hline([(.25, .17), (.5, .17)], .012, BLUE, 4); p_hline([(.25, -.07), (.5, -.07)], .012, BLUE, 5); p_hline([(1.0, .05), (1.3, .05)], .012, BLUE, 6)
            hw('−', .12, BLUE, .54, .15, 63); hw('+', .12, BLUE, .54, -.09, 64)
            hw('ส่งรายงานภายในวันศุกร์!!', .14, RED, L, -.28, 65, 1.6, slant=.08)
            p_hline([(L, -.4), (L + 1.5, -.41)], .012, RED, 7)
        else:
            faded, ghost = (.55, .62, .78), (.8, .82, .86)
            hw('ทบทวนก่อนสอบ', .16, faded, L, .3, 71, 1.3, slant=.08); hw('บทที่ 1 - 5', .13, faded, L, .08, 72, 1.0, slant=.08)
            hw('Q = C × V', .12, ghost, -.1, .25, 74, .9, slant=.08); hw('Xc = 1 / (2 pi f C)', .11, ghost, -.15, .02, 75, 1.0, slant=.08)
            p_hline([(.65, -.08), (1.33, -.07), (1.32, -.43), (.64, -.42), (.65, -.08)], .014, RED, 8, .006)
            hw('ห้ามลบ!!', .16, RED, .98, -.25, 73, .55, 'CENTER', slant=.08)
    make_print(f'Marker_{n}', 3.0, 1.0, None, draw, rough=.2, transparent=True, post=marker_ink(1 if n == 1 else .75, 300 + n))

for n in (1, 2): chalk_board(n); marker_board(n)

# ------------------------------------------------------------------ taped-up A4 sheets (printed or written in a hurry)


def taped_quiet(w, h):
    p_rect(0, 0, w - .012, h - .012, (.99, .93, .2)); p_rect(0, 0, w - .03, h - .03, WHITE)
    p_text('เงียบ', .05, INK, 0, .07, w - .04, font=K)
    p_text('กำลังสอบ', .03, RED, 0, .015, w - .04, font=K)
    p_text('กรุณางดใช้เสียงบริเวณนี้', .012, INK, 0, -.035, w - .04, font=SB)
    p_text('QUIET PLEASE - EXAM IN PROGRESS', .0075, GREY, 0, -.055, w - .04, font=SB)
make_print('Taped_Quiet', .21, .297, None, taped_quiet, post=paper(.3, 414))


def taped_night(w, h):
    # Someone's warning in ballpoint, pressed hard, written twice where the pen skipped.
    o = p_hand('อย่าอยู่เกินสองทุ่ม', .024, INK, 0, .06, w - .02, 'CENTER', font=FONT_H, seed=420, slant=.18, wobble=2.2); o.rotation_euler.z = -.06
    o = p_hand('เขายังสอนอยู่', .022, INK, 0, .01, w - .02, 'CENTER', font=FONT_H, seed=421, slant=.18, wobble=2.4); o.rotation_euler.z = .04
    o = p_hand('อย่าตอบถ้าเขาเรียกชื่อ', .016, (.45, .05, .05), 0, -.045, w - .03, 'CENTER', font=FONT_H, seed=422, slant=.2, wobble=2.6); o.rotation_euler.z = -.02
make_print('Taped_Night', .21, .297, PAPER, taped_night, post=paper(.75, 415))

# ------------------------------------------------------------------ story documents (readable in game; the HUD shows the same text)
# The backstory, all fictional: on 11 Dec 2567 a fire broke out in power lab EE-417 on floor 4. Asst. Prof. Prasert
# Sriwongchai died inside; four students got out. Floor 4 has been closed since. The four witnesses go missing one by one,
# and staff hear someone calling the roll after hours.
def fake_lines(x, y, w, n, pitch, size, rgb=GREY, seed=0, last=.6):
    """Body copy too small to read at arm's length: grey word blocks with ragged line ends."""
    rng = random.Random(seed)
    for k in range(n):
        ln = w * (last if k == n - 1 else rng.uniform(.86, 1)); xx = x
        while xx < x + ln:
            wd = min(rng.uniform(.012, .034) * size / .004, x + ln - xx)
            p_rect(xx + wd / 2, y - k * pitch, wd, size * .55, rgb); xx += wd + size * .45


# ---- the owner's papers: pictures in ArtSource/Papers (made from ArtSource/Prompts/STORY_PAPERS.md), used as they are.
def _cubic(a, H, W):
    """Catmull-Rom enlargement, rows then columns."""
    for axis, n in ((0, H), (1, W)):
        m = a.shape[axis]; x = (np.arange(n) + .5) * m / n - .5; i = np.floor(x).astype(int); t = (x - i).astype(np.float32)
        k = (-.5 * t + t ** 2 - .5 * t ** 3, 1 - 2.5 * t ** 2 + 1.5 * t ** 3, .5 * t + 2 * t ** 2 - 1.5 * t ** 3, -.5 * t ** 2 + .5 * t ** 3)
        sh = [1] * a.ndim; sh[axis] = n
        a = sum(np.take(a, np.clip(i + d - 1, 0, m - 1), axis=axis) * k[d].reshape(sh) for d in range(4))
    return np.clip(a, 0, 1).astype(np.float32)


def owner_paper(name, w=.21, h=.297, crop=None, lines=(), rough=.6):
    """One of the owner's pictures as a print. crop = (x0, y0, x1, y1) in picture pixels; left out, the sides are trimmed to
    the sheet's proportions. lines = (text, x0, y0, x1, y1[, font]): a line of small print where the generator garbled
    letters. The ink inside that box is lifted off the paper and the right words are set in its place, at the same size,
    width and baseline, so folds, stamps, photos and layout stay the owner's. A line that now says something else also gives
    the words that were there (after the font): those set the size."""
    if _ONLY and name not in _ONLY: PRINT_SPECS[name] = (rough, 0, False); return
    img = bpy.data.images.load(str(ROOT / f'ArtSource/Papers/{name}.jpeg')); W, H = img.size
    a = np.empty(W * H * 4, np.float32); img.pixels.foreach_get(a); a = a.reshape(H, W, 4)[::-1, :, :3].copy()
    if crop is None:
        cw = min(W, H * w / h); ch = cw * h / w; crop = ((W - cw) / 2, (H - ch) / 2, (W + cw) / 2, (H + ch) / 2)
    cx0, cy0, cx1, cy1 = (int(round(c)) for c in crop); k = w / (cx1 - cx0); rng = np.random.default_rng(len(name)); sets = []
    for text, x0, y0, x1, y1, *font in lines:
        x0, y0, x1, y1 = int(x0), int(y0), int(x1), int(y1); box = a[y0:y1, x0:x1]; lum = box.mean(2); ink = lum < lum.max() - .28
        if not ink.any(): raise RuntimeError(f'{name}: no ink to replace at {x0},{y0}: {text}')
        cols = np.where(ink.any(0))[0]; rows = ink.sum(1).astype(float)
        step = rows[:-1] - rows[1:]; half = len(rows) // 2; base = half + int(np.argmax(step[half:])); top = int(np.argmin(step[:base - 3])) + 1  # foot and head of the consonants
        colour = box[lum <= np.percentile(lum[ink], 15)].mean(0)
        wide = lum < lum.max() - .05; m = wide.copy()
        for dy in (-1, 0, 1):
            for dx in (-1, 0, 1): m |= np.roll(np.roll(wide, dy, 0), dx, 1)
        pad = a[max(0, y0 - 8):y1 + 8, x0:x1]; oy = y0 - max(0, y0 - 8); ok = np.ones(pad.shape[:2], np.float32); ok[oy:oy + y1 - y0][m] = 0
        ok[pad.mean(2) < lum.max() - .12] = 0  # neighbouring lines are not paper either
        paper_under = np.empty(pad.shape, np.float32); paper_under[:] = pad[ok > 0].mean(0)
        for rad in (40, 14, 6):  # the nearest clean paper wins; further off only under solid lettering
            share = _blur(ok, rad); t = np.clip(share * 12, 0, 1)[..., None]
            near = np.stack([_blur(pad[..., c] * ok, rad) for c in range(3)], 2) / np.maximum(share, 1e-3)[..., None]
            paper_under = paper_under * (1 - t) + near * t
        paper_under = paper_under[oy:oy + y1 - y0]
        grain = (box[~m] - paper_under[~m]).std() if (~m).any() else .004
        box[m] = paper_under[m] + rng.normal(0, min(grain, .008), (int(m.sum()), 1))
        sets.append((text, x0 + cols[0], x0 + cols[-1] + 1, y0 + base + 1, base + 1 - top, font[0] if font else SR, tuple(float(c) for c in colour), font[1] if len(font) > 1 else text))
    s = 2048 / max(w, h); page = np.ones((round(h * s), round(w * s), 4), np.float32)
    page[..., :3] = _cubic(a[cy0:cy1, cx0:cx1], *page.shape[:2])

    def draw(w, h):
        p_image(0, 0, w, h, page[::-1])
        for text, l, r, base, body, font, rgb, was in sets:
            cu = bpy.data.curves.new('text', 'FONT'); cu.body = was; cu.font = font; cu.size = 1; cu.align_y = 'TOP_BASELINE'
            o = _put(cu, rgb); ev = o.evaluated_get(bpy.context.evaluated_depsgraph_get()); xs = [v.co.x for v in ev.to_mesh().vertices]; ev.to_mesh_clear(); cu.body = text
            f = (r - l) * k / (max(xs) - min(xs)); o.scale = (f, f / .9, 1)  # the generator's face is Sarabun about a tenth narrower
            o.location.x = (l - cx0) * k - w / 2 - min(xs) * f; o.location.y = h / 2 - (base - cy0) * k

    def soften(p):  # the new words get the same slightly soft edge as the rest of the picture
        n = k * s
        for _, l, r, base, body, *_ in sets:
            x0, x1 = int((l - cx0 - 2) * n), int((r - cx0 + 2) * n); y1, y0 = p.shape[0] - int((base - cy0 - body * 2.2) * n), p.shape[0] - int((base - cy0 + body * 1.1) * n)
            for c in range(3): p[y0:y1, x0:x1, c] = _blur(p[y0:y1, x0:x1, c], 1)
        return p
    make_print(name, w, h, None, draw, ppm=99999, rough=rough, post=soften)


owner_paper('KeyLog', lines=(('เปลี่ยนรหัสตู้แล้ว ใช้ตัวต้านทานสาธิตของ อ.ประเสริฐ', 200, 935, 664, 971), ('สามตัว ตัวละหลัก ตามตำแหน่งแถบสี', 296, 972, 568, 1007)))
owner_paper('Merit')
owner_paper('Taped_Toilet')
owner_paper('Taped_Lost', crop=(46, 33, 819, 1117))  # the sheet itself; TapedA4Torn has the two torn-off strips cut out of the paper
owner_paper('Calendar', .3, .46)
owner_paper('StudentNote', .296, .216, crop=(47, 46, 1108, 820))
owner_paper('NightMemo', lines=(
    ('งานอาคารสถานที่ คณะวิศวกรรมศาสตร์', 220, 201, 500, 226), ('การปฏิบัติงานของแม่บ้านกะกลางคืน', 155, 279, 412, 305),
    ('เรียน', 100, 359, 142, 390), ('หัวหน้าแม่บ้าน บริษัทผู้รับจ้าง', 152, 359, 364, 390),
    ('ตามที่คณะวิศวกรรมศาสตร์ได้ดำเนินงานปรับปรุงและตรวจสอบพื้นที่อาคารสถานที่ งาน', 152, 407, 783, 438),
    ('อาคารสถานที่จึงขอแจ้งแนวทางการปฏิบัติงานสำหรับพนักงานทำความสะอาด (แม่บ้าน) กะกลางคืน', 100, 439, 783, 468), ('ดังนี้', 100, 468, 142, 497),
    ('๑. งดทำความสะอาดชั้น ๔ ทุกห้อง จนกว่าจะแจ้งเปลี่ยนแปลง', 152, 510, 584, 541), ('๒. เลิกงานและออกจากอาคารก่อนเวลา ๒๐.๐๐ น.', 152, 542, 506, 571),
    ('๓. หากได้ยินเสียงเรียกชื่อ หรือเสียงเช็คชื่อ ห้ามขานรับ', 152, 572, 532, 602),
    ('๔. หากจำเป็นต้องหลบ ให้หลบในจุดที่ไม่มีผู้ใดมองเห็น และอยู่นิ่งจนเสียงเดินผ่านไปแล้ว', 152, 604, 756, 633),
    ('๕. ห้ามเปิดตู้กุญแจหน้าห้องภาควิชาฯ ชั้น ๕', 152, 634, 462, 666), ('จึงเรียนมาเพื่อโปรดทราบและถือปฏิบัติโดยเคร่งครัด', 152, 682, 512, 713)))
owner_paper('ResearchNotice', lines=(
    ('ตามที่ห้องเครือข่าย (Server) ชั้น ๓ ปิดปรับปรุงภายหลังเหตุเพลิงไหม้ห้อง EE-417 เพื่อความ', 152, 388, 771, 416),
    ('ปลอดภัยของบุคลากรและทรัพย์สินของทางราชการ จึงขอแจ้งดังนี้', 100, 419, 540, 448),
    ('ห้องเครือข่ายชั้น ๓ ปิดใช้งาน ห้ามบุคคลที่ไม่เกี่ยวข้องเข้าโดยเด็ดขาด', 178, 461, 640, 489), ('กุญแจห้องเครือข่ายเก็บรวมไว้กับแฟ้มรายงานเหตุการณ์ ในห้องภาควิชาฯ ชั้น ๕', 178, 493, 709, 521),
    ('กุญแจสำรองห้องภาควิชาฯ อยู่ในตู้กุญแจสีเทา ข้างประตูห้องภาควิชาฯ', 178, 526, 652, 556), ('งานอาคารฯ เปลี่ยนรหัสตู้กุญแจแล้ว รายละเอียดดูที่ทะเบียนยืม-คืนกุญแจ', 178, 559, 674, 588),
    ('แฟ้มรายงานเหตุการณ์วางอยู่บนโต๊ะมุมในสุดของห้องภาควิชาฯ', 178, 592, 602, 621), ('จึงประกาศมาเพื่อทราบโดยทั่วกัน', 152, 641, 380, 669),
    ('ประกาศ ณ วันที่ ๑๔ ธันวาคม พ.ศ. ๒๕๖๙', 405, 709, 700, 736), ('(ผู้ช่วยศาสตราจารย์ ดร.ธนา วงศ์ประเสริฐ)', 407, 808, 699, 837),
    ('หัวหน้าภาควิชาวิศวกรรมไฟฟ้า', 445, 842, 658, 867)))
owner_paper('Records', lines=(
    ('กรณีเพลิงไหม้ห้องปฏิบัติการไฟฟ้ากำลัง EE-417 ชั้น ๔', 96, 183, 545, 217),
    ('นายภูริ', 128, 584, 200, 613, SB), ('นายต้น', 305, 584, 380, 613, SB), ('น.ส.มินท์', 478, 584, 564, 613, SB), ('น.ส.แก้ว', 658, 584, 742, 613, SB),
    ('ขาดเรียนตั้งแต่ 12 พ.ย. 69', 81, 646, 246, 669), ('ขาดเรียนตั้งแต่ 3 ธ.ค. 69', 264, 646, 420, 669), ('ขาดเรียน', 490, 646, 552, 669), ('ขาดเรียน', 669, 646, 731, 669),
    ('พยานทั้งสี่ออกจากห้องทางหน้าต่าง และไม่มีผู้ใดแจ้งว่ายังมีผู้ติดอยู่ภายใน', 81, 778, 682, 815), ('ประตูห้องปฏิบัติการอยู่ในสภาพปิดเมื่อเจ้าหน้าที่ไปถึง', 81, 826, 518, 861),
    ('พยานทุกรายขอไม่ให้การเพิ่มเติม', 81, 873, 352, 908), ('อย่าให้เขาเห็นขณะหลบใต้โต๊ะ', 240, 1074, 453, 1101)))
owner_paper('MaintLog', lines=tuple((t, 180, y, 682, y + 52, SR, was or t) for t, y, was in (
    ('UPS สำรองไฟ จ่ายได้ไม่เกิน 10 แอมป์', 277, 'UPS สำรองไฟ จ่ายเฉพาะเครือข่ายภายใน (LAN) เท่านั้น'), ('เปิดเกินกำลัง เบรกเกอร์จะเด้งกลับเอง', 340, 'สายแพทช์หนึ่งเส้นต่อหนึ่งช่อง ห้ามต่อซ้ำช่อง'),
    ('ไฟดับ ให้ปิดแอร์กับไฟห้องก่อน เน็ตจึงจะขึ้น', 403, 'ARCHIVE เก็บประวัตินักศึกษา ไม่ได้ส่งต่อข้อมูล'), ('รหัสตู้ ดูไฟกะพริบสุดทางเดิน ชั้น 2 3 5', 467, 'ตรวจพัดลมระบายความร้อน ตู้ R17 ปกติ'), ('จอห้องแล็บเปิดเองตอนตี 2 อีกแล้ว', 530, None))))


# Three leaflets about old beliefs, handed out as merit-making (the owner's pictures, ArtSource/Papers/Belief_*.jpeg).
LEAFLET = {}  # name -> (width, height, rows of (v from the foot, u left, u right)): the worn outline, which build_props cuts the sheet along


def belief_leaflet(name, tails=(), w=.21):
    """The picture used as it is. tails = (x, y) of the top of a letter the generator drew as Do Dek where the word has To Tao: the
    same pen stroke gets the small dip in its head that tells the two apart, so print and handwriting stay the owner's."""
    if _ONLY and name not in _ONLY: PRINT_SPECS[name] = PRINT_SPECS[name + '_Back'] = (.85, 0, False); return
    img = bpy.data.images.load(str(ROOT / f'ArtSource/Papers/{name}.jpeg')); W, H = img.size
    a = np.empty(W * H * 4, np.float32); img.pixels.foreach_get(a); a = a.reshape(H, W, 4)[::-1, :, :3].copy()
    sheet = _blur((a.max(2) - a.min(2) > .05).astype(np.float32), 2) > .5  # cream paper on the generator's white
    rows = np.where(sheet.mean(1) > .5)[0]; y0, y1 = rows[0] + 1, rows[-1]
    left = np.array([np.argmax(sheet[y]) for y in range(y0, y1)]) + 2; right = np.array([W - np.argmax(sheet[y][::-1]) for y in range(y0, y1)]) - 2
    x0, x1 = int(left.min()), int(right.max()); page = a[y0:y1].copy()
    for k in range(y1 - y0):  # paper colour carried past the edge, so no white shows along the cut
        page[k, :left[k] + 1] = page[k, left[k] + 1]; page[k, right[k] - 1:] = page[k, right[k] - 2]
    page = page[:, x0:x1]; h = w * page.shape[0] / page.shape[1]; s = 2048 / h; f = s * w / page.shape[1]
    LEAFLET[name] = (w, h, [(1 - (k + .5) / len(left), (left[k] - x0) / (x1 - x0), (right[k] - x0) / (x1 - x0)) for k in range(len(left))])
    big = np.ones((round(h * s), round(w * s), 4), np.float32); big[..., :3] = _cubic(page, *big.shape[:2]); lum = page.mean(2)
    for x, y in tails:
        # Middle of the letter's head: the ink between its two stems, on the row where the head is widest.
        x, y = x - x0, y - y0; head = lum[int(y) - 3:int(y) + 5, int(x) - 3:int(x) + 4]; paper_l = np.percentile(lum[int(y) - 6:int(y) + 12, int(x) - 8:int(x) + 9], 90)
        ink = (paper_l - head).clip(0); top = int(y) - 3 + int(np.argmax(ink.sum(1)))
        cx, cy = (x + .5) * f, (top + .5) * f; half, deep = 2.3 * f, 2.0 * f; X = np.arange(int(cx - half), int(cx + half) + 1)
        for col in X:
            dip = deep * max(0., 1 - abs(col - cx) / half); r0, r1 = int(cy - 1.5 * f), int(cy + 5 * f); y_ = np.arange(r0, r1, dtype=np.float32)
            src = y_ - dip * np.clip((r1 - y_) / (2.4 * f), 0, 1) * np.clip((y_ - r0) / (2.2 * f), 0, 1); i = np.floor(src).astype(int); t = (src - i)[:, None]
            big[r0:r1, col, :3] = (big[i, col, :3] * (1 - t) + big[i + 1, col, :3] * t).copy()
    make_print(name, w, h, None, lambda w, h: p_image(0, 0, w, h, big[::-1]), ppm=99999, rough=.85)
    # The back: the same old paper without the ink, a breath of the print showing through.
    ink = _blur(((_blur(lum, 12) - lum > .035) | (lum < np.median(lum) - .13)).astype(np.float32), 3); ok = (ink < .02).astype(np.float32); clean = np.empty_like(page); clean[:] = page[ok > 0].mean(0)
    for rad in (60, 22, 8):
        share = _blur(ok, rad); t = np.clip(share * 6, 0, 1)[..., None]
        clean = clean * (1 - t) + np.stack([_blur(page[..., c] * ok, rad) for c in range(3)], 2) / np.maximum(share, 1e-3)[..., None] * t
    m = np.clip(_blur(ok, 2), 0, 1)[..., None] ** 3; clean = clean * (1 - m) + page * m + np.random.default_rng(len(name)).normal(0, .008, lum.shape)[..., None]
    clean *= 1 - .05 * _blur((lum < .45).astype(np.float32), 2)[..., None]
    small = np.ones((1024, round(1024 * w / h), 4), np.float32); small[..., :3] = _cubic(np.clip(clean, 0, 1)[:, ::-1], *small.shape[:2])
    make_print(name + '_Back', w, h, None, lambda w, h: p_image(0, 0, w, h, small[::-1]), ppm=1024 / h, rough=.85)


belief_leaflet('Belief_RollCall', ((344.6, 1069), (361.5, 1069), (294.5, 970), (228, 1104.5)))
belief_leaflet('Belief_Substitute', ((250.2, 936.6), (414.8, 936.6), (526.4, 936.4), (341.7, 1062), (359.4, 1062), (559.3, 1008)))
belief_leaflet('Belief_Dusk', ((345, 1066.2), (362.2, 1066.2), (692, 791)))


# The old newspaper of F5: front page from the owner's picture, back page typeset (see ArtSource/Handmade/src/newspaper_stack.py).
picture_print('Newspaper', ROOT / 'ArtSource/Handmade/src/NewspaperPage.png')
picture_print('NewspaperBack', ROOT / 'ArtSource/Handmade/src/NewspaperBackPage.png')


def paperclip(x, y, s, rgb=(.62, .63, .66)):
    pts = [(x, y - s * .9), (x, y + s * .45), (x + s * .22, y + s * .6), (x + s * .44, y + s * .45), (x + s * .44, y - s * .7),
           (x + s * .3, y - s * .82), (x + s * .14, y - s * .7), (x + s * .14, y + s * .25)]
    p_line(pts, s * .06, rgb)


# ------------------------------------------------------------------ the player's phone: lock screen, cracked glass
def bokeh_photo(W, H, seed=0):
    """The wallpaper the owner picked: a night street shot thrown out of focus, so the lights are soft discs of sodium
    orange, white and the odd shop sign green, darker towards the top, with lens noise. Rows bottom-up."""
    rng = np.random.default_rng(seed); yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    img = np.zeros((H, W, 3), np.float32) + np.array([.03, .03, .05]) + (1 - yy / H)[..., None] * np.array([.07, .05, .04])
    cols = np.array([[1, .62, .25], [1, .78, .45], [.95, .95, .9], [.4, .9, .55], [.95, .3, .2], [.5, .7, 1]])
    for k in range(70):
        cx, cy = rng.random() * W, (rng.random() ** 1.7) * H * .75; r = W * (.025 + .07 * rng.random())
        c = cols[rng.choice(6, p=[.36, .22, .16, .08, .1, .08])]; d = np.hypot(xx - cx, yy - cy) / r
        disc = np.clip((1 - d) * 6, 0, 1) * (.75 + .25 * d) * (.08 + .22 * rng.random())   # brighter rim, like a real lens
        img += disc[..., None] * c
    img = img * (.55 + .45 * (1 - yy / H))[..., None]                                       # lock-screen dimming at the top
    img += rng.normal(0, .012, img.shape)
    out = np.ones((H, W, 4), np.float32); out[..., :3] = np.clip(img, 0, 1); return out


def glass_crack(seed=77, ox=.06, oy=.18):
    """Post: a dropped phone. Radial cracks branch out from an impact point near the lower-left corner, concentric
    breaks ring the point, a frosted chip sits where it hit. Each crack is a bright edge with a dark twin a pixel off,
    so it reads as broken glass over the screen rather than lines drawn on it."""
    def f(a):
        h, w = a.shape[:2]; rr = random.Random(seed); mask = np.zeros((h, w), np.float32)
        def seg(x0, y0, x1, y1, v):
            n = int(max(abs(x1 - x0), abs(y1 - y0)) * 2) + 1
            xs = np.clip(np.linspace(x0, x1, n).astype(int), 0, w - 1); ys = np.clip(np.linspace(y0, y1, n).astype(int), 0, h - 1)
            mask[ys, xs] = np.maximum(mask[ys, xs], v)
        X, Y = ox * w, oy * h; tips = []
        for k in range(11):
            ang = rr.uniform(-1.3, 1.45); x, y = X, Y; v = rr.uniform(.55, 1); step = w * .03
            for s in range(rr.randint(6, 30)):
                ang += rr.uniform(-.28, .28); nx_, ny_ = x + math.cos(ang) * step, y + math.sin(ang) * step
                seg(x, y, nx_, ny_, v); x, y = nx_, ny_; v *= .97
                if rr.random() < .2:                                      # side branch
                    b = ang + rr.choice((-1, 1)) * rr.uniform(.5, 1.1); bx, by = x, y
                    for t in range(rr.randint(2, 6)):
                        b += rr.uniform(-.3, .3); ex, ey = bx + math.cos(b) * step * .7, by + math.sin(b) * step * .7; seg(bx, by, ex, ey, v * .7); bx, by = ex, ey
                if not (0 <= x < w and 0 <= y < h): break
            tips.append(ang)
        for ring in (w * .05, w * .11, w * .2):                           # concentric breaks between the radials
            a0 = rr.uniform(-1.3, -.6)
            while a0 < 1.5:
                a1 = a0 + rr.uniform(.15, .4)
                if rr.random() < .7: seg(X + math.cos(a0) * ring, Y + math.sin(a0) * ring, X + math.cos(a1) * ring * rr.uniform(.9, 1.1), Y + math.sin(a1) * ring * rr.uniform(.9, 1.1), .6)
                a0 = a1
        rgb = a[..., :3]
        dark = np.roll(np.roll(mask, 1, 0), 1, 1)
        rgb = rgb * (1 - .45 * dark[..., None]) + (.85 * mask + .35 * _blur(mask, 2))[..., None]
        chip = np.exp(-(((np.mgrid[0:h, 0:w][1] - X) / (w * .035)) ** 2 + ((np.mgrid[0:h, 0:w][0] - Y) / (w * .035)) ** 2))
        rgb = rgb * (1 - .5 * chip[..., None]) + .55 * chip[..., None] * (.6 + .4 * _fbm(h, w, seed, 40, 3))[..., None]
        a[..., :3] = np.clip(rgb, 0, 1); return a
    return f


def phone_lock(w, h, clock='02:47', notes=None):
    W = 400; p_image(0, 0, w, h, bokeh_photo(W, int(W * h / w), 31))
    p_text('ไม่มีบริการ', .0028, (.9, .9, .92), -w / 2 + .012, h / 2 - .0062, .03, 'LEFT', font=SR)
    p_text('9%', .0028, (.9, .9, .92), w / 2 - .0165, h / 2 - .0062, .01, font=SB)
    p_box(w / 2 - .0075, h / 2 - .0062, .0062, .003, .00035, (.9, .9, .92))                  # battery outline
    p_rect(w / 2 - .0075 - .0024, h / 2 - .0062, .0009, .0021, RED)                          # 9% charge, in red
    p_rect(w / 2 - .0042, h / 2 - .0062, .0004, .0012, (.9, .9, .92))
    p_text('อังคาร 15 ธันวาคม', .0042, (.92, .92, .94), 0, .049, w, font=SB)
    p_text(clock, .0205, (.96, .96, .98), 0, .033, w, font=K)
    for k, (app, who, what, when) in enumerate(notes or (('call', 'แม่', 'สายที่ไม่ได้รับ (3)', '1 ชม.'), ('msg', 'แม่', 'ทำไมยังไม่กลับบ้าน ตอบแม่ด้วย', '38 นาที'),
                                                ('msg', '+66 8x-xxx-0417', 'ยังอยู่ที่ตึกใช่ไหม', 'ตอนนี้'))):
        y = -.006 - k * .0155
        p_round(0, y, w - .007, .0135, .0032, (.24, .23, .25))
        p_round(-w / 2 + .0085, y, .0068, .0068, .0016, (.2, .75, .35) if app == 'msg' else (.25, .8, .4))
        if app == 'call': p_circle(-w / 2 + .0085, y, .0018, WHITE, 10)
        else: p_round(-w / 2 + .0085, y + .0004, .0042, .003, .0012, WHITE)
        p_text(who, .0029, WHITE, -w / 2 + .0145, y + .0028, .04, 'LEFT', font=SB)
        p_text(when, .0024, (.7, .7, .72), w / 2 - .007, y + .0028, .02, 'RIGHT', font=SR)
        p_text(what, .0028, (.88, .88, .9), -w / 2 + .0145, y - .0025, .05, 'LEFT', font=SR)
    for sx in (-1, 1):                                                                       # torch and camera buttons
        cx, cy = sx * (w / 2 - .011), -h / 2 + .013; p_circle(cx, cy, .0052, (.16, .16, .18), 24)
        if sx < 0: p_rect(cx, cy - .0008, .0011, .0026, (.9, .9, .9)); p_poly([(cx - .0013, cy + .0005), (cx + .0013, cy + .0005), (cx + .0009, cy + .0016), (cx - .0009, cy + .0016)], (.9, .9, .9))
        else: p_round(cx, cy, .0038, .0027, .0006, (.9, .9, .9)); p_circle(cx, cy, .0008, (.16, .16, .18), 12)
    p_round(0, -h / 2 + .0035, .024, .0011, .0005, (.9, .9, .92))
make_print('Phone_Lock', .068, .146, (0, 0, 0), phone_lock, ppm=12000, rough=.1, emission=1.1, post=glass_crack())
# The ending: the number that has been writing all night, and the help that answered, are the same.
make_print('Phone_Message', .068, .146, (0, 0, 0), lambda w, h: phone_lock(w, h, '03:26', (('msg', '+66 8x-xxx-0417', 'เห็นคุณแล้ว ยืนรออยู่ตรงนั้น', 'ตอนนี้'), ('msg', '+66 8x-xxx-0417', 'กำลังไปรับ รอที่ทางออกชั้น 2', '9 นาที'), ('call', 'แม่', 'สายที่ไม่ได้รับ (7)', '41 นาที'))),
           ppm=12000, rough=.1, emission=1.1, post=glass_crack())


# ---------------------------------------------------------------- outdoors, for the ending. Pictures named Cut_* are cut out along their
# alpha (leaves, grass); the others lie over a surface.
def _leaf(x, y, a, L, W, rgb):
    """One leaf shape lying along angle a from its stalk at (x, y)."""
    c, s = math.cos(a), math.sin(a); pts = [(0, 0), (.25, .42), (.55, .5), (.85, .28), (1, 0), (.85, -.28), (.55, -.5), (.25, -.42)]
    p_poly([(x + c * u * L - s * v * W, y + s * u * L + c * v * W) for u, v in pts], rgb)


def rain_spray(w, h):
    """A twig of the rain tree: side stalks in pairs, each with its rows of small oblong leaflets."""
    rr = random.Random(7); p_line([(0, -h / 2), (.01, 0), (-.005, h * .42)], .006, (.07, .05, .025))
    for k in range(7):
        y = -h * .40 + k * h * .128; size = 1 - abs(k - 2.5) * .11
        for side in (-1, 1):
            a = math.pi / 2 - side * (1.05 - k * .07) + rr.uniform(-.14, .14); L = w * .50 * size; x0, y0 = .004, y + side * .01
            p_line([(x0, y0), (x0 + math.cos(a) * L, y0 + math.sin(a) * L)], .003, (.08, .07, .03))
            for j in range(7):
                t = .16 + j * .13; x, yy = x0 + math.cos(a) * L * t, y0 + math.sin(a) * L * t
                for q in (-1, 1):
                    if rr.random() < .07: continue
                    g = rr.uniform(.75, 1.25); _leaf(x, yy, a + q * rr.uniform(.85, 1.15), w * .115 * size, w * .052 * size, (.055 * g, .105 * g, .030 * g) if rr.random() < .93 else (.22, .17, .05))
make_print('Cut_RainSpray', 1.0, 1.0, None, rain_spray, ppm=512, rough=.75, transparent=True)


def leaf_litter(w, h):
    rr = random.Random(9)
    for _ in range(420):
        g = rr.uniform(.6, 1.3); _leaf(rr.uniform(-w / 2, w / 2) * .94, rr.uniform(-h / 2, h / 2) * .94, rr.uniform(0, 6.28), rr.uniform(.035, .075), rr.uniform(.015, .03), rr.choice(((.20, .115, .045), (.15, .085, .035), (.26, .19, .07), (.09, .06, .035))) if g else 0)
make_print('Cut_LeafLitter', 2.0, 2.0, None, leaf_litter, ppm=512, rough=.9, transparent=True)


def grass_tuft(w, h):
    rr = random.Random(11)
    for _ in range(150):
        x = rr.uniform(-w * .46, w * .46); L = h * rr.uniform(.35, .95) * (1 - .4 * abs(x) / w); lean = rr.uniform(-.28, .28); g = rr.uniform(.7, 1.3); b = -h / 2; W = rr.uniform(.003, .006)
        p_poly([(x - W, b), (x + W, b), (x + lean * L * .35 + W * .7, b + L * .6), (x + lean * L, b + L), (x + lean * L * .35 - W * .7, b + L * .6)], (.055 * g, .085 * g, .024 * g) if rr.random() < .75 else (.17 * g, .14 * g, .055 * g))
make_print('Cut_Grass', .6, .3, None, grass_tuft, ppm=853, rough=.9, transparent=True)


def road_wear(a):
    """What years do to ten metres of campus road: oil down the middle of the lanes, pale wheel tracks, cracks, a tarred patch, grit at the kerbs."""
    h, w = a.shape[:2]; yy, xx = np.mgrid[0:h, 0:w]; x = xx / w * 7 - 3.5; y = yy / h * 10
    n1, n2, n3 = _fbm(h, w, 301, 6, 5), _fbm(h, w, 302, 24, 4), _fbm(h, w, 303, 90, 2); rgb = np.zeros((h, w, 3), np.float32); al = np.zeros((h, w), np.float32)
    def over(col, m):
        nonlocal rgb, al
        m = np.clip(m, 0, 1); out = m + al * (1 - m); rgb = np.where(out[..., None] > 1e-4, (np.array(col) * m[..., None] + rgb * (al * (1 - m))[..., None]) / np.maximum(out, 1e-4)[..., None], rgb); al = out
    for c in (-2.45, -.95, .95, 2.45): over((.135, .13, .12), .55 * np.exp(-((x - c) / .26) ** 2) * (.3 + n1))
    for c in (-1.7, 1.7): over((.012, .011, .010), .8 * np.exp(-((x - c) / .30) ** 2) * np.clip(n1 * 1.6 - .45, 0, 1) + .9 * (n2 > .66) * np.exp(-((x - c) / .5) ** 2))
    edge = np.abs(np.abs(x) - 3.5); over((.17, .14, .10), .8 * np.exp(-(edge / .34) ** 2) * np.clip(.2 + n2 * 1.2, 0, 1))
    # long cracks, two of them sealed with tar
    rr = random.Random(5)
    for k in range(7):
        cx = rr.uniform(-3, 3); wob = (_fbm(h, w, 310 + k, 5, 4) - .5) * 1.7; d = np.abs(x - cx - wob - (y - 5) * rr.uniform(-.25, .25)); part = np.clip((_fbm(h, w, 330 + k, 3, 2) - .42) * 6, 0, 1)
        over((.006, .006, .006), part * (np.exp(-(d / (.035 if k < 2 else .009)) ** 2)))
    for k in range(4):
        cy = rr.uniform(0, 10); wob = (_fbm(h, w, 350 + k, 5, 4) - .5) * 1.3; part = np.clip((_fbm(h, w, 360 + k, 3, 2) - .45) * 6, 0, 1); over((.006, .006, .006), part * np.exp(-(np.abs(y - cy - wob) / .010) ** 2))
    px = np.maximum(np.abs(x + 1.35) - .85, np.abs(y - 6.4) - 1.15) + (n2 - .5) * .10; over((.026, .026, .028), np.clip(-px * 30, 0, 1) * .93); over((.004, .004, .004), np.exp(-(px / .035) ** 2) * .9)
    over((.12, .11, .095), np.clip(n3 * n1 * 2.2 - .78, 0, 1)); fade = np.clip(np.minimum(y, 10 - y) / .5, 0, 1); near = np.clip(edge / .03, 0, 1)
    a[..., :3] = np.clip(rgb, 0, 1) ** (1 / 2.2); a[..., 3] = al * fade * near; return a
make_print('RoadWear', 7.0, 10.0, None, lambda w, h: p_rect(0, 0, w, h, (0, 0, 0)), ppm=150, rough=.82, transparent=True, post=road_wear)


def lit_room(w, h):
    """A classroom on an upper floor with its light left on, as it looks from the road: the ceiling, two tubes, the top of a curtain."""
    p_grad(0, 0, w, h, (.20, .19, .14), (.46, .47, .38)); p_rect(0, h * .36, w, h * .30, (.62, .64, .54))
    for x in (-w * .22, w * .24): p_rect(x, h * .33, w * .24, h * .045, (1, 1, .95))
    rr = random.Random(3); x = -w / 2
    while x < -w * .12: d = rr.uniform(.04, .09); p_rect(x + d / 2, -h * .08, d * .96, h * .84, (.30 * rr.uniform(.7, 1.1), .25, .14)); x += d
    p_rect(w * .33, -h * .25, w * .17, h * .5, (.11, .10, .08)); p_rect(w * .06, -h * .32, w * .14, h * .20, (.10, .09, .07))
make_print('LitRoom', 3.1, 1.5, (.3, .3, .24), lit_room, ppm=110, rough=.6, emission=.45)


def burnt_resistor(left):
    """The unrolled skin of one of the demonstration resistors. Across: its length; up: round it, 0 and 1 underneath at the back."""
    def f(a):
        h, w = a.shape[:2]; yy, xx = np.mgrid[0:h, 0:w]; x = (xx / w * 2 - 1) * .104; t = yy / h * 2 * math.pi; rr = .022
        # noise on the surface of a cylinder, so the two long edges of the picture meet
        n = _fbm(h, w, 400 + left, 5, 5); n = n * (.5 - .5 * np.cos(t)) + n[::-1] * (.5 + .5 * np.cos(t)); f2 = _fbm(h, w, 410 + left, 60, 3)
        rgb = np.array([.46, .35, .20]) * (.72 + .5 * f2)[..., None]
        for c, k in ((.080, 1), (.044, 2), (.018, 3), (-.008, 4)): rgb = np.where((np.abs(x - c) < .0062)[..., None], np.array([.02, .018, .017]) * (1 + f2)[..., None], rgb)
        rgb = np.where((np.abs(x + .080) < .0062)[..., None], np.array([.42, .28, .07]) * (.6 + .7 * f2)[..., None], rgb)
        heat = n * 2 - .72 - .42 * np.sin(t) + (f2 - .5) * .35; brown = np.clip(heat * 3.2 + .9, 0, 1); char = np.clip(heat * 9, 0, 1)
        rgb = rgb * (1 - .75 * brown[..., None]) + np.array([.075, .036, .014]) * .75 * brown[..., None]; crack = np.clip(1 - np.abs(_fbm(h, w, 420 + left, 26, 3) - .5) * 26, 0, 1)
        rgb = rgb * (1 - char[..., None]) + (np.array([.013, .012, .011]) * (1 + 2.2 * np.clip(f2 - .5, 0, 1)[..., None]) + np.array([.07, .066, .06]) * (np.clip(f2 * 3 - 1.9, 0, 1))[..., None]) * char[..., None]
        rgb *= (1 - .6 * crack * brown)[..., None]; a[..., :3] = np.clip(rgb, 0, 1) ** (1 / 2.2); a[..., 3] = 1; return a
    return f
for _k in (1, 2, 3): make_print(f'BurntResistor{_k}', .208, .15, (.5, .4, .25), lambda w, h: None, ppm=3300, rough=.85, post=burnt_resistor(_k))
