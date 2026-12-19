"""The sky of the ending: an overcast night over a Thai town, sodium glow along the horizon, a few stars in the gaps.
Run from the project root:  blender -b --factory-startup --python ArtSource/Blender/night_sky.py
Writes Assets/_Game/Art/Environment/NightSky.png (2048 x 1024, latitude / longitude; FullGameBuilder.Courtyard makes the skybox of it)."""
import bpy, numpy as np
from pathlib import Path
W, H = 2048, 1024; rng = np.random.default_rng(31)

def cloud(cycles, seed):
    out = np.zeros((H, W)); r = np.random.default_rng(seed); fx = np.fft.fftfreq(W, 1 / W); fy = np.fft.fftfreq(H, 1 / H)[:, None]
    for o in range(5):
        c = cycles * 2 ** o; n = np.real(np.fft.ifft2(np.fft.fft2(r.standard_normal((H, W))) * np.exp(-(fx / c) ** 2 - (fy / (c * 1.6)) ** 2))); out += n / n.std() * .55 ** o
    return out / out.std()

el = (np.arange(H) + .5)[:, None] / H * 180 - 90                       # rows bottom-up: -90 .. 90 degrees
az = (np.arange(W) + .5)[None] / W * 360 - 180
up = np.clip(el / 90, 0, 1)
town = .62 + .38 * np.cos(np.radians(az - 25)) * .6 + .25 * np.exp(-((az + 60) / 35) ** 2)
glow = np.exp(-np.clip(el, 0, None) / 11) * town + .35 * np.exp(-np.clip(el, 0, None) / 32)
c = np.clip(cloud(5, 7) * .5 + .55, 0, 1.4) * (1 - .4 * up)
base = np.array([.0030, .0042, .0078]); warm = np.array([.052, .034, .021])
sky = base * (1 + .7 * c[..., None]) + warm * (glow * (.55 + .55 * c))[..., None]
stars = (rng.random((H, W)) > .99986) * (el > 14) * np.clip(1 - c * 1.1, 0, 1) * rng.uniform(.05, .3, (H, W)); sky += stars[..., None]
sky = np.where(el[..., None] < 0, np.array([.006, .0055, .005]), sky)
srgb = np.where(sky <= .0031308, sky * 12.92, 1.055 * np.clip(sky, 1e-9, None) ** (1 / 2.4) - .055) + rng.uniform(-.5, .5, (H, W, 1)) / 255   # dithered: no bands
px = np.ones((H, W, 4), np.float32); px[..., :3] = np.clip(srgb, 0, 1)
im = bpy.data.images.new('NightSky', W, H); im.colorspace_settings.name = 'sRGB'; im.pixels.foreach_set(px.ravel()); im.file_format = 'PNG'
im.filepath_raw = str(Path.cwd() / 'Assets/_Game/Art/Environment/NightSky.png'); im.save(); print('SKY DONE')

# The glare round a lamp seen through damp night air (EndingScenery puts it in front of the lamps, added to what is behind).
S = 256; yy, xx = np.mgrid[0:S, 0:S]; r = np.clip(np.hypot(xx - 127.5, yy - 127.5) / 127.5, 0, 1)
g = np.clip((.16 * np.exp(-r / .34) + .9 * np.exp(-(r / .07) ** 2)) * (1 - r) ** 1.4, 0, 1); px = np.ones((S, S, 4), np.float32); px[..., :3] = (np.clip(g, 0, 1) ** (1 / 2.2))[..., None]
im = bpy.data.images.new('Glare', S, S); im.pixels.foreach_set(px.ravel()); im.file_format = 'PNG'; im.filepath_raw = str(Path.cwd() / 'Assets/_Game/Art/Environment/Glare.png'); im.save(); print('GLARE DONE')
