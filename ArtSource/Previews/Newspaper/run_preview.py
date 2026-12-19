"""Print preview runner that never touches Assets/.

build_props.py's preview mode (AH_PRINTS_OUT) still rebuilds every prop texture and decal under Assets/ before it gets
to the prints. This runner executes only the print stage of build_props.py (the helper block between the
'printed graphics' banner and the prints.py exec), then prints.py (which, with AH_PRINTS_ONLY set, renders nothing of
its own and only defines its helpers), then the AH_PRINT_EXTRA script. Run from the project root:

  $env:AH_PRINTS_OUT="$PWD\\ArtSource\\Previews\\Newspaper"; $env:AH_PRINTS_ONLY="NewspaperBack,NewspaperFront_flat,NewspaperPen"
  $env:AH_PRINT_EXTRA="$PWD\\ArtSource\\Previews\\Newspaper\\newspaper_front.py"; $env:AH_PRINT_MAX="3200"
  blender -b --factory-startup --python ArtSource/Previews/Newspaper/run_preview.py
"""
import bpy, bmesh, math, json, random, sys, os
import numpy as np
from pathlib import Path
from mathutils import Vector, Matrix

ROOT = Path.cwd()
_PREVIEW_OUT = os.environ.get('AH_PRINTS_OUT', '')
if not _PREVIEW_OUT or 'Assets' in Path(_PREVIEW_OUT).parts:
    raise SystemExit('run_preview.py needs AH_PRINTS_OUT pointing outside Assets/')
_ONLY = {s.strip() for s in os.environ.get('AH_PRINTS_ONLY', '').split(',') if s.strip()} or {'-none-'}
_EXTRA = os.environ.get('AH_PRINT_EXTRA', ''); _PRINT_MAX = int(os.environ.get('AH_PRINT_MAX', '2048'))
OUT = ROOT / 'Assets/_Game/Art/Props'          # referenced by the print block only when AH_PRINTS_OUT is unset (never here)
for o in list(bpy.data.objects): bpy.data.objects.remove(o, do_unlink=True)
scene = bpy.context.scene; MATS = {}
FONT = bpy.data.fonts.load('C:/Windows/Fonts/tahomabd.ttf')   # defined above the print block in build_props.py

src = (ROOT / 'ArtSource/Blender/build_props.py').read_text(encoding='utf-8')
a = src.index('# ---------------------------------------------------------------- printed graphics')
b = src.index("exec(compile((ROOT / 'ArtSource/Blender/prints.py')")
exec(compile(src[a:b], 'build_props.py[print stage]', 'exec'))
assert str(PRINTS) == str(Path(_PREVIEW_OUT)), PRINTS
exec(compile((ROOT / 'ArtSource/Blender/prints.py').read_text(encoding='utf-8'), 'prints.py', 'exec'))
if _EXTRA: exec(compile(Path(_EXTRA).read_text(encoding='utf-8'), Path(_EXTRA).name, 'exec'))
print('PREVIEW PRINTS IN', PRINTS)
