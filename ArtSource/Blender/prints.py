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


def halftone(img, cell=4.0, angle=45, k=3):
    """Newsprint screen: the photo as black ink dots on a rotated grid, dot size by darkness (at k x the source size)."""
    h, w = img.shape[:2]; big = np.repeat(np.repeat(img[..., :3].mean(axis=2), k, 0), k, 1)
    yy, xx = np.mgrid[0:h * k, 0:w * k].astype(np.float32); t = np.radians(angle)
    u = (xx * np.cos(t) - yy * np.sin(t)) / (cell * k); v = (xx * np.sin(t) + yy * np.cos(t)) / (cell * k)
    dot = (np.cos(2 * np.pi * u) + np.cos(2 * np.pi * v)) * .25 + .5          # 0..1 screen
    ink = np.clip(((1 - big) - (1 - dot)) * 6 + .5, 0, 1)                     # soft-edged dots
    out = np.ones((h * k, w * k, 4), np.float32); out[..., :3] = (1 - ink * .88)[..., None] * np.array([.93, .91, .86])
    return out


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
    p_text('ลิฟต์งดให้บริการ กรุณาใช้บันได', .015, RED, -w / 2 + .085, y - .02, .4, 'LEFT', font=SR)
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
    """The R17 / D12 / S04 clue as a wiring diagram: each patch port runs to what it feeds."""
    p_rect(0, h / 2 - .035, w, .07, RED); i_warn(-w / 2 + .04, h / 2 - .035, .045)
    p_text('ผังสายสัญญาณ  PATCH SCHEDULE', .026, WHITE, .02, h / 2 - .035, w - .14, font=SB)
    p_round(-w / 2 + .1, -.02, .12, .25, .01, (.2, .2, .22)); p_text('PATCH', .012, WHITE, -w / 2 + .1, .09, font=SB)
    rows = [('R17', 'perimeter feed', 'กล้องวงจรปิดรอบอาคาร', i_cctv), ('D12', 'workstation bank', 'เครื่องในห้องปฏิบัติการ', i_monitor), ('S04', 'archive vault', 'คลังข้อมูลนักศึกษา', i_db)]
    for k, ((port, eng, thai, icon), col) in enumerate(zip(rows, (ORANGE, BLUE, GREEN))):
        y = .045 - k * .075
        p_rect(-w / 2 + .08, y, .035, .028, col); p_text(port, .02, WHITE, -w / 2 + .135, y, .06, font=K)
        p_line([(-w / 2 + .16, y), (.02, y)], .006, col); p_circle(.02, y, .008, col)
        p_round(.15, y, .25, .062, .01, (.95, .95, .95)); icon(.06, y, .045, col)
        p_text(eng, .019, INK, .09, y + .01, .17, 'LEFT', font=SB); p_text(thai, .012, GREY, .09, y - .015, .17, 'LEFT', font=SR)
    i_battery(-w / 2 + .05, -h / 2 + .05, .05, GREEN)
    p_text('ไฟสำรองจ่ายเฉพาะเครือข่ายภายในเท่านั้น', .014, INK, -w / 2 + .09, -h / 2 + .06, .4, 'LEFT', font=SB)
    p_text('ต่อสายแต่ละเส้นได้ครั้งเดียว  ห้ามถอดโดยไม่ได้รับอนุญาต', .011, RED, -w / 2 + .09, -h / 2 + .035, .4, 'LEFT', font=SR)
    p_hand('D12 ห้ามสลับ!!', .024, PEN, .2, -h / 2 + .045, .14, 'CENTER', font=M, seed=4)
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


def calendar(w, h):
    top = h / 2
    p_grad(0, top - .085, w, .17, (.95, .7, .45), (.45, .7, .95))
    p_rect(0, top - .16, w, .02, (.24, .44, .2))
    for x, r in ((-.11, .028), (-.085, .02), (.11, .024), (.125, .018)): p_circle(x, top - .148 + r * .4, r, (.16, .36, .14))
    p_poly([(-.035, top - .15), (.035, top - .15), (.02, top - .125), (-.02, top - .125)], (.85, .6, .15))
    p_poly([(-.014, top - .125), (.014, top - .125), (0, top - .045)], GOLD)
    for dx in (-.03, .03): p_poly([(dx - .008, top - .15), (dx + .008, top - .15), (dx, top - .1)], GOLD)
    p_rect(0, top - .195, w, .05, RED); p_text('ธันวาคม 2569', .028, WHITE, -.03, top - .195, .16, font=K); p_text('DECEMBER', .012, WHITE, .1, top - .195, .08, font=SB)
    cw = (w - .02) / 7; row = top - .237
    for k, d in enumerate(('อา', 'จ', 'อ', 'พ', 'พฤ', 'ศ', 'ส')): p_text(d, .012, RED if k == 0 else INK, -w / 2 + .01 + cw * (k + .5), row, cw, font=SB)
    holiday = {5: 'วันพ่อ', 10: 'รัฐธรรมนูญ', 31: 'สิ้นปี'}
    for day in range(1, 32):  # 1 December 2026 is a Tuesday
        r, c = divmod(day + 1, 7); x, y = -w / 2 + .01 + cw * (c + .5), row - .034 - r * .032
        p_text(str(day), .016, RED if c == 0 or day in holiday else INK, x, y, cw, font=K)
        if day in holiday: p_text(holiday[day], .0055, RED, x, y - .012, cw, font=SR)
    for day in range(1, 14): r, c = divmod(day + 1, 7); x, y = -w / 2 + .01 + cw * (c + .5), row - .034 - r * .032; p_line([(x - .012, y - .008), (x + .012, y + .008)], .0016, (.75, .1, .1))
    p_rect(0, -h / 2 + .025, w, .05, (.95, .92, .85))
    p_text('ร้านถ่ายเอกสาร ส.การพิมพ์  หน้ามหาวิทยาลัย', .011, MAROON, 0, -h / 2 + .033, w - .02, font=SB)
    p_text('ถ่ายเอกสาร · เข้าเล่มรายงาน · ปริ้นสี · เคลือบบัตร', .0075, INK, 0, -h / 2 + .015, w - .02, font=SR)
make_print('Calendar', .3, .46, WHITE, calendar, post=paper(.1, 30))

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


def missing(w, h):
    p_text('ประกาศตามหา', .042, RED, 0, h / 2 - .035, w - .02, font=K); p_text('MISSING', .016, INK, 0, h / 2 - .066, w, font=SB)
    p_image(0, .065, .11, .13, photo('Phuri', .11 / .13, contrast=1.1, grain=.03, seed=23)); p_box(0, .065, .11, .13, .002, INK)
    p_para(['นาย ภูริ (ไม่ทราบนามสกุล)  อายุ 21 ปี', 'นักศึกษาชั้นปีที่ 3 สาขาวิศวกรรมไฟฟ้า', 'สูงประมาณ 172 ซม. สวมชุดนักศึกษา', 'พบเห็นครั้งสุดท้าย ชั้น 5 วันที่ 12 พ.ย. 2569'], .0112, INK, 0, -.02, w - .03, .018, 'CENTER', font=SB)
    p_round(0, -.1, w - .04, .03, .008, RED); p_text('หากพบเห็น โปรดแจ้ง รปภ. 2222 ทันที', .0115, WHITE, 0, -.1, w - .05, font=K)
    p_hand('อย่าอยู่หลัง 2 ทุ่ม', .016, (.1, .1, .12), .02, -.128, .2, 'CENTER', font=M, seed=19)
    tear_strips(w, h, 'แจ้ง รปภ. 2222', 9, RED)
make_print('Poster_Missing', .297, .42, WHITE, missing, post=chain(copier(44, .7), paper(.5, 44)))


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
def taped_lift(w, h):
    o = p_hand('ลิฟต์เสีย', .05, RED, 0, .07, w - .02, 'CENTER', font=M, seed=401, slant=.06); o.rotation_euler.z = -.03
    o = p_hand('ห้ามใช้!!', .045, RED, 0, -.005, w - .02, 'CENTER', font=M, seed=402, slant=.06); o.rotation_euler.z = .02
    p_hline([(-.07, -.035), (.07, -.04)], .004, RED, 403)
    p_hand('ใช้บันไดหนีไฟแทน', .016, PEN, 0, -.075, w - .03, 'CENTER', font=M, seed=404)
    p_hand('- งานอาคารฯ', .012, PEN, .03, -.11, .1, 'LEFT', font=M, seed=405)
make_print('Taped_Lift', .21, .297, PAPER, taped_lift, post=paper(.45, 410))


def taped_toilet(w, h):
    p_rect(0, h / 2 - .04, w, .08, NAVY)
    p_text('ห้องน้ำปิดปรับปรุง', .019, WHITE, 0, h / 2 - .035, w - .02, font=K)
    p_text('TOILET CLOSED', .01, (.8, .85, .95), 0, h / 2 - .062, w - .02, font=SB)
    i_wc(0, .02, .07, NAVY); i_prohibit(0, .02, .05)
    p_text('กรุณาใช้ห้องน้ำ ชั้น 3', .015, INK, 0, -.05, w - .03, font=SB); arrow(0, -.08, .04, NAVY, 'right')
    p_text('ขออภัยในความไม่สะดวก', .009, GREY, 0, -.115, w - .03, font=SR)
make_print('Taped_Toilet', .21, .297, WHITE, taped_toilet, post=paper(.35, 411))


def taped_lost(w, h):
    p_text('ประกาศ ของหาย', .022, RED, 0, h / 2 - .035, w - .02, font=K)
    i_idcard(0, .055, .07, NAVY)
    p_text('บัตรนักศึกษา + กุญแจห้อง', .013, INK, 0, .0, w - .03, font=SB)
    p_text('หายแถวชั้น 4 หลังสองทุ่ม', .011, INK, 0, -.02, w - .03, font=SR)
    p_text('ใครเจอ ฝากไว้ห้อง EE-207 ครับ', .011, INK, 0, -.038, w - .03, font=SR)
    p_hand('ขอบคุณมากครับ', .012, PEN, 0, -.062, w - .03, 'CENTER', font=M, seed=412)
    for k in range(7):
        x = -w / 2 + .015 + k * (w - .03) / 6
        p_line([(x, -h / 2), (x, -h / 2 + .055)], .0006, GREY)
        o = p_text('EE-207', .007, INK, x + (w - .03) / 12, -h / 2 + .028, .05, font=SR); o.rotation_euler.z = math.pi / 2
make_print('Taped_Lost', .21, .297, WHITE, taped_lost, post=paper(.5, 413))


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


def key_log(w, h):
    """Key sign-out sheet hung beside the key cabinet: a ruled table filled in by hand, the last line written tonight."""
    top = h / 2
    p_text('ทะเบียนยืม-คืนกุญแจ', .0125, INK, 0, top - .02, w - .02, font=SB)
    p_text('ภาควิชาวิศวกรรมไฟฟ้า  ·  ตู้กุญแจหน้าห้องภาควิชา ชั้น 5', .0068, GREY, 0, top - .034, w - .02, font=SR)
    cols = (-w / 2 + .012, -.052, .005, .052, .078); heads = ('วันที่', 'กุญแจห้อง', 'ผู้ยืม', 'เวลายืม', 'คืน')
    y = top - .052; p_rect(0, y, w - .016, .011, (.9, .9, .88))
    for x, t in zip(cols, heads): p_text(t, .0062, INK, x, y, .05, 'LEFT', font=SB)
    rows = (('8 ธ.ค.', 'EE-207', 'ฝน', '08.10', '16.30'), ('8 ธ.ค.', 'EE-509', 'อ.ธนา', '13.00', '16.05'),
            ('9 ธ.ค.', 'EE-306', 'ช่างวิทย์', '09.20', '11.45'), ('10 ธ.ค.', 'EE-204', 'ฝน', '07.55', '17.10'),
            ('11 ธ.ค.', 'EE-510', 'อ.วรรณ', '10.30', '12.00'), ('14 ธ.ค.', 'EE-207', 'ภาคฯ', '08.00', '17.00'),
            ('15 ธ.ค.', 'ห้องภาคฯ', 'อ.ประเสริฐ', '00.05', ''))
    for r, row in enumerate(rows):
        yy = y - .016 - r * .0165
        p_line([(-w / 2 + .008, yy - .0082), (w / 2 - .008, yy - .0082)], .0004, PALE)
        last = r == len(rows) - 1
        for k, (x, t) in enumerate(zip(cols, row)):
            if t: p_hand(t, .0072, (.45, .04, .04) if last else PEN, x, yy, .046, 'LEFT', font=M, seed=700 + r * 7 + k, slant=.05, wobble=1.6 if last else .6)
    for x in cols[1:]: p_line([(x - .004, y + .006), (x - .004, y - .016 - len(rows) * .0165)], .0004, PALE)
    # Building services wrote the cabinet rule along the bottom in red ballpoint.
    o = p_hand('เปลี่ยนรหัสตู้แล้ว = เลขห้องแล็บที่เกิดเหตุ', .0115, (.72, .05, .05), 0, -h / 2 + .058, w - .02, 'CENTER', font=M, seed=741, slant=.06); o.rotation_euler.z = .02
    p_hand('ห้ามจดรหัสไว้ที่นี่เด็ดขาด!!  - งานอาคารฯ', .0098, (.72, .05, .05), 0, -h / 2 + .038, w - .03, 'CENTER', font=M, seed=742, slant=.06)
    signature(.06, -h / 2 + .016, .03, 43)
make_print('KeyLog', .21, .297, PAPER, key_log, ppm=6800, post=chain(copier(520, .8), paper(.4, 520)))


def smoke_photo(n=400, seed=0):
    """Night press photo of the fire: the building face in floodlight from below, one fourth-floor window burning with
    a glow round it, a smoke plume rising lit from beneath, a fire-truck ladder and onlookers in silhouette."""
    W = int(n * 1.4); yy, xx = np.mgrid[0:n, 0:W] / n
    img = np.ones((n, W, 4)); g = .12 + .1 * yy                                   # night sky, lighter at the horizon? no: city glow below
    g = .16 - .08 * yy
    bld = (xx > .1) & (xx < 1.3) & (yy < .7)
    g = np.where(bld, .3 - .22 * yy + .04 * _fbm(n, W, seed + 1, 8, 3), g)       # facade floodlit from the street
    for gx in np.arange(.16, 1.26, .085):
        for gy in (.1, .25, .4, .55):
            win = (abs(xx - gx) < .026) & (abs(yy - gy) < .038); g = np.where(win & bld, .08, g)
    fx, fy = .73, .55
    glow = np.exp(-(((xx - fx) / .12) ** 2 + ((yy - fy) / .1) ** 2)); g = g + .55 * glow
    fire = (abs(xx - fx) < .026) & (abs(yy - fy) < .038); g = np.where(fire, 1.0, g)
    plume = np.clip(_fbm(n, W, seed, 4, 5) * 1.7 - .5, 0, 1) * np.clip((yy - fy) * 4, 0, 1) * np.exp(-((xx - fx - (yy - fy) * .5) / (.12 + (yy - fy) * .5)) ** 2)
    g = g * (1 - plume * .75) + (.55 + .3 * np.clip(1 - (yy - fy) * 2, 0, 1)) * plume * .75
    ladder = (abs((xx - .35) - (yy - .05) * .9) < .012) & (yy > .05) & (yy < .5)  # aerial ladder up to the third floor
    truck = (xx > .18) & (xx < .55) & (yy < .1)
    g = np.where(ladder | truck, .04, g)
    for k in range(9):                                                           # onlookers along the bottom edge
        r = random.Random(seed + k); cx = r.uniform(.6, 1.35); hh = r.uniform(.07, .1)
        body = (((xx - cx) / .022) ** 2 + ((yy - hh * .45) / (hh * .5)) ** 2 < 1) | (((xx - cx) / .013) ** 2 + ((yy - hh) / .016) ** 2 < 1)
        g = np.where(body, .03, g)
    img[..., :3] = np.clip(g, 0, 1)[..., None] + np.random.default_rng(seed).normal(0, .03, (n, W, 1))
    return np.clip(img, 0, 1)


def newspaper(w, h):
    """Front half of an old (fictional) regional daily, folded once, kept since the fire."""
    top = h / 2
    p_rect(0, top - .028, w - .016, .046, INK)
    p_text('นครข่าว', .03, WHITE, -w / 2 + .02, top - .026, .14, 'LEFT', font=K)
    p_text('ฉบับวันพฤหัสบดีที่ 12 ธันวาคม พ.ศ. 2567  ·  ราคา 10 บาท', .0058, PALE, w / 2 - .016, top - .04, .14, 'RIGHT', font=SR)
    p_text('ไฟไหม้แล็บตึกวิศวฯ', .028, RED, 0, top - .074, w - .03, font=K)
    p_text('อาจารย์ดับคาห้อง นศ. 4 คนหนีรอด', .019, INK, 0, top - .102, w - .03, font=K)
    p_image(-.045, top - .168, .17, .12, halftone(smoke_photo(seed=5), 2.4, k=2)); p_box(-.045, top - .168, .17, .12, .0012, INK)
    p_text('เพลิงลุกไหม้ห้องปฏิบัติการไฟฟ้ากำลัง EE-417 ชั้น 4 ช่วงค่ำวันที่ 11 ธ.ค.', .0058, INK, -.045, top - .236, .17, font=SB)
    col = w / 2 - .065
    # The dead lecturer's staff-card photo, screened for newsprint, above his caption.
    p_image(col + .026, top - .14, .044, .055, halftone(photo('Prasert', .8, bw=True, contrast=1.2), 2.6)); p_box(col + .026, top - .14, .044, .055, .0006, INK)
    p_para(['ผศ.ดร.ประเสริฐ ศรีวงศ์ชัย', 'อายุ 58 ปี อาจารย์ประจำ', 'ภาควิชาวิศวกรรมไฟฟ้า'], .0058, INK, col, top - .176, .055, .0092, font=SB)
    body_text(col, top - .207, .052, 6, .0072, .0042, seed=11)
    p_text('นศ. ปี 3 จำนวน 4 คนที่อยู่ในห้องขณะเกิดเหตุ', .0075, INK, -w / 2 + .015, -.056, w - .03, 'LEFT', font=SB)
    p_text('หนีออกมาได้ทางหน้าต่าง ตร.เร่งตรวจสอบสาเหตุ คาดไฟฟ้าลัดวงจร', .0075, INK, -w / 2 + .015, -.069, w - .03, 'LEFT', font=SB)
    for c in range(3): body_text(-w / 2 + .015 + c * .09, -.086, .084, 14, .0072, .0042, seed=20 + c * 5)
    p_line([(-w / 2 + .01, -.193), (w / 2 - .01, -.193)], .0008, INK)
    body_text(-w / 2 + .015, -.199, w - .03, 1, .0072, .0042, seed=30, last=.8)
    # Someone ringed the room number in pen and wrote over the photo.
    p_box(-.03, top - .236, .028, .011, .0009, PEN)
    o = p_hand('417', .012, PEN, .045, top - .214, .04, 'LEFT', font=M, seed=811); o.rotation_euler.z = .2
    # Written across the dark photo in correction pen, the only thing that shows on it.
    o = p_hand('เราปิดประตูตามหลัง', .017, (.96, .96, .93), -.05, top - .2, .16, 'CENTER', font=FONT_H, seed=812, slant=.15, wobble=1.8); o.rotation_euler.z = .05
make_print('Newspaper', .29, .40, (.90, .88, .82), newspaper, ppm=5100, post=chain(copier(521, .5, (.5,), .2), paper(.85, 521, .03)))


def merit(w, h):
    """Invitation to the second-anniversary merit-making, printed in black and white on the faculty copier."""
    top = h / 2
    # Black mourning band across the top-left corner, as on every Thai funeral/merit notice.
    L, b = -w / 2, .011
    p_poly([(L, top - .036), (L + .036, top), (L + .036 + b * 1.41, top), (L, top - .036 - b * 1.41)], INK)
    p_text('ขอเชิญร่วมทำบุญอุทิศส่วนกุศล', .0135, INK, .012, top - .03, w - .06, font=K)
    p_text('ครบรอบ 2 ปี', .012, INK, .012, top - .048, w - .06, font=SB)
    # His staff photo, photocopied in black and white with the contrast the copier always adds.
    p_image(0, .04, .085, .1, photo('Prasert', .85, bw=True, contrast=1.35, grain=.03, seed=61))
    p_box(0, .04, .093, .108, .003, INK)
    p_text('ผศ.ดร.ประเสริฐ ศรีวงศ์ชัย', .0125, INK, 0, -.026, w - .03, font=SB)
    p_text('11 ธันวาคม 2510 – 11 ธันวาคม 2567', .0075, GREY, 0, -.04, w - .03, font=SR)
    p_para(['วันศุกร์ที่ 11 ธันวาคม 2569', 'เวลา 07.00 น. ตักบาตรพระสงฆ์ 9 รูป', 'ณ ลานหน้าอาคารวิศวกรรมไฟฟ้า', 'งดใช้ห้อง EE-417 ชั้น 4 (ปิดปรับปรุง)'], .0082, INK, 0, -.062, w - .04, .0135, 'CENTER', font=SR)
    p_text('ภาควิชาวิศวกรรมไฟฟ้า', .0078, INK, 0, -h / 2 + .022, w - .03, font=SB)
    o = p_hand('ทำไมยังได้ยินเสียงอาจารย์เช็คชื่อ', .0105, PEN, .0, -.1135, w - .04, 'CENTER', font=FONT_H, seed=820, slant=.14, wobble=1.6); o.rotation_euler.z = .03
make_print('Merit', .21, .297, WHITE, merit, ppm=6800, post=chain(copier(522, 1.0), paper(.35, 522, .025)))


def student_note(w, h):
    """An open lecture notebook: circuit notes on the left, the last page written fast on the right."""
    for side in (-1, 1):
        x0 = side * w / 4
        for k in range(20): p_rect(x0, h / 2 - .022 - k * .0092, w / 2 - .01, .0004, (.62, .74, .9))
    p_rect(0, 0, .002, h, (.78, .76, .72))
    L = -w / 2 + .012
    p_hand('EE301  วงจร 2   10/12', .0078, PEN, L, h / 2 - .016, .13, font=M, seed=830, wobble=.6)
    for k, t in enumerate(('Thevenin: Vth = Voc', 'Rth = Vth / Isc', 'ไฟ 3 เฟส  VL = √3 Vp', 'P = √3 VL IL x PF', '', 'ส่งแล็บ 417 ไม่ได้แล้ว', 'อาจารย์ไม่อยู่แล้ว')):
        if t: p_hand(t, .0072, PEN, L, h / 2 - .031 - k * .0092, .13, font=M, seed=831 + k, wobble=.7)
    R = .008
    lines = ('คืนนั้นเราสี่คนอยู่ในแล็บ 417', 'อาจารย์ไม่ให้ใครกลับจนกว่าจะเสร็จ', 'เบรกเกอร์ระเบิด ไฟลามเร็วมาก',
             'เราพังหน้าต่างออกมาได้', 'อาจารย์ยังอยู่ข้างใน', 'แล้วเราก็ปิดประตูตามหลัง', '',
             'ภูริหายไปแล้ว คนต่อไปคือใคร', 'ถ้าเขาเรียกชื่อ อย่าขาน', 'ถ้าต้องหลบ อย่าให้เขาเห็นตอนหลบ')
    for k, t in enumerate(lines):
        if t: p_hand(t, .0074, INK if k < 7 else (.45, .04, .04), R, h / 2 - .022 - k * .0092, w / 2 - .02, font=FONT_H, seed=850 + k, slant=.16, wobble=1.4 + k * .1)
    p_hand('- ต้น', .0075, INK, w / 2 - .05, -h / 2 + .02, .04, font=FONT_H, seed=870)
make_print('StudentNote', .30, .21, (.97, .96, .92), student_note, ppm=6800, post=paper(.3, 523, .02))


def night_memo(w, h):
    """Internal memo from building services to the night cleaning contractor."""
    top = h / 2; emblem(-w / 2 + .03, top - .028, .014)
    p_text('บันทึกข้อความ', .016, INK, .01, top - .026, w - .06, font=SB)
    for k, (a, b) in enumerate((('ส่วนราชการ', 'งานอาคารสถานที่ คณะวิศวกรรมศาสตร์'), ('ที่', 'อว 0000.15/2569   วันที่ 1 ธันวาคม 2569'), ('เรื่อง', 'การปฏิบัติงานของแม่บ้านกะกลางคืน'))):
        y = top - .052 - k * .013
        p_text(a, .0078, INK, -w / 2 + .016, y, .04, 'LEFT', font=SB); p_text(b, .0076, INK, -w / 2 + .052, y, w - .07, 'LEFT', font=SR)
    p_line([(-w / 2 + .014, top - .09), (w / 2 - .014, top - .09)], .0005, INK)
    p_text('เรียน  หัวหน้าแม่บ้าน บริษัทผู้รับจ้าง', .0078, INK, -w / 2 + .016, top - .102, w, 'LEFT', font=SR)
    items = ['๑. งดทำความสะอาดชั้น ๔ ทุกห้อง จนกว่าจะแจ้งเปลี่ยนแปลง', '๒. เลิกงานและออกจากอาคารก่อนเวลา ๒๐.๐๐ น.',
             '๓. หากได้ยินเสียงเรียกชื่อ หรือเสียงเช็คชื่อ ห้ามขานรับ', '๔. หากจำเป็นต้องหลบ ให้หลบในจุดที่ไม่มีผู้ใดมองเห็น',
             '    และอยู่นิ่งจนเสียงเดินผ่านไปแล้ว', '๕. ห้ามเปิดตู้กุญแจหน้าห้องภาควิชาฯ ชั้น ๕']
    p_para(items, .0076, INK, -w / 2 + .024, top - .122, w - .04, .0135, font=SR)
    p_text('จึงเรียนมาเพื่อโปรดทราบและถือปฏิบัติโดยเคร่งครัด', .0076, INK, -w / 2 + .03, top - .21, w, 'LEFT', font=SR)
    signature(.04, -h / 2 + .06, .05, 48)
    p_text('หัวหน้างานอาคารสถานที่', .007, INK, .04, -h / 2 + .036, .1, font=SR)
    stamp('ลับ', w / 2 - .04, top - .03, .014, -.15)
    o = p_hand('ข้อ 3 เรื่องจริง', .011, (.45, .04, .04), -w / 2 + .05, -h / 2 + .04, .09, font=M, seed=880, slant=.06); o.rotation_euler.z = .12
make_print('NightMemo', .21, .297, WHITE, night_memo, ppm=6800, post=chain(copier(524, .9, (1 / 3, 2 / 3)), paper(.3, 524)))

def research_notice(w, h):
    """Department announcement taped up on floor 5: where the network-room key and the office spare key are kept."""
    top = h / 2; emblem(0, top - .03, .016)
    p_text('ประกาศภาควิชาวิศวกรรมไฟฟ้า', .0125, INK, 0, top - .062, w - .03, font=SB)
    p_text('เรื่อง  การใช้ห้องเครือข่ายและห้องภาควิชาฯ นอกเวลาราชการ', .0085, INK, 0, top - .077, w - .03, font=SB)
    p_line([(-.05, top - .086), (.05, top - .086)], .0005, INK)
    p_para(['ตามที่ห้องเครือข่าย (Server) ชั้น ๓ ปิดปรับปรุงภายหลังเหตุเพลิงไหม้ห้อง EE-417', 'เพื่อความปลอดภัยของบุคลากรและทรัพย์สินของทางราชการ จึงขอแจ้งดังนี้'],
           .0074, INK, -w / 2 + .02, top - .1, w - .04, .012, font=SR)
    items = ['๑. ห้องเครือข่ายชั้น ๓ ปิดใช้งาน ห้ามบุคคลที่ไม่เกี่ยวข้องเข้าโดยเด็ดขาด',
             '๒. กุญแจห้องเครือข่ายเก็บรวมไว้กับแฟ้มรายงานเหตุการณ์ ในห้องภาควิชาฯ ชั้น ๕',
             '๓. กุญแจสำรองห้องภาควิชาฯ อยู่ในตู้กุญแจสีเทา ข้างประตูห้องภาควิชาฯ',
             '๔. งานอาคารฯ เปลี่ยนรหัสตู้กุญแจแล้ว รายละเอียดดูที่ทะเบียนยืม-คืนกุญแจ',
             '๕. แฟ้มรายงานเหตุการณ์วางอยู่บนโต๊ะมุมในสุดของห้องภาควิชาฯ']
    p_para(items, .0072, INK, -w / 2 + .026, top - .132, w - .05, .0128, font=SR)
    p_text('จึงประกาศมาเพื่อทราบโดยทั่วกัน', .0074, INK, -w / 2 + .03, top - .204, w, 'LEFT', font=SR)
    p_text('ประกาศ ณ วันที่ ๑๔ ธันวาคม พ.ศ. ๒๕๖๙', .0072, INK, .035, -h / 2 + .095, .12, font=SR)
    signature(.035, -h / 2 + .072, .045, 91)
    p_text('(ผู้ช่วยศาสตราจารย์ ดร.ธนา วงศ์ประเสริฐ)', .0066, INK, .035, -h / 2 + .052, .13, font=SR)
    p_text('หัวหน้าภาควิชาวิศวกรรมไฟฟ้า', .0066, INK, .035, -h / 2 + .041, .13, font=SR)
    # Scratched into the paper underneath with a key or a pen pressed hard, over and over.
    for k in range(3):
        o = p_hand('เขายังเช็คชื่อคนที่อยู่หลังเลิกงาน', .0102, (.16, .14, .16), -.012 + k * .0004, -h / 2 + .02 + k * .0003, w - .03, 'CENTER', font=M, seed=930, slant=.1, wobble=2.2)
        o.rotation_euler.z = -.035
make_print('ResearchNotice', .21, .297, WHITE, research_notice, ppm=6800, post=chain(copier(930, 1.0, (1 / 3, 2 / 3)), paper(.25, 930)))


def paperclip(x, y, s, rgb=(.62, .63, .66)):
    pts = [(x, y - s * .9), (x, y + s * .45), (x + s * .22, y + s * .6), (x + s * .44, y + s * .45), (x + s * .44, y - s * .7),
           (x + s * .3, y - s * .82), (x + s * .14, y - s * .7), (x + s * .14, y + s * .25)]
    p_line(pts, s * .06, rgb)


def records(w, h):
    """A page from the department's incident file: the four student witnesses, their ID photos, and what became of them."""
    top = h / 2
    paperclip(-w / 2 + .03, top - .012, .03)
    p_text('รายงานการสอบสวนข้อเท็จจริง', .0118, INK, .01, top - .022, w - .06, font=SB)
    p_text('กรณีเพลิงไหม้ห้องปฏิบัติการไฟฟ้ากำลัง EE-417 ชั้น ๔  วันที่ ๑๑ ธันวาคม ๒๕๖๗', .0068, INK, .01, top - .036, w - .05, font=SR)
    stamp('ลับ', w / 2 - .03, top - .03, .012, .12)
    p_line([(-w / 2 + .012, top - .046), (w / 2 - .012, top - .046)], .0005, INK)
    p_text('ส่วนที่ ๓  รายชื่อนักศึกษาผู้อยู่ในเหตุการณ์ (พยาน)', .0076, INK, -w / 2 + .014, top - .058, w, 'LEFT', font=SB)
    people = (('Phuri', 'นายภูริ', '64010417'), ('Ton', 'นายต้น', '64010422'), ('Mint', 'น.ส.มินท์', '64010436'), ('Kaew', 'น.ส.แก้ว', '64010451'))
    status = ('ขาดเรียนตั้งแต่ 12 พ.ย. 69', 'ขาดเรียนตั้งแต่ 3 ธ.ค. 69', 'ขาดเรียน', 'ขาดเรียน')
    cw = (w - .03) / 4
    for k, (who, name, sid) in enumerate(people):
        x = -w / 2 + .015 + cw * (k + .5); y = top - .098
        p_image(x, y, .036, .045, photo(who, .8, bw=True, contrast=1.25, grain=.035, seed=40 + k)); p_box(x, y, .036, .045, .0006, INK)
        p_text(name, .0066, INK, x, y - .031, cw, font=SB); p_text(sid, .0058, GREY, x, y - .041, cw, font=SR)
        p_text(status[k], .0052, INK, x, y - .05, cw - .004, font=SR)
    # Someone in the office kept count, in red, over the photos.
    o = p_hand('หาย', .012, (.72, .05, .05), -w / 2 + .015 + cw * .5, top - .085, .03, 'CENTER', font=M, seed=941); o.rotation_euler.z = .3
    p_line([(-w / 2 + .015 + cw * .5 - .02, top - .076), (-w / 2 + .015 + cw * .5 + .02, top - .121)], .0009, (.72, .05, .05))
    o = p_hand('?', .014, (.72, .05, .05), -w / 2 + .015 + cw * 1.5 + .016, top - .08, .02, 'CENTER', font=M, seed=942)
    p_text('ส่วนที่ ๔  ข้อเท็จจริงจากการสอบปากคำ', .0076, INK, -w / 2 + .014, top - .168, w, 'LEFT', font=SB)
    body_text(-w / 2 + .018, top - .182, w - .036, 8, .0088, .0062, seed=50)
    p_text('สรุป: ไม่พบผู้กระทำผิด ให้ยุติเรื่อง', .0072, INK, -w / 2 + .018, top - .26, w, 'LEFT', font=SB)
    o = p_hand('อย่าให้เขาเห็นตอนมุดใต้โต๊ะ', .0112, (.12, .1, .12), .0, -h / 2 + .013, w - .03, 'CENTER', font=FONT_H, seed=950, slant=.18, wobble=2.6)
    o.rotation_euler.z = .05
make_print('Records', .21, .297, WHITE, records, ppm=6800, post=chain(copier(940, 1.1), paper(.35, 940)))


def maint_log(w, h):
    """Server-room maintenance log on floor 3: a printed table filled in by the network technicians."""
    top = h / 2
    p_text('บันทึกการบำรุงรักษาระบบเครือข่าย', .0115, INK, 0, top - .02, w - .03, font=SB)
    p_text('ห้อง Server ชั้น ๓  ·  ศูนย์คอมพิวเตอร์ คณะวิศวกรรมศาสตร์', .0066, GREY, 0, top - .033, w - .03, font=SR)
    cols = (-w / 2 + .012, -.062, .068); y = top - .05
    p_rect(0, y, w - .016, .011, (.9, .9, .88))
    for x, t in zip(cols, ('วันที่', 'รายการ / หมายเหตุ', 'ผู้บันทึก')): p_text(t, .0062, INK, x, y, .06, 'LEFT', font=SB)
    rows = (('2 ธ.ค.', 'UPS สำรองไฟ จ่ายเฉพาะเครือข่ายภายใน (LAN) เท่านั้น', 'วิทย์'),
            ('4 ธ.ค.', 'สายแพทช์แต่ละเส้น ใช้ได้ครั้งเดียว ห้ามต่อซ้ำช่อง', 'วิทย์'),
            ('5 ธ.ค.', 'ARCHIVE เก็บประวัตินักศึกษา ไม่ได้ส่งต่อ traffic', 'ต่อ'),
            ('8 ธ.ค.', 'ตรวจพัดลมระบายความร้อน ตู้ R17 ปกติ', 'ต่อ'),
            ('9 ธ.ค.', 'จอห้องแล็บเปิดเองตอนตี 2 อีกแล้ว', 'วิทย์'))
    for r, row in enumerate(rows):
        yy = y - .017 - r * .02
        p_line([(-w / 2 + .008, yy - .01), (w / 2 - .008, yy - .01)], .0004, PALE)
        for k, (x, t) in enumerate(zip(cols, row)):
            p_hand(t, .0066, PEN, x, yy, (.125 if k == 1 else .04), 'LEFT', font=M, seed=960 + r * 5 + k, slant=.05, wobble=.7)
    for r in range(len(rows), 11):
        yy = y - .017 - r * .02; p_line([(-w / 2 + .008, yy - .01), (w / 2 - .008, yy - .01)], .0004, PALE)
    for x in cols[1:]: p_line([(x - .004, y + .006), (x - .004, y - .027 - 10 * .02)], .0004, PALE)
    o = p_hand('ถ้าจอเปิดเอง อย่ามองเงาสะท้อนในจอ', .0105, (.72, .05, .05), 0, -h / 2 + .03, w - .03, 'CENTER', font=M, seed=990, slant=.08, wobble=2.0)
    o.rotation_euler.z = -.03
make_print('MaintLog', .21, .297, PAPER, maint_log, ppm=6800, post=chain(copier(960, .8), paper(.45, 960)))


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


def phone_lock(w, h):
    W = 400; p_image(0, 0, w, h, bokeh_photo(W, int(W * h / w), 31))
    p_text('ไม่มีบริการ', .0028, (.9, .9, .92), -w / 2 + .012, h / 2 - .0062, .03, 'LEFT', font=SR)
    p_text('9%', .0028, (.9, .9, .92), w / 2 - .0165, h / 2 - .0062, .01, font=SB)
    p_box(w / 2 - .0075, h / 2 - .0062, .0062, .003, .00035, (.9, .9, .92))                  # battery outline
    p_rect(w / 2 - .0075 - .0024, h / 2 - .0062, .0009, .0021, RED)                          # 9% charge, in red
    p_rect(w / 2 - .0042, h / 2 - .0062, .0004, .0012, (.9, .9, .92))
    p_text('อังคาร 15 ธันวาคม', .0042, (.92, .92, .94), 0, .049, w, font=SB)
    p_text('02:47', .0205, (.96, .96, .98), 0, .033, w, font=K)
    for k, (app, who, what, when) in enumerate((('call', 'แม่', 'สายที่ไม่ได้รับ (3)', '1 ชม.'), ('msg', 'แม่', 'ทำไมยังไม่กลับบ้าน ตอบแม่ด้วย', '38 นาที'),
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
