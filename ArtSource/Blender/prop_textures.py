"""Procedural, tileable PBR textures for the AFTER HOURS props (used by build_props.py).
Every finish gets three 512px maps that tile seamlessly (built with FFT-filtered noise):
  <name>_Albedo.png  (sRGB colour, with grime, scuffs, stains and wear baked in)
  <name>_MS.png      (linear: R = metallic, A = smoothness, as Unity URP Lit expects)
  <name>_Normal.png  (OpenGL tangent-space normal map from a height field)
"""
import numpy as np

N = 512
_fx, _fy = np.meshgrid(np.fft.fftfreq(N) * N, np.fft.fftfreq(N) * N)  # cycles per tile; columns = u (x), rows = v (y)
_X, _Y = np.meshgrid(np.arange(N), np.arange(N))


def noise(seed, cycles, aniso=(1.0, 1.0)):
    """Tileable smooth noise (zero mean, unit std) with features about N/cycles px across.
    aniso=(a,b) penalises u/v frequencies; a>1 smooths along u, giving streaks that run along u."""
    w = np.random.default_rng(seed).standard_normal((N, N))
    k = np.sqrt((_fx * aniso[0]) ** 2 + (_fy * aniso[1]) ** 2)
    out = np.real(np.fft.ifft2(np.fft.fft2(w) * np.exp(-(k / cycles) ** 2)))
    out -= out.mean()
    return out / (out.std() + 1e-9)


def fbm(seed, cycles, octaves=4, aniso=(1.0, 1.0)):
    out = sum(noise(seed + i, cycles * 2 ** i, aniso) * .5 ** i for i in range(octaves))
    return out / out.std()


def unit(a):
    a = a - a.min()
    return a / (a.max() + 1e-9)


def strokes(seed, count, length, width=1, curl=.0, jitter=.0):
    """Mask of thin wrapped strokes (scratches, pen marks). length=(min,max) px."""
    rng = np.random.default_rng(seed)
    m = np.zeros((N, N), np.float32)
    for _ in range(count):
        x, y = rng.uniform(0, N, 2)
        a = rng.uniform(0, 2 * np.pi)
        L = int(rng.uniform(*length))
        strength = rng.uniform(.35, 1)
        bend = rng.normal(0, curl)
        for t in range(L):
            a += bend + rng.normal(0, jitter)
            x += np.cos(a); y += np.sin(a)
            for dx in range(width):
                for dy in range(width):
                    xi, yi = int(x + dx) % N, int(y + dy) % N
                    m[yi, xi] = max(m[yi, xi], strength * (1 - .5 * t / L))
    return m


def rings(seed, count, radius=(14, 34), width=2.5):
    """Coffee-cup / bottle rings."""
    rng = np.random.default_rng(seed)
    m = np.zeros((N, N))
    for _ in range(count):
        cx, cy = rng.uniform(0, N, 2)
        r = rng.uniform(*radius)
        dx = (_X - cx + N / 2) % N - N / 2
        dy = (_Y - cy + N / 2) % N - N / 2
        d = np.abs(np.sqrt(dx * dx + dy * dy) - r)
        arc = .55 + .45 * np.cos(np.arctan2(dy, dx) - rng.uniform(0, 6.3))
        m = np.maximum(m, np.clip(1 - d / width, 0, 1) * arc * rng.uniform(.4, 1))
    return m


def blur(a, px):
    k = np.sqrt(_fx ** 2 + _fy ** 2)
    return np.real(np.fft.ifft2(np.fft.fft2(a) * np.exp(-(k * px / N * 3.0) ** 2)))


def mix(a, b, t):
    t = np.clip(t, 0, 1)[..., None] if np.ndim(t) == 2 else t
    return a * (1 - t) + b * t


def to_srgb(c):
    c = np.clip(c, 0, 1)
    return np.where(c <= .0031308, c * 12.92, 1.055 * np.power(c, 1 / 2.4) - .055)


def normal_map(h, strength):
    dx = (np.roll(h, -1, 1) - np.roll(h, 1, 1)) * .5 * strength
    dy = (np.roll(h, -1, 0) - np.roll(h, 1, 0)) * .5 * strength
    n = np.dstack([-dx, -dy, np.ones_like(h)])
    n /= np.linalg.norm(n, axis=2, keepdims=True)
    return n * .5 + .5


# ------------------------------------------------------------------ real wear maps
# CC0 scans from ambientCG (ArtSource/Downloads/ambientCG, credited in CHARACTER_CREDITS.md): photographed smears,
# scratches, fingerprints and paint chips replace most of the synthetic noise, which on its own reads as camouflage blotches.
REAL = None
GRIME = 1.0
_REAL_FILES = {'imperf': 'SurfaceImperfections003/SurfaceImperfections003_1K-JPG_Color.jpg',
               'scratch': 'Scratches005/Scratches005_1K-JPG_Opacity.jpg',
               'prints': 'Fingerprints002/Fingerprints002_1K-JPG_Opacity.jpg',
               'smear': 'Smear008/Smear008_1K-JPG_Roughness.jpg',
               'chip': 'PaintedMetal012/PaintedMetal012_1K-JPG_Metalness.jpg'}


def load_real(bpy, folder):
    global REAL, GRIME
    REAL = {}
    for key, rel in _REAL_FILES.items():
        img = bpy.data.images.load(str(folder / rel)); img.scale(N, N)
        a = np.array(img.pixels[:], dtype=np.float64).reshape(N, N, 4)[..., :3].mean(axis=2)
        lo, hi = np.percentile(a, 2), np.percentile(a, 98)
        REAL[key] = np.clip((a - lo) / (hi - lo + 1e-9), 0, 1)
        bpy.data.images.remove(img)
    GRIME = .45


def _real(key, seed):
    """The scan, shifted and flipped per finish so two props never share the same marks."""
    rng = np.random.default_rng(seed)
    a = np.roll(REAL[key], (int(rng.integers(N)), int(rng.integers(N))), (0, 1))
    if rng.random() < .5: a = a[:, ::-1]
    if rng.random() < .5: a = a.T
    return a


def _top(a, frac):
    """Soft mask of the strongest frac of a map (a chip or scratch map limited to the given coverage)."""
    if frac <= 0: return np.zeros_like(a)
    q = np.percentile(a, 100 - frac * 100)
    return np.clip((a - q) / (a.max() - q + 1e-9) * 3, 0, 1)


def finish(kind, rgb, metallic, roughness, seed, wear=1.0):
    alb, met, rough, h, strength = _finish_base(kind, rgb, metallic, roughness, seed, wear)
    if REAL is None or kind in ('fabric', 'felt', 'paper'):
        return alb, met, rough, h, strength
    imp, scr, fp, sm, ch = (_real(k, seed * 7 + i) for i, k in enumerate(('imperf', 'scratch', 'prints', 'smear', 'chip')))
    rough = rough + (.04 if kind == 'paint' else .1) * (imp - .5)
    if kind in ('paint', 'brushed', 'plastic', 'laminate', 'wood', 'rubber'):
        dirt = _top(sm, .2) * min(wear, 1.6)  # smears on a fifth of the surface, not a wash over all of it
        pale = kind == 'plastic' and float(np.mean(rgb)) > .5  # every mark shows on white plastic: keep smears faint
        alb = alb * (1 - (.05 if pale else .12) * dirt)[..., None]; rough = rough + .08 * dirt
    if kind == 'paint':
        chip = _top(ch, .025 * min(wear, 1.6))
        alb = mix(alb, np.array([.16, .16, .165]), chip)
        met = mix(met[..., None], np.ones(1) * .85, chip)[..., 0]
        sc = _top(scr, .05) * wear
        alb = mix(alb, np.minimum(alb * 1.25 + .03, 1), .35 * sc)
        rough = rough - .1 * sc; h = h - .5 * sc - .4 * chip
    elif kind == 'brushed':
        rough = rough + .2 * fp * wear + .1 * _top(scr, .08)
    elif kind == 'gilt':  # only touched by fingers when it is dusted or moved: prints show in the shine, not the colour
        rough = rough + .06 * fp * wear
    elif kind == 'plastic':
        sc = _top(scr, .05) * wear
        alb = mix(alb, np.minimum(alb * 1.25 + .03, 1), .35 * sc)
        rough = rough + .15 * sc + .12 * fp; h = h - .3 * sc
    elif kind in ('laminate', 'wood'):
        sc = _top(scr, .06) * wear
        alb = mix(alb, np.minimum(alb * 1.15, 1), .4 * sc)
        rough = rough + .1 * sc + .08 * fp; h = h - .4 * sc
    elif kind in ('glass', 'screen', 'whiteboard'):
        rough = rough + .3 * fp * wear
    return alb, met, rough, h, strength


def _finish_base(kind, rgb, metallic, roughness, seed, wear=1.0):
    """Returns (albedo linear NxNx3, metallic NxN, roughness NxN, height NxN, normal strength)."""
    base = np.ones((N, N, 3)) * np.array(rgb)
    met = np.full((N, N), float(metallic))
    rough = np.full((N, N), float(roughness))
    h = np.zeros((N, N))
    grime = np.clip(fbm(seed + 50, 3), 0, None) * wear * GRIME  # broad patchy dirt (weaker once real smear maps take over)

    if kind == 'paint':  # powder-coated / enamelled steel
        met[:] = .08
        h = .05 * noise(seed, 140) + .025 * noise(seed + 1, 40)  # faint orange peel; stronger reads as stucco
        alb = base * (1 + .015 * noise(seed + 2, 30))[..., None]  # powder coat is even in colour; wear sits in chips and scratches
        alb *= (1 - .05 * grime)[..., None]
        rough = roughness + .08 * grime + .03 * noise(seed + 3, 60)
        sc = strokes(seed + 4, int(35 * wear), (12, 90), 1, .004)
        alb = mix(alb, np.minimum(base * 1.25 + .035, 1), .35 * sc)
        rough -= .12 * sc; h -= .6 * sc
        chip = np.clip((noise(seed + 5, 110) - 2.35) * 3, 0, 1) * np.clip(fbm(seed + 6, 4) + .3, 0, 1) * min(1, wear)
        alb = mix(alb, np.array([.16, .16, .165]), chip)
        met = mix(met[..., None], np.ones(1) * .85, chip)[..., 0]
        rough = mix(rough[..., None], np.ones(1) * .38, chip)[..., 0]
        rust = np.clip((noise(seed + 7, 70) - 2.2) * 2, 0, 1) * np.clip(fbm(seed + 8, 3), 0, 1) * wear
        alb = mix(alb, np.array([.22, .09, .03]), .8 * rust)
        rough += .3 * rust; h -= .4 * chip
        return alb, met, rough, h, 2.2

    if kind == 'gilt':  # gold paint / gold leaf on a cast statue: one even warm colour, no brush streaks, no dirt patches
        alb = base * (1 + .015 * noise(seed, 5))[..., None]  # a broad, barely-there shift between leaf sheets
        flake = np.clip(noise(seed + 1, 200) - 2.3, 0, 1)  # tiny brighter flecks where leaf edges overlap
        alb = mix(alb, np.minimum(base * 1.12, 1), .5 * flake)
        rough = roughness + .03 * noise(seed + 2, 20) - .05 * flake
        h = .03 * noise(seed + 3, 140)
        return alb, met, rough, h, .6

    if kind == 'brushed':
        streak = noise(seed, 220, (14, 1))
        alb = base * (1 + .05 * streak)[..., None] * (1 - .08 * grime)[..., None]
        rough = roughness + .05 * streak + .1 * grime
        sc = strokes(seed + 1, int(25 * wear), (8, 50), 1)
        rough += .12 * sc; h = .08 * streak - .3 * sc
        return alb, met, rough, h, 1.2

    if kind == 'plastic':
        h = .1 * noise(seed, 170) + .04 * noise(seed + 1, 30)
        lum = float(np.mean(rgb))
        if lum > .5:
            # Moulded white ABS is even in colour; mid-size blotches on it read as concrete or marble.
            # Age shows as a broad, gentle yellow cast and a little dust, not as patches.
            alb = base * (1 + .012 * noise(seed + 2, 10))[..., None]
            alb = mix(alb, alb * np.array([1, .95, .82]), (.6 if REAL is None else .4) * unit(fbm(seed + 3, 2, 2)))
            alb *= (1 - .04 * grime)[..., None]
        else:
            alb = base * (1 + .04 * noise(seed + 2, 40))[..., None]
            alb *= (1 - .12 * grime)[..., None]
        scuff = blur(strokes(seed + 4, int(22 * wear), (10, 50), 2, .01), 2)
        scuff = np.clip(scuff * 1.6, 0, 1)
        target = np.minimum(base * 1.6 + .04, 1) if lum < .3 else np.minimum(base * 1.25 + .04, 1)
        alb = mix(alb, target, .3 * scuff)
        rough = roughness + .1 * grime + .15 * scuff + .03 * noise(seed + 5, 80)
        h -= .4 * scuff
        return alb, met, rough, h, 1.0

    if kind == 'laminate':
        grain = noise(seed, 60, (10, 1))
        alb = base * (1 + .03 * grain + .025 * noise(seed + 1, 220))[..., None]
        alb *= (1 - .08 * grime)[..., None]
        ring = rings(seed + 2, int(3 * wear))
        alb = mix(alb, alb * np.array([.62, .5, .38]), .35 * ring)
        ink = strokes(seed + 3, int(6 * wear), (40, 160), 1, .03, .12)
        ink_col = np.array([.05, .08, .35]) if seed % 2 else np.array([.03, .03, .035])
        alb = mix(alb, ink_col, .7 * ink)
        sc = strokes(seed + 4, int(60 * wear), (10, 90), 1, .003)
        alb = mix(alb, np.minimum(alb * 1.12, 1), .5 * sc)
        rough = roughness + .1 * grime + .12 * sc + .05 * ring
        h = .04 * noise(seed + 5, 200) - .5 * sc
        return alb, met, rough, h, 1.4

    if kind == 'wood':
        warp = fbm(seed, 2, 3, (6, 1)) * 1.6
        v = _Y / N * 9 + warp
        figure = .5 + .5 * np.sin(2 * np.pi * v)
        figure = np.power(figure, 2.2)
        pores = np.clip(noise(seed + 1, 260, (30, 1)) - 1.4, 0, None)
        dark, light = base * .72, np.minimum(base * 1.18, 1)
        alb = mix(light, dark, .75 * figure + .25 * unit(noise(seed + 2, 12, (8, 1))))
        alb = mix(alb, base * .45, .5 * np.clip(pores, 0, 1))
        alb *= (1 - .12 * grime)[..., None]
        sc = strokes(seed + 3, int(40 * wear), (10, 80), 1, .003)
        alb = mix(alb, np.minimum(base * 1.4, 1), .4 * sc)
        rough = roughness + .08 * figure + .1 * grime + .1 * sc
        h = .3 * figure - .8 * np.clip(pores, 0, 1) - .4 * sc
        return alb, met, rough, h, 1.6

    if kind == 'fabric':
        p = 6
        checker = ((_X // p + _Y // p) % 2).astype(float)
        wx = np.abs(np.sin(np.pi * _X / p)); wy = np.abs(np.sin(np.pi * _Y / p))
        weave = checker * wx + (1 - checker) * wy
        fuzz = noise(seed, 200)
        alb = base * (.82 + .3 * weave + .05 * fuzz)[..., None]
        alb *= (1 - .07 * grime)[..., None]
        stain = np.clip(fbm(seed + 1, 5) - 1.6, 0, 1) * wear
        alb = mix(alb, alb * .8, stain)
        pill = np.clip(noise(seed + 2, 150) - 2.3, 0, 1)
        alb = mix(alb, np.minimum(alb * 1.3 + .02, 1), .35 * pill)
        rough = roughness + .03 * fuzz
        h = .9 * weave + .15 * fuzz + .2 * pill
        return alb, met, rough, h, 2.0

    if kind == 'felt':
        fuzz = fbm(seed, 120, 3)
        alb = base * (1 + .08 * fuzz)[..., None]
        # Faded rectangles where notices hung for years, and pin holes.
        rng = np.random.default_rng(seed)
        fade = np.zeros((N, N))
        for _ in range(7):
            x0, y0 = rng.integers(0, N, 2); w, hh = rng.integers(60, 140, 2)
            fade[np.ix_((np.arange(hh) + y0) % N, (np.arange(w) + x0) % N)] = 1
        alb = mix(alb, np.minimum(alb * 1.35, 1), .45 * blur(fade, 3))
        holes = np.clip(noise(seed + 1, 240) - 2.6, 0, 1)
        alb = mix(alb, alb * .2, holes)
        h = .4 * fuzz - .8 * holes
        return alb, met, roughness + .04 * fuzz, h, 2.0

    if kind == 'whiteboard':
        ghost = np.clip(fbm(seed, 4) - .2, 0, None) * unit(noise(seed + 1, 30, (1, 5)))
        alb = mix(base, np.array([.6, .66, .78]), .22 * ghost * wear)
        writing = blur(strokes(seed + 2, 40, (30, 120), 1, .05, .25), 1.5)
        alb = mix(alb, np.array([.55, .6, .7]), .25 * np.clip(writing * 2, 0, 1) * wear)
        rough = roughness + .25 * ghost + .05 * noise(seed + 3, 40)
        return alb, met, rough, .02 * noise(seed + 4, 100), .6

    if kind == 'glass':
        smudge = np.clip(fbm(seed, 6) - .4, 0, None) * wear
        prints = np.clip(noise(seed + 1, 90) - 1.8, 0, 1) * np.clip(fbm(seed + 2, 4), 0, 1)
        alb = base * (1 + .1 * smudge)[..., None]
        rough = roughness + .22 * smudge + .3 * prints
        return alb, met, rough, np.zeros((N, N)), 0

    if kind == 'paper':
        fibre = noise(seed, 220) * .5 + noise(seed + 1, 60, (3, 1)) * .5
        alb = base * (1 + .025 * fibre)[..., None]
        # Rows of "text": dashes of grey on a 14 px line pitch, in blocks like a printed page.
        line = ((_Y % 14) < 3).astype(float)
        words = (noise(seed + 2, 90, (1, 40)) > -.3).astype(float)
        block = ((_Y // 70) % 3 != 2).astype(float) * ((_X % 256) > 24) * ((_X % 256) < 232)
        text = line * words * block
        alb = mix(alb, np.array([.12, .12, .13]), .55 * text)
        alb *= (1 - .08 * grime)[..., None]
        return alb, met, roughness + .05 * fibre, .1 * fibre, .8

    if kind == 'screen':
        smudge = np.clip(fbm(seed, 5) - .3, 0, None)
        dust = np.clip(noise(seed + 1, 240) - 2.5, 0, 1)
        alb = mix(base, np.array([.12, .12, .12]), .5 * dust)
        return alb, met, roughness + .25 * smudge + .3 * dust, np.zeros((N, N)), 0

    if kind in ('ground', 'asphalt'):  # outdoor surfaces: stones in the mix, broad stains; asphalt keeps damp patches after rain
        stone = noise(seed, 190); fine = noise(seed + 1, 250); broad = fbm(seed + 2, 3)
        alb = base * np.clip(1 + .28 * np.clip(stone - .6, 0, None) + .12 * fine + .06 * broad, .35, 2)[..., None]
        damp = np.clip(fbm(seed + 3, 3) * .35 + .25, 0, .8) if kind == 'asphalt' else 0
        alb = alb * (1 - .2 * np.asarray(damp))[..., None] if kind == 'asphalt' else alb
        return alb, met, np.clip(roughness - .5 * damp + .04 * fine, .2, 1), (.35 * stone + .2 * fine) * (1 - .6 * damp), .45 if kind == 'asphalt' else 1.2

    # 'rubber' and anything else: matte with slight variation
    alb = base * (1 + .06 * noise(seed, 80))[..., None] * (1 - .1 * grime)[..., None]
    return alb, met, roughness + .05 * noise(seed + 1, 50), .2 * noise(seed + 2, 150), 1.0


# ------------------------------------------------------------------ alpha grime decals
DECALS = ('grime_base', 'streak', 'ceiling_stain', 'mold', 'floor_dirt', 'leak', 'peel', 'scuff', 'crack')


def decal(kind, seed):
    """RGBA decal (sRGB colour, straight alpha). Image row 0 is the bottom edge (v=0).
    grime_base / streak / floor_dirt tile along u; the others fade out before every edge."""
    u, v = _X / N, _Y / N
    r = np.sqrt((u - .5) ** 2 + (v - .5) ** 2) * 2
    fade = np.clip((1 - r) * 5, 0, 1)
    if kind == 'grime_base':  # scuffed, dirty band along the foot of a wall
        n = unit(fbm(seed, 6, 4, (1, 3)))
        a = np.clip((1 - v) ** 2.4 * (.35 + .9 * n), 0, 1) * .75 + strokes(seed + 1, 40, (8, 40), 2, .03) * (1 - v) * .35
        col = np.array((.16, .14, .11))
    elif kind == 'streak':  # rain-water streaks hanging from a sill or a window head
        n = unit(fbm(seed, 14, 3, (1, 9)))
        a = np.clip((n - .45) * 2.2, 0, 1) * v ** 1.3 * .6
        col = np.array((.22, .19, .14))
    elif kind == 'ceiling_stain':  # water damage with a darker tide line
        d = r + .25 * fbm(seed, 3)
        fill = np.clip((.72 - d) * 5, 0, 1); tide = np.exp(-((d - .72) / .035) ** 2); inner = np.exp(-((d - .42) / .03) ** 2)
        a = np.clip(fill * .3 + tide * .7 + inner * .35, 0, 1) * fade
        col = mix(np.ones((N, N, 3)) * (.55, .45, .25), np.ones((N, N, 3)) * (.34, .24, .11), tide)
    elif kind == 'mold':  # black mould speckle for damp corners
        blob = np.clip(1 - r - .3 * fbm(seed, 4), 0, 1) ** 1.2
        spots = np.clip((noise(seed + 3, 170) - 1.1) * 2, 0, 1)
        a = np.clip(blob * (.4 * unit(fbm(seed + 1, 30)) + spots), 0, 1) * .85 * fade
        col = np.array((.05, .06, .045))
    elif kind == 'floor_dirt':  # tracked-in dirt, rubber marks and dust
        n = unit(fbm(seed, 5))
        a = np.clip((n - .45) * 1.4, 0, 1) * .45 + strokes(seed + 2, 70, (15, 70), 2, .02) * .3
        col = np.array((.13, .11, .09))
    elif kind == 'peel':  # paint lifting off damp plaster: grey-brown bare patches, pale flake edges and a dark damp halo
        d = r + .35 * fbm(seed, 5)
        bare = np.clip((.55 - d) * 9, 0, 1) * np.clip((unit(fbm(seed + 4, 12)) - .25) * 3, 0, 1)
        lip = np.exp(-((d - .55) / .025) ** 2) * (unit(noise(seed + 5, 40)) > .35)
        halo = np.clip((.85 - d) * 2.5, 0, 1) * .25
        a = np.clip(np.maximum(np.maximum(bare, lip * .9), halo), 0, 1) * fade
        col = mix(mix(np.ones((N, N, 3)) * (.30, .27, .22), np.ones((N, N, 3)) * (.52, .49, .43), unit(noise(seed + 6, 60))[..., None]),
                  np.ones((N, N, 3)) * (.86, .84, .78), lip[..., None])
        col = mix(np.ones((N, N, 3)) * (.20, .18, .14), col, np.clip(bare + lip, 0, 1)[..., None])
    elif kind == 'scuff':  # wall at hip/shoulder height beside doors and benches: rubber marks, hand smudges, a drag line
        hands = np.zeros((N, N))
        rng = np.random.default_rng(seed)
        for _ in range(6):
            cx, cy = rng.uniform(.2, .8), rng.uniform(.35, .75)
            hands += np.exp(-(((u - cx) / .05) ** 2 + ((v - cy) / .07) ** 2)) * rng.uniform(.3, .6)
        a = (np.clip(hands, 0, 1) * unit(fbm(seed + 1, 30)) * .55 + strokes(seed + 2, 50, (10, 60), 2, .02) * .55) * fade
        col = np.array((.12, .10, .08))
    elif kind == 'crack':  # hairline settlement crack with a little dirt in it, branching once or twice
        rng = np.random.default_rng(seed); m = np.zeros((N, N))
        for branch in range(3):
            x, y = (N * .5, N * .95) if branch == 0 else (rng.uniform(.3, .7) * N, rng.uniform(.3, .7) * N)
            ang = -np.pi / 2 + rng.uniform(-.5, .5)
            for _ in range(int(N * (.9 if branch == 0 else .35))):
                ang += rng.normal(0, .18); x += np.cos(ang); y += np.sin(ang)
                if not (2 <= x < N - 2 and 2 <= y < N - 2): break
                m[int(y) - 1:int(y) + 1, int(x) - 1:int(x) + 1] = 1
        k = np.exp(-((_fx ** 2 + _fy ** 2) / (N / 3.5) ** 2))
        soft = np.real(np.fft.ifft2(np.fft.fft2(m) * k))
        a = np.clip(m * .95 + unit(soft) * .4, 0, 1) * fade
        col = np.array((.09, .08, .07))
    else:  # 'leak': rust-brown run-off from a ceiling crack down a wall (top edge)
        n = unit(fbm(seed, 10, 3, (1, 10)))
        a = np.clip((n - .35) * 2, 0, 1) * np.exp(-((u - .5) / .2) ** 2) * v ** .7 * .75
        col = np.array((.30, .20, .10))
    rgb = col if np.ndim(col) == 3 else np.ones((N, N, 3)) * col
    return np.dstack([rgb, np.clip(a, 0, 1)])


def write_decal(bpy, folder, kind, rgba):
    img = bpy.data.images.new('Decal_' + kind, N, N, alpha=True)
    img.colorspace_settings.name = 'sRGB'
    img.pixels.foreach_set(np.ascontiguousarray(rgba, dtype=np.float32).ravel())
    img.filepath_raw = str(folder / f'Decal_{kind}.png'); img.file_format = 'PNG'; img.save()


def write(bpy, folder, name, maps):
    """Saves the three maps as PNG; returns (albedo, ms, normal) bpy images for the preview materials."""
    alb, met, rough, h, strength = maps
    images = []
    a = np.dstack([to_srgb(alb), np.ones((N, N))])
    ms = np.dstack([np.clip(met, 0, 1)] * 3 + [np.clip(1 - rough, 0, 1)])
    nm = np.dstack([normal_map(h, strength), np.ones((N, N))])
    for suffix, data, srgb in (('Albedo', a, True), ('MS', ms, False), ('Normal', nm, False)):
        path = folder / f'{name}_{suffix}.png'
        img = bpy.data.images.new(f'{name}_{suffix}', N, N, alpha=True)
        img.colorspace_settings.name = 'sRGB' if srgb else 'Non-Color'
        img.pixels.foreach_set(np.ascontiguousarray(data, dtype=np.float32).ravel())
        img.filepath_raw = str(path); img.file_format = 'PNG'; img.save()
        images.append(img)
    return images
