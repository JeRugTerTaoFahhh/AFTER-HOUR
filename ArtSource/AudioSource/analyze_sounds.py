import sys, pathlib
sys.path.insert(0, str(pathlib.Path(__file__).parent))
import audio_tools as at
root = pathlib.Path(__file__).parent / 'Downloads'
pats = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else ['*']
for pat in pats:
    for p in sorted(root.rglob(pat)):
        if p.suffix.lower() not in ('.wav', '.ogg', '.flac', '.mp3') or 'Preview' in p.name: continue
        try:
            d, r = at.load(p); s = at.stats(d, r)
            print(f"{p.relative_to(root)} | {s['dur']:.2f}s ch{s['ch']} {s['rate']} | peak {s['peak']:.1f} rms {s['rms']:.1f} | lead {s['lead']:.2f} tail {s['tail']:.2f} | centroid {s['centroid']:.0f}")
        except Exception as e:
            print('ERR', p, e)
