"""Back page of the 'นครข่าว' of 12 Dec 2567: seen when the player turns the newspaper over in the inspect view.

Typeset with the helpers of newspaper_front.py (only its definitions are used, its front page is not rendered), in the
muted green/yellow of the front-page picture. Writes ArtSource/Handmade/src/NewspaperBackPage.png. Run with run_preview.py:

  $env:AH_PRINTS_OUT="$PWD\\ArtSource\\Previews\\Newspaper"; $env:AH_PRINTS_ONLY="NewspaperBackPage_flat"
  $env:AH_PRINT_EXTRA="$PWD\\ArtSource\\Previews\\Newspaper\\newspaper_back.py"; $env:AH_PRINT_MAX="1536"
  blender -b --factory-startup --python ArtSource/Previews/Newspaper/run_preview.py
"""
_src = (ROOT / 'ArtSource/Previews/Newspaper/newspaper_front.py').read_text(encoding='utf-8')
exec(compile(_src[:_src.index("\nmake_print('NewspaperBack'")], 'newspaper_front.py[helpers]', 'exec'))
HANDMADE_SRC = ROOT / 'ArtSource/Handmade/src'
G, Y_, K_ = (.05, .36, .23), (.86, .67, .22), (.13, .13, .13)      # the inks as they look in the front-page picture


def back(w, h):
    L, R, T, B = LM + .004, RM - .004, TOPY - .004, BOTY + .004; W8 = R - L; cw = (W8 - 7 * GUT) / 8
    def cx(i): return L + i * (cw + GUT)
    def sp(n): return n * cw + (n - 1) * GUT
    # Page header.
    bar(L, R, T - .008, .016, G, '', WHITE_)
    fitbox('นครข่าว', HX, WHITE_, L + .003, L + .06, T - .0025, hmax=.0115)
    label('วันพฤหัสบดีที่ 12 ธันวาคม 2567', .0056, WHITE_, 0, T - .008, None, 'CENTER', HCB)
    label('ข่าวต่อจากหน้า 1   |   หน้า 20', .0056, Y_, R - .003, T - .008, None, 'RIGHT', HCB)
    # Continuation of the fire: headline on black, one picture, the story round it.
    t = T - .0185; y1 = fitbox('ปิดตายชั้น 4 ตึกวิศวฯ', HX, WHITE_, L + .004, R - .004, t - .004, hmax=.050, stretch=1.1, draw=False)
    y2 = fitbox('ตั้งกรรมการสอบใน 7 วัน นศ. ขวัญผวา', HC, Y_, L + .004, R - .004, y1 - .003, hmax=.022, draw=False); pb = y2 - .004
    p_rect(0, (t + pb) / 2, W8, t - pb, K_)
    fitbox('ปิดตายชั้น 4 ตึกวิศวฯ', HX, WHITE_, L + .004, R - .004, t - .004, hmax=.050, stretch=1.1, align='CENTER')
    fitbox('ตั้งกรรมการสอบใน 7 วัน นศ. ขวัญผวา', HC, Y_, L + .004, R - .004, y1 - .003, hmax=.022, align='CENTER')
    pw = sp(5); ph = pw / 1.75; pt = pb - .003
    raw = load_rgba(ROOT / 'ArtSource/Blender/PressPhotos/Fire_EE417.png'); H0, W0 = raw.shape[:2]
    picture(L + pw / 2, pt - ph / 2, pw, ph, crop_aspect(prepress(crop_px(raw, int(W0 * .30), int(H0 * .14), int(W0 * .92), int(H0 * .70)), 1.05, .5), 1.75), frame=False)
    bar(L, L + pw, pt - ph - .0038, .0076, K_, 'สภาพห้องปฏิบัติการไฟฟ้ากำลัง ชั้น 4 หลังเพลิงสงบ เจ้าหน้าที่กั้นพื้นที่ห้ามเข้า', WHITE_, BB, size=.0046)
    mid = -.075; s, p = .0050, .0061                                        # a little larger than page 1: this page is a 1K texture
    st = pt - .0035
    nr = int((st - mid - .004) / p); yl = pt - ph - .0076
    bar(L, L + pw, yl - .0075, .0115, G, '‘ประตูห้องแล็บปิดอยู่’ ปมที่ยังไม่มีคำตอบ', WHITE_, HC, size=.0078)
    sl = yl - .0185; nl = int((sl - mid - .004) / p)
    flow('\n'.join((LEAD, WEATHER, BACK, BACK)), [(cx(5 + i), st, cw, nr) for i in range(3)], s, p, BR, K_)
    flow('\n'.join((EXPERT, CRASH, BACK)), [(cx(i), sl, cw, nl) for i in range(5)], s, p, BR, K_)
    p_rect(0, mid, W8, .0009, K_)
    # Lower half: a furniture warehouse and the small ads.
    at, aw = mid - .004, sp(5); ah = at - B
    p_rect(L + aw / 2, (at + B) / 2, aw, ah, Y_)
    p_rect(L + aw / 2, at - .020, aw, .040, G)
    fitbox('โกดังเฟอร์นิเจอร์นคร', HX, WHITE_, L + .006, L + aw - .006, at - .006, hmax=.028, align='CENTER')
    y = fitbox('ล้างสต็อก', HX, K_, L + .006, L + aw * .56, at - .048, hmax=.040)
    y = fitbox('ก่อนปีใหม่', HC, G, L + .006, L + aw * .56, y - .004, hmax=.022)
    for j, q in enumerate(('โต๊ะทำงานเหล็ก  เริ่มต้น 1,890.-', 'เก้าอี้สำนักงาน  เริ่มต้น 690.-', 'ตู้เอกสาร 4 ลิ้นชัก  เริ่มต้น 2,450.-')):
        label(q, .0078, K_, L + .006, y - .012 - j * .0118, aw * .6, 'LEFT', HCB)
    bx, by, br = L + aw * .79, at - .085, .036
    p_poly([(bx + (br if k % 2 == 0 else br * .84) * math.cos(math.pi * k / 16), by + (br if k % 2 == 0 else br * .84) * math.sin(math.pi * k / 16)) for k in range(32)], G)
    y = fitbox('ลดสูงสุด', HC, WHITE_, bx - .022, bx + .022, by + .020, hmax=.010, align='CENTER')
    fitbox('70%', HX, Y_, bx - .026, bx + .026, y - .003, hmax=.026, align='CENTER')
    bar(L, L + aw, B + .0065, .013, K_, 'ถนนเลี่ยงเมือง กม.4  เปิดทุกวัน 09.00-20.00 น.  ส่งฟรีในเมือง', WHITE_, HCB, size=.0066, align='CENTER')
    a0, a1 = cx(5), R; am = (a0 + a1) / 2
    bar(a0, a1, at - .0055, .011, G, 'ประกาศย่อย', WHITE_, HC, size=.0078, align='CENTER')
    ads = (('ห้องพักให้เช่า', ('ใกล้มหาวิทยาลัย เดินได้ 5 นาที', 'เดือนละ 2,800 น้ำไฟแยก')), ('รับสมัครงาน', ('แม่บ้านกะดึก 2 อัตรา', 'อาคารเรียน ค่าแรงพิเศษ')),
           ('ขายที่ดิน', ('2 ไร่ 1 งาน ติดถนนลาดยาง', 'เจ้าของขายเอง')), ('ของหาย', ('กุญแจพวง มีป้ายทองเหลือง', 'ผู้พบเห็นส่งคืนหน้าตึก')))
    bh = (at - .012 - B) / len(ads)
    for j, (hd, ln) in enumerate(ads):
        y0 = at - .012 - j * bh
        p_box(am, y0 - bh / 2, a1 - a0, bh - .0025, .0004, K_)
        y = fitbox(hd, HC, K_, a0 + .003, a1 - .003, y0 - .0045, hmax=.0105)
        for i, q in enumerate(ln): label(q, .0060, K_, a0 + .003, y - .0065 - i * .0082, a1 - a0 - .006, 'LEFT', BB)


SCREENS.clear()
make_print('NewspaperBackPage_flat', PW, PH, (1, 1, 1), back, ppm=99999)


def finish_back():
    a = load_rgba(PRINTS / 'NewspaperBackPage_flat.png')[..., :3]; H, W = a.shape[:2]
    front = load_rgba(HANDMADE_SRC / 'NewspaperPage.png')[..., :3]; fh, fw = front.shape[:2]
    paper = np.median(front[int(fh * .2):int(fh * .8), int(fw * .008):int(fw * .022)].reshape(-1, 3), axis=0) * 1.05; print('PAPER', paper)
    rng = np.random.default_rng(20)
    film = (.90 + .14 * _fbm(H, W, 5, 30, 3))[..., None]                      # the ink never lies quite even
    out = paper * (1 - (1 - a) * film)
    out = .82 * out + .18 * np.dstack([_blur(out[..., i], 1) for i in range(3)])
    out *= 1 + .05 * (_fbm(H, W, 9, 6, 4) - .5)[..., None]
    out += rng.normal(0, .012, (H, W, 1))
    y = np.arange(H)[:, None] - H * .493                                          # the fold across the middle
    out *= (1 - .16 * np.exp(-(y / 2.2) ** 2) + .05 * np.exp(-((y - 6) / 5.) ** 2) - .05 * np.exp(-((y + 10) / 14.) ** 2))[..., None]
    save_png(out.astype(np.float32), HANDMADE_SRC / 'NewspaperBackPage.png')


finish_back()
print('BACK PAGE DONE')
