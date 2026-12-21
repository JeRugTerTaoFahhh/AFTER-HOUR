# Cuts the owner's title lettering (ArtSource/Papers/UI/UI_Logo.jpeg, white on black) out of its background:
# the picture's brightness becomes the opacity of plain white, trimmed to the letters.
# blender -b --factory-startup --python ArtSource/Blender/title_logo.py  -> Assets/_Game/Resources/Title/Logo.png
import os
import bpy
import numpy as np

ROOT = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", ".."))
OUT = os.path.join(ROOT, "Assets", "_Game", "Resources", "Title", "Logo.png")

src = bpy.data.images.load(os.path.join(ROOT, "ArtSource", "Papers", "UI", "UI_Logo.jpeg"))
src.colorspace_settings.name = "Non-Color"      # the numbers as they are in the file
w, h = src.size
a = np.array(src.pixels[:], np.float32).reshape(h, w, 4)[..., :3].mean(2)
a = np.clip((a - .08) / .84, 0, 1)              # JPEG noise in the black goes to nothing
rows, cols = np.where(a.max(1) > .5)[0], np.where(a.max(0) > .5)[0]
m = 4
a = a[max(0, rows[0] - m):rows[-1] + 1 + m, max(0, cols[0] - m):cols[-1] + 1 + m]
out = np.ones(a.shape + (4,), np.float32)
out[..., 3] = a
img = bpy.data.images.new("Logo", a.shape[1], a.shape[0], alpha=True)
img.colorspace_settings.name = "Non-Color"
img.alpha_mode = "STRAIGHT"
img.pixels = out.ravel()
img.filepath_raw = OUT
img.file_format = "PNG"
os.makedirs(os.path.dirname(OUT), exist_ok=True)
img.save()
print("LOGO", a.shape[1], a.shape[0])
