"""Where every Thai mark goes on every letter, for the fonts in Assets/_Game/Resources/Fonts.
Unity's Text draws a mark at one default height and knows nothing of the font's own placement rules (GPOS mark and mkmk). This reads
those rules from each .ttf and writes the shifts, in em, to <font>_marks.txt beside it; ThaiText.cs applies them.
Run from the project root with any Python 3:  python ArtSource/Fonts/font_marks.py"""
import struct
from pathlib import Path

FOLDER = Path('Assets/_Game/Resources/Fonts')
VOWELS = 'ัิีึื็ํ'; TONES = '่้๊๋์'; LOWER = 'ฺุู'; MARKS = VOWELS + TONES + LOWER; LETTERS = [chr(c) for c in range(0xe01, 0xe2f)]


def read(path):
    b = path.read_bytes(); u = lambda o: struct.unpack('>H', b[o:o + 2])[0]; s = lambda o: struct.unpack('>h', b[o:o + 2])[0]; l = lambda o: struct.unpack('>I', b[o:o + 4])[0]
    T = {b[12 + i * 16:16 + i * 16].decode(): l(20 + i * 16) for i in range(u(4))}
    em, long_loca, metrics, glyph = u(T['head'] + 18), s(T['head'] + 50), u(T['hhea'] + 34), {}
    for i in range(u(T['cmap'] + 2)):
        o = T['cmap'] + l(T['cmap'] + 8 + i * 8)
        if u(o) != 4: continue
        n = u(o + 6) // 2
        for k in range(n):
            end, start, delta, away = u(o + 14 + k * 2), u(o + 16 + n * 2 + k * 2), u(o + 16 + n * 4 + k * 2), u(o + 16 + n * 6 + k * 2)
            for c in range(start, min(end, 0xfffe) + 1):
                g = (c + delta) & 0xffff if away == 0 else u(o + 16 + n * 6 + k * 2 + away + (c - start) * 2)
                if away and g: g = (g + delta) & 0xffff
                if g: glyph[c] = g
    advance = lambda g: u(T['hmtx'] + min(g, metrics - 1) * 4)
    def box(g):
        at = [l(T['loca'] + k * 4) if long_loca else u(T['loca'] + k * 2) * 2 for k in (g, g + 1)]
        return struct.unpack('>4h', b[T['glyf'] + at[0] + 2:T['glyf'] + at[0] + 10]) if at[0] != at[1] else (0, 0, 0, 0)
    def coverage(o):
        if u(o) == 1: return [u(o + 4 + 2 * i) for i in range(u(o + 2))]
        return [g for i in range(u(o + 2)) for g in range(u(o + 4 + 6 * i), u(o + 6 + 6 * i) + 1)]
    G = T['GPOS']; features, lookups = G + u(G + 6), G + u(G + 8); wanted = {'mark': set(), 'mkmk': set()}
    for i in range(u(features)):
        tag = b[features + 2 + 6 * i:features + 6 + 6 * i].decode(); f = features + u(features + 6 + 6 * i)
        if tag in wanted: wanted[tag] |= {u(f + 4 + 2 * k) for k in range(u(f + 2))}
    # (base glyph, mark glyph) -> shift of the mark's origin against the base's origin; a later lookup overrides an earlier one, the
    # first subtable that fits wins inside a lookup.
    out = {}
    for tag, kind in (('mark', 4), ('mkmk', 6)):
        put = out[tag] = {}
        for i in sorted(wanted[tag]):
            L = lookups + u(lookups + 2 + 2 * i); here = {}
            for k in range(u(L + 4)):
                S, t = L + u(L + 6 + 2 * k), u(L)
                if t == 9: t, S = u(S + 2), S + l(S + 4)
                if t != kind: continue
                marks, bases, classes, MA, BA = coverage(S + u(S + 2)), coverage(S + u(S + 4)), u(S + 6), S + u(S + 8), S + u(S + 10)
                for m, g in enumerate(marks):
                    c, a = u(MA + 2 + 4 * m), MA + u(MA + 4 + 4 * m)
                    for n, h in enumerate(bases):
                        w = u(BA + 2 + 2 * (n * classes + c))
                        if w: here.setdefault((h, g), (s(BA + w + 2) - s(a + 2), s(BA + w + 4) - s(a + 4)))
            put.update(here)
    return em, glyph, advance, box, out


for path in sorted(FOLDER.glob('*.ttf')):
    em, glyph, advance, box, out = read(path); lines = []; g = lambda c: glyph.get(ord(c))
    def row(base, pairs): lines.append('%04X' % ord(base) + ''.join(' %04X,%.4f,%.4f' % (ord(m), x / em, y / em) for m, (x, y) in pairs if round(x / em, 3) or round(y / em, 3)))
    for c in LETTERS:  # Unity puts the mark's origin where the letter ends
        row(c, [(m, (out['mark'][g(c), g(m)][0] - advance(g(c)), out['mark'][g(c), g(m)][1])) for m in MARKS if (g(c), g(m)) in out['mark']])
    for v in VOWELS: row(v, [(t, out['mkmk'][g(v), g(t)]) for t in TONES if (g(v), g(t)) in out['mkmk']])  # on top of the vowel's own shift
    am, ring = box(g('ำ')), box(g('ํ'))  # the ring drawn inside Sara Am, against the ring on its own
    row('ำ', [(t, (am[0] - ring[0] + out['mkmk'][g('ํ'), g(t)][0], am[3] - ring[3] + out['mkmk'][g('ํ'), g(t)][1])) for t in TONES if (g('ํ'), g(t)) in out['mkmk']])
    lines = [r for r in lines if ' ' in r]; (FOLDER / (path.stem + '_marks.txt')).write_text('\n'.join(lines) + '\n', encoding='ascii')
    show = {r[:4]: r for r in lines}; print(path.stem, len(lines), 'letters |', '|'.join(show.get(k, k + ' -')[:120] for k in ('0E01', '0E1B', '0E0D', '0E35', '0E33')), '| mark advances', [advance(g(m)) for m in MARKS])
