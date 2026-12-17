"""Prepare linear material data and sRGB colour from the licensed 2 m scan."""
from pathlib import Path
import numpy as np
from PIL import Image

source = Path(__file__).resolve().parent / "TerrazzoSource"
assets = source.parents[2] / "Assets/_Game/Art/Environment/Corridor"

def pixels(name):
    return np.asarray(Image.open(source / (name + ".jpg")).convert("RGB"), dtype=np.float32) / 255

def write(name, values):
    Image.fromarray((np.clip(values, 0, 1) * 255 + .5).astype(np.uint8)).save(assets / (name + ".png"))

colour = pixels("Diffuse")
luma = colour @ np.array([.2126, .7152, .0722], dtype=np.float32)
# Keep the fine stone and tile joints, shift the brown binder toward cool grey.
detail = (luma - np.median(luma)) * 1.10
for name, base in (("AH_Terrazzo", [.72,.715,.698]), ("AH_Basalt", [.385,.381,.371])):
    write(name + "_Chips", np.array(base) + detail[:,:,None] + .14 * (colour-luma[:,:,None]))

rough = .19 + .33 * pixels("Rough")[:,:,0]
packed = np.zeros((*rough.shape, 4),dtype=np.float32)
packed[:,:,3] = 1 - rough
write("AH_Terrazzo_MetalGloss", packed)
write("AH_Terrazzo_Roughness", rough)
write("AH_Terrazzo_NormalGL", pixels("nor_gl"))

# A periodic, shallow roller stipple. The normal map repeats every metre.
rng = np.random.default_rng(1297)
grain = rng.normal(0, 1, (512,512)).astype(np.float32)
height = (grain + np.roll(grain,1,0) + np.roll(grain,1,1)) / 3
normal = np.stack([.065*(height-np.roll(height,1,1)), .065*(height-np.roll(height,1,0)), np.ones_like(height)],axis=-1)
normal /= np.linalg.norm(normal,axis=-1,keepdims=True)
write("AH_Paint_NormalGL", .5*normal+.5)

# Modest repaint variation and cleaning marks around the skirting.
size = 1024
freq = np.fft.fftfreq(size)
fx, fy = np.meshgrid(freq,freq)
def mottling(radius):
    field = rng.normal(size=(size,size))
    smooth = np.fft.ifft2(np.fft.fft2(field)*np.exp(-(fx*fx+fy*fy)*radius**2)).real
    return smooth / smooth.std()

elevation = (1 - (np.arange(size)[:,None]+.5)/size) * 3.12
scuffs = np.maximum(mottling(26)-.65,0) * np.exp(-((elevation-.46)/.33)**2)
paint = .955 + .011*mottling(173) + .004*mottling(16) - .023*scuffs
write("AH_Chalk_Paint", np.repeat(paint[:,:,None],3,axis=2))
