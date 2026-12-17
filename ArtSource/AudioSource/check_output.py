"""Checks the processed WAVs: loop seams, noise floor between events, clipping and DC offset; draws a waveform sheet."""
import sys, pathlib, wave
HERE = pathlib.Path(__file__).parent
import numpy as np, bpy
OUT = HERE.parent.parent / 'Assets/_Game/Audio/Imported'
files = sorted(OUT.glob('*.wav'))
W, ROW = 1600, 60
img = np.ones((ROW * len(files), W, 4), np.float32) * .12; img[..., 3] = 1
for k, f in enumerate(files):
    with wave.open(str(f)) as w:
        ch, n = w.getnchannels(), w.getnframes()
        d = np.frombuffer(w.readframes(n), '<i2').reshape(-1, ch).astype(np.float32) / 32768
    m = d.mean(1); rms = np.sqrt((m ** 2).mean())
    env = np.sqrt(np.convolve(m ** 2, np.ones(441) / 441, 'valid'))
    floor = 20 * np.log10(np.percentile(env, 10) + 1e-9)
    seam = abs(m[-1] - m[0]) / (rms + 1e-9)
    clip = int((np.abs(d) > .999).sum()); dc = float(m.mean())
    flag = ' LOOP-SEAM?' if ('loop' in f.stem or 'bed_' in f.stem or 'tension' in f.stem or 'tone' in f.stem) and seam > 2 else ''
    print(f'{f.stem:26s} floor {floor:6.1f} dB  seam {seam:5.2f}  clip {clip}  dc {dc:+.4f}{flag}')
    cols = np.array_split(np.abs(m), W)
    for x, c in enumerate(cols):
        h = int(min(1, c.max() * 1.0) * (ROW / 2 - 2)); y0 = (len(files) - 1 - k) * ROW + ROW // 2
        img[y0 - h:y0 + h + 1, x, :3] = (.4, .8, .5)
im = bpy.data.images.new('wave', W, ROW * len(files)); im.pixels.foreach_set(img.ravel())
im.filepath_raw = str(HERE / 'waveforms.png'); im.file_format = 'PNG'; im.save()
print('CHECK DONE', len(files))
