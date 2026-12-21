"""AFTER HOURS - Thai university furniture and fixtures.
Run headless from the project root:
  blender -b --factory-startup --python ArtSource/Blender/build_props.py
Conventions: metres, Z up, origin on the floor (or on the wall plane for wall items).
The user / viewer side faces +Y (Blender). The FBX export maps Blender (x,y,z) to Unity (-x,z,-y),
so +Y here becomes local -Z in Unity, matching the game's prefabs (seated person faces -Z, chair back at +Z).
Writes Assets/_Game/Art/Props/<Prop>.fbx, PropMaterials.json and review renders in ArtSource/Blender/Props.
"""
import bpy, bmesh, math, json, random, shutil
from pathlib import Path
from mathutils import Vector, Matrix

ROOT = Path.cwd()
OUT = ROOT / 'Assets/_Game/Art/Props'
REVIEW = ROOT / 'ArtSource/Blender/Props'
OUT.mkdir(parents=True, exist_ok=True); REVIEW.mkdir(parents=True, exist_ok=True)

for o in list(bpy.data.objects): bpy.data.objects.remove(o, do_unlink=True)
for m in list(bpy.data.meshes): bpy.data.meshes.remove(m)
scene = bpy.context.scene

# ---------------------------------------------------------------- materials
import sys
sys.path.insert(0, str(ROOT / 'ArtSource/Blender'))
import prop_textures as ptex
import numpy as np, os
# AH_PRINTS_ONLY="Merit,Records": re-render just those pictures and stop after the prints (for reviewing a print change).
_ONLY = {s.strip() for s in os.environ.get('AH_PRINTS_ONLY', '').split(',') if s.strip()}
# Design previews that must not touch the game: AH_PRINTS_OUT=<folder> writes the pictures there and leaves
# PropMaterials.json alone, AH_PRINT_EXTRA=<script> runs one more print script after prints.py, AH_PRINT_MAX=<px>
# raises the 2048 px cap on the longest side.
_PREVIEW_OUT = os.environ.get('AH_PRINTS_OUT', ''); _EXTRA = os.environ.get('AH_PRINT_EXTRA', '')
_PRINT_MAX = int(os.environ.get('AH_PRINT_MAX', '2048'))
TEX = OUT / 'Textures'; TEX.mkdir(exist_ok=True)
FONT = bpy.data.fonts.load('C:/Windows/Fonts/tahomabd.ttf')  # Thai-capable; glyphs are converted to mesh, no font file ships
PALETTE = {
    # name: (rgb, metallic, roughness, emission, alpha, texture kind, metres per texture tile, wear)
    'SteelBlack':   ((.035, .036, .04), .55, .42, 0, 1, 'paint', 1.0, 1),
    'SteelGrey':    ((.50, .52, .50), .35, .48, 0, 1, 'paint', 1.0, 1),
    'SteelCream':   ((.74, .72, .64), .25, .5, 0, 1, 'paint', 1.0, 1),
    'Chrome':       ((.80, .80, .82), 1, .14, 0, 1, 'brushed', .5, 1),
    'Aluminium':    ((.72, .73, .74), .9, .34, 0, 1, 'brushed', .5, 1),
    'PlasticBlue':  ((.09, .29, .52), 0, .42, 0, 1, 'plastic', .5, 1),
    'PlasticBlueB': ((.13, .35, .56), 0, .5, 0, 1, 'plastic', .5, 2.2),
    'PlasticBlack': ((.018, .018, .02), 0, .5, 0, 1, 'plastic', .5, 1),
    'PlasticWhite': ((.86, .86, .84), 0, .38, 0, 1, 'plastic', .5, 1),
    'PlasticGrey':  ((.32, .33, .34), 0, .5, 0, 1, 'plastic', .5, 1),
    'Laminate':     ((.78, .72, .58), 0, .38, 0, 1, 'laminate', .8, 1),
    'LaminateB':    ((.74, .68, .55), 0, .42, 0, 1, 'laminate', .8, 2.4),
    'LaminateWhite':((.88, .88, .86), 0, .34, 0, 1, 'laminate', .8, .8),
    'WoodLight':    ((.60, .42, .25), 0, .42, 0, 1, 'wood', 1.2, 1),
    'WoodVeneer':   ((.27, .14, .07), 0, .44, 0, 1, 'wood', 1.2, 1),
    'EdgeBand':     ((.07, .055, .045), 0, .5, 0, 1, 'plastic', .5, 1),
    'FabricCharcoal':((.07, .075, .085), 0, .92, 0, 1, 'fabric', .15, 1),
    'FabricMaroon': ((.30, .045, .07), 0, .9, 0, 1, 'fabric', .15, 1),
    'FabricPanel':  ((.20, .25, .30), 0, .95, 0, 1, 'fabric', .15, 1),
    'BagNavy':      ((.03, .05, .12), 0, .8, 0, 1, 'fabric', .12, 1),
    'BagGrey':      ((.16, .17, .18), 0, .8, 0, 1, 'fabric', .12, 1),
    'Rubber':       ((.012, .012, .012), 0, .85, 0, 1, 'rubber', .5, 1),
    'Soil':         ((.06, .04, .025), 0, .95, 0, 1, 'rubber', .3, 1),
    'LeafGreen':    ((.05, .16, .05), 0, .55, 0, 1, 'rubber', .3, 0),
    'Ceramic':      ((.85, .84, .8), 0, .2, 0, 1, 'plastic', .3, .6),
    'Screen':       ((.008, .01, .012), 0, .1, 0, 1, 'screen', .6, 1),
    'Glass':        ((.62, .72, .74), 0, .04, 0, .22, 'glass', 1.0, 1),
    'GlassDark':    ((.06, .08, .09), 0, .05, 0, .32, 'glass', 1.0, 1),
    'BottleBlue':   ((.45, .65, .85), 0, .1, 0, .45, 'glass', .3, 1),
    'Whiteboard':   ((.93, .94, .93), 0, .12, 0, 1, 'whiteboard', 2.0, 1),
    'Paper':        ((.92, .90, .84), 0, .8, 0, 1, 'paper', .3, 1),
    'Manila':       ((.80, .66, .42), 0, .85, 0, 1, 'paper', .4, 1),
    'FeltGreen':    ((.06, .22, .16), 0, .95, 0, 1, 'felt', .8, 1),
    'BinderBlue':   ((.08, .22, .55), 0, .5, 0, 1, 'plastic', .5, 1),
    'BinderRed':    ((.55, .07, .07), 0, .5, 0, 1, 'plastic', .5, 1),
    'BinderGreen':  ((.08, .36, .18), 0, .5, 0, 1, 'plastic', .5, 1),
    'BinderYellow': ((.85, .62, .08), 0, .5, 0, 1, 'plastic', .5, 1),
    'StoolPink':    ((.80, .45, .55), 0, .4, 0, 1, 'plastic', .5, 1),
    'StoolTeal':    ((.15, .48, .45), 0, .4, 0, 1, 'plastic', .5, 1),
    'StoolYellow':  ((.85, .72, .35), 0, .4, 0, 1, 'plastic', .5, 1),
    'SignNavy':     ((.02, .05, .16), 0, .35, 0, 1, 'plastic', .5, .5),
    'SignYellow':   ((.85, .6, .02), 0, .4, 0, 1, 'plastic', .5, 1),
    'Ink':          ((.02, .02, .025), 0, .5, 0, 1, None, 1, 0),
    'InkWhite':     ((.9, .9, .88), 0, .4, 0, 1, None, 1, 0),
    'InkRed':       ((.5, .03, .03), 0, .5, 0, 1, None, 1, 0),
    'LedGreen':     ((.1, 1, .25), 0, .3, 6, 1, None, 1, 0),
    'LedAmber':     ((1, .55, .05), 0, .3, 6, 1, None, 1, 0),
    'LedRed':       ((1, .09, .05), 0, .3, 4, 1, None, 1, 0),
    'BrassKey':     ((.72, .58, .30), .9, .38, 0, 1, None, 1, 0),
    'CableBlue':    ((.1, .3, .75), 0, .55, 0, 1, None, 1, 0),
    'CableYellow':  ((.85, .7, .1), 0, .55, 0, 1, None, 1, 0),
    'CableBlack':   ((.02, .02, .02), 0, .55, 0, 1, None, 1, 0),
    'PlasticOrange':((.78, .30, .05), 0, .42, 0, 1, 'plastic', .5, 1.4),
    'PlasticRed':   ((.55, .05, .05), 0, .42, 0, 1, 'plastic', .5, 1.4),
    'PlasticGreen': ((.10, .40, .20), 0, .42, 0, 1, 'plastic', .5, 1.4),
    'MopYellow':    ((.85, .62, .05), 0, .45, 0, 1, 'plastic', .5, 1.8),
    'Stainless':    ((.62, .63, .64), .95, .3, 0, 1, 'brushed', .5, 1.6),
    'ExtinguisherRed': ((.55, .02, .02), .2, .35, 0, 1, 'paint', 1.0, .8),
    'DoorGreen':    ((.18, .26, .22), .3, .45, 0, 1, 'paint', 1.0, 1.6),
    'CurtainBlue':  ((.10, .20, .38), 0, .9, 0, 1, 'fabric', .2, 1.4),
    'CurtainCream': ((.62, .55, .40), 0, .9, 0, 1, 'fabric', .2, 1.8),
    'CurtainMaroon':((.30, .05, .06), 0, .9, 0, 1, 'fabric', .2, 1.4),
    'ScreenWhite':  ((.80, .80, .78), 0, .85, 0, 1, 'rubber', .5, .3),
    'Cardboard':    ((.42, .27, .13), 0, .9, 0, 1, 'rubber', .4, 1),
    'PackingTape':  ((.50, .38, .20), 0, .3, 0, 1, None, 1, 0),
    'ChalkWhite':   ((.85, .85, .80), 0, .9, 0, 1, None, 1, 0),
    'GlassFrosted': ((.70, .74, .74), 0, .55, 0, 1, None, 1, 0),
    'Straw':        ((.55, .44, .24), 0, .85, 0, 1, 'fabric', .1, 1.2),
    'Bamboo':       ((.62, .52, .30), 0, .6, 0, 1, 'wood', .6, 1.4),
    'PhoneNavy':    ((.035, .045, .07), .6, .3, 0, 1, 'brushed', .2, .6),
    'CaseClear':    ((.80, .74, .52), 0, .25, 0, .55, None, 1, 0),
    'Marigold':     ((.95, .45, .03), 0, .7, 0, 1, None, 1, 0),
    'Jasmine':      ((.93, .92, .86), 0, .6, 0, 1, None, 1, 0),
    'Gilt':         ((.78, .58, .18), .9, .35, 0, 1, 'gilt', .3, 1.2),
    'ClothYellow':  ((.85, .62, .10), 0, .9, 0, 1, 'fabric', .15, 1.6),
    'WoodRed':      ((.32, .08, .05), 0, .4, 0, 1, 'wood', 1.0, 1.4),
    'IncenseRed':   ((.55, .10, .06), 0, .8, 0, 1, None, 1, 0),
    'SandalBlue':   ((.10, .20, .45), 0, .75, 0, 1, 'rubber', .3, 1.6),
    'SandalWhite':  ((.80, .80, .76), 0, .75, 0, 1, 'rubber', .3, 2.0),
    # outdoors, seen only in the ending
    'Asphalt':      ((.085, .086, .090), 0, .85, 0, 1, 'asphalt', 5.0, 1),
    'Paving':       ((.24, .235, .215), 0, .9, 0, 1, 'ground', 2.0, 1),
    'Grass':        ((.030, .052, .016), 0, .95, 0, 1, 'ground', 1.2, 1),
    'KerbRed':      ((.36, .045, .035), 0, .8, 0, 1, 'ground', 1.0, 1),
    'KerbWhite':    ((.55, .54, .49), 0, .8, 0, 1, 'ground', 1.0, 1),
    'Render':       ((.42, .41, .37), 0, .9, 0, 1, 'ground', 6.0, 1),
    'Bark':         ((.085, .062, .042), 0, .95, 0, 1, 'ground', .5, 1),
    'LeafNight':    ((.035, .070, .018), 0, 1, 0, 1, None, 1, 0),
    'Puddle':       ((.010, .011, .013), 0, .04, 0, 1, None, 1, 0),
    'LampSodium':   ((1, .60, .26), 0, .4, 6, 1, None, 1, 0),
    'LampTube':     ((.80, .95, .92), 0, .4, 4, 1, None, 1, 0),
    'WindowLit':    ((.85, .62, .32), 0, .5, .55, 1, None, 1, 0),
    # the burnt demonstration resistors; the game paints the surviving band (HiddenCodes)
    'Char':         ((.016, .014, .013), 0, .96, 0, 1, 'rubber', .25, 2.0),
    'ResistorBody': ((.62, .50, .32), 0, .55, 0, 1, 'plastic', .4, 2.4),
    'ResistorBand1': ((.9, .9, .88), 0, .5, 0, 1, None, 1, 0),
    'ResistorBand2': ((.9, .9, .88), 0, .5, 0, 1, None, 1, 0),
    'ResistorBand3': ((.9, .9, .88), 0, .5, 0, 1, None, 1, 0),
    'LampRed':      ((1, .05, .02), 0, .25, 5, 1, None, 1, 0),
    'HeadLamp':     ((.95, .97, 1), 0, .3, 8, 1, None, 1, 0),
}
ptex.load_real(bpy, ROOT / 'ArtSource/Downloads/ambientCG')
TILE = {k: v[6] for k, v in PALETTE.items()}
VERTICAL_GRAIN = {'WoodVeneer'}
MATS = {}
for name, (rgb, metal, rough, emit, alpha, kind, tile, wear) in PALETTE.items():
    m = bpy.data.materials.new('AHP_' + name); m.use_nodes = True
    nt = m.node_tree
    bsdf = next(n for n in nt.nodes if n.type == 'BSDF_PRINCIPLED')
    bsdf.inputs['Base Color'].default_value = (*rgb, 1)
    bsdf.inputs['Metallic'].default_value = metal
    bsdf.inputs['Roughness'].default_value = rough
    if kind:
        seed = sum(ord(c) * (i + 1) for i, c in enumerate(name)) % 9973
        alb, ms, nrm = ptex.write(bpy, TEX, 'AHP_' + name, ptex.finish(kind, rgb, metal, rough, seed, wear))
        ta = nt.nodes.new('ShaderNodeTexImage'); ta.image = alb
        tm = nt.nodes.new('ShaderNodeTexImage'); tm.image = ms
        tn = nt.nodes.new('ShaderNodeTexImage'); tn.image = nrm
        nt.links.new(ta.outputs['Color'], bsdf.inputs['Base Color'])
        sep = nt.nodes.new('ShaderNodeSeparateColor'); nt.links.new(tm.outputs['Color'], sep.inputs['Color'])
        nt.links.new(sep.outputs[0], bsdf.inputs['Metallic'])
        inv = nt.nodes.new('ShaderNodeMath'); inv.operation = 'SUBTRACT'; inv.inputs[0].default_value = 1
        nt.links.new(tm.outputs['Alpha'], inv.inputs[1]); nt.links.new(inv.outputs[0], bsdf.inputs['Roughness'])
        nm = nt.nodes.new('ShaderNodeNormalMap'); nt.links.new(tn.outputs['Color'], nm.inputs['Color'])
        nt.links.new(nm.outputs['Normal'], bsdf.inputs['Normal'])
    if emit:
        bsdf.inputs['Emission Color'].default_value = (*rgb, 1); bsdf.inputs['Emission Strength'].default_value = emit
    if alpha < 1:
        bsdf.inputs['Alpha'].default_value = alpha
        try: m.surface_render_method = 'BLENDED'
        except Exception: pass
    m.diffuse_color = (*rgb, alpha)
    MATS[name] = m
print('TEXTURES DONE')

# Alpha grime decals (wall bases, water streaks, ceiling stains, mould, tracked-in dirt): Unity lays them on quads.
DECALS = OUT / 'Decals'; DECALS.mkdir(exist_ok=True)
for i, kind in enumerate(ptex.DECALS):
    ptex.write_decal(bpy, DECALS, kind, ptex.decal(kind, 900 + i * 17))
print('DECALS DONE')

# ---------------------------------------------------------------- printed graphics
# Every sign, notice, poster and board drawing is a flat picture rendered here (Workbench, orthographic camera)
# and mapped onto a quad, so nothing in the game is typed text: lettering only exists inside images.
PRINTS = Path(_PREVIEW_OUT) if _PREVIEW_OUT else OUT / 'Prints'; PRINTS.mkdir(parents=True, exist_ok=True)
FONT_R = bpy.data.fonts.load('C:/Windows/Fonts/tahoma.ttf')
# Thai typefaces (SIL Open Font License, ArtSource/Fonts): Sarabun is the standard face of Thai official documents,
# Kanit the usual headline face of campus posters, Sriracha and Mali are handwriting (boards, pens, signatures).
_FD = ROOT / 'ArtSource/Fonts'
FONT_SR = bpy.data.fonts.load(str(_FD / 'Sarabun-Regular.ttf')); FONT_SB = bpy.data.fonts.load(str(_FD / 'Sarabun-Bold.ttf'))
FONT_K = bpy.data.fonts.load(str(_FD / 'Kanit-Bold.ttf')); FONT_H = bpy.data.fonts.load(str(_FD / 'Sriracha-Regular.ttf'))
FONT_M = bpy.data.fonts.load(str(_FD / 'Mali-Regular.ttf'))
PRINT_SPECS = {}
PCOL = bpy.data.collections.new('PrintStage'); scene.collection.children.link(PCOL)
pcam = bpy.data.objects.new('PrintCamera', bpy.data.cameras.new('PrintCamera')); PCOL.objects.link(pcam)
pcam.data.type = 'ORTHO'; pcam.location = (0, 0, 5); pcam.data.clip_start = .1; pcam.data.clip_end = 20
scene.render.engine = 'BLENDER_WORKBENCH'; scene.render.resolution_percentage = 100
_sh = scene.display.shading; _sh.light = 'FLAT'; _sh.color_type = 'TEXTURE'  # flat inks fall back to their colour; picture layers show their image
for _a in ('show_cavity', 'show_shadows', 'show_object_outline', 'show_specular_highlight', 'show_xray'):
    try: setattr(_sh, _a, False)
    except Exception: pass
for _aa in ('16', '11', '8'):
    try: scene.display.render_aa = _aa; break
    except TypeError: pass
scene.view_settings.view_transform = 'Standard'
try: scene.view_settings.look = 'None'
except TypeError: pass
scene.render.image_settings.file_format = 'PNG'; scene.render.image_settings.color_depth = '8'
_inks = {}; _layer = [0.0]


def _ink(rgb):
    lin = tuple(c / 12.92 if c <= .04045 else ((c + .055) / 1.055) ** 2.4 for c in rgb)
    key = tuple(round(c, 4) for c in lin)
    if key not in _inks:
        m = bpy.data.materials.new('Ink'); m.diffuse_color = (*lin, 1); _inks[key] = m
    return _inks[key]


def _put(data, rgb):
    o = bpy.data.objects.new('print', data); PCOL.objects.link(o)
    data.materials.append(_ink(rgb)); _layer[0] += .0005; o.location.z = _layer[0]
    return o


def p_poly(pts, rgb):
    me = bpy.data.meshes.new('poly'); me.from_pydata([(x, y, 0) for x, y in pts], [], [list(range(len(pts)))])
    return _put(me, rgb)


def p_rect(x, y, w, h, rgb):
    return p_poly([(x - w / 2, y - h / 2), (x + w / 2, y - h / 2), (x + w / 2, y + h / 2), (x - w / 2, y + h / 2)], rgb)


def p_circle(x, y, r, rgb, seg=48, r0=0):
    ring = [(math.cos(2 * math.pi * i / seg), math.sin(2 * math.pi * i / seg)) for i in range(seg)]
    if not r0: return p_poly([(x + r * c, y + r * s) for c, s in ring], rgb)
    vs = [(x + rr * c, y + rr * s, 0) for rr in (r, r0) for c, s in ring]
    me = bpy.data.meshes.new('ring'); me.from_pydata(vs, [], [(i, (i + 1) % seg, seg + (i + 1) % seg, seg + i) for i in range(seg)])
    return _put(me, rgb)


def p_line(pts, w, rgb):
    for (x0, y0), (x1, y1) in zip(pts, pts[1:]):
        dx, dy = x1 - x0, y1 - y0; L = math.hypot(dx, dy) or 1
        nx, ny, ex, ey = -dy / L * w / 2, dx / L * w / 2, dx / L * w / 2, dy / L * w / 2
        p_poly([(x0 - nx - ex, y0 - ny - ey), (x1 - nx + ex, y1 - ny + ey), (x1 + nx + ex, y1 + ny + ey), (x0 + nx - ex, y0 + ny - ey)], rgb)


def p_box(x, y, w, h, t, rgb):
    p_line([(x - w / 2, y - h / 2), (x + w / 2, y - h / 2), (x + w / 2, y + h / 2), (x - w / 2, y + h / 2), (x - w / 2, y - h / 2)], t, rgb)


def p_text(body, size, rgb, x=0, y=0, width=None, align='CENTER', bold=True, font=None):
    cu = bpy.data.curves.new('text', 'FONT'); cu.body = body; cu.font = font or (FONT if bold else FONT_R)
    cu.size = size; cu.align_x = align; cu.align_y = 'CENTER'
    o = _put(cu, rgb); o.location.x, o.location.y = x, y
    if width:
        ev = o.evaluated_get(bpy.context.evaluated_depsgraph_get()); me = ev.to_mesh()
        xs = [v.co.x for v in me.vertices]; ev.to_mesh_clear()
        span = (max(xs) - min(xs)) if xs else 0
        if span > width: o.scale = (width / span, width / span, 1)
    return o


def p_para(lines, size, rgb, x, y, width, pitch=None, align='LEFT', bold=False, font=None):
    pitch = pitch or size * 1.6
    for i, line in enumerate(lines): p_text(line, size, rgb, x, y - i * pitch, width, align, bold, font)


def p_round(x, y, w, h, r, rgb, seg=8):
    r = min(r, w / 2, h / 2); pts = []
    for cx, cy, a0 in ((x + w / 2 - r, y + h / 2 - r, 0), (x - w / 2 + r, y + h / 2 - r, 90), (x - w / 2 + r, y - h / 2 + r, 180), (x + w / 2 - r, y - h / 2 + r, 270)):
        pts += [(cx + r * math.cos(math.radians(a0 + 90 * i / seg)), cy + r * math.sin(math.radians(a0 + 90 * i / seg))) for i in range(seg + 1)]
    return p_poly(pts, rgb)


def p_image(x, y, w, h, rgba):
    '''Picture layer from an sRGB float array (rows bottom-up), e.g. gradients and textures.'''
    hh, ww = rgba.shape[:2]
    img = bpy.data.images.new('layer', ww, hh, alpha=True); img.pixels.foreach_set(np.ascontiguousarray(rgba, np.float32).ravel())
    me = bpy.data.meshes.new('layer'); me.from_pydata([(x - w / 2, y - h / 2, 0), (x + w / 2, y - h / 2, 0), (x + w / 2, y + h / 2, 0), (x - w / 2, y + h / 2, 0)], [], [(0, 1, 2, 3)])
    uv = me.uv_layers.new()
    for i, c in enumerate(((0, 0), (1, 0), (1, 1), (0, 1))): uv.data[i].uv = c
    m = bpy.data.materials.new('layer'); m.use_nodes = True; tn = m.node_tree.nodes.new('ShaderNodeTexImage'); tn.image = img; m.node_tree.nodes.active = tn
    o = bpy.data.objects.new('print', me); PCOL.objects.link(o); me.materials.append(m); _layer[0] += .0005; o.location.z = _layer[0]
    return o


def p_grad(x, y, w, h, c0, c1, vertical=True):
    '''Linear gradient from c0 (bottom/left) to c1 (top/right).'''
    t = np.linspace(0, 1, 128)[:, None] if vertical else np.linspace(0, 1, 128)[None, :]
    a = np.ones((128, 128, 4), np.float32)
    for k in range(3): a[..., k] = c0[k] + (c1[k] - c0[k]) * t
    return p_image(x, y, w, h, a)


def p_hand(body, size, rgb, x=0, y=0, width=None, align='LEFT', font=None, seed=0, slant=.12, wobble=1.0):
    '''Handwriting: a handwriting font whose letters drift, tilt and wander off the line like a real hand.'''
    cu = bpy.data.curves.new('hand', 'FONT'); cu.body = body; cu.font = font or FONT_H; cu.size = size
    tmp = bpy.data.objects.new('hand', cu); PCOL.objects.link(tmp)
    me = bpy.data.meshes.new_from_object(tmp.evaluated_get(bpy.context.evaluated_depsgraph_get()))
    bpy.data.objects.remove(tmp); bpy.data.curves.remove(cu)
    bm = bmesh.new(); bm.from_mesh(me); rng = random.Random(seed); ph = rng.random() * 6; seen = set()
    for f in bm.faces:
        if f in seen: continue
        isl, stack = set(), [f]
        while stack:
            g = stack.pop()
            if g in isl: continue
            isl.add(g); stack.extend(n for e in g.edges for n in e.link_faces if n not in isl)
        seen |= isl
        vs = {v for g in isl for v in g.verts}; c = sum((v.co for v in vs), Vector()) / len(vs)
        ang = math.radians(wobble * (3.5 * math.sin(c.x / size * 1.7 + ph) + rng.uniform(-2, 2)))
        dy = size * wobble * (.045 * math.sin(c.x / size * .9 + ph * 2) + rng.uniform(-.015, .015))
        k = 1 + wobble * .04 * math.sin(c.x / size * 1.3 + ph * 3)
        for v in vs:
            px, py = (v.co.x - c.x) * k, (v.co.y - c.y) * k
            v.co.x = c.x + px * math.cos(ang) - py * math.sin(ang); v.co.y = c.y + px * math.sin(ang) + py * math.cos(ang) + dy
    for v in bm.verts: v.co.x += v.co.y * slant; v.co.y += wobble * .03 * size * math.sin(v.co.x / size * .45 + ph)
    xs = [v.co.x for v in bm.verts] or [0]; lo, hi = min(xs), max(xs); s = 1
    if width and hi - lo > width: s = width / (hi - lo)
    shift = -lo if align == 'LEFT' else -(lo + hi) / 2 if align == 'CENTER' else -hi
    for v in bm.verts: v.co.x = (v.co.x + shift) * s; v.co.y *= s
    bm.to_mesh(me); bm.free(); o = _put(me, rgb); o.location.x, o.location.y = x, y
    return o


def p_hline(pts, w, rgb, seed=0, jitter=.004):
    '''Hand-drawn line: wobbly, slightly uneven width.'''
    rng = random.Random(seed); out = []
    for (x0, y0), (x1, y1) in zip(pts, pts[1:]):
        n = max(2, int(math.hypot(x1 - x0, y1 - y0) / .02))
        out += [(x0 + (x1 - x0) * i / n + rng.uniform(-jitter, jitter), y0 + (y1 - y0) * i / n + rng.uniform(-jitter, jitter)) for i in range(n)]
    out.append(pts[-1])
    for a, b in zip(out, out[1:]): p_line([a, b], w * rng.uniform(.8, 1.15), rgb)


def p_qr(x, y, s, seed=0, rgb=(0, 0, 0)):
    '''QR-style code (random modules with the three finder squares), one mesh.'''
    n = 25; m = s / n; rng = random.Random(seed); cells = set()
    for i in range(n):
        for j in range(n):
            box = next(((i - a, j - b) for a, b in ((0, 0), (0, n - 7), (n - 7, 0)) if 0 <= i - a < 7 and 0 <= j - b < 7), None)
            near = any(-1 <= i - a <= 7 and -1 <= j - b <= 7 for a, b in ((0, 0), (0, n - 7), (n - 7, 0)))
            if box: li, lj = box; on = li in (0, 6) or lj in (0, 6) or (2 <= li <= 4 and 2 <= lj <= 4)
            else: on = not near and rng.random() < .5
            if on: cells.add((i, j))
    vs, fs = [], []
    for i, j in cells:
        x0, y0 = x - s / 2 + j * m, y + s / 2 - (i + 1) * m; k = len(vs)
        vs += [(x0, y0, 0), (x0 + m, y0, 0), (x0 + m, y0 + m, 0), (x0, y0 + m, 0)]; fs.append((k, k + 1, k + 2, k + 3))
    me = bpy.data.meshes.new('qr'); me.from_pydata(vs, [], fs); return _put(me, rgb)


def make_print(name, w, h, bg, draw, ppm=1400, rough=.55, emission=0, transparent=False, post=None):
    """Render draw(w, h) (metres, origin at the centre, +y up) to Prints/<name>.png and register AHP_Print_<name>."""
    if _ONLY and name not in _ONLY:  # quick print review: keep the existing picture, register the material only
        PRINT_SPECS[name] = (rough, emission, transparent); return
    if name.startswith(('Poster_', 'Notice_', 'Taped_')) or name in ('Timetable', 'PatchChart', 'ResistorChart', 'MorseChart'): ppm = 1180 / max(w, h)  # held up and read close
    s = min(ppm, _PRINT_MAX / max(w, h))
    scene.render.resolution_x = max(16, round(w * s)); scene.render.resolution_y = max(16, round(h * s))
    pcam.data.ortho_scale = max(w, h); scene.camera = pcam
    scene.render.film_transparent = transparent
    scene.render.image_settings.color_mode = 'RGBA' if transparent else 'RGB'
    _layer[0] = 0
    if bg: p_rect(0, 0, w * 1.02, h * 1.02, bg)
    draw(w, h)
    path = PRINTS / (name + '.png'); scene.render.filepath = str(path)
    bpy.ops.render.render(write_still=True)
    for o in [o for o in PCOL.objects if o is not pcam]:
        data = o.data; bpy.data.objects.remove(o, do_unlink=True)
        (bpy.data.meshes if isinstance(data, bpy.types.Mesh) else bpy.data.curves).remove(data)
    img = bpy.data.images.load(str(path), check_existing=False)
    if post:  # paper grain, ageing, chalk dust etc. applied to the finished picture
        W, H = img.size; a = np.empty(W * H * 4, np.float32); img.pixels.foreach_get(a)
        a = np.clip(post(a.reshape(H, W, 4)), 0, 1).astype(np.float32)
        img.pixels.foreach_set(a.ravel()); img.filepath_raw = str(path); img.file_format = 'PNG'; img.save()
    register_print(name, img, rough, emission, transparent)


def picture_print(name, path, rough=.85):
    """A finished picture (ready-made page texture) used as a print exactly as it is."""
    shutil.copyfile(path, PRINTS / (name + '.png'))
    register_print(name, bpy.data.images.load(str(PRINTS / (name + '.png')), check_existing=False), rough, 0, False)


def register_print(name, img, rough, emission, transparent):
    PRINT_SPECS[name] = (rough, emission, transparent)
    m = bpy.data.materials.new('AHP_Print_' + name); m.use_nodes = True; nt = m.node_tree
    bsdf = next(n for n in nt.nodes if n.type == 'BSDF_PRINCIPLED')
    t = nt.nodes.new('ShaderNodeTexImage'); t.image = img; t.extension = 'EXTEND'
    nt.links.new(t.outputs['Color'], bsdf.inputs['Base Color']); bsdf.inputs['Roughness'].default_value = rough
    if transparent:
        nt.links.new(t.outputs['Alpha'], bsdf.inputs['Alpha'])
        try: m.surface_render_method = 'BLENDED'
        except Exception: pass
    if emission:
        nt.links.new(t.outputs['Color'], bsdf.inputs['Emission Color']); bsdf.inputs['Emission Strength'].default_value = emission
    MATS['Print_' + name] = m


exec(compile((ROOT / 'ArtSource/Blender/prints.py').read_text(encoding='utf-8'), 'prints.py', 'exec'))
if _EXTRA: exec(compile(Path(_EXTRA).read_text(encoding='utf-8'), Path(_EXTRA).name, 'exec'))
if _PREVIEW_OUT: print('PREVIEW PRINTS IN', PRINTS); sys.exit(0)
PCOL.objects.unlink(pcam); scene.collection.children.unlink(PCOL)
(OUT / 'PropMaterials.json').write_text(json.dumps([
    {'name': 'AHP_' + k, 'color': list(v[0]), 'metallic': v[1], 'roughness': v[2], 'emission': v[3], 'alpha': v[4], 'textured': bool(v[5])}
    for k, v in PALETTE.items()] + [
    {'name': 'AHP_Print_' + k, 'color': [1, 1, 1], 'metallic': 0, 'roughness': r, 'emission': e, 'alpha': 1, 'textured': False, 'print': k, 'transparent': t}
    for k, (r, e, t) in PRINT_SPECS.items()], indent=1))
print('PRINTS DONE', len(PRINT_SPECS))
if _ONLY: print('PRINTS ONLY', sorted(_ONLY)); sys.exit(0)


def box_uv(o):
    """World-scale box projection: texel density is the same on every prop, so wood grain and weave read at real size."""
    me = o.data
    names = [m.name[4:] if m else '' for m in me.materials]
    keep = {}  # printed faces and photo-textured (Scan_) faces keep their own mapping
    old = me.uv_layers.get('UVMap')
    if old:
        for p in me.polygons:
            if names and names[p.material_index].startswith(('Print_', 'Scan_')):
                for li in p.loop_indices: keep[li] = tuple(old.data[li].uv)
    while me.uv_layers: me.uv_layers.remove(me.uv_layers[0])
    uv = me.uv_layers.new(name='UVMap')
    rnd = random.Random(o.name)
    ox, oy = rnd.random(), rnd.random()
    verts = me.vertices
    for p in me.polygons:
        mat = names[p.material_index] if names else ''
        if mat.startswith(('Print_', 'Scan_')):
            for li in p.loop_indices: uv.data[li].uv = keep.get(li, (0, 0))
            continue
        tile = TILE.get(mat, 1.0)
        n = p.normal; ax = max(range(3), key=lambda i: abs(n[i]))
        for li in p.loop_indices:
            co = verts[me.loops[li].vertex_index].co
            a, b = (co.x, co.y) if ax == 2 else (co.x, co.z) if ax == 1 else (co.y, co.z)
            if mat in VERTICAL_GRAIN and ax != 2: a, b = b, a
            uv.data[li].uv = (a / tile + ox, b / tile + oy)


def printed(name, tex, center, w, h, facing='front'):
    """A printed picture (Prints/<tex>.png) on a quad. facing: 'front' (+Y, the prop's front = Unity -Z), 'back', '+x', '-x'."""
    hw, hh = w / 2, h / 2
    vs = {'front': [(hw, 0, -hh), (-hw, 0, -hh), (-hw, 0, hh), (hw, 0, hh)],
          'back': [(-hw, 0, -hh), (hw, 0, -hh), (hw, 0, hh), (-hw, 0, hh)],
          '+x': [(0, -hw, -hh), (0, hw, -hh), (0, hw, hh), (0, -hw, hh)],
          '-x': [(0, hw, -hh), (0, -hw, -hh), (0, -hw, hh), (0, hw, hh)]}[facing]
    me = bpy.data.meshes.new(name); c = Vector(center)
    me.from_pydata([Vector(v) + c for v in vs], [], [(0, 1, 2, 3)])
    uv = me.uv_layers.new(name='UVMap')
    for li, t in enumerate(((0, 0), (1, 0), (1, 1), (0, 1))): uv.data[li].uv = t
    return link(name, me, 'Print_' + tex)

# ---------------------------------------------------------------- primitives
parts = []
def link(name, mesh, mat=None, smooth=False):
    if not mesh.uv_layers: mesh.uv_layers.new(name='UVMap')
    o = bpy.data.objects.new(name, mesh); scene.collection.objects.link(o)
    if mat: mesh.materials.append(MATS[mat])
    if smooth:
        for p in mesh.polygons: p.use_smooth = True
    parts.append(o); return o

def bake(o):
    dg = bpy.context.evaluated_depsgraph_get()
    me = bpy.data.meshes.new_from_object(o.evaluated_get(dg))
    o.modifiers.clear(); old = o.data; o.data = me
    if old.users == 0: bpy.data.meshes.remove(old)
    return o

def box(name, center, size, mat, bevel=.003, seg=2, rot=(0, 0, 0)):
    bm = bmesh.new(); bmesh.ops.create_cube(bm, size=1)
    bmesh.ops.scale(bm, vec=Vector(size), verts=bm.verts)
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free()
    o = link(name, me, mat)
    if bevel > 0:
        b = o.modifiers.new('bevel', 'BEVEL'); b.width = min(bevel, min(size) * .45); b.segments = seg
        b.limit_method = 'ANGLE'; bake(o)
    o.data.transform(Matrix.Translation(Vector(center)) @ Matrix.Rotation(rot[2], 4, 'Z') @ Matrix.Rotation(rot[1], 4, 'Y') @ Matrix.Rotation(rot[0], 4, 'X'))
    return o

def cyl(name, p1, p2, r, mat, seg=12, r2=None, smooth=True):
    p1, p2 = Vector(p1), Vector(p2); d = p2 - p1
    bm = bmesh.new(); bmesh.ops.create_cone(bm, cap_ends=True, cap_tris=False, segments=seg, radius1=r, radius2=r if r2 is None else r2, depth=d.length)
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free()
    q = Vector((0, 0, 1)).rotation_difference(d.normalized())
    me.transform(Matrix.Translation((p1 + p2) / 2) @ q.to_matrix().to_4x4())
    return link(name, me, mat, smooth)

def fillet(points, r, steps=4):
    pts = [Vector(p) for p in points]; out = [pts[0]]
    for i in range(1, len(pts) - 1):
        a, p, b = pts[i - 1], pts[i], pts[i + 1]
        ra = min(r, (a - p).length * .45); rb = min(r, (b - p).length * .45)
        p1 = p + (a - p).normalized() * ra; p2 = p + (b - p).normalized() * rb
        for s in range(steps + 1):
            t = s / steps; out.append((1 - t) ** 2 * p1 + 2 * (1 - t) * t * p + t ** 2 * p2)
    out.append(pts[-1]); return out

def tube(name, points, r, mat, bend=.04, seg=8):
    pts = fillet(points, bend) if bend > 0 and len(points) > 2 else [Vector(p) for p in points]
    cu = bpy.data.curves.new(name, 'CURVE'); cu.dimensions = '3D'
    sp = cu.splines.new('POLY'); sp.points.add(len(pts) - 1)
    for i, p in enumerate(pts): sp.points[i].co = (*p, 1)
    cu.bevel_depth = r; cu.bevel_resolution = max(1, seg // 4 - 1); cu.use_fill_caps = True
    tmp = bpy.data.objects.new(name, cu); scene.collection.objects.link(tmp)
    dg = bpy.context.evaluated_depsgraph_get(); me = bpy.data.meshes.new_from_object(tmp.evaluated_get(dg))
    bpy.data.objects.remove(tmp, do_unlink=True); bpy.data.curves.remove(cu)
    return link(name, me, mat, True)

def shell(name, w, d, thickness, mat, shape, center, tilt=0, nx=6, ny=6):
    """Moulded plastic shell: a grid deformed by shape(u,v)->(dy,dz) then solidified and smoothed."""
    bm = bmesh.new(); bmesh.ops.create_grid(bm, x_segments=nx, y_segments=ny, size=.5)
    for v in bm.verts:
        u, t = v.co.x * 2, v.co.y * 2
        dy, dz = shape(u, t); v.co = Vector((u * w / 2, t * d / 2 + dy, dz))
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free()
    o = link(name, me, mat, True)
    s = o.modifiers.new('solid', 'SOLIDIFY'); s.thickness = thickness; s.offset = 0
    sub = o.modifiers.new('sub', 'SUBSURF'); sub.levels = 1; sub.render_levels = 1
    bake(o)
    for p in o.data.polygons: p.use_smooth = True
    o.data.transform(Matrix.Translation(Vector(center)) @ Matrix.Rotation(tilt, 4, 'X'))
    return o

def sphere(name, center, r, mat, seg=12):
    bm = bmesh.new(); bmesh.ops.create_uvsphere(bm, u_segments=seg, v_segments=max(4, seg * 2 // 3), radius=r)
    bmesh.ops.translate(bm, vec=Vector(center), verts=bm.verts)
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free()
    return link(name, me, mat, True)

def slab(name, outline, z0, z1, mat, bevel=.003):
    """Extruded 2D outline (x,y) between heights z0..z1."""
    bm = bmesh.new(); vs = [bm.verts.new((x, y, z0)) for x, y in outline]
    f = bm.faces.new(vs); bmesh.ops.recalc_face_normals(bm, faces=[f])
    if f.normal.z > 0: f.normal_flip()
    ext = bmesh.ops.extrude_face_region(bm, geom=[f])
    for v in [e for e in ext['geom'] if isinstance(e, bmesh.types.BMVert)]: v.co.z = z1
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free()
    o = link(name, me, mat)
    if bevel:
        b = o.modifiers.new('bevel', 'BEVEL'); b.width = bevel; b.segments = 2; b.limit_method = 'ANGLE'; bake(o)
    return o

def rounded_rect(w, d, r, steps=4, cx=0, cy=0):
    pts = []
    for (sx, sy, a0) in [(1, 1, 0), (-1, 1, 90), (-1, -1, 180), (1, -1, 270)]:
        c = (cx + sx * (w / 2 - r), cy + sy * (d / 2 - r))
        for s in range(steps + 1):
            a = math.radians(a0 + 90 * s / steps); pts.append((c[0] + r * math.cos(a), c[1] + r * math.sin(a)))
    return pts

# ---------------------------------------------------------------- handmade parts
# Models shaped by hand (or interactively over Blender MCP) live as ArtSource/Handmade/<name>.glb, so a rebuild never
# loses them. Rules for a handmade part:
#   - its origin is the point it stands on (base centre), its front faces +Y, units are metres;
#   - every material is NAMED after a PALETTE finish ('Gilt', 'WoodRed', ...; an 'AHP_' prefix or '.001' suffix is
#     ignored), because merge() re-projects UVs for the procedural finishes; anything else stops the build.
# handmade_part returns False when the file is missing, so the caller can fall back to its scripted version.
HANDMADE = ROOT / 'ArtSource/Handmade'
def handmade_part(name, at=(0, 0, 0), yaw=0.0, scale=1.0):
    path = HANDMADE / (name + '.glb')
    if not path.exists(): return False
    before = set(bpy.data.objects)
    bpy.ops.import_scene.gltf(filepath=str(path))
    new = [o for o in bpy.data.objects if o not in before]
    meshes = [o for o in new if o.type == 'MESH']
    if not meshes: raise RuntimeError(f'{path.name} has no mesh')
    bpy.ops.object.select_all(action='DESELECT')
    for o in meshes: o.select_set(True)
    bpy.context.view_layer.objects.active = meshes[0]
    bpy.ops.object.parent_clear(type='CLEAR_KEEP_TRANSFORM')
    for o in new:
        if o.type != 'MESH': bpy.data.objects.remove(o, do_unlink=True)
    place = Matrix.Translation(Vector(at)) @ Matrix.Rotation(math.radians(yaw), 4, 'Z') @ Matrix.Scale(scale, 4)
    imported = set()
    for o in meshes:
        me = o.data; me.transform(place @ o.matrix_world); o.matrix_world = Matrix.Identity(4)
        for i, m in enumerate(me.materials):
            key = (m.name if m else '').split('.')[0].removeprefix('AHP_')
            if key not in MATS: raise RuntimeError(f'{path.name}: material "{key}" is not a PALETTE finish')
            if m is not MATS[key]: imported.add(m)
            me.materials[i] = MATS[key]
        o.name = name; parts.append(o)
    for m in imported:  # the glTF copies, now unused; the shared finishes stay
        if m.users == 0: bpy.data.materials.remove(m)
    print('HANDMADE', name, sum(len(p.vertices) - 2 for o in meshes for p in o.data.polygons), 'tris')
    return True

# ---------------------------------------------------------------- Meshy parts
# AI-generated models from the owner's Meshy account (Private licence), reduced to a game budget and real size by
# ArtSource/Blender/meshy_prep.py into ArtSource/Meshy/<name>/<name>.glb (same origin/front rules as handmade parts).
# Unlike handmade parts they keep their own baked textures: each glTF material becomes an AHP_Scan_Meshy_<name> finish
# (albedo, URP metallic/smoothness, OpenGL normal), and box_uv leaves Scan_ faces on the model's own UVs.
MESHY = ROOT / 'ArtSource/Meshy'
SCAN_SPECS = {}
MESHY_MATTE = {'StudentBackpack', 'WornOfficeChair', 'NeglectedPlant', 'GrimyMopBucket', 'FadedStool', 'FullWasteBin', 'LeatherShoes', 'SpiritHouse', 'FoodCart'}  # cloth, plastic, leather: never metal
def meshy_recolour(px, colour):
    """The same object in another colour, made from its albedo (n x 4 floats), so wear and dirt stay where they are."""
    r, g, b = px[:, 0].copy(), px[:, 1].copy(), px[:, 2].copy(); grey = r * .3 + g * .5 + b * .2
    if colour == 'Blue': px[:, 0], px[:, 1], px[:, 2] = b * .85, g * .8 + r * .12, r * .78       # a red one: red and blue change places
    elif colour == 'BluePaint':                                                                     # only what is red; chrome, rubber and dust stay
        m = ((r - np.maximum(g, b)) / .10).clip(0, 1); px[:, 0], px[:, 1], px[:, 2] = r * (1 - m) + b * .55 * m, g * (1 - m) + (g * .9 + r * .10) * m, b * (1 - m) + r * .62 * m
    elif colour == 'Grey': px[:, 0], px[:, 1], px[:, 2] = (grey * 1.25 + r * .05, grey * 1.23 + g * .05, grey * 1.18)
    else: raise RuntimeError('Unknown colour ' + colour)
    px[:, :3] = px[:, :3].clip(0, 1); return px
def meshy_finish(name, mat, colour=None):
    if mat.name.startswith('AHP_Scan_'): return mat
    imgs = {}
    for n in mat.node_tree.nodes:
        if n.type != 'TEX_IMAGE' or not n.image: continue
        for l in (l for o in n.outputs for l in o.links):
            t = l.to_node.type
            if t == 'BSDF_PRINCIPLED' and l.to_socket.name == 'Base Color': imgs['diff'] = n.image
            elif t == 'NORMAL_MAP': imgs['nor'] = n.image
            elif t in ('SEPARATE_COLOR', 'SEPARATE_RGB'): imgs['mr'] = n.image  # glTF: G roughness, B metallic
    if 'diff' not in imgs: raise RuntimeError(f'Meshy {name}: material "{mat.name}" has no base colour texture')
    key = 'Scan_Meshy_' + name + ('_' + colour if colour else '')
    existing = bpy.data.materials.get('AHP_' + key)  # a second copy of the same model shares the first finish
    if existing: return existing
    for k, suffix in (('diff', 'Albedo'), ('nor', 'Normal')):  # copied pixel for pixel: GLB images are packed
        if k in imgs:
            im = imgs[k]; cw, ch = im.size
            cp = bpy.data.images.new(f'AHP_{key}_{suffix}', cw, ch, alpha=False)
            cp.colorspace_settings.name = im.colorspace_settings.name
            px = np.array(im.pixels[:], dtype=np.float32)
            if colour and k == 'diff': px = meshy_recolour(px.reshape(-1, 4), colour).ravel()
            cp.pixels.foreach_set(px)
            cp.filepath_raw = str(TEX / f'AHP_{key}_{suffix}.png'); cp.file_format = 'PNG'; cp.save(); bpy.data.images.remove(cp)
    w, h = imgs['diff'].size
    if 'mr' in imgs:
        src = imgs['mr']; w, h = src.size; px = np.array(src.pixels[:], dtype=np.float32).reshape(h, w, 4)
        metal, rough = px[..., 2], px[..., 1]
    else:
        metal, rough = np.zeros((h, w), np.float32), np.full((h, w), .5, np.float32)
    if name == 'OldScooter': metal, rough = metal * .3, np.maximum(rough, .30)   # nothing bright to mirror out there at night
    if name in MESHY_MATTE: metal, rough = np.zeros_like(metal), np.maximum(rough, .42)
    out = bpy.data.images.new(f'AHP_{key}_MS', w, h, alpha=True); out.colorspace_settings.name = 'Non-Color'
    out.pixels.foreach_set(np.ascontiguousarray(np.dstack([metal, metal, metal, 1 - rough]), dtype=np.float32).ravel())
    out.filepath_raw = str(TEX / f'AHP_{key}_MS.png'); out.file_format = 'PNG'; out.save(); bpy.data.images.remove(out)
    SCAN_SPECS[key] = {'name': 'AHP_' + key, 'color': [1, 1, 1], 'metallic': 0, 'roughness': .5, 'emission': 0, 'alpha': 1, 'textured': True}
    mat.name = 'AHP_' + key
    return mat

def meshy_part(name, at=(0, 0, 0), yaw=0.0, scale=1.0, colour=None):
    """Adds ArtSource/Meshy/<name>/<name>.glb to the current prop; False when the file is missing."""
    path = MESHY / name / (name + '.glb')
    if not path.exists(): return False
    before = set(bpy.data.objects)
    bpy.ops.import_scene.gltf(filepath=str(path))
    new = [o for o in bpy.data.objects if o not in before]
    meshes = [o for o in new if o.type == 'MESH']
    if not meshes: raise RuntimeError(f'{path.name} has no mesh')
    bpy.ops.object.select_all(action='DESELECT')
    for o in meshes: o.select_set(True)
    bpy.context.view_layer.objects.active = meshes[0]
    bpy.ops.object.parent_clear(type='CLEAR_KEEP_TRANSFORM')
    for o in new:
        if o.type != 'MESH': bpy.data.objects.remove(o, do_unlink=True)
    place = Matrix.Translation(Vector(at)) @ Matrix.Rotation(math.radians(yaw), 4, 'Z') @ Matrix.Scale(scale, 4)
    for o in meshes:
        me = o.data; me.transform(place @ o.matrix_world); o.matrix_world = Matrix.Identity(4)
        for i, m in enumerate(me.materials):
            if m: me.materials[i] = meshy_finish(name, m, colour)
        o.name = name; parts.append(o)
    print('MESHY', name, sum(len(p.vertices) - 2 for o in meshes for p in o.data.polygons), 'tris')
    return True

# ---------------------------------------------------------------- prop assembly
EXPORTED = []
def merge(objs, name):
    """Join objects into one mesh, keeping per-face materials."""
    bm = bmesh.new(); mats = []
    for o in objs:
        me = o.data.copy(); me.transform(o.matrix_world)
        remap = []
        for m in me.materials:
            if m not in mats: mats.append(m)
            remap.append(mats.index(m))
        for p in me.polygons: p.material_index = remap[p.material_index] if remap else 0
        bm.from_mesh(me); bpy.data.meshes.remove(me)
    out = bpy.data.meshes.new(name); bm.to_mesh(out); bm.free()
    for m in mats: out.materials.append(m)
    for o in objs: bpy.data.objects.remove(o, do_unlink=True)
    o = bpy.data.objects.new(name, out); scene.collection.objects.link(o); box_uv(o); return o

def finish(prop, keep=(), body_name=None):
    """Merge the current parts into <prop>; objects named in keep stay separate (Unity looks them up)."""
    global parts
    groups = {name: [o for o in parts if o.name.split('.')[0] == name] for name in keep}
    separate = [o for g in groups.values() for o in g]
    body = merge([o for o in parts if o not in separate], body_name or prop)
    objs = [body]
    for name, group in groups.items():
        if group:
            m = merge(group, name); m.name = name
            c = sum((m.matrix_world @ Vector(v.co) for v in m.data.vertices), Vector()) / max(1, len(m.data.vertices))
            m.data.transform(Matrix.Translation(-c)); m.location = c; objs.append(m)
    bpy.ops.object.select_all(action='DESELECT')
    for o in objs: o.select_set(True)
    bpy.context.view_layer.objects.active = body
    bpy.ops.export_scene.fbx(filepath=str(OUT / (prop + '.fbx')), use_selection=True, axis_forward='-Z', axis_up='Y',
                             apply_scale_options='FBX_SCALE_ALL', bake_space_transform=True, bake_anim=False,
                             path_mode='STRIP', mesh_smooth_type='FACE', add_leaf_bones=False)
    tris = sum(len(p.vertices) - 2 for o in objs for p in o.data.polygons)
    for o in objs[1:]: o.name = prop + '_' + o.name  # free the plain name for the next prop
    EXPORTED.append((prop, objs, tris)); parts = []
    print('EXPORTED', prop, tris, 'tris')

# ================================================================ props
# --- Outside the east exit, seen once, at the end: the campus road at night. Light models: they are looked at from 8 m and more.
def cards(name, quads, mat):
    """Many flat pictures in one mesh: quads is a list of (centre, half across, half up)."""
    vs, fs = [], []
    for c, u, v in quads:
        k = len(vs); vs += [c - u - v, c + u - v, c + u + v, c - u + v]; fs.append((k, k + 1, k + 2, k + 3))
    me = bpy.data.meshes.new(name); me.from_pydata(vs, [], fs); uv = me.uv_layers.new(name='UVMap')
    for i in range(len(fs)):
        for j, t in enumerate(((0, 0), (1, 0), (1, 1), (0, 1))): uv.data[i * 4 + j].uv = t
    return link(name, me, mat)


def campus_road(prop='CampusRoad', seed=12):
    """10 m of road: worn asphalt, kerbs painted red and white (no stopping), gutter grates, a paved path and grass on both sides. Runs along Y."""
    rnd = random.Random(seed); flat = lambda x, y, z, a, sx, sy: (Vector((x, y, z)), Vector((math.cos(a) * sx, math.sin(a) * sx, 0)), Vector((-math.sin(a) * sy, math.cos(a) * sy, 0)))
    box('Asphalt', (0, 0, -.05), (7, 10, .1), 'Asphalt', 0)
    cards('Wear', [flat(0, 0, .004, 0 if seed == 12 else math.pi, 3.5, 5)], 'Print_RoadWear')
    for s in (-1, 1):
        for k in range(5):   # no two kerb stones sit quite alike
            box('Kerb', (s * (3.6 + rnd.uniform(-.012, .012)), -4 + k * 2, .03 + rnd.uniform(-.014, .010)), (.2, 1.97, .24), 'KerbRed' if k % 2 else 'KerbWhite', .03, 2, rot=(rnd.uniform(-.008, .008), rnd.uniform(-.03, .03), rnd.uniform(-.006, .006)))
        box('Gutter', (s * 3.38, 0, .004), (.26, 10, .01), 'Paving', 0); box('Grate', (s * 3.38, 1.4, .011), (.24, .5, .012), 'SteelBlack', 0)
        for k in range(8):
            for x, w in ((4.1, .78), (4.9, .78)): box('Paver', (s * x, -4.375 + k * 1.25, .06 + rnd.uniform(-.012, .010)), (w, 1.23, .14), 'Paving', .008, 1, rot=(rnd.uniform(-.009, .009), rnd.uniform(-.012, .012), 0))
        box('Grass', (s * 15.3, 0, .02), (20, 10, .16), 'Grass', 0)
    tufts = []
    for _ in range(210):
        s = rnd.choice((-1, 1)); x = s * (5.36 + abs(rnd.gauss(0, 1.5))); a = rnd.uniform(0, 3.14); w = rnd.uniform(.13, .32); h = w * rnd.uniform(.42, .62); tufts.append((Vector((x, rnd.uniform(-5, 5), .09 + h * .92)), Vector((math.cos(a) * w, math.sin(a) * w, 0)), Vector((rnd.uniform(-.2, .2) * h, rnd.uniform(-.2, .2) * h, h))))
    for _ in range(26):   # weeds out of the joint behind the kerb
        s = rnd.choice((-1, 1)); a = rnd.uniform(0, 3.14); w = rnd.uniform(.05, .12); tufts.append((Vector((s * 3.72, rnd.uniform(-5, 5), .14 + w * .5)), Vector((math.cos(a) * w, math.sin(a) * w, 0)), Vector((0, 0, w * .6))))
    cards('Tufts', tufts, 'Print_Cut_Grass')
    leaves = [flat(s * rnd.uniform(3.1, 3.5), rnd.uniform(-4.4, 4.4), .0135 + .0004 * k, rnd.uniform(0, 6.28), .5, .5) for k in range(6) for s in (-1, 1)] + [flat(s * rnd.uniform(4.2, 5.0), rnd.uniform(-4.2, 4.2), .148, rnd.uniform(0, 6.28), rnd.uniform(.5, .9), rnd.uniform(.5, .9)) for _ in range(3) for s in (-1, 1)] + [flat(rnd.uniform(-2.6, 2.6), rnd.uniform(-4, 4), .0095, rnd.uniform(0, 6.28), .9, .9) for _ in range(2)]
    cards('Litter', leaves, 'Print_Cut_LeafLitter')
    for s, y, L in ((1, -2.6, 1.5), (-1, 2.9, 1.1)):   # rain left standing in the gutter
        pts = []
        for k in range(26):
            a = k / 26 * 2 * math.pi; r = 1 + .25 * math.sin(a * 3 + seed) + .14 * math.sin(a * 5 + 1); pts.append((min(3.47, 3.22 + math.cos(a) * .34 * r), y + math.sin(a) * L * r))
        slab('Puddle', [(s * px, py) for px, py in (pts if s > 0 else pts[::-1])], .0105, .0118, 'Puddle', 0)
    finish(prop)


def campus_forecourt():
    """The paving in front of the exit door, 24 x 8 m."""
    for i in range(16):
        for j in range(5): box('Slab', (-11.25 + i * 1.5, -3.2 + j * 1.6, -.05), (1.485, 1.585, .12), 'Paving', .006, 1)
    finish('CampusForecourt')


def campus_gate():
    """Two pillars and a low rendered boundary with steel bars on it; the road goes through the middle. Origin on the road's centre line."""
    for s in (-1, 1):
        box('Pillar', (s * 5.9, 0, 1.6), (.8, .8, 3.2), 'Render', .03); box('Cap', (s * 5.9, 0, 3.26), (1.02, 1.02, .14), 'Render', .03)
        box('Pillar light', (s * 5.9, .41, 2.5), (.22, .03, .5), 'PlasticGrey', .01)
        box('Plinth', (s * 15.3, 0, .45), (18, .25, .9), 'Render', .02); box('Rail', (s * 15.3, 0, 1.95), (18, .05, .05), 'SteelBlack', 0); box('Rail', (s * 15.3, 0, 1.0), (18, .05, .05), 'SteelBlack', 0)
        for k in range(100): box('Bar', (s * (6.4 + k * .18), 0, 1.5), (.022, .022, 1.05), 'SteelBlack', 0)
        for k in range(1, 6): box('Post', (s * (6.3 + k * 3.6), 0, 1.0), (.3, .34, 2.1), 'Render', .02)
    finish('CampusGate')


def rain_tree(prop, seed):
    """Rain tree (chamchuri), the tree of Thai campuses: short thick trunk, limbs that spread low, a wide flat crown."""
    rnd = random.Random(seed); tips = []
    cyl('Trunk', (0, 0, -.1), (rnd.uniform(-.1, .1), .05, 1.2), .46, 'Bark', 12, .34); cyl('Trunk', (0, .05, 1.15), (.1, 0, 2.5), .34, 'Bark', 12, .3)
    for k in range(6):
        a = k * 1.047 + rnd.uniform(-.3, .3); r1, r2, r3 = rnd.uniform(1.2, 1.8), rnd.uniform(2.8, 3.8), rnd.uniform(4.6, 6.2); z = rnd.uniform(5.2, 6.6)
        p = [(.1, 0, 2.2), (math.cos(a) * r1, math.sin(a) * r1, 3.5), (math.cos(a + .15) * r2, math.sin(a + .15) * r2, 4.6), (math.cos(a + .05) * r3, math.sin(a + .05) * r3, z)]
        for (u, v, ra, rb) in ((p[0], p[1], .2, .15), (p[1], p[2], .15, .09), (p[2], p[3], .09, .04)): cyl('Limb', u, v, ra, 'Bark', 8, rb)
        tips += [p[3], p[2]]
        for _ in range(3):
            b = a + rnd.uniform(-.9, .9); r = rnd.uniform(2.6, 5.4); q = (math.cos(b) * r, math.sin(b) * r, rnd.uniform(5.2, 7.2)); cyl('Twig', p[2], q, .05, 'Bark', 5, .015); tips.append(q)
    sprays = []
    for tx, ty, tz in tips:
        for _ in range(64):   # whole sprays of leaves, near level as the tree holds them, drooping at the ends
            near = lambda s: max(-1.7 * s, min(1.7 * s, rnd.gauss(0, s))); c = Vector((tx + near(.95), ty + near(.95), tz + .35 + near(.34))); a = rnd.uniform(0, 6.28); size = rnd.uniform(.2, .4); dip = rnd.uniform(-.75, .35); tip_ = rnd.uniform(-.5, .5)
            v = Vector((math.cos(a), math.sin(a), dip)).normalized(); u = Vector((-math.sin(a), math.cos(a), tip_)); u = (u - v * u.dot(v)).normalized(); sprays.append((c, u * size, v * size))
    cards('Leaves', sprays, 'Print_Cut_RainSpray')
    finish(prop)


def street_lamp():
    """Galvanised 7 m pole, the arm reaches towards +Y."""
    box('Footing', (0, 0, .1), (.5, .5, .3), 'Render', .02); box('Base plate', (0, 0, .26), (.34, .34, .02), 'SteelGrey', 0)
    cyl('Pole', (0, 0, .25), (0, 0, 6.6), .085, 'SteelBlack', 14, .05); tube('Arm', [(0, 0, 6.4), (0, .25, 6.95), (0, 1.5, 7.1)], .035, 'SteelBlack', .3)
    box('Hatch', (0, .085, 1.1), (.09, .02, .32), 'SteelGrey', .004)
    box('Head', (0, 1.75, 7.1), (.26, .62, .12), 'SteelGrey', .04, 3); box('Glow', (0, 1.78, 7.032), (.2, .46, .02), 'LampSodium', .004)
    finish('StreetLamp', keep=('Glow',))


def guard_booth():
    """Guard's booth, 1.9 m square, windows on three sides, the light left on and nobody inside."""
    W, H = 1.9, 2.45
    box('Step', (0, 0, .06), (2.3, 2.3, .16), 'Paving', .01); box('Roof', (0, 0, H + .1), (2.7, 2.7, .14), 'Render', .02); box('Fascia', (0, 1.33, H + .05), (2.72, .04, .26), 'SignNavy', .01)
    for x in (-1, 1):
        for y in (-1, 1): box('Corner', (x * (W / 2 - .05), y * (W / 2 - .05), H / 2 + .1), (.1, .1, H), 'Aluminium', .004)
    for (cx, cy, w, d) in ((0, W / 2 - .05, W - .2, .05), (-W / 2 + .05, 0, .05, W - .2), (W / 2 - .05, 0, .05, W - .2), (0, -W / 2 + .05, W - .2, .05)):
        box('Panel', (cx, cy, .6), (w, d, .95), 'SteelCream', .004); box('Pane', (cx, cy, 1.68), (w, .012 if d < .1 else d, 1.18) if w > d else (.012, d, 1.18), 'Glass', 0); box('Sill', (cx, cy, 1.1), (w + .02, d + .03, .04), 'Aluminium', .003); box('Head', (cx, cy, 2.3), (w, d, .1), 'Aluminium', .003)
    box('Desk', (0, .55, 1.02), (1.5, .5, .03), 'Laminate', .003); box('Logbook', (.25, .5, 1.05), (.3, .22, .02), 'BinderBlue', .002, rot=(0, 0, .2)); box('Radio', (-.4, .55, 1.1), (.07, .05, .14), 'PlasticBlack', .008)
    cyl('Seat', (.1, -.1, .78), (.1, -.1, .84), .17, 'FabricMaroon', 16); cyl('Stem', (.1, -.1, .12), (.1, -.1, .78), .025, 'Chrome', 8)
    box('Glow', (0, 0, H - .02), (.9, .06, .04), 'LampTube', .01)
    finish('GuardBooth', keep=('Glow',))


def barrier_arm():
    """Boom gate: motor box at the origin, a 6.4 m red and white boom towards +X, shut."""
    box('Motor box', (0, 0, .55), (.34, .42, 1.1), 'PlasticOrange', .03, 3); box('Foot', (0, 0, .03), (.5, .6, .08), 'Render', .01)
    for k in range(8): box('Boom', (.35 + .8 * k, .26, .98), (.8, .05, .1), 'KerbRed' if k % 2 else 'KerbWhite', .004)
    box('Rest', (6.35, .26, .45), (.08, .08, .95), 'SteelGrey', .004); box('Reflector', (3.2, .29, .98), (.2, .02, .14), 'PlasticRed', .004)
    finish('BarrierArm')


def campus_block():
    """Five-storey teaching block, 44 m wide, for the distance: bays, sun ledges, dark windows, three rooms with a light on."""
    W, D, F = 44, 12, 3.5; lit = {(2, 3), (1, 9), (3, 1)}
    box('Body', (0, -D / 2, F * 2.5), (W, D - .6, F * 5), 'Render', 0); box('Parapet', (0, -D / 2, F * 5 + .4), (W + .6, D + .4, .9), 'Render', 0); box('Tank room', (9, -D / 2, F * 5 + 2), (6, 5, 2.6), 'Render', 0)
    for f in range(5):
        box('Ledge', (0, .25, f * F + .1), (W, 1.2, .2), 'Render', 0)
        for b in range(11):
            x = -20 + b * 4
            if (f, b) in lit: printed('Lit room', 'LitRoom', (x, -.2, f * F + 1.95), 3.1, 1.5)
            else: box('Window', (x, -.26, f * F + 1.95), (3.1, .1, 1.5), 'GlassDark', 0)
            for m in (-.75, .75): box('Mullion', (x + m, -.18, f * F + 1.95), (.06, .06, 1.5), 'SteelGrey', 0)
    for f in (1, 2, 4):   # tubes left on along the galleries
        for b in range(f % 3, 11, 3): box('Tube', (-20 + b * 4, .35, f * F - .03), (1.1, .07, .05), 'LampTube', 0)
    for b in range(12): box('Fin', (-22 + b * 4, .1, F * 2.5), (.35, 1.2, F * 5), 'Render', 0)
    finish('CampusBlock')


def power_line():
    """Roadside concrete poles with the usual mess of cables between them, along X, 60 m."""
    rnd = random.Random(4); xs = (-30, 0, 30)
    for x in xs:
        box('Pole', (x, 0, 4.6), (.24, .24, 9.2), 'Render', .02); box('Cross arm', (x, 0, 8.7), (.1, 1.9, .12), 'Render', 0); box('Bracket', (x, .16, 5.7), (.5, .1, .5), 'SteelBlack', 0)
        for y in (-.85, 0, .85): cyl('Insulator', (x, y, 8.76), (x, y, 9.0), .06, 'Ceramic', 8)
    def wire(x0, x1, y, z, sag, r): tube('Wire', [(x0 + (x1 - x0) * t / 10, y, z - sag * 4 * (t / 10) * (1 - t / 10)) for t in range(11)], r, 'CableBlack', 0, 4)
    for a, b in zip(xs, xs[1:]):
        for y in (-.85, 0, .85): wire(a, b, y, 9.0, .5, .012)
        for _ in range(7): wire(a, b, .2 + rnd.uniform(-.08, .08), 5.7 + rnd.uniform(-.2, .2), rnd.uniform(.5, 1.0), rnd.uniform(.014, .03))
    finish('PowerLine')


def pickup_truck():
    """A pickup waiting beyond the gate, seen from the front behind its own lamps. Front towards +Y."""
    def across(name, pts, x0, x1, mat, bev=.03):
        o = slab(name, [(y, z) for y, z in pts], x0, x1, mat, bev); o.data.transform(Matrix(((0, 0, 1, 0), (1, 0, 0, 0), (0, 1, 0, 0), (0, 0, 0, 1))))
    across('Body', [(2.55, .45), (2.62, .75), (2.5, 1.02), (1.35, 1.14), (-2.6, 1.14), (-2.6, .5)], -.9, .9, 'SteelBlack', .05)
    across('Cabin', [(1.35, 1.12), (.65, 1.74), (-.85, 1.76), (-1.05, 1.12)], -.78, .78, 'SteelBlack', .06)
    box('Windscreen', (0, 1.02, 1.43), (1.4, .02, .82), 'GlassDark', .01, rot=(.85, 0, 0)); box('Grille', (0, 2.63, .78), (.9, .04, .2), 'PlasticBlack', .01); box('Bumper', (0, 2.66, .48), (1.8, .14, .2), 'PlasticGrey', .04, 3); box('Number plate', (0, 2.74, .48), (.34, .01, .12), 'PlasticWhite', .002)
    for s in (-1, 1):
        box('Lamps', (s * .68, 2.6, .82), (.34, .08, .18), 'HeadLamp', .03, 3); box('Mirror', (s * 1.02, .95, 1.22), (.18, .1, .16), 'PlasticBlack', .02)
        for y in (1.62, -1.6): cyl('Tyre', (s * .72, y, .37), (s * .95, y, .37), .37, 'Rubber', 20)
    finish('PickupTruck', keep=('Lamps',))


def old_scooter(prop, colour=None):
    """A small step-through motorcycle left for the night, on its side stand. Origin under the middle of it, front towards +Y."""
    if not meshy_part('OldScooter', yaw=90, colour=colour): raise RuntimeError('ArtSource/Meshy/OldScooter is missing')
    finish(prop)


def spirit_house():
    """The campus spirit house on its pillar, with a string of red bulbs that somebody lights every evening."""
    if not meshy_part('SpiritHouse'): raise RuntimeError('ArtSource/Meshy/SpiritHouse is missing')
    for k in range(9):
        t = k / 8; x = -.40 + .80 * t; z = 1.60 - .10 * math.sin(t * math.pi)
        o = cyl('Glow', (x, .43, z), (x, .43, z + .035), .011, 'LampRed', 8)
    tube('Flex', [(-.40 + .1 * k, .43, 1.64 - .10 * math.sin(k / 8 * math.pi)) for k in range(9)], .004, 'CableBlack', 0, 4)
    finish('SpiritHouse', keep=('Glow',))


def food_cart():
    """A food cart tied up under its tarpaulin until the morning."""
    if not meshy_part('FoodCart'): raise RuntimeError('ArtSource/Meshy/FoodCart is missing')
    finish('FoodCart')


def traffic_cone():
    """Orange cone with a reflective band, faded and dirty."""
    box('Foot', (0, 0, .02), (.36, .36, .04), 'Rubber', .015, 2); cyl('Cone', (0, 0, .04), (0, 0, .70), .125, 'PlasticOrange', 24, .026); cyl('Band', (0, 0, .36), (0, 0, .50), .0745, 'KerbWhite', 24, .054)
    finish('TrafficCone')


# --- Lecture chair: black steel tube frame, blue polypropylene shell, right-hand writing tablet, wire book rack.
def lecture_chair():
    for x in (-.205, .205):
        tube('Frame', [(x, .215, 0.012), (x, .195, .425), (x, -.185, .425), (x, -.215, 0.012)], .011, 'SteelBlack', .05)
        tube('Frame', [(x * .93, -.165, .425), (x * .93, -.2, .58), (x * .93, -.235, .85)], .01, 'SteelBlack', .06)
        for y in (.215, -.215): cyl('Glide', (x, y, 0), (x, y, .016), .014, 'Rubber')
    for y, z in ((.2, .14), (-.2, .14), (.12, .41), (-.12, .41)):
        tube('Frame', [(-.205, y, z), (.205, y, z)], .009, 'SteelBlack', 0)
    for x in (-.15, -.075, 0, .075, .15): tube('Book rack', [(x, -.16, .24), (x, .13, .24)], .0035, 'SteelBlack', 0)
    for y in (-.16, .13): tube('Book rack', [(-.17, y, .24), (.17, y, .24)], .0045, 'SteelBlack', 0)
    for x in (-.17, .17): tube('Book rack', [(x, -.16, .24), (x, -.18, .41)], .0045, 'SteelBlack', 0)
    shell('Seat', .45, .43, .009, 'PlasticBlue',
          lambda u, v: (0, .012 * (1 - u * u) * -1 + (-.035 * (v - .55) ** 2 if v > .55 else 0) + .02 * u * u), (0, .01, .445))
    shell('Back', .43, .3, .009, 'PlasticBlue', lambda u, v: (.03 * u * u, 0), (0, -.218, .735), tilt=math.radians(-80))
    box('Shell bracket', (0, -.2, .6), (.3, .02, .05), 'SteelBlack', .004)
    tube('Tablet arm', [(.205, .1, .425), (.24, .08, .6), (.2, .1, .69), (.1, .15, .69)], .01, 'SteelBlack', .04)
    outline = [(.13, -.02), (.27, -.03), (.31, .01), (.325, .12), (.305, .3), (.25, .39), (.15, .43), (.04, .42), (-.02, .37), (-.02, .3), (.05, .2), (.1, .08)]
    slab('Writing tablet', outline, .695, .713, 'Laminate', .004)
    slab('Tablet edge', [(x * 1.0, y) for x, y in outline], .69, .695, 'EdgeBand', 0)
    box('Tablet plate', (.17, .14, .684), (.14, .1, .008), 'SteelBlack', .002)
    finish('LectureChair')

# --- Lecturer / hiding desk: wood-grain laminate top, grey steel legs, modesty panel to the class, hanging drawer pedestal.
def teacher_desk():
    W, D, H = 1.6, .8, .76
    box('Top', (0, 0, H - .0125), (W, D, .025), 'WoodLight', .004)
    box('Edge', (0, 0, H - .0125), (W + .004, D + .004, .021), 'EdgeBand', .002)
    for x in (-W / 2 + .04, W / 2 - .04):
        for y in (-D / 2 + .04, D / 2 - .04):
            box('Leg', (x, y, (H - .025) / 2), (.04, .04, H - .025), 'SteelGrey', .004)
            cyl('Foot', (x, y, 0), (x, y, .01), .018, 'Rubber')
        box('Rail', (x, 0, H - .05), (.03, D - .08, .03), 'SteelGrey', .003)
    for y in (-D / 2 + .04, D / 2 - .04): box('Rail', (0, y, H - .05), (W - .08, .03, .03), 'SteelGrey', .003)
    box('Modesty panel', (0, D / 2 - .03, .47), (W - .12, .008, .42), 'SteelGrey', .002)
    px = W / 2 - .24
    box('Pedestal', (px, 0, .515), (.4, D - .12, .4), 'SteelGrey', .004)
    for i, z in enumerate((.62, .43)):
        box('Drawer', (px, -D / 2 + .055, z), (.37, .012, .17), 'SteelCream', .003)
        box('Pull', (px, -D / 2 + .045, z + .05), (.12, .012, .012), 'Chrome', .003)
    finish('TeacherDesk')

def monitor(x, y, z, scale=1.0):
    w, h = .5 * scale, .3 * scale
    box('Monitor stand', (x, y + .02, z + .006), (.22, .16, .012), 'PlasticBlack', .004)
    box('Monitor stand', (x, y + .035, z + .1), (.04, .025, .19), 'PlasticBlack', .004)
    box('Monitor', (x, y, z + .12 + h / 2), (w + .02, .022, h + .02), 'PlasticBlack', .004)
    box('Screen', (x, y - .0115, z + .12 + h / 2 + .003), (w - .004, .002, h - .006), 'Screen', 0)

def keyboard(x, y, z):
    box('Keyboard', (x, y, z + .008), (.44, .14, .016), 'PlasticBlack', .003)
    for row in range(5):
        for col in range(15):
            box('Keys', (x - .2 + col * .0285, y - .052 + row * .026, z + .018), (.024, .021, .006), 'PlasticGrey', 0)
    box('Mouse', (x + .29, y, z + .015), (.06, .1, .03), 'PlasticBlack', .012, 3)

# --- Thai government-office steel desk: grey body, laminate top under a glass sheet, three-drawer pedestal, LCD, keyboard, phone, files.
def staff_desk(prop='StaffDesk', variant='A'):
    W, D, H = 1.2, .7, .75
    box('Top', (0, 0, H - .015), (W, D, .03), 'Laminate', .004)
    box('Glass top', (0, 0, H + .003), (W - .04, D - .04, .006), 'Glass', .001)
    box('Side panel', (-W / 2 + .015, 0, (H - .03) / 2), (.03, D - .02, H - .03), 'SteelGrey', .004)
    box('Pedestal', (W / 2 - .2, 0, (H - .03) / 2), (.4, D - .02, H - .03), 'SteelGrey', .004)
    for z, h in ((.63, .13), (.47, .15), (.21, .3)):
        box('Drawer', (W / 2 - .2, -D / 2 + .004, z), (.37, .012, h), 'SteelGrey', .003)
        box('Pull', (W / 2 - .2, -D / 2 - .004, z + h / 2 - .03), (.14, .01, .012), 'Chrome', .003)
    box('Modesty panel', (-.1, D / 2 - .02, .45), (W - .45, .01, .5), 'SteelGrey', .002)
    monitor(-.1, .2, H + .006)
    keyboard(-.12, -.13, H + .006)
    T = H + .006
    # Cables: monitor and phone leads drop through the gap behind the glass top.
    tube('Cable', [(-.1, .25, T + .08), (-.1, .31, T + .03), (-.05, .33, T - .02), (-.05, .33, .05), (.1, .3, .005)], .004, 'CableBlack', .03, 6)
    tube('Cable', [(.12, -.06, T + .008), (.2, .05, T + .008), (.3, .3, T + .008), (.32, .335, T - .03)], .002, 'CableBlack', .02, 6)
    rnd = random.Random(variant)
    if variant != 'C':
        box('Desk phone', (.38, .16, T + .024), (.18, .2, .045), 'PlasticGrey', .01, 3)
        box('Desk phone', (.33, .16, T + .054), (.05, .19, .03), 'PlasticBlack', .012, 3)
        tube('Cable', [(.42, .26, T + .02), (.45, .31, T + .005), (.45, .335, T - .03)], .002, 'CableBlack', .02, 6)
    for i, c in enumerate(('BinderBlue', 'BinderRed', 'BinderGreen')[:3 if variant != 'B' else 1]):
        box('Folder', (.4, -.05, T + .013 + i * .026), (.24, .32, .025), c, .004, 2, (0, 0, rnd.uniform(-.12, .12)))
    for k in range(rnd.randint(1, 6) if variant == 'C' else 1):
        box('Papers', (-.42 + rnd.uniform(-.02, .02), .06, T + .006 + k * .004), (.21, .297, .003), 'Paper', 0, 1, (0, 0, rnd.uniform(-.1, .1)))
    cyl('Pen cup', (.5, .27, T), (.5, .27, T + .105), .035, 'PlasticBlack', 16)
    for dx in (-.01, .012): cyl('Pen', (.5 + dx, .27, T + .05), (.5 + dx * 2, .27 + dx, T + .16), .004, 'BinderBlue', 6)
    if variant == 'B':
        mug(.28, -.22, T, 'Ceramic')
        for k, z in enumerate((T + .004, T + .075)):  # two-tier document tray
            box('Tray', (-.42, .12, z + .02), (.26, .34, .006), 'PlasticBlack', .002)
            for s in (-1, 1): box('Tray', (-.42 + s * .128, .12, z + .035), (.006, .34, .07), 'PlasticBlack', .002)
            box('Tray papers', (-.42, .12, z + .03), (.21, .297, .008 + k * .01), 'Paper', 0)
    if variant == 'C':
        bottle(.27, -.2, T)
        for k in range(4):
            box('Paper pile', (-.2 + k * .004, .22, T + .03 + k * .028), (.23, .31, .026), 'Paper' if k % 2 else 'BinderYellow', .002, 2, (0, 0, rnd.uniform(-.15, .15)))
    finish(prop, keep=('Screen',))


def mug(x, y, z, mat):
    cyl('Mug', (x, y, z), (x, y, z + .095), .04, mat, 20)
    cyl('Coffee', (x, y, z + .08), (x, y, z + .083), .036, 'WoodVeneer', 16)
    tube('Mug handle', [(x + .04, y, z + .075), (x + .07, y, z + .07), (x + .07, y, z + .03), (x + .04, y, z + .025)], .007, mat, .015, 6)


def bottle(x, y, z, h=.23):
    cyl('Bottle', (x, y, z), (x, y, z + h * .8), .035, 'BottleBlue', 16)
    cyl('Bottle', (x, y, z + h * .8), (x, y, z + h * .92), .035, 'BottleBlue', 16, .015)
    cyl('Cap', (x, y, z + h * .92), (x, y, z + h), .016, 'PlasticBlue', 12)
    cyl('Label', (x, y, z + h * .35), (x, y, z + h * .6), .0355, 'Paper', 16)

# --- Office chair (fabric) on a five-star base with castors.
def office_chair(prop, fabric):
    if meshy_part('WornOfficeChair'): finish(prop); return
    for i in range(5):
        a = math.radians(90 + i * 72); dx, dy = math.cos(a), math.sin(a)
        box('Base', (dx * .15, dy * .15, .07), (.3, .045, .035), 'PlasticBlack', .01, 2, (0, 0, a))
        cyl('Castor', (dx * .29 - dy * .012, dy * .29 + dx * .012, .032), (dx * .29 + dy * .012, dy * .29 - dx * .012, .032), .03, 'PlasticBlack', 12)
        box('Castor fork', (dx * .29, dy * .29, .07), (.03, .04, .03), 'PlasticBlack', .006)
    cyl('Gas lift', (0, 0, .09), (0, 0, .25), .03, 'PlasticBlack', 16)
    cyl('Gas lift', (0, 0, .25), (0, 0, .39), .022, 'Chrome', 16)
    box('Mechanism', (0, 0, .4), (.24, .24, .035), 'SteelBlack', .006)
    box('Seat', (0, .02, .45), (.48, .46, .075), fabric, .03, 4)
    box('Seat shell', (0, .02, .412), (.46, .44, .01), 'PlasticBlack', .004)
    tube('Back bar', [(0, -.04, .405), (0, -.25, .405), (0, -.27, .62)], .018, 'SteelBlack', .05)
    box('Back', (0, -.28, .8), (.45, .06, .48), fabric, .028, 4, (math.radians(-8), 0, 0))
    box('Back shell', (0, -.305, .8), (.43, .012, .46), 'PlasticBlack', .006, 2, (math.radians(-8), 0, 0))
    for x in (-.27, .27):
        tube('Armrest', [(x * .8, .08, .41), (x, .08, .45), (x, .06, .63)], .012, 'PlasticBlack', .05)
        box('Arm pad', (x, .03, .645), (.06, .24, .025), 'PlasticBlack', .01, 3)
    finish(prop)

# --- Computer-lab workstation: white laminate bench, steel frame, LCD, desktop tower, keyboard and mouse.
def lab_workstation():
    W, D, H = 1.2, .75, .75
    box('Bench top', (0, 0, H - .0125), (W, D, .025), 'LaminateWhite', .003)
    box('Bench edge', (0, 0, H - .0125), (W + .003, D + .003, .02), 'PlasticGrey', .002)
    for x in (-W / 2 + .03, W / 2 - .03):
        for y in (-D / 2 + .05, D / 2 - .05): box('Leg', (x, y, (H - .025) / 2), (.04, .04, H - .025), 'SteelGrey', .004)
        box('Foot rail', (x, 0, .05), (.035, D - .1, .03), 'SteelGrey', .003)
        box('Top rail', (x, 0, H - .05), (.03, D - .1, .03), 'SteelGrey', .003)
    box('Modesty panel', (0, D / 2 - .05, .47), (W - .1, .008, .42), 'SteelGrey', .002)
    box('Cable tray', (0, D / 2 - .12, H - .1), (W - .2, .1, .05), 'SteelGrey', .002)
    monitor(-.12, .16, H)
    keyboard(-.14, -.17, H)
    tx, ty = .4, .08
    box('Tower', (tx, ty, H + .21), (.19, .42, .42), 'PlasticBlack', .006)
    box('Tower front', (tx, ty - .212, H + .21), (.17, .006, .4), 'PlasticGrey', .002)
    box('Asset sticker', (tx + .096, ty - .05, H + .3), (.002, .09, .05), 'Paper', 0)
    box('Asset sticker', (tx + .096, ty + .1, H + .33), (.002, .06, .015), 'BinderYellow', 0)
    cyl('Power button', (tx, ty - .214, H + .37), (tx, ty - .218, H + .37), .008, 'LedGreen', 10)
    # Power strip in the cable tray with the monitor, tower and keyboard leads running into it.
    box('Power strip', (0, D / 2 - .12, H - .07), (.34, .055, .04), 'PlasticWhite', .006)
    for k in range(4): box('Socket', (-.12 + k * .08, D / 2 - .12, H - .049), (.035, .03, .003), 'PlasticGrey', 0)
    tube('Cable', [(-.12, .2, H + .09), (-.12, .3, H + .03), (-.12, .3, H - .02), (-.12, D / 2 - .12, H - .045)], .004, 'CableBlack', .03, 6)
    tube('Cable', [(tx, ty + .21, H + .06), (tx, .3, H + .02), (.04, .3, H - .02), (.04, D / 2 - .12, H - .045)], .005, 'CableBlack', .03, 6)
    tube('Cable', [(-.14, -.1, H + .01), (.05, -.02, H + .004), (.29, .02, H + .004), (tx - .095, ty, H + .05)], .0022, 'CableBlack', .02, 6)
    tube('Cable', [(.16, D / 2 - .12, H - .05), (.25, D / 2 - .1, H - .15), (.3, D / 2 - .06, .3), (.35, D / 2 - .05, .005)], .005, 'CableBlack', .05, 6)
    finish('LabWorkstation', keep=('Screen',))

# --- 42U network rack: black frame, tinted glass door, servers with status LEDs, patch panel and cabling.
def server_rack():
    W, D, H = .6, 1.0, 2.0
    for x in (-W / 2 + .02, W / 2 - .02):
        for y in (-D / 2 + .02, D / 2 - .02): box('Post', (x, y, H / 2), (.04, .04, H), 'SteelBlack', .004)
    for z in (.05, H - .02): box('Frame', (0, 0, z), (W, D, .04 if z > 1 else .1), 'SteelBlack', .004)
    for x in (-W / 2 + .004, W / 2 - .004): box('Side panel', (x, 0, H / 2), (.008, D - .06, H - .14), 'SteelBlack', .002)
    box('Rear door', (0, -D / 2 + .004, H / 2), (W - .06, .008, H - .14), 'SteelBlack', .002)
    for x in (-.12, .12): cyl('Roof fan', (x, 0, H), (x, 0, H + .006), .06, 'PlasticBlack', 16)
    rng = random.Random(4); z = .14
    while z < H - .25:
        u = rng.choice((1, 1, 2, 2, 3)); h = u * .0445
        if rng.random() < .15: z += .0445; continue
        box('Server', (0, 0, z + h / 2), (.48, .72, h - .004), 'SteelGrey' if rng.random() < .5 else 'SteelBlack', .002)
        fy = .36 + .01
        box('Bezel', (0, fy, z + h / 2), (.48, .012, h - .006), 'PlasticBlack', .002)
        for b in range(rng.choice((2, 4, 6))):
            box('Drive bay', (-.2 + b * .055, fy + .008, z + h / 2), (.045, .004, min(.03, h - .014)), 'PlasticGrey', 0)
        for k in range(rng.randint(2, 4)):
            box('LEDs', (.16 + k * .016, fy + .009, z + h - .012), (.006, .003, .006), 'LedAmber' if rng.random() < .2 else 'LedGreen', 0)
        z += h + .002
    pz = H - .2
    box('Patch panel', (0, .37, pz), (.48, .02, .044), 'SteelBlack', .002)
    for k in range(24): box('Port', (-.21 + k * .0183, .382, pz), (.012, .004, .012), 'PlasticBlack', 0)
    for k in range(10):
        x = -.2 + k * .04; c = 'CableBlue' if k % 3 else 'CableYellow'
        tube('Cable', [(x, .385, pz), (x, .43, pz - .02), (x * .3 + .25, .43, pz - .08), (.26, .3, pz - .1)], .0035, c, .03, 6)
    for z in (.075, H - .075): box('Door frame', (0, D / 2 - .01, z), (W - .02, .02, .05), 'SteelBlack', .003)
    for x in (-W / 2 + .035, W / 2 - .035): box('Door frame', (x, D / 2 - .01, H / 2), (.05, .02, H - .1), 'SteelBlack', .003)
    box('Door glass', (0, D / 2 - .005, H / 2), (W - .1, .006, H - .2), 'GlassDark', .001)
    box('Handle', (W / 2 - .06, D / 2 + .012, 1.05), (.02, .02, .18), 'Chrome', .004)
    for x in (-W / 2 + .04, W / 2 - .04):
        for y in (-D / 2 + .04, D / 2 - .04): cyl('Foot', (x, y, 0), (x, y, .03), .02, 'PlasticBlack')
    finish('ServerRack', keep=('LEDs',))

# --- Wall-mounted network cabinet with patch panel and switch: the interactive recovery console.
def network_cabinet():
    W, D, H = .6, .45, .6
    box('Cabinet', (0, D / 2, H / 2), (W, D, H), 'SteelBlack', .004)
    box('Door glass', (0, D + .003, H / 2), (W - .08, .006, H - .08), 'GlassDark', .001)
    box('Door frame', (0, D + .001, H / 2), (W, .006, H), 'SteelBlack', .002)
    box('Lock', (W / 2 - .04, D + .01, H / 2), (.02, .012, .06), 'Chrome', .003)
    for i, z in enumerate((.45, .36, .25)):
        box('Unit', (0, D - .03, z), (.48, .02, .04), 'SteelGrey' if i == 1 else 'PlasticBlack', .002)
        for k in range(16): box('Port', (-.2 + k * .025, D - .019, z), (.016, .003, .014), 'PlasticBlack', 0)
    for k in range(12): box('LEDs', (-.2 + k * .025, D - .018, .372), (.005, .003, .005), 'LedGreen' if k % 5 else 'LedAmber', 0)
    for k in range(8):
        x = -.19 + k * .05
        tube('Cable', [(x, D - .02, .45), (x, D - .06, .42), (x + .02, D - .06, .38), (x + .01, D - .02, .36)], .003, 'CableBlue' if k % 2 else 'CableYellow', .015, 6)
    box('Display', (0, D - .03, .14), (.3, .02, .14), 'PlasticBlack', .003)
    box('Screen', (0, D - .019, .14), (.27, .002, .11), 'Screen', 0)
    finish('NetworkCabinet', keep=('LEDs', 'Screen'))

# --- Steel low cabinet with sliding glass doors and binders (Thai office storage).
def low_cabinet():
    W, D, H = 1.0, .45, .9
    box('Body', (0, 0, H / 2 + .02), (W, D, H - .04), 'SteelCream', .004)
    box('Plinth', (0, 0, .015), (W - .04, D - .04, .03), 'SteelBlack', .002)
    box('Interior', (0, .02, .62), (W - .04, D - .02, .5), 'SteelBlack', 0)
    box('Shelf', (0, .02, .62), (W - .05, D - .05, .012), 'SteelCream', .002)
    rng = random.Random(9); x = -W / 2 + .05
    while x < W / 2 - .08:
        t = rng.uniform(.035, .07); c = rng.choice(('BinderBlue', 'BinderRed', 'BinderGreen', 'BinderYellow', 'BinderBlue'))
        box('Binder', (x + t / 2, 0, .76), (t - .004, .28, .26), c, .004); x += t
    for i, x in enumerate((-.24, .24)):
        box('Glass door', (x, D / 2 - .01 - i * .015, .62), (.5, .006, .48), 'Glass', .001)
    for z in (.37, .87): box('Track', (0, D / 2 - .015, z), (W - .02, .03, .014), 'Aluminium', .002)
    for x in (-.25, .25):
        box('Lower door', (x, D / 2 + .003, .2), (.49, .01, .32), 'SteelCream', .003)
        box('Pull', (x + (.18 if x < 0 else -.18), D / 2 + .012, .3), (.012, .012, .08), 'Chrome', .003)
    finish('LowCabinet')

# --- Grey steel shelving full of ring binders, box files and paper.
def bookshelf():
    W, D, H = 1.2, .45, 2.0
    for x in (-W / 2 + .015, W / 2 - .015):
        for y in (-D / 2 + .015, D / 2 - .015):
            box('Angle post', (x, y, H / 2), (.03, .03, H), 'SteelGrey', .002)
    shelves = (.04, .45, .85, 1.25, 1.65, 1.98)
    for z in shelves: box('Shelf', (0, 0, z), (W, D, .02), 'SteelGrey', .002)
    box('Back brace', (0, -D / 2 + .01, H / 2), (W - .04, .004, H - .1), 'SteelGrey', 0)
    rng = random.Random(11)
    for z in shelves[:-1]:
        x = -W / 2 + .04
        while x < W / 2 - .1:
            kind = rng.random()
            if kind < .65:
                t = rng.uniform(.04, .075); h = rng.uniform(.28, .32)
                box('Binder', (x + t / 2, .02, z + .01 + h / 2), (t - .004, .29, h), rng.choice(('BinderBlue', 'BinderRed', 'BinderGreen', 'BinderYellow', 'BinderBlue', 'BinderBlue')), .004)
                box('Label', (x + t / 2, .166, z + .01 + h * .65), (t * .6, .002, .07), 'Paper', 0)
                x += t
            elif kind < .85:
                box('Box file', (x + .05, .0, z + .13), (.09, .32, .24), 'SteelCream', .004); x += .1
            else:
                for k in range(rng.randint(3, 8)):
                    box('Paper stack', (x + .12, -.02, z + .015 + k * .012), (.21, .297, .011), 'Paper', .001)
                x += .25
    finish('Bookshelf')

# --- Wall-mounted whiteboard with aluminium frame, tray, markers and eraser. Origin: wall plane, board centre.
def whiteboard(prop, W):
    Hh = 1.2
    box('Board', (0, .01, 0), (W, .015, Hh), 'Whiteboard', .001)
    for z in (-Hh / 2, Hh / 2): box('Frame', (0, .015, z), (W + .02, .025, .025), 'Aluminium', .006)
    for x in (-W / 2, W / 2): box('Frame', (x, .015, 0), (.025, .025, Hh + .02), 'Aluminium', .006)
    box('Tray', (0, .05, -Hh / 2 - .03), (W * .7, .08, .02), 'Aluminium', .004)
    box('Tray lip', (0, .088, -Hh / 2 - .015), (W * .7, .006, .03), 'Aluminium', .002)
    for i, c in enumerate(('BinderBlue', 'BinderRed', 'PlasticBlack')):
        x = -W * .2 + i * .14
        cyl('Marker', (x - .06, .05, -Hh / 2 - .009), (x + .06, .05, -Hh / 2 - .009), .009, 'PlasticWhite', 10)
        cyl('Marker', (x + .06, .05, -Hh / 2 - .009), (x + .08, .05, -Hh / 2 - .009), .0095, c, 10)
    box('Eraser', (W * .15, .05, -Hh / 2 - .002), (.14, .05, .035), 'PlasticBlack', .006)
    box('Eraser felt', (W * .15, .05, -Hh / 2 - .018), (.135, .045, .006), 'FabricCharcoal', .002)
    finish(prop)

# --- Classroom door leaf: dark timber veneer, vision panel, lever handles, kick plates, hinges. Origin: leaf centre.
def class_door():
    W, H, T = 1.19, 2.19, .045  # fills the 1.2 x 2.2 m lined opening with a 5 mm clearance
    gw, gh, gz = .36, .62, .5
    # Leaf built as four rails/stiles around the vision panel so the glass is genuinely see-through.
    box('Leaf', (0, 0, (-H / 2 + gz - gh / 2) / 2), (W, T, gz - gh / 2 + H / 2), 'WoodVeneer', .004)
    top = gz + gh / 2
    box('Leaf', (0, 0, (top + H / 2) / 2), (W, T, H / 2 - top), 'WoodVeneer', .004)
    sw = (W - gw) / 2
    for x in (-W / 2 + sw / 2, W / 2 - sw / 2): box('Leaf', (x, 0, gz), (sw, T, gh), 'WoodVeneer', .002)
    for z in (gz - gh / 2, gz + gh / 2): box('Bead', (0, 0, z), (gw + .04, T + .012, .02), 'WoodVeneer', .003)
    for x in (-gw / 2, gw / 2): box('Bead', (x, 0, gz), (.02, T + .012, gh + .04), 'WoodVeneer', .003)
    box('Door glass', (0, 0, gz), (gw, .006, gh), 'Glass', 0)
    for s in (-1, 1):
        box('Kick plate', (0, s * (T / 2 + .001), -H / 2 + .1), (W - .04, .002, .2), 'Aluminium', .001)
        box('Rose', (-.45, s * (T / 2 + .006), -.075), (.05, .012, .17), 'Chrome', .004)
        tube('Lever', [(-.45, s * (T / 2 + .01), -.03), (-.45, s * (T / 2 + .06), -.03), (-.33, s * (T / 2 + .06), -.03)], .009, 'Chrome', .02)
    for z in (-.85, 0, .85): cyl('Hinge', (W / 2, 0, z - .06), (W / 2, 0, z + .06), .01, 'Chrome', 10)
    finish('ClassDoor', keep=('Door glass',), body_name='Lower panel')

# --- Smartphone. Stands in the XZ plane with the screen towards +Y (Unity -Z), origin at its centre.
def phone():
    """A few years old: navy metal body in a clear case gone yellow, two-lens camera bump, cracked lock screen (Print_Phone_Lock)."""
    o = slab('Body', rounded_rect(.072, .152, .009, 5), -.0038, .0038, 'PhoneNavy', .0015)
    o.data.transform(Matrix.Rotation(math.radians(-90), 4, 'X'))
    c = slab('Case', rounded_rect(.0765, .1565, .011, 5), -.0052, .0039, 'CaseClear', .0012)  # open front: the case wraps the back and sides only
    c.data.transform(Matrix.Rotation(math.radians(-90), 4, 'X'))
    box('Bezel', (0, .0043, 0), (.0705, .0008, .1505), 'PlasticBlack', 0)
    printed('Screen', 'Phone_Lock', (0, .0049, 0), .068, .146)
    bump = slab('Camera bump', rounded_rect(.028, .036, .006, 4, 0, 0), 0, .0018, 'PhoneNavy', .0006)
    bump.data.transform(Matrix.Translation((-.019, -.0038, .053)) @ Matrix.Rotation(math.radians(90), 4, 'X'))
    for z in (.061, .046):
        cyl('Lens', (-.023, -.0056, z), (-.023, -.0068, z), .0058, 'PlasticBlack', 16)
        cyl('Lens glass', (-.023, -.0068, z), (-.023, -.0070, z), .0042, 'GlassDark', 16)
    cyl('Flash', (-.011, -.0056, .061), (-.011, -.0062, .061), .0022, 'Jasmine', 10)
    for z in (.035, .02): box('Volume key', (-.0385, 0, z), (.0012, .0035, .011), 'PhoneNavy', .0004)
    box('Power key', (.0385, 0, .03), (.0012, .0035, .016), 'PhoneNavy', .0004)
    finish('Phone', keep=('Screen',), body_name='Handset')

# --- Thai wall fan (16 in): bracket on the wall, motor head tilted down into the room, wire guard, pull cords. Origin: wall plane.
def wall_fan():
    box('Bracket', (0, .02, 0), (.09, .04, .14), 'PlasticWhite', .01)
    cyl('Arm', (0, .04, 0), (0, .12, -.03), .016, 'PlasticWhite', 12)
    head = []
    head.append(cyl('Motor', (0, .12, -.03), (0, .27, -.03), .065, 'PlasticWhite', 20, .055))
    head.append(cyl('Hub', (0, .27, -.03), (0, .31, -.03), .035, 'PlasticGrey', 16, .02))
    for i in range(3):
        a = math.radians(i * 120 + 15)
        head.append(box('Blade', (.1, .305, -.03), (.17, .004, .08), 'BottleBlue', .02, 3, (0, 0, 0)))
        head[-1].data.transform(Matrix.Translation((0, .305, -.03)) @ Matrix.Rotation(a, 4, 'Y') @ Matrix.Translation((0, -.305, .03)))
    for y in (.285, .335):
        for r in (.07, .14, .2):
            ring = [(math.cos(2 * math.pi * k / 24) * r, y, -.03 + math.sin(2 * math.pi * k / 24) * r) for k in range(25)]
            head.append(tube('Guard', ring, .0016, 'PlasticWhite', 0, 4))
    for k in range(16):
        a = 2 * math.pi * k / 16
        head.append(tube('Guard', [(0, .3, -.03), (math.cos(a) * .2, .285 + .025, -.03 + math.sin(a) * .2)], .0014, 'PlasticWhite', 0, 4))
    head.append(cyl('Badge', (0, .336, -.03), (0, .34, -.03), .03, 'BottleBlue', 16))
    for o in head:  # aimed down and slightly sideways, as they always end up
        o.data.transform(Matrix.Translation((0, .12, -.03)) @ Matrix.Rotation(math.radians(-22), 4, 'X') @ Matrix.Rotation(math.radians(14), 4, 'Z') @ Matrix.Translation((0, -.12, .03)))
    for x, col in ((-.025, 'PlasticWhite'), (.025, 'PlasticWhite')):
        tube('Pull cord', [(x, .2, -.09), (x + .01, .21, -.55)], .0012, 'Rubber', 0, 4)
        cyl('Cord bob', (x + .01, .21, -.55), (x + .01, .21, -.6), .006, col, 8)
    finish('WallFan')

# --- Plastic stool (the red one every Thai building has a few of). Origin: floor.
def plastic_stool(prop, mat):
    """One moulded piece: a splayed, hollow square body with a big arched cut-out in each side, and a seat with a hand hole."""
    if meshy_part('FadedStool', colour='Blue' if mat == 'PlasticBlue' else None): finish(prop); return
    # Real proportions (the common 45 cm Thai stool): 36 cm square at the floor, 29 cm under the seat, openings 20 cm wide
    # and 30 cm high, so the corner legs are broad and the skirt under the seat is a deep band.
    bm = bmesh.new(); bmesh.ops.create_cone(bm, cap_ends=False, cap_tris=False, segments=4, radius1=.255, radius2=.205, depth=.43)
    bmesh.ops.rotate(bm, verts=bm.verts, cent=(0, 0, 0), matrix=Matrix.Rotation(math.radians(45), 3, 'Z'))
    bmesh.ops.translate(bm, vec=(0, 0, .215), verts=bm.verts)
    me = bpy.data.meshes.new('Body'); bm.to_mesh(me); bm.free(); body = link('Body', me, mat)
    s = body.modifiers.new('solid', 'SOLIDIFY'); s.thickness = .007; s.offset = -1
    cutters = []
    for a in range(4):  # round-topped opening on every side leaves four corner legs and a skirt under the seat
        r = math.radians(a * 90)
        c = cyl('Cut', (math.cos(r) * -.3, math.sin(r) * -.3, .2), (math.cos(r) * .3, math.sin(r) * .3, .2), .1, mat, 24)
        k = box('Cut', (0, 0, .1), (.6 if a % 2 == 0 else .2, .2 if a % 2 == 0 else .6, .2), mat, 0)
        cutters += [c, k]
    for c in cutters:
        b = body.modifiers.new('cut', 'BOOLEAN'); b.operation = 'DIFFERENCE'; b.object = c; b.solver = 'EXACT'
    bv = body.modifiers.new('bevel', 'BEVEL'); bv.width = .003; bv.segments = 2; bv.limit_method = 'ANGLE'
    bake(body)
    for c in cutters: parts.remove(c); bpy.data.objects.remove(c, do_unlink=True)
    for p in body.data.polygons: p.use_smooth = False
    seat = slab('Seat', rounded_rect(.3, .3, .05, 6), .43, .45, mat, .005)
    slab('Seat rim', rounded_rect(.31, .31, .055, 6), .415, .435, mat, .003)
    slab('Skirt rib', rounded_rect(.305, .305, .05, 6), .33, .338, mat, .002)
    slab('Hand hole', rounded_rect(.09, .025, .012, 4), .4501, .4502, 'PlasticBlack', 0)
    for x, y in ((-.08, -.08), (.08, -.08), (-.08, .08), (.08, .08)): cyl('Drain hole', (x, y, .4501), (x, y, .4502), .009, 'PlasticBlack', 12)
    finish(prop)

# --- Thai grass broom (mai kwat dok ya) and a long-handled dustpan, leaning on a wall. Origin: floor at the wall.
def grass_broom():
    lean = math.radians(16)
    handle = [cyl('Handle', (0, 0, .32), (0, 0, 1.25), .013, 'Bamboo', 10)]
    handle.append(cyl('Binding', (0, 0, .25), (0, 0, .4), .024, 'PlasticRed', 12, .018))
    rng = random.Random(9)
    for k in range(70):  # the grass head fans out, flattened and worn on one side
        a = rng.uniform(-.75, .75); L = rng.uniform(.22, .3)
        handle.append(tube('Grass', [(rng.uniform(-.012, .012), rng.uniform(-.01, .01), .27), (math.sin(a) * .12 * L / .3, rng.uniform(-.03, .03), .27 - L * math.cos(a * .5))], .0018, 'Straw', 0, 4))
    for o in handle: o.data.transform(Matrix.Translation((0, .1, 0)) @ Matrix.Rotation(lean, 4, 'X'))
    pan = [box('Pan', (0, 0, .015), (.26, .2, .006), 'PlasticGreen', .004), box('Pan lip', (0, -.1, .045), (.26, .006, .06), 'PlasticGreen', .003)]
    for x in (-.13, .13): pan.append(box('Pan side', (x, -.03, .035), (.006, .15, .05), 'PlasticGreen', .003))
    pan.append(cyl('Pan handle', (0, -.1, .07), (0, -.1, .82), .011, 'PlasticGreen', 10))
    for o in pan: o.data.transform(Matrix.Translation((.32, .12, 0)) @ Matrix.Rotation(math.radians(8), 4, 'X'))
    finish('GrassBroom')

# --- Stainless drinking-water trough with push taps (corridor drinking point). Origin: wall plane, floor.
def water_cooler():
    W = 1.2
    box('Cabinet', (0, .22, .42), (W, .44, .84), 'Stainless', .006)
    box('Trough', (0, .25, .87), (W + .02, .5, .06), 'Stainless', .008)
    box('Trough well', (0, .27, .885), (W - .06, .4, .03), 'SteelBlack', .002)
    box('Splash back', (0, .02, 1.05), (W, .04, .36), 'Stainless', .006)
    for i in range(4):
        x = -W / 2 + .15 + i * .3
        cyl('Tap body', (x, .04, 1.0), (x, .14, 1.0), .016, 'Chrome', 12)
        cyl('Tap nozzle', (x, .14, 1.0), (x, .14, .95), .008, 'Chrome', 10)
        box('Push button', (x, .1, 1.025), (.03, .03, .012), 'BinderBlue', .004)
    for x in (-.4, .4): box('Kick plate', (x, .44, .04), (.35, .004, .08), 'Rubber', .002)
    # Louvred vent, panel seams, screws, drain grille in the trough and the cord to the wall: the small parts that sell it.
    for k in range(7): box('Vent slat', (0, .443, .22 + k * .025), (.4, .006, .008), 'SteelBlack', .001)
    for x in (-W / 6, W / 6): box('Panel seam', (x, .4405, .42), (.003, .002, .8), 'SteelBlack', 0)
    for x in (-W / 2 + .03, W / 2 - .03):
        for z in (.05, .8): cyl('Screw', (x, .44, z), (x, .444, z), .005, 'Chrome', 8)
    for k in range(-9, 10): box('Grille', (k * .055, .27, .9), (.008, .36, .006), 'Stainless', .001)
    box('Spec plate', (W / 2 - .12, .4415, .7), (.12, .002, .07), 'Aluminium', .001)
    tube('Cord', [(-W / 2 + .05, .02, .1), (-W / 2 - .05, .01, .05), (-W / 2 - .25, .01, .006), (-W / 2 - .45, .006, .3)], .004, 'CableBlack', .05)
    finish('WaterCooler')

# --- Power strip on the floor with a cable run back to the wall and a phone charger left plugged in. Origin: floor at the wall.
def power_strip():
    box('Strip', (.35, .45, .02), (.28, .06, .035), 'PlasticWhite', .008)
    for i in range(4): box('Socket', (.25 + i * .065, .45, .038), (.035, .035, .002), 'PlasticGrey', .001)
    box('Switch', (.47, .45, .039), (.018, .025, .006), 'InkRed', .002)
    tube('Cable', [(.21, .45, .015), (.05, .42, .006), (-.1, .3, .006), (-.12, .08, .006), (-.12, .012, .25)], .004, 'PlasticWhite', .06)
    box('Plug', (-.12, .02, .27), (.04, .03, .05), 'PlasticWhite', .004)
    box('Charger', (.315, .45, .055), (.03, .03, .035), 'PlasticWhite', .004)
    tube('Charger lead', [(.315, .465, .07), (.32, .55, .006), (.6, .62, .006), (.75, .5, .006)], .0018, 'PlasticWhite', .05)
    finish('PowerStrip')

# --- A pair of flip-flops kicked off outside a door. Origin: floor.
def sandals(prop, mat):
    for side, (x, y, rot) in enumerate(((-.06, 0, .12), (.07, .05, -.25))):
        objs = [slab('Sole', [(math.cos(2 * math.pi * k / 20) * (.045 if math.sin(2 * math.pi * k / 20) < .2 else .05), math.sin(2 * math.pi * k / 20) * .13) for k in range(20)], 0, .018, mat, .004)]
        objs.append(slab('Footbed', [(math.cos(2 * math.pi * k / 20) * .04, math.sin(2 * math.pi * k / 20) * .12) for k in range(20)], .018, .02, 'SandalWhite', 0))
        objs.append(tube('Strap', [(-.042, -.01, .02), (0, .07, .045), (.042, -.01, .02)], .006, mat, .03, 6))
        objs.append(tube('Toe post', [(0, .07, .045), (0, .085, .02)], .004, mat, 0, 6))
        for o in objs: o.data.transform(Matrix.Translation((x, y, 0)) @ Matrix.Rotation(rot, 4, 'Z'))
    finish(prop)

# --- Office shrine shelf (hing phra): red-lacquered shelf high on the wall, yellow cloth, a small gilt seated figure,
#     garlands, two vases and an incense pot. Origin: wall plane at shelf height.
def shrine_shelf():
    box('Shelf', (0, .16, 0), (.6, .32, .03), 'WoodRed', .006)
    box('Apron', (0, .315, -.04), (.6, .02, .08), 'WoodRed', .004)
    for x in (-.25, .25): box('Bracket', (x, .1, -.1), (.03, .2, .17), 'WoodRed', .004)
    box('Cloth', (0, .17, .016), (.5, .28, .004), 'ClothYellow', .002)
    box('Cloth fall', (0, .322, -.035), (.42, .004, .07), 'ClothYellow', .002)
    # Seated Buddha statuette in meditation on a lotus base, the usual small brass image of an office shrine.
    def blob(name, c, r, mat='Gilt', seg=16):
        o = sphere(name, (0, 0, 0), 1, mat, seg); o.data.transform(Matrix.Translation(Vector(c)) @ Matrix.Diagonal((*r, 1))); return o
    cx, cy = 0, .14
    box('Plinth', (cx, cy, .03), (.18, .13, .03), 'WoodRed', .004)
    # The statue (lotus base included) stands on the plinth top. The Meshy statue (worn gilt, own textures) wins, then
    # ArtSource/Handmade/BuddhaSeated.glb, then the scripted blobs below.
    if not meshy_part('BuddhaMeshy', (cx, cy, .045)) and not handmade_part('BuddhaSeated', (cx, cy, .045)):
        cyl('Lotus', (cx, cy, .045), (cx, cy, .06), .05, 'Gilt', 20, .056)
        for k in range(12):
            a = 2 * math.pi * k / 12
            blob('Petal', (cx + math.cos(a) * .05, cy + math.sin(a) * .04, .056), (.014, .009, .012), seg=10)
        blob('Legs', (cx, cy + .004, .075), (.056, .034, .017))
        blob('Knees', (cx, cy + .022, .074), (.06, .016, .014))
        blob('Torso', (cx, cy - .004, .112), (.03, .021, .04))
        blob('Shoulders', (cx, cy - .004, .14), (.037, .02, .013))
        blob('Robe fold', (cx - .012, cy + .012, .12), (.016, .008, .03))
        blob('Hands', (cx, cy + .024, .088), (.019, .011, .007))
        cyl('Neck', (cx, cy - .004, .148), (cx, cy - .004, .16), .009, 'Gilt', 10)
        blob('Head', (cx, cy - .003, .172), (.016, .017, .02))
        for s in (-1, 1): blob('Ear', (cx + s * .016, cy - .004, .168), (.003, .006, .011), seg=8)
        blob('Ushnisha', (cx, cy - .004, .19), (.009, .009, .008), seg=10)
        cyl('Flame', (cx, cy - .004, .196), (cx, cy - .004, .214), .004, 'Gilt', 8, .0005)
    for x in (-.2, .2):
        cyl('Vase', (x, .2, .02), (x, .2, .1), .022, 'Ceramic', 14, .015)
        rng = random.Random(int(x * 100))
        for k in range(5): tube('Stem', [(x, .2, .09), (x + rng.uniform(-.04, .04), .2 + rng.uniform(-.03, .03), .17 + rng.uniform(0, .04))], .0018, 'LeafGreen', 0, 4)
    # A pair of small electric lotus lamps (red bulb in a gilt lotus cup), always left on: the shrine's own glow at night.
    for x in (-.255, .255):
        cyl('Lamp foot', (x, .07, .015), (x, .07, .03), .022, 'Gilt', 12, .016)
        cyl('Lamp stem', (x, .07, .03), (x, .07, .075), .005, 'Gilt', 8)
        cyl('Lamp cup', (x, .07, .075), (x, .07, .1), .012, 'Gilt', 12, .024)
        sphere('Lamp bulb', (x, .07, .1), .013, 'LedRed', 10)
    cyl('Incense pot', (.11, .25, .02), (.11, .25, .06), .028, 'Gilt', 16, .032)
    for k in range(3): tube('Incense', [(.105 + k * .005, .25, .05), (.1 + k * .01, .245, .17)], .0012, 'IncenseRed', 0, 4)
    # Marigold and jasmine garlands (phuang malai) hung from the apron front. The Meshy garland (42 cm, flat loop in
    # its XZ plane, origin at the bottom of the tassel) hangs with its back on the apron; two copies, slightly
    # different in size and turn so they don't read as clones. Scripted bead loops below are the fallback.
    apron_front, top = .325, -.03
    hung = False
    for gx, s, yaw in ((-.2, .8, -6), (.2, .76, 5)):
        h, d = .42 * s, .099 * s
        hung = meshy_part('MarigoldGarland', (gx, apron_front + d / 2, top - h), yaw, s) or hung
    for gx in (() if hung else (-.2, .2)):
        rng = random.Random(int(gx * 50) + 7)
        pts = [(gx + math.cos(math.pi * k / 40) * .06, .33, -.04 - math.sin(math.pi * k / 40) * .16) for k in range(41)]
        tube('Garland string', pts, .002, 'Jasmine', 0, 4)
        for k in range(0, 41, 1):  # threaded flowers packed tight along a drooping loop, slightly uneven like a real garland
            px, py, pz = pts[k]
            sphere('Garland', (px + rng.uniform(-.002, .002), py + rng.uniform(-.003, .003), pz), .0105 + rng.uniform(-.002, .002),
                   'Jasmine' if k in (0, 1, 2, 38, 39, 40) or k % 9 == 4 else 'Marigold', 8)
        cyl('Tassel', (gx, .33, -.2), (gx, .33, -.26), .012, 'IncenseRed', 10, .004)
    finish('ShrineShelf')

# --- Ceiling fan (standard in Thai classrooms). Origin: ceiling attachment point; hangs downward.
def ceiling_fan():
    cyl('Canopy', (0, 0, -.05), (0, 0, 0), .07, 'PlasticWhite', 20, .05)
    cyl('Downrod', (0, 0, -.5), (0, 0, -.05), .012, 'PlasticWhite', 10)
    cyl('Motor', (0, 0, -.6), (0, 0, -.49), .12, 'PlasticWhite', 24, .1)
    cyl('Motor cap', (0, 0, -.64), (0, 0, -.6), .05, 'PlasticWhite', 16, .12)
    for i in range(3):
        a = math.radians(i * 120)
        box('Blade iron', (math.cos(a) * .17, math.sin(a) * .17, -.56), (.14, .03, .01), 'PlasticGrey', .003, 2, (0, 0, a))
        box('Blade', (math.cos(a) * .5, math.sin(a) * .5, -.555), (.6, .12, .006), 'PlasticWhite', .02, 3, (math.radians(10), 0, a))
    finish('CeilingFan', body_name='Fan')

# --- Split-type wall air conditioner. Origin: wall plane, unit centre.
def wall_ac():
    # A 12,000 BTU indoor unit: 77-89 x 20-23 x 29-35 cm (REFERENCE_BOARD #2). The refrigerant pipes leave
    # through the wall beside it inside a short white PVC trunking duct, the usual Thai install.
    W, D, H = .82, .215, .3
    box('Body', (0, D / 2, 0), (W, D, H), 'PlasticWhite', .03, 4)
    box('Front panel', (0, D + .002, .03), (W - .04, .004, .2), 'PlasticWhite', .004)
    box('Panel seam', (0, D + .001, -.072), (W - .05, .003, .004), 'PlasticGrey', 0)
    for i in range(7):  # intake slats along the top, seen from the far side of the room
        box('Intake slat', (0, .035 + i * .022, H / 2 + .0005), (W - .12, .009, .002), 'PlasticGrey', 0)
    box('Outlet', (0, D - .03, -H / 2 + .02), (W - .12, .06, .025), 'PlasticGrey', .004)
    box('Louver', (0, D - .01, -H / 2 + .005), (W - .14, .05, .006), 'PlasticWhite', .002)
    box('Display', (W / 2 - .12, D + .004, -.06), (.08, .003, .02), 'GlassDark', 0)
    box('Duct', (-W / 2 - .13, .033, -H / 2 + .06), (.26, .066, .075), 'PlasticWhite', .004)
    box('Duct cap', (-W / 2 - .265, .036, -H / 2 + .06), (.02, .072, .085), 'PlasticWhite', .004)
    box('Wall plate', (-W / 2 - .2, .002, -H / 2 + .06), (.12, .004, .12), 'PlasticWhite', .002)
    finish('WallAC', body_name='AirConditioner')

# --- Wall clock. Origin: wall plane.
def wall_clock():
    cyl('Rim', (0, 0, 0), (0, .045, 0), .155, 'PlasticBlack', 40)
    cyl('Face', (0, .045, 0), (0, .047, 0), .14, 'PlasticWhite', 40)
    for i in range(12):
        a = math.radians(i * 30); r = .12
        box('Tick', (math.sin(a) * r, .048, math.cos(a) * r), (.006, .002, .02 if i % 3 else .03), 'PlasticBlack', 0, 1, (0, a, 0))
    box('Hand', (.03, .05, .02), (.07, .002, .007), 'PlasticBlack', 0, 1, (0, math.radians(-30), 0))
    box('Hand', (-.01, .052, .045), (.004, .002, .1), 'PlasticBlack', 0, 1, (0, math.radians(15), 0))
    finish('WallClock', body_name='Clock')

# --- Corridor notice board: green felt, aluminium frame, pinned notices. Origin: wall plane, board centre.
def notice_board():
    W, H = 1.8, 1.0
    box('Felt', (0, .012, 0), (W, .02, H), 'FeltGreen', .001)
    for z in (-H / 2, H / 2): box('Frame', (0, .02, z), (W + .03, .03, .03), 'Aluminium', .006)
    for x in (-W / 2, W / 2): box('Frame', (x, .02, 0), (.03, .03, H + .03), 'Aluminium', .006)
    rng = random.Random(5)
    for i in range(9):
        x = -.72 + (i % 5) * .36 + rng.uniform(-.04, .04); z = .22 - (i // 5) * .42 + rng.uniform(-.04, .04)
        w, h = (.297, .21) if i in (3, 6) else (.21, .297)
        a = rng.uniform(-.06, .06)
        sheet = [box('Notice', (x, .023, z), (w, .002, h), 'Paper', 0, 1), printed('Notice face', f'Board_{i}', (x, .0242, z), w, h)]
        for o in sheet: o.data.transform(Matrix.Translation((x, 0, z)) @ Matrix.Rotation(a, 4, 'Y') @ Matrix.Translation((-x, 0, -z)))
        for px in ((0,) if rng.random() < .6 else (-w / 2 + .02, w / 2 - .02)):
            cyl('Pin', (x + px, .025, z + h / 2 - .02), (x + px, .034, z + h / 2 - .02), .006, rng.choice(('BinderRed', 'BinderBlue', 'BinderYellow')), 8)
    finish('NoticeBoard')


# --- Clutter and Thai signage -----------------------------------------------------------
def tilt(objs, angle, pivot):
    """Rotate already-built parts about the X axis through pivot (used for leaning panels)."""
    m = Matrix.Translation(Vector(pivot)) @ Matrix.Rotation(angle, 4, 'X') @ Matrix.Translation(-Vector(pivot))
    for o in objs: o.data.transform(m)


def backpack(prop, fabric):
    """Student backpack, standing. Origin at the bottom centre; front pocket towards +Y."""
    if meshy_part('StudentBackpack', colour='Grey' if fabric == 'BagGrey' else None): finish(prop); return
    box('Body', (0, 0, .21), (.3, .16, .42), fabric, .06, 4)
    box('Pocket', (0, .095, .14), (.24, .06, .2), fabric, .03, 3)
    box('Zip', (0, .126, .2), (.2, .004, .008), 'PlasticBlack', .001)
    tube('Zip', [(-.13, .0, .41), (0, .0, .425), (.13, .0, .41)], .004, 'PlasticBlack', .05, 6)
    cyl('Puller', (.1, .128, .2), (.1, .132, .16), .005, 'Chrome', 6)
    tube('Handle', [(-.04, -.03, .42), (-.03, -.03, .46), (.03, -.03, .46), (.04, -.03, .42)], .008, fabric, .02, 6)
    for x in (-.08, .08):
        tube('Strap', [(x, -.085, .38), (x * 1.2, -.11, .3), (x * 1.3, -.11, .14), (x * 1.4, -.085, .04)], .018, fabric, .06, 6)
    cyl('Bottle pocket', (.155, 0, .02), (.155, 0, .16), .045, fabric, 12)
    finish(prop)


def water_bottle():
    bottle(0, 0, 0)
    finish('WaterBottle')


def paper_sheets():
    rnd = random.Random(3)
    for k in range(4):
        box('Sheet', (rnd.uniform(-.03, .03), rnd.uniform(-.03, .03), .001 + k * .0012), (.21, .297, .001), 'Paper', 0, 1, (0, 0, rnd.uniform(-.35, .35)))
    finish('PaperSheets')


def snake_plant():
    if meshy_part('NeglectedPlant'): finish('SnakePlant'); return
    cyl('Pot', (0, 0, 0), (0, 0, .28), .11, 'PlasticWhite', 24, .15)
    cyl('Pot rim', (0, 0, .26), (0, 0, .3), .155, 'PlasticWhite', 24)
    cyl('Soil', (0, 0, .27), (0, 0, .285), .14, 'Soil', 20)
    rnd = random.Random(8)
    for i in range(11):
        h = rnd.uniform(.45, .8); w = rnd.uniform(.045, .07)
        outline = [(-w / 2, 0), (w / 2, 0), (w * .55, h * .5), (w * .3, h * .85), (0, h), (-w * .3, h * .85), (-w * .55, h * .5)]
        leaf = slab('Leaf', outline, -.003, .003, 'LeafGreen', 0)
        a = rnd.uniform(0, 2 * math.pi); lean = rnd.uniform(.04, .28); r = rnd.uniform(0, .06)
        leaf.data.transform(Matrix.Translation((math.cos(a) * r, math.sin(a) * r, .28)) @ Matrix.Rotation(a, 4, 'Z') @ Matrix.Rotation(lean, 4, 'X') @ Matrix.Rotation(math.pi / 2, 4, 'X') @ Matrix.Rotation(rnd.uniform(-.6, .6), 4, 'Y'))
    finish('SnakePlant')


def wall_calendar():
    """Hanging calendar, origin at the wall plane (front +Y)."""
    box('Sheet', (0, .004, 0), (.3, .004, .46), 'Paper', 0)
    for k in range(5): box('Torn page', (0, .0015, .232 - k * .002), (.3, .002, .004), 'Paper', 0)
    printed('Page', 'Calendar', (0, .0062, 0), .3, .46)
    cyl('Hook', (0, 0, .25), (0, .02, .25), .004, 'Chrome', 6)
    finish('WallCalendar')


def wet_floor_sign():
    """Yellow A-frame 'caution wet floor' sign. Origin on the floor, front towards +Y."""
    H, W, lean = .62, .3, math.radians(14)
    for side in (1, -1):
        start = len(parts)
        box('Panel', (0, 0, H / 2), (W, .012, H), 'SignYellow', .01, 3)
        printed('Print', 'WetFloor', (0, .0066, H / 2), W - .02, H - .02)
        panel = parts[start:]
        if side == -1:
            for o in panel: o.data.transform(Matrix.Rotation(math.pi, 4, 'Z'))
        tilt(panel, lean * side, (0, 0, H))
    box('Hinge', (0, 0, H - .01), (W * .9, .03, .03), 'SignYellow', .01)
    finish('WetFloorSign')


def room_plate():
    """Door plate (white acrylic); the face picture is swapped per room in Unity. Origin at the wall plane."""
    w, h = .36, .15
    box('Plate', (0, .004, 0), (w + .008, .008, h + .008), 'PlasticWhite', .002)
    printed('Face', 'Blank', (0, .0083, 0), w, h)
    for x in (-w / 2 + .012, w / 2 - .012): cyl('Screw', (x, .008, h / 2 - .01), (x, .0092, h / 2 - .01), .0035, 'Chrome', 8)
    finish('RoomPlate')


def flag_sign():
    """Double-sided room sign projecting into the corridor above a door. Origin at the wall plane, panel centre height."""
    w, h, t = .36, .15, .016
    box('Mount', (0, .006, .1), (.07, .012, .05), 'Aluminium', .002)
    box('Arm', (0, .25, h / 2 + .03), (.018, .5, .018), 'Aluminium', .003)
    box('Panel', (0, .3, 0), (t, w + .012, h + .012), 'PlasticWhite', .003)
    for y in (.17, .43): box('Hanger', (0, y, h / 2 + .015), (.006, .012, .03), 'Aluminium', 0)
    printed('Face', 'Blank', (t / 2 + .0006, .3, 0), w, h, '+x')
    printed('Face', 'Blank', (-t / 2 - .0006, .3, 0), w, h, '-x')
    finish('FlagSign')


def sign_board(prop, w, h, tex='Blank', face='PlasticWhite', edge='Aluminium', depth=.012):
    """Rigid sign with an aluminium edge; the picture faces +Y. Origin at the wall plane, board centre."""
    box('Board', (0, depth / 2, 0), (w, depth, h), face, .002)
    for z in (-h / 2, h / 2): box('Edge', (0, depth / 2 + .001, z), (w + .01, depth + .004, .01), edge, .002)
    for x in (-w / 2, w / 2): box('Edge', (x, depth / 2 + .001, 0), (.01, depth + .004, h + .01), edge, .002)
    printed('Face', tex, (0, depth + .0006, 0), w - .004, h - .004)
    finish(prop)


def exit_sign():
    """Illuminated exit box. Origin at the wall plane."""
    w, h = .36, .15
    box('Housing', (0, .03, 0), (w + .03, .06, h + .03), 'PlasticWhite', .006)
    printed('Face', 'Exit', (0, .0607, 0), w, h)
    finish('ExitSign')


def paper_sheet(tex, w, h, seed, taped=('tl', 'tr'), lift=.009, wave=.0012, folds=(), flat=False, nx=14, nz=20, tape=True, torn=()):
    """A real sheet of paper, not a card: a grid that bellies off the wall, lifts and curls at its untaped corners and
    keeps the ridges of the folds it came out of the envelope with. Printed face (+Y, UV 0..1) and a plain back face.
    torn = ((u0, u1, v), ...): strips torn off the bottom edge between u0 and u1, up to height v (picture fractions).
    Corners: tl tr bl br (as seen from the front). flat=True lays the same sheet on a desk instead (+Z up)."""
    corners = {'tl': (0, 1), 'tr': (1, 1), 'bl': (0, 0), 'br': (1, 0)}
    free = [corners[k] for k in corners if k not in taped]
    ph = random.Random(seed).random() * 6
    us = sorted({i / nx for i in range(nx + 1)} | {u for t in torn for u in t[:2]}); ws = sorted({j / nz for j in range(nz + 1)} | {t[2] for t in torn})
    nx, nz = len(us) - 1, len(ws) - 1

    def depth(u, v):
        y = wave * (1 + .6 * math.sin(u * 4.7 + ph) * math.sin(v * 3.3 + ph * .7) + .4 * math.sin(u * 9.1 + v * 6.7 + ph * 2))
        for cu, cv in free:
            d = max(0., 1 - math.hypot((u - cu) * w, (v - cv) * h) / (.42 * min(w, h)))
            y += lift * d * d * (1.4 if cv == 0 else 1)
        for k, f in enumerate(folds):
            y += .0016 * (1 if k % 2 == 0 else -.6) * max(0., 1 - abs(v - f) / .05) ** 2
        return .0005 + max(0., y)

    def build(name, mat, off, flip):
        vs, fs, uvs = [], [], []
        for j in range(nz + 1):
            for i in range(nx + 1):
                u, v = us[i], ws[j]
                vs.append((w / 2 - u * w, depth(u, v) + off, (v - .5) * h)); uvs.append((u, v))
        for j in range(nz):
            for i in range(nx):
                if any(u0 <= us[i] < u1 and ws[j] < v for u0, u1, v in torn): continue
                a = j * (nx + 1) + i; q = (a, a + 1, a + nx + 2, a + nx + 1)
                fs.append(q[::-1] if flip else q)
        me = bpy.data.meshes.new(name); me.from_pydata(vs, [], fs)
        uv = me.uv_layers.new(name='UVMap')
        for p in me.polygons:
            for li in p.loop_indices: uv.data[li].uv = uvs[me.loops[li].vertex_index]
        o = link(name, me, mat, smooth=True)
        if flat: o.data.transform(Matrix.Rotation(math.pi / 2, 4, 'X'))  # face up, top of the page away from the reader
        return o

    build('Face', 'Print_' + tex, .0002, False)
    build('Sheet', 'Paper', 0, True)
    if not tape: return
    # Clear tape over the corners that hold it.
    rng = random.Random(seed + 1)
    for k in taped:
        cu, cv = corners[k]; x = w / 2 - cu * w + (.009 if cu == 0 else -.009); z = (cv - .5) * h + (-.006 if cv == 1 else .006)
        box('Tape', (x, depth(cu, cv) + .0006, z), (.042, .0003, .017), 'Glass', 0, 1, (0, rng.uniform(.45, .75) * (1 if (cu == cv) else -1), 0))


def old_leaflet(prop, tex, seed, wall=False):
    """One of the owner's old leaflets as a sheet of its own: cut along the worn outline of the picture, creased in eighths where the
    picture shows the folds (each of the eight panels is its own mesh, so the creases stay sharp), corners curling, its bare back behind.
    Lying on a table (+Z up, top of the page towards +Y); wall=True: taped to a wall by its top corners."""
    w, h, outline = LEAFLET[tex]; vv = np.array([r[0] for r in outline])[::-1]; lo = np.array([r[1] for r in outline])[::-1]; hi = np.array([r[2] for r in outline])[::-1]
    rng = random.Random(seed); ph = rng.random() * 6; folds = (.25, .5, .75); up = [(-1) ** (k + seed) for k in range(3)]
    curl = {c: rng.uniform(.5, 1) for c in ((0, 0), (1, 0), (0, 1), (1, 1))}; taped = ((0, 1), (1, 1)) if wall else ()

    def depth(u, v):
        y = .0022 * (1 + .5 * math.sin(u * 5 + ph) * math.sin(v * 4 + ph))
        y += .0052 * max(0., 1 - abs(u - .5) / .5) ** 1.7 * (.75 + .25 * math.sin(v * 7 + ph))                         # opened out along the middle, never quite flat again
        for f, s in zip(folds, up): y += (.0034 if s > 0 else -.0016) * max(0., 1 - abs(v - f) / .125) ** 1.6
        for (cu, cv), g in curl.items():
            if (cu, cv) not in taped: y += .013 * g * max(0., 1 - math.hypot((u - cu) * w, (v - cv) * h) / .075) ** 2
        if wall: y = y * min(1, (1 - v) / .12 + .12) + .010 * (1 - v) ** 2 * (1 - v)                                    # held at the top, hanging free below
        return .0006 + max(0., y)

    def build(name, mat, off, flip):
        me = bpy.data.meshes.new(name); vs, fs, uvs = [], [], []
        for pj in range(4):
            for pi in range(2):
                n, m, k = 7, 6, len(vs)
                for j in range(m + 1):
                    v = (pj + j / m) / 4; v = min(max(v, vv[0]), vv[-1])
                    a, b = np.interp(v, vv, lo), np.interp(v, vv, hi)
                    for i in range(n + 1):
                        t = (pi + i / n) / 2; u = a + (.5 - a) * t * 2 if t <= .5 else .5 + (b - .5) * (t - .5) * 2
                        vs.append((w / 2 - u * w, depth(u, v) + off, (v - .5) * h)); uvs.append((1 - u if flip else u, v))
                for j in range(m):
                    for i in range(n): c = k + j * (n + 1) + i; q = (c, c + 1, c + n + 2, c + n + 1); fs.append(q[::-1] if flip else q)
        me.from_pydata(vs, [], fs); uv = me.uv_layers.new(name='UVMap')
        for p in me.polygons:
            for li in p.loop_indices: uv.data[li].uv = uvs[me.loops[li].vertex_index]
        o = link(name, me, mat, smooth=True)
        if not wall: o.data.transform(Matrix(((-1, 0, 0, 0), (0, 0, 1, 0), (0, 1, 0, 0), (0, 0, 0, 1))))
    build('Face', 'Print_' + tex, .0003, False); build('Back', 'Print_' + tex + '_Back', 0, True)
    for cu, cv in taped:
        box('Tape', (w / 2 - cu * w + (.010 if cu == 0 else -.010), depth(cu, .985) + .0009, (cv - .5) * h - .010), (.044, .0003, .017), 'Glass', 0, 1, (0, rng.uniform(.45, .75) * (1 if cu == cv else -1), 0))
    finish(prop)


def poster(prop, w, h, tex='Blank', laminated=False):
    """Paper poster taped to a wall; picture swapped per instance. Origin at the wall plane."""
    rng = random.Random(prop)
    if laminated:  # laminated sheets stay stiff: a slight bow, all four corners taped
        paper_sheet(tex, w, h, rng.randint(0, 99), ('tl', 'tr', 'bl', 'br'), lift=.002, wave=.0008)
    else:
        taped = ('tl', 'tr', 'bl', 'br') if w > .25 else ('tl', 'tr')
        paper_sheet(tex, w, h, rng.randint(0, 99), taped, lift=.006 if w > .25 else .011, wave=.0014)
    finish(prop)


def folded_notice(prop, w, h, tex='Blank'):
    """An A4 memo that came folded in three (envelope folds still in it), taped at the top and one bottom corner."""
    paper_sheet(tex, w, h, 17, ('tl', 'tr', 'bl'), lift=.01, wave=.0011, folds=(1 / 3, 2 / 3))
    finish(prop)


def torn_notice(prop, w, h, tex='Blank'):
    """A lost-and-found sheet with tear-off strips along the bottom, two of them already taken (cut as in the Taped_Lost picture)."""
    paper_sheet(tex, w, h, 23, ('tl', 'tr'), lift=.011, wave=.0014, torn=((.142, .286, .172), (.714, .86, .172)))
    finish(prop)


def a4_notice(prop, tex):
    """Laminated A4 notice taped to a wall. Origin at the wall plane."""
    poster(prop, .21, .297, tex, laminated=True)


def desk_nameplate():
    """Acrylic desk nameplate (wedge), picture on the sloping front. Origin on the desk top."""
    L, D, H = .26, .06, .075
    bm = bmesh.new(); pts = ((-D / 2, 0), (D / 2, 0), (-D / 2 + .012, H))
    vs = [bm.verts.new((x, y, z)) for x in (-L / 2, L / 2) for y, z in pts]
    for f in ((0, 1, 2), (5, 4, 3), (0, 3, 4, 1), (1, 4, 5, 2), (2, 5, 3, 0)): bm.faces.new([vs[i] for i in f])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    me = bpy.data.meshes.new('Nameplate'); bm.to_mesh(me); bm.free(); link('Nameplate', me, 'PlasticWhite')
    a = math.atan2(D - .012, H); c = Vector((0, (D / 2 + (-D / 2 + .012)) / 2 + .0008, H / 2))
    face = printed('Face', 'Nameplate', c, .24, .07)
    face.data.transform(Matrix.Translation(c) @ Matrix.Rotation(a, 4, 'X') @ Matrix.Translation(-c))
    finish('DeskNameplate')


# --- Corridor and classroom furniture -------------------------------------------------------
def fire_extinguisher():
    """Dry-powder extinguisher on a wall bracket, handle at about 1.1 m. Origin: wall plane at floor level."""
    R, y, z0 = .075, .095, .58
    cyl('Cylinder', (0, y, z0), (0, y, z0 + .42), R, 'ExtinguisherRed', 24)
    cyl('Shoulder', (0, y, z0 + .42), (0, y, z0 + .47), R, 'ExtinguisherRed', 24, .03)
    cyl('Base ring', (0, y, z0 - .012), (0, y, z0 + .01), R * .98, 'PlasticBlack', 24)
    cyl('Valve', (0, y, z0 + .47), (0, y, z0 + .52), .017, 'Chrome', 12)
    box('Handle', (0, y, z0 + .55), (.03, .13, .012), 'Chrome', .003, 2, (.25, 0, 0))
    box('Lever', (0, y + .01, z0 + .528), (.026, .11, .01), 'Chrome', .003, 2, (-.15, 0, 0))
    cyl('Gauge', (0, y + .016, z0 + .5), (0, y + .032, z0 + .5), .017, 'PlasticWhite', 16)
    tube('Hose', [(0, y + .02, z0 + .49), (.06, y + .07, z0 + .44), (.09, y + .08, z0 + .25), (.08, y + .07, z0 + .1)], .009, 'Rubber', .05)
    cyl('Nozzle', (.08, y + .07, z0 + .1), (.08, y + .07, z0 + .04), .013, 'PlasticBlack', 10)
    box('Label', (0, y + R - .004, z0 + .2), (.075, .01, .13), 'PlasticWhite', .002)
    box('Bracket', (0, .01, z0 + .36), (.07, .02, .16), 'SteelBlack', .003)
    tube('Strap', [(-.075, .02, z0 + .33), (-.07, y, z0 + .33), (0, y + R + .004, z0 + .33), (.07, y, z0 + .33), (.075, .02, z0 + .33)], .004, 'SteelBlack', .05)
    finish('FireExtinguisher')


def switch_conduit():
    """Surface-mounted switch with PVC conduit running up to the 3.1 m ceiling. Origin: wall plane, floor level."""
    box('Switch plate', (0, .006, 1.2), (.12, .012, .12), 'PlasticWhite', .003)
    for x in (-.032, 0, .032): box('Rocker', (x, .0135, 1.2), (.024, .006, .055), 'PlasticWhite', .002)
    cyl('Conduit', (0, .014, 1.26), (0, .014, 3.09), .011, 'PlasticWhite', 10)
    for z in (1.5, 2.0, 2.5, 3.0): box('Saddle', (0, .014, z), (.032, .03, .014), 'PlasticWhite', .002)
    box('Junction box', (0, .022, 3.05), (.075, .044, .075), 'PlasticWhite', .004)
    finish('SwitchConduit')


def power_outlet():
    """Thai twin socket (flat + round pins). Origin: wall plane, floor level."""
    box('Outlet plate', (0, .005, .32), (.13, .01, .075), 'PlasticWhite', .002)
    for x in (-.032, .032):
        box('Socket', (x, .0102, .32), (.04, .001, .04), 'PlasticGrey', 0)
        for dx in (-.007, .007): box('Pin hole', (x + dx, .0108, .324), (.0032, .0008, .009), 'PlasticBlack', 0)
        box('Pin hole', (x, .0108, .309), (.0045, .0008, .0045), 'PlasticBlack', 0)
    finish('PowerOutlet')


def class_table():
    """Two-seat student table, steel frame with book shelf. Sitters at -Y face +Y. Origin on the floor."""
    W, D, H = 1.2, .5, .74
    box('Top', (0, 0, H - .012), (W, D, .024), 'Laminate', .004)
    box('Edge', (0, 0, H - .012), (W + .004, D + .004, .02), 'EdgeBand', .002)
    for x in (-W / 2 + .03, W / 2 - .03):
        for y in (-D / 2 + .03, D / 2 - .03):
            box('Leg', (x, y, (H - .024) / 2), (.03, .03, H - .024), 'SteelGrey', .003)
            cyl('Foot', (x, y, 0), (x, y, .01), .016, 'Rubber')
        box('Rail', (x, 0, .12), (.025, D - .06, .025), 'SteelGrey', .003)
    box('Book shelf', (0, .04, H - .17), (W - .08, D - .14, .012), 'SteelGrey', .002)
    box('Front panel', (0, D / 2 - .03, .5), (W - .08, .006, .3), 'SteelGrey', .002)
    finish('ClassTable')


def plastic_chair_parts(dz=0, dy=0, mat='PlasticBlue'):
    for x in (-.19, .19):
        tube('Frame', [(x, .2 + dy, dz + .012), (x, .19 + dy, dz + .43), (x, -.19 + dy, dz + .43), (x, -.21 + dy, dz + .012)], .011, 'SteelGrey', .04)
        tube('Frame', [(x * .93, -.18 + dy, dz + .43), (x * .93, -.22 + dy, dz + .84)], .01, 'SteelGrey', .03)
        for y in (.2, -.21): cyl('Glide', (x, y + dy, dz), (x, y + dy, dz + .014), .013, 'Rubber')
    tube('Frame', [(-.19, .12 + dy, dz + .41), (.19, .12 + dy, dz + .41)], .009, 'SteelGrey', 0)
    shell('Seat', .42, .4, .008, mat, lambda u, v: (0, -.015 * (1 - u * u)), (0, .0 + dy, dz + .45))
    shell('Back', .41, .26, .008, mat, lambda u, v: (.025 * u * u, 0), (0, -.225 + dy, dz + .72), tilt=math.radians(-82))


def plastic_chair():
    plastic_chair_parts(); finish('PlasticChair')


def chair_stack():
    for k in range(5): plastic_chair_parts(k * .055, k * .012, ('PlasticBlue', 'PlasticGrey', 'PlasticBlue', 'PlasticOrange', 'PlasticBlue')[k])
    finish('ChairStack')


def chalkboard(prop, W, tex):
    """Green chalkboard with timber frame, chalk tray, chalk and duster. Origin: wall plane, board centre."""
    Hh = 1.2
    box('Backing', (0, .009, 0), (W, .016, Hh), 'SteelBlack', .001)
    printed('Board', tex, (0, .0175, 0), W, Hh)
    for z in (-Hh / 2 - .02, Hh / 2 + .02): box('Frame', (0, .016, z), (W + .08, .035, .045), 'WoodLight', .006)
    for x in (-W / 2 - .02, W / 2 + .02): box('Frame', (x, .016, 0), (.045, .035, Hh + .08), 'WoodLight', .006)
    box('Tray', (0, .06, -Hh / 2 - .05), (W * .85, .1, .02), 'WoodLight', .004)
    box('Tray lip', (0, .105, -Hh / 2 - .035), (W * .85, .01, .03), 'WoodLight', .002)
    rng = random.Random(prop)
    for k in range(6):
        x = rng.uniform(-W * .4, W * .4)
        cyl('Chalk', (x, .07, -Hh / 2 - .033), (x + rng.uniform(-.06, .06), .07 + rng.uniform(-.02, .02), -Hh / 2 - .033), .006, 'ChalkWhite', 8)
    box('Duster', (W * .2, .06, -Hh / 2 - .015), (.13, .05, .03), 'WoodLight', .006)
    box('Duster felt', (W * .2, .06, -Hh / 2 - .034), (.125, .045, .01), 'FabricCharcoal', .002)
    finish(prop)


def projector_screen():
    """Pull-down projection screen in a wall housing, pulled two-thirds down. Origin: wall plane, housing centre."""
    W = 2.2
    cyl('Housing', (-W / 2 - .06, .07, 0), (W / 2 + .06, .07, 0), .045, 'PlasticWhite', 16)
    for x in (-W / 2 - .07, W / 2 + .07): box('Cap', (x, .06, 0), (.03, .1, .1), 'PlasticGrey', .006)
    for x in (-W / 2 + .1, W / 2 - .1): box('Bracket', (x, .025, .03), (.04, .05, .08), 'SteelBlack', .003)
    box('Screen', (0, .07, -.73), (W - .1, .003, 1.4), 'ScreenWhite', 0)
    for x in (-W / 2 + .07, W / 2 - .07): box('Border', (x, .0718, -.73), (.04, .001, 1.4), 'PlasticBlack', 0)
    cyl('Bottom bar', (-W / 2 + .03, .07, -1.44), (W / 2 - .03, .07, -1.44), .012, 'Aluminium', 10)
    tube('Cord', [(0, .07, -1.45), (0, .075, -1.7)], .002, 'PlasticBlack', 0)
    cyl('Cord pull', (0, .075, -1.74), (0, .075, -1.7), .01, 'PlasticBlack', 10)
    finish('ProjectorScreen')


def projector():
    """Ceiling-mounted projector, lens towards +Y. Origin: ceiling attachment."""
    cyl('Mount plate', (0, 0, -.01), (0, 0, 0), .07, 'SteelBlack', 16)
    cyl('Pole', (0, 0, -.42), (0, 0, -.01), .02, 'SteelBlack', 10)
    box('Cradle', (0, 0, -.43), (.26, .22, .015), 'SteelBlack', .003)
    box('Body', (0, 0, -.49), (.32, .26, .1), 'PlasticWhite', .015, 3)
    cyl('Lens', (.07, .13, -.49), (.07, .155, -.49), .036, 'PlasticBlack', 20)
    cyl('Lens glass', (.07, .155, -.49), (.07, .157, -.49), .028, 'GlassDark', 20)
    for k in range(6): box('Vent', (-.15, -.06 + k * .02, -.49), (.004, .01, .06), 'PlasticGrey', 0)
    tube('Cable', [(0, .0, -.05), (.02, -.03, -.3), (-.05, -.13, -.47)], .005, 'CableBlack', .04, 6)
    finish('Projector')


def drape(x0, x1, top, bottom, folds, depth, mat, y=.12):
    nx = max(10, int(abs(x1 - x0) / .03))
    bm = bmesh.new(); rows = []
    for zi, z in enumerate((top, (top + bottom) / 2, bottom)):
        row = []
        for i in range(nx + 1):
            t = i / nx; amp = depth * (1 + .25 * zi)
            row.append(bm.verts.new((x0 + (x1 - x0) * t, y + amp * math.sin(t * folds * 2 * math.pi), z)))
        rows.append(row)
    for r in range(2):
        for i in range(nx): bm.faces.new((rows[r][i], rows[r][i + 1], rows[r + 1][i + 1], rows[r + 1][i]))
    me = bpy.data.meshes.new('Curtain'); bm.to_mesh(me); bm.free()
    o = link('Curtain', me, mat, True)
    s = o.modifiers.new('solid', 'SOLIDIFY'); s.thickness = .004; bake(o)
    for p in o.data.polygons: p.use_smooth = True


def curtains(prop, mode):
    """Window curtains for a 4 m bay (Unity scales X to the bay). Origin: wall plane, rod height; drops 1.9 m."""
    W, drop = 4.0, 1.9
    cyl('Rod', (-W / 2, .12, 0), (W / 2, .12, 0), .012, 'Aluminium', 10)
    for x in (-W / 2 + .05, W / 2 - .05): box('Rod bracket', (x, .06, 0), (.02, .12, .02), 'Aluminium', .003)
    if mode == 'open':
        drape(-W / 2 + .05, -W / 2 + .6, -.02, -drop, 6, .055, 'CurtainBlue')
        drape(W / 2 - .6, W / 2 - .05, -.02, -drop, 6, .055, 'CurtainBlue')
    elif mode == 'closed':
        drape(-W / 2 + .05, -.08, -.02, -drop, 11, .035, 'CurtainBlue')
        drape(.22, W / 2 - .05, -.02, -drop, 10, .035, 'CurtainBlue')
    else:  # half drawn
        drape(-W / 2 + .05, -W / 2 + .6, -.02, -drop, 6, .055, 'CurtainBlue')
        drape(-.3, W / 2 - .05, -.02, -drop, 12, .035, 'CurtainBlue')
    finish(prop)


def corridor_bench():
    """Stainless-steel corridor bench with a low backrest; sitters face +Y. Origin on the floor."""
    L, D, H = 1.8, .42, .45
    for k in range(5): box('Slat', (0, -D / 2 + .045 + k * .083, H - .01), (L, .068, .02), 'Stainless', .004)
    for k in range(2): box('Back slat', (0, -D / 2 + .01, H + .2 + k * .12), (L, .02, .08), 'Stainless', .004, 2, (math.radians(-8), 0, 0))
    for x in (-L / 2 + .1, L / 2 - .1):
        tube('Leg', [(x, -D / 2 + .03, .012), (x, -D / 2 + .03, H - .03), (x, D / 2 - .03, H - .03), (x, D / 2 - .03, .012)], .02, 'Stainless', .03)
        tube('Back post', [(x, -D / 2 + .03, H - .03), (x, -D / 2 + .0, H + .38)], .016, 'Stainless', 0)
        for y in (-D / 2 + .03, D / 2 - .03): cyl('Glide', (x, y, 0), (x, y, .012), .02, 'Rubber')
    tube('Rail', [(-L / 2 + .1, 0, H - .045), (L / 2 - .1, 0, H - .045)], .016, 'Stainless', 0)
    finish('CorridorBench')


def folding_table():
    """White-top folding table (1.8 x 0.6) as left in faculty corridors. Origin on the floor."""
    L, D, H = 1.8, .6, .74
    box('Top', (0, 0, H - .02), (L, D, .04), 'LaminateWhite', .006)
    box('Apron', (0, 0, H - .055), (L - .08, D - .08, .03), 'SteelGrey', .003)
    for x in (-L / 2 + .12, L / 2 - .12):
        for y in (-D / 2 + .05, D / 2 - .05): tube('Leg', [(x, y, .012), (x, y, H - .07)], .014, 'SteelGrey', 0)
        tube('Leg brace', [(x, -D / 2 + .05, .15), (x, D / 2 - .05, .15)], .01, 'SteelGrey', 0)
        tube('Fold arm', [(x, 0, .15), (x * .7, 0, H - .07)], .008, 'SteelGrey', 0)
    finish('FoldingTable')


def locker_bank():
    """Grey steel student lockers, 3 x 3 doors. Origin on the floor, doors towards +Y."""
    W, D, H = .9, .45, 1.83
    box('Body', (0, 0, H / 2 + .04), (W, D, H - .08), 'SteelGrey', .004)
    box('Plinth', (0, 0, .025), (W - .02, D - .02, .05), 'SteelBlack', .002)
    rng = random.Random(12); dw, dh = (W - .03) / 3, (H - .13) / 3
    for c in range(3):
        for r in range(3):
            x = -W / 2 + .015 + dw * (c + .5); z = .07 + dh * (r + .5)
            box('Locker door', (x, D / 2 + .004, z), (dw - .008, .01, dh - .01), 'SteelCream' if rng.random() < .25 else 'SteelGrey', .003)
            for k in range(4): box('Vent', (x, D / 2 + .0095, z + dh / 2 - .06 - k * .02), (dw * .5, .002, .007), 'SteelBlack', 0)
            box('Handle', (x + dw / 2 - .05, D / 2 + .016, z), (.015, .016, .08), 'Chrome', .003)
            box('Name card', (x - .02, D / 2 + .0095, z - dh / 2 + .05), (.08, .002, .03), 'Paper', 0)
            if rng.random() < .45:
                box('Padlock', (x + dw / 2 - .05, D / 2 + .03, z - .06), (.035, .015, .04), rng.choice(('BinderRed', 'BinderBlue', 'Chrome')), .004)
                tube('Shackle', [(x + dw / 2 - .062, D / 2 + .03, z - .04), (x + dw / 2 - .062, D / 2 + .03, z - .02), (x + dw / 2 - .038, D / 2 + .03, z - .02), (x + dw / 2 - .038, D / 2 + .03, z - .04)], .003, 'Chrome', .008, 6)
            if rng.random() < .3: box('Sticker', (x + rng.uniform(-.06, .02), D / 2 + .0095, z + rng.uniform(-.05, .1)), (.05, .002, .05), rng.choice(('BinderYellow', 'StoolPink', 'BinderGreen')), 0)
    finish('LockerBank')


def carton(prop, w, d, h, open_top=False):
    """Cardboard box with packing tape (open: hollow, four flaps folded back on their creases, old files inside). Origin on the floor."""
    if open_top:
        t = .005; L = min(w, d) * .46
        box('Box bottom', (0, 0, t / 2), (w, d, t), 'Cardboard', 0)
        for s in (-1, 1):
            box('Box side', (s * (w - t) / 2, 0, h / 2), (t, d, h), 'Cardboard', .0015, 1)
            box('Box side', (0, s * (d - t) / 2, h / 2), (w - 2 * t, t, h), 'Cardboard', .0015, 1)
        # Each flap turns on the top edge of its own wall; how far it has fallen back differs, as it does on a real box.
        def flap(axis, s, lean):
            a = math.radians(lean); out, up = math.sin(a) * L / 2, h + math.cos(a) * L / 2
            if axis == 'x': box('Flap', (s * (w / 2 - t / 2 + out), 0, up), (t, d - .006, L), 'Cardboard', .0015, 1, (0, s * a, 0))
            else: box('Flap', (0, s * (d / 2 - t / 2 + out), up), (w - .006, t, L), 'Cardboard', .0015, 1, (-s * a, 0, 0))
        flap('x', 1, 124); flap('x', -1, 108); flap('y', 1, 137); flap('y', -1, 72)
        box('Tape', (0, d / 2 + .0008, h - .05), (.05, .0016, .1), 'PackingTape', 0); box('Tape', (0, -d / 2 - .0008, h - .05), (.05, .0016, .1), 'PackingTape', 0)
        # Old files standing in it, a few leaning, with a loose stack of paper beside them.
        rng = random.Random(prop); x = -w / 2 + .03
        for mat in ('Manila', 'BinderBlue', 'Manila', 'Manila', 'BinderRed', 'Manila', 'BinderBlue', 'Manila'):
            th = rng.uniform(.012, .04) if mat == 'Manila' else .045; hh = h * rng.uniform(.72, .9)
            if x + th > w / 2 - .2: break
            box('File', (x + th / 2, rng.uniform(-.01, .01), .01 + hh / 2), (th, d - .06, hh), mat, .002, 1, (0, math.radians(rng.uniform(-2, 4)), 0))
            box('File paper', (x + th / 2, 0, .012 + hh / 2), (th * .6, d - .07, hh + .006), 'Paper', 0, 1, (0, math.radians(rng.uniform(-1, 2)), 0)); x += th + .006
        for k in range(5): box('Paper load', (w / 2 - .1 + rng.uniform(-.008, .008), rng.uniform(-.015, .015), .02 + h * .13 * k + h * .065), (.17, d - .07, h * .13), 'Paper', .001, 1, (0, 0, math.radians(rng.uniform(-4, 4))))
    else:
        box('Box', (0, 0, h / 2), (w, d, h), 'Cardboard', .004)
        box('Seam', (0, 0, h + .0002), (.0025, d - .004, .0008), 'Ink', 0)
        box('Tape', (0, 0, h + .001), (.05, d + .004, .002), 'PackingTape', 0)
        for s in (-1, 1): box('Tape', (0, s * (d / 2 + .001), h - .06), (.05, .002, .12), 'PackingTape', 0)
    finish(prop)


def mop_bucket():
    """Cleaner's wringer bucket with a mop leaning on it. Origin on the floor."""
    if meshy_part('GrimyMopBucket'): finish('MopBucket'); return
    cyl('Bucket', (0, 0, .02), (0, 0, .3), .16, 'MopYellow', 24, .19)
    for x, y in ((-.13, -.13), (.13, -.13), (-.13, .13), (.13, .13)): cyl('Castor', (x, y, 0), (x, y, .04), .02, 'PlasticBlack', 10)
    box('Wringer', (0, .06, .38), (.22, .14, .16), 'PlasticGrey', .02)
    tube('Bucket handle', [(-.18, 0, .28), (0, 0, .42), (.18, 0, .28)], .005, 'Chrome', .06)
    cyl('Water', (0, 0, .2), (0, 0, .205), .17, 'GlassDark', 24)
    tube('Mop handle', [(.0, -.05, .25), (.12, -.15, 1.35)], .013, 'Aluminium', 0)
    cyl('Mop head', (0, -.05, .25), (0, -.05, .06), .08, 'BagGrey', 16, .04)
    finish('MopBucket')


def fire_door():
    """Painted steel single-leaf fire door with panic bar and wired-glass vision panel. Origin: wall plane, floor, door centre."""
    W, H = 1.1, 2.1
    box('Frame', (0, .02, H + .03), (W + .12, .04, .06), 'SteelBlack', .004)
    for x in (-W / 2 - .03, W / 2 + .03): box('Frame', (x, .02, H / 2 + .03), (.06, .04, H + .06), 'SteelBlack', .004)
    box('Leaf', (0, .03, H / 2), (W, .05, H), 'DoorGreen', .004)
    box('Vision frame', (.22, .057, 1.45), (.24, .006, .42), 'SteelBlack', .002)
    box('Vision panel', (.22, .058, 1.45), (.2, .006, .38), 'GlassDark', 0)
    for k in range(5): box('Wire', (.22, .0615, 1.28 + k * .085), (.2, .001, .002), 'SteelBlack', 0)
    box('Panic bar', (0, .09, 1.0), (W - .2, .04, .05), 'Chrome', .01)
    for x in (-W / 2 + .12, W / 2 - .12): box('Bar mount', (x, .07, 1.0), (.06, .04, .1), 'SteelBlack', .006)
    box('Kick plate', (0, .056, .12), (W - .06, .002, .22), 'Stainless', .001)
    box('Closer', (-W / 2 + .2, .075, H - .08), (.3, .05, .06), 'SteelBlack', .006)
    finish('FireDoor')

# --- Corridor table set with attached swing stools (as in the faculty corridor). Origin: centre on the floor.
def corridor_table():
    pts = [(math.cos(math.radians(30 + 60 * i)) * .52, math.sin(math.radians(30 + 60 * i)) * .52) for i in range(6)]
    slab('Table top', pts, .725, .745, 'BinderBlue', .004)
    slab('Table edge', pts, .72, .725, 'PlasticBlack', 0)
    for i, c in enumerate(('StoolTeal', 'StoolPink', 'StoolYellow', 'BinderGreen')):
        a = math.radians(45 + i * 90); sx, sy = math.cos(a) * .78, math.sin(a) * .78
        tube('Arm', [(math.cos(a) * .12, math.sin(a) * .12, .1), (sx, sy, .1), (sx, sy, .43)], .02, 'SteelBlack', .06)
        cyl('Stool', (sx, sy, .43), (sx, sy, .46), .16, c, 24)
        cyl('Stool rim', (sx, sy, .425), (sx, sy, .432), .162, 'PlasticBlack', 24)
    tube('Base', [(-.12, 0, .1), (.12, 0, .1)], .025, 'SteelBlack', 0)
    for a in (0, 90):
        r = math.radians(a)
        tube('Foot', [(-math.cos(r) * .55, -math.sin(r) * .55, .03), (math.cos(r) * .55, math.sin(r) * .55, .03)], .025, 'SteelBlack', 0)
    cyl('Column', (0, 0, .03), (0, 0, .72), .035, 'SteelBlack', 16)
    tube('Top frame', [(-.4, 0, .7), (.4, 0, .7)], .02, 'SteelBlack', 0)
    tube('Top frame', [(0, -.4, .7), (0, .4, .7)], .02, 'SteelBlack', 0)
    finish('CorridorTable')

def trash_bin():
    if meshy_part('FullWasteBin'): finish('TrashBin'); return
    cyl('Bin', (0, 0, 0), (0, 0, .42), .14, 'PlasticGrey', 24, .17)
    cyl('Bin rim', (0, 0, .42), (0, 0, .45), .175, 'PlasticGrey', 24)
    box('Lid flap', (0, 0, .455), (.24, .26, .012), 'PlasticBlack', .004)
    finish('TrashBin')

# --- Wall key cabinet (the grey steel key box of every Thai faculty office) and its door, as two props so the door can swing.
# Both have their origin on the HINGE line at the wall plane, and the box runs along +X from it, so whichever way the
# exporter maps X, the door (placed KEYBOX_D in front of the cabinet origin) always lines up with its hinge.
KEYBOX_W, KEYBOX_H, KEYBOX_D = .34, .44, .085
KEY_HOOKS = [(.04 + k * .052, z) for z in (.14, .05, -.04, -.13) for k in range(6)]   # (x along the box, height)
OFFICE_HOOK = 3                                                                          # top row, fourth hook: left empty


def key_cabinet():
    W, H, D, t = KEYBOX_W, KEYBOX_H, KEYBOX_D, .01
    box('Back panel', (W / 2, t / 2, 0), (W, t, H), 'SteelCream', .002)
    for x in (t / 2, W - t / 2): box('Side', (x, D / 2, 0), (t, D, H), 'SteelCream', .002)
    for z in (H / 2 - t / 2, -H / 2 + t / 2): box('Top' if z > 0 else 'Bottom', (W / 2, D / 2, z), (W, D, t), 'SteelCream', .002)
    box('Hook board', (W / 2, t + .002, 0), (W - .03, .004, H - .03), 'SteelGrey', .001)
    for x in (.08, W - .08): cyl('Screw', (x, .014, H / 2 - .03), (x, .017, H / 2 - .03), .004, 'Chrome', 8)
    rng = random.Random(41); tags = ('BinderRed', 'BinderBlue', 'BinderYellow', 'BinderGreen', 'PlasticWhite')
    for i, (x, z) in enumerate(KEY_HOOKS):
        cyl('Hook', (x, t + .002, z), (x, t + .03, z), .0022, 'Chrome', 6)
        cyl('Hook tip', (x, t + .03, z), (x, t + .03, z + .008), .0022, 'Chrome', 6)
        if i == OFFICE_HOOK or rng.random() < .22: continue      # empty hooks: keys out on loan
        swing = rng.uniform(-.12, .12)
        ring = cyl('Ring', (x, t + .026, z - .006), (x, t + .029, z - .006), .007, 'Chrome', 10, smooth=False)
        tag = box('Tag', (x, t + .03, z - .03), (.02, .003, .032), rng.choice(tags), .002)
        key = box('Key', (x + .006, t + .024, z - .03), (.009, .002, .036), 'BrassKey', .0008)
        for o in (ring, tag, key): o.data.transform(Matrix.Translation((x, 0, z)) @ Matrix.Rotation(swing, 4, 'Y') @ Matrix.Translation((-x, 0, -z)))
    finish('KeyCabinet')


def key_cabinet_door():
    """Door leaf, origin on the hinge at its back face; closed it covers the cabinet front along +X."""
    W, H = KEYBOX_W, KEYBOX_H
    box('Leaf', (W / 2, .005, 0), (W - .002, .01, H - .002), 'SteelCream', .002)
    box('Window', (W / 2 - .03, .0107, .05), (W - .14, .0015, H - .2), 'GlassFrosted', 0)
    for z in (H / 2 - .06, -H / 2 + .06): cyl('Hinge', (0, .004, z - .03), (0, .004, z + .03), .005, 'Chrome', 8)
    # 3-wheel combination lock, the same one the player sees close up (puzzle_plates.py): wheels side by side, knob on the
    # viewer's right. Seen from the front (+Y) the viewer's right is -X.
    lx = W - .053
    box('Lock body', (lx, .016, 0), (.078, .012, .036), 'PlasticBlack', .002)
    for dx in (.0256, .0105, -.0046):
        box('Wheel slot', (lx + dx, .0221, 0), (.0126, .0006, .0226), 'SteelBlack', 0)
        cyl('Code wheel', (lx + dx - .0054, .0145, 0), (lx + dx + .0054, .0145, 0), .0112, 'PlasticBlack', 20)
        box('Digit', (lx + dx, .0257, 0), (.0022, .0003, .0042), 'PlasticWhite', 0)
    cyl('Knob plate', (lx - .0253, .021, 0), (lx - .0253, .0235, 0), .0085, 'SteelBlack', 24)
    cyl('Knob', (lx - .0253, .0235, 0), (lx - .0253, .0265, 0), .006, 'Chrome', 20)
    box('Knob grip', (lx - .0253, .030, 0), (.0034, .0075, .0125), 'Chrome', .0008)
    finish('KeyCabinetDoor')


def office_key():
    """The department office's spare key on a ring with a maroon tag. Origin at the ring top (it hangs on a hook)."""
    # Held up to the eyes, so it is a real key: split ring, round bow with its hole, a cut blade with a milled groove, a plastic tag.
    def circle(r, cx, cy, n, cw=False): return [(cx + r * math.cos(math.pi / 2 + (-1 if cw else 1) * 2 * math.pi * k / n), cy + r * math.sin(math.pi / 2 + (-1 if cw else 1) * 2 * math.pi * k / n)) for k in range(n + 1)]
    for turn, off in ((.45, 0), (.45, .0013)):
        ring = tube('Ring', [(x, 0, z) for x, z in circle(.0095, 0, -.0095, 28)], .00062, 'Chrome', 0)
        ring.data.transform(Matrix.Rotation(turn, 4, 'Z') @ Matrix.Translation((0, off - .0006, 0)))
    up = Matrix.Translation((0, 0, -.036)) @ Matrix.Rotation(math.pi / 2, 4, 'X')
    bow = slab('Bow', circle(.0118, 0, .0095, 30) + circle(.0030, 0, .0168, 14, True), -.0011, .0011, 'BrassKey', 0)
    cuts = [(.0042, .002), (.0042, -.006), (.0022, -.0078), (.0022, -.0092), (.0036, -.0108), (.0014, -.0132), (.0014, -.0146), (.0032, -.0166), (.0018, -.0184), (.0018, -.0198), (.0038, -.022), (.0012, -.0248), (.0012, -.026), (.0034, -.0284), (.0034, -.031), (0, -.0345)]
    blade = slab('Blade', [(-.0042, .002)] + cuts + [(-.0042, -.031)], -.00095, .00095, 'BrassKey', .00015)
    shoulder = slab('Shoulder', rounded_rect(.0125, .0052, .0012, 3, 0, .0012), -.0012, .0012, 'BrassKey', .0002)
    for o in (bow, blade, shoulder): o.data.transform(up)
    for s in (-1, 1): box('Groove', (-.0021, s * .00096, -.0495), (.0009, .0002, .0235), 'SteelBlack', 0)
    start = len(parts)
    slab('Tag', rounded_rect(.021, .036, .0035, 5), -.0013, .0013, 'PlasticRed', .0004)
    for s in (-1, 1):
        slab('Tag card', rounded_rect(.0155, .0205, .001, 2, 0, -.0048), s * .0013 - .00012, s * .0013 + .00012, 'Paper', 0)
        slab('Tag eyelet', circle(.0026, 0, .0132, 16) + circle(.0014, 0, .0132, 10, True), s * .0014 - .00025, s * .0014 + .00025, 'Chrome', 0)
    for o in parts[start:]: o.data.transform(Matrix.Translation((.0215, .0024, -.0275)) @ Matrix.Rotation(-.42, 4, 'Y') @ Matrix.Rotation(math.pi / 2, 4, 'X'))
    finish('OfficeKey')


def demo_resistor(left):
    """A lecture-hall model of a five-band resistor, 27 cm long, on two wire legs and a wooden base: out of a burnt laboratory. Only band
    number <left> still shows a colour. The first band is at +X, which is the left for somebody looking at the front (+Y)."""
    from mathutils import noise
    seed = Vector((left * 7.3, left * 3.1, 0)); cz = .083; L = .104
    def radius(x):
        a = abs(x); bulge = .5 - .5 * math.cos(math.pi * min(1, max(0, (a - .055) / .022))); end = max(0, (a - .092) / (L - .092))
        return (.0225 + .0055 * bulge) * math.sqrt(max(.02, 1 - end ** 2.4))
    # Vertical loops fall exactly on the edges of the bands, so the paint has clean sides and only the fire has ragged ones.
    bands = ((.080, 1), (.044, 2), (.018, 3), (-.008, 4), (-.080, 5)); half = .0062; cuts = sorted({s * L for s in (-1, 1)} | {x + s * half for x, _ in bands for s in (-1, 1)})
    xs = [cuts[0]]
    for a, b in zip(cuts, cuts[1:]):
        n = max(1, round((b - a) / .0048)); xs += [a + (b - a) * (k + 1) / n for k in range(n)]
    seg = 34; bm = bmesh.new(); rings = []
    for x in xs:
        ring = []
        for k in range(seg):
            a = 2 * math.pi * k / seg; r = radius(x); p = Vector((x, math.cos(a) * r, math.sin(a) * r)); r += .0007 * noise.noise(p * 90 + seed)   # blistered
            ring.append(bm.verts.new((x, math.cos(a) * r, cz + math.sin(a) * r)))
        rings.append(ring)
    names = [f'Print_BurntResistor{left}', 'Char', f'ResistorBand{left}']; uvs = bm.loops.layers.uv.new('UVMap')
    for i in range(len(xs) - 1):
        for k in range(seg):
            f = bm.faces.new((rings[i][k], rings[i][(k + 1) % seg], rings[i + 1][(k + 1) % seg], rings[i + 1][k])); f.smooth = True
            c = f.calc_center_median(); p = Vector((c.x, c.y, c.z - cz)); band = next((n for x, n in bands if abs(c.x - x) < half), 0)
            f.material_index = 2 if band == left else 0
            for lp, (a, b) in zip(f.loops, ((i, k), (i, k + 1), (i + 1, k + 1), (i + 1, k))): lp[uvs].uv = ((xs[a] / L + 1) / 2, (b / seg + .5) % 1 if b < seg else (.5 if k != seg - 1 else (k / seg + .5) % 1 + 1 / seg))
    for ring in (rings[0], rings[-1]): bm.faces.new(ring).material_index = 1
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces); me = bpy.data.meshes.new('Body'); bm.to_mesh(me); bm.free()
    for n in names: me.materials.append(MATS[n])
    link('Body', me)
    for s in (-1, 1): tube('Leg', [(s * .100, 0, cz), (s * .128, 0, cz), (s * .128, 0, .016)], .0024, 'Stainless' if s == left % 2 * 2 - 1 else 'Char', .012, 8)
    outline = [(-.148, -.036), (.148, -.036), (.148, .036), (-.148, .036)]
    if left == 2: outline = [(-.148, -.036), (.148, -.036), (.148, .010), (.141, .017), (.133, .019), (.127, .030), (.118, .036), (-.148, .036)]   # a corner broken off
    slab('Base', outline, 0, .018, 'WoodVeneer', .0015)
    slab('Scorched edge', [(x * 1.002, y * 1.004) for x, y in ((-.148, -.036), (-.052 + left * .02, -.036), (-.075, -.020), (-.092, -.024), (-.110, .004), (-.131, .010), (-.148, .022))], -.0002, .0183, 'Char', 0)
    finish(f'DemoResistor{left}')


def signal_lamp():
    """Round red bulkhead lamp behind a wire guard, the cable running up the wall. Origin at the wall plane, lamp centre."""
    cyl('Base', (0, 0, 0), (0, .034, 0), .082, 'SteelGrey', 28); cyl('Rim', (0, .030, 0), (0, .044, 0), .074, 'Rubber', 28)
    bm = bmesh.new(); bmesh.ops.create_uvsphere(bm, u_segments=24, v_segments=12, radius=.062)
    bmesh.ops.delete(bm, geom=[v for v in bm.verts if v.co.z < -.001], context='VERTS'); me = bpy.data.meshes.new('Lens'); bm.to_mesh(me); bm.free()
    me.transform(Matrix.Translation((0, .042, 0)) @ Matrix.Rotation(-math.pi / 2, 4, 'X')); link('Lens', me, 'LampRed', True)
    for a in (0, math.pi / 3, -math.pi / 3):
        m = Matrix.Rotation(a, 4, 'Y'); tube('Guard', [m @ Vector(p) for p in ((-.077, .036, 0), (-.066, .086, 0), (-.030, .114, 0), (.030, .114, 0), (.066, .086, 0), (.077, .036, 0))], .0026, 'Chrome', .03, 6)
    cyl('Conduit', (0, .014, .078), (0, .014, .64), .009, 'PlasticWhite', 10); box('Saddle', (0, .014, .34), (.028, .028, .012), 'PlasticWhite', .002)
    finish('SignalLamp', keep=('Lens',))


def newspaper():
    """Three folded copies of the old daily lying flat, front page up, the top of the page towards +Y (handmade model,
    ArtSource/Handmade/src/newspaper_stack.py). The player can turn it over, so the underside carries the back page."""
    if not handmade_part('NewspaperStack'): raise RuntimeError('ArtSource/Handmade/NewspaperStack.glb is missing (run newspaper_stack.py)')
    finish('Newspaper')


def desk_file(prop, tex):
    """An A4 file lying on a desk: manila folder open under a printed page, one corner of the page lifting."""
    w, h = .21, .297
    start = len(parts)
    box('Folder', (0, -.0015, 0), (w + .03, .002, h + .02), 'Manila', .001)
    for o in parts[start:]: o.data.transform(Matrix.Translation((0, 0, .002)) @ Matrix.Rotation(math.pi / 2, 4, 'X'))
    start = len(parts)
    paper_sheet(tex, w, h, len(prop), ('tl', 'bl', 'br'), lift=.007, wave=.0007, flat=True, nx=10, nz=14, tape=False)
    for o in parts[start:]: o.data.transform(Matrix.Translation((0, 0, .0032)))
    finish(prop)


def open_notebook():
    """A lecture notebook lying open (both pages printed as one picture), blue card cover showing round the edge."""
    w, h = .30, .218
    start = len(parts)
    box('Cover', (0, -.0045, 0), (w + .008, .002, h + .008), 'BinderBlue', .001)
    for s in (-1, 1): box('Pages', (s * w / 4, -.002, 0), (w / 2 - .002, .004 + .001 * s, h), 'Paper', .001)
    printed('Spread', 'StudentNote', (0, .0012, 0), w - .004, h - .002)
    for o in parts[start:]: o.data.transform(Matrix.Translation((0, 0, .0055)) @ Matrix.Rotation(math.pi / 2, 4, 'X'))
    finish('OpenNotebook')

def water_dispenser():
    box('Cabinet', (0, 0, .5), (.32, .33, 1.0), 'PlasticWhite', .02, 3)
    box('Drip tray', (0, .16, .75), (.2, .06, .02), 'PlasticGrey', .004)
    for x in (-.05, .05): box('Tap', (x, .17, .86), (.035, .03, .05), 'BinderBlue' if x < 0 else 'BinderRed', .006)
    cyl('Bottle', (0, 0, 1.0), (0, 0, 1.38), .13, 'GlassDark', 24)
    cyl('Bottle neck', (0, 0, 1.38), (0, 0, 1.42), .05, 'GlassDark', 16)
    finish('WaterDispenser')

# --- Grey steel 4-drawer filing cabinet (the standard Thai government-office cabinet).
def filing_cabinet():
    W, D, H = .47, .62, 1.32
    box('Body', (0, 0, H / 2), (W, D, H), 'SteelGrey', .006)
    box('Plinth', (0, .02, .025), (W - .02, D - .04, .05), 'SteelBlack', .002)
    for i in range(4):
        z = .07 + i * .31 + .15
        box('Drawer', (0, D / 2 + .004, z), (W - .03, .012, .29), 'SteelGrey', .004)
        box('Pull', (0, D / 2 + .02, z + .05), (.13, .02, .02), 'Chrome', .006)
        box('Label holder', (0, D / 2 + .012, z + .1), (.09, .004, .04), 'Chrome', .001)
        box('Label', (0, D / 2 + .015, z + .1), (.075, .002, .03), 'Paper', 0)
    cyl('Lock', (.17, D / 2, H - .04), (.17, D / 2 + .012, H - .04), .012, 'Chrome', 12)
    finish('FilingCabinet')

# --- Fabric desk partition between facing staff desks. Origin: panel centre.
def desk_divider():
    W, H = 3.6, .42
    box('Panel', (0, 0, 0), (W - .04, .03, H - .04), 'FabricPanel', .004)
    for z in (-H / 2 + .01, H / 2 - .01): box('Frame', (0, 0, z), (W, .036, .02), 'Aluminium', .004)
    for x in (-W / 2 + .01, -W / 6, W / 6, W / 2 - .01): box('Frame', (x, 0, 0), (.02, .036, H), 'Aluminium', .004)
    for i, x in enumerate((-1.2, 0, 1.2)):
        for s in (-1, 1):
            box('Memo', (x + s * .25, s * .017, .05 + .03 * s), (.1, .002, .1), 'BinderYellow' if (i + s) % 2 else 'Paper', 0, 1, (0, .06 * s, 0))
    finish('DeskDivider')

# ================================================================ scanned props
# Real-world CC0 scans from Poly Haven (ArtSource/Downloads/PolyHaven, credited in CHARACTER_CREDITS.md). Each keeps
# its photographed textures; they become AHP_Scan_* finishes (albedo, URP metallic/smoothness, OpenGL normal).
SCANS = ROOT / 'ArtSource/Downloads/PolyHaven'
SCAN_STEMS = {}  # image datablock name -> original file stem, before it was re-saved as AHP_Scan_*
def scan_finish(pid, mat):
    """Turns one imported glTF material into an AHP_Scan_* finish; returns the material to use."""
    if mat.name.startswith('AHP_Scan_'):  # already converted for an earlier mesh of this scan
        return mat
    imgs = {}
    for n in mat.node_tree.nodes:
        if n.type == 'TEX_IMAGE' and n.image:
            # Images are re-saved under AHP_ names below; a second material sharing them (a broom's bristles) must
            # still see the original '_diff' name, or it falls back to glass.
            stem = SCAN_STEMS.get(n.image.name, Path(n.image.filepath).stem).lower()
            for key in ('diff', 'nor_gl', 'arm', 'rough'):
                if '_' + key in stem: imgs[key] = n.image
    if 'diff' not in imgs:  # untextured parts (a clock's glass) use the shared glass finish
        return MATS['Glass']
    diff_stem = SCAN_STEMS.get(imgs['diff'].name, Path(imgs['diff'].filepath).stem)
    name = 'Scan_' + ''.join(c for c in diff_stem.replace('_diff_1k', '') if c.isalnum() or c == '_')
    if name not in SCAN_SPECS:
        for key, suffix in (('diff', 'Albedo'), ('nor_gl', 'Normal')):  # re-encoded as real PNG (Unity picks the decoder by extension)
            im = imgs[key]; SCAN_STEMS[im.name] = Path(im.filepath).stem
            im.filepath_raw = str(TEX / f'AHP_{name}_{suffix}.png'); im.file_format = 'PNG'; im.save()
        src = imgs.get('arm') or imgs.get('rough')
        w, h = src.size; px = np.array(src.pixels[:], dtype=np.float32).reshape(h, w, 4)
        if 'arm' in imgs: metal, rough = px[..., 2], px[..., 1]
        else: metal, rough = np.zeros((h, w), np.float32), px[..., 0]
        ms = np.dstack([metal, metal, metal, 1 - rough])
        out = bpy.data.images.new(f'AHP_{name}_MS', w, h, alpha=True); out.colorspace_settings.name = 'Non-Color'
        out.pixels.foreach_set(np.ascontiguousarray(ms, dtype=np.float32).ravel())
        out.filepath_raw = str(TEX / f'AHP_{name}_MS.png'); out.file_format = 'PNG'; out.save(); bpy.data.images.remove(out)
        SCAN_SPECS[name] = {'name': 'AHP_' + name, 'color': [1, 1, 1], 'metallic': 0, 'roughness': .5, 'emission': 0, 'alpha': 1, 'textured': True}
    existing = bpy.data.materials.get('AHP_' + name)  # a second import of the same scan reuses the first finish
    if existing and existing != mat: return existing
    mat.name = 'AHP_' + name
    return mat

def _bounds(o):
    vs = [v.co for v in o.data.vertices]
    return Vector([min(v[k] for v in vs) for k in range(3)]), Vector([max(v[k] for v in vs) for k in range(3)])

def pens_in_cup(meshes):
    """The stationery scan is a flat display: pens in a row beside an empty cup. Stand them in the cup, leaning out a
    little, and lay the eraser on the desk beside it."""
    cup = next(o for o in meshes if 'pencilcup' in o.name)
    clo, chi = _bounds(cup); cc = (clo + chi) / 2; rr = min(chi.x - clo.x, chi.y - clo.y) * .2
    pens = [o for o in meshes if o is not cup and 'eraser' not in o.name]
    for i, o in enumerate(pens):
        lo, hi = _bounds(o); size = hi - lo; me = o.data
        me.transform(Matrix.Translation(-(lo + hi) / 2))
        axis = max(range(3), key=lambda k: size[k])
        if axis == 0: me.transform(Matrix.Rotation(math.radians(90), 4, 'Y'))
        elif axis == 1: me.transform(Matrix.Rotation(math.radians(90), 4, 'X'))
        a = i * 2.4 + .3
        me.transform(Matrix.Rotation(math.radians(7 + 3 * (i % 3)), 4, Vector((-math.sin(a), math.cos(a), 0))))  # top leans outward
        lo, hi = _bounds(o)
        me.transform(Matrix.Translation(Vector((cc.x + math.cos(a) * rr, cc.y + math.sin(a) * rr, clo.z + .006 - lo.z))))
    for o in meshes:
        if 'eraser' in o.name:
            lo, hi = _bounds(o)
            o.data.transform(Matrix.Translation(Vector((clo.x - .04 - hi.x, cc.y - (lo.y + hi.y) / 2, clo.z - lo.z))))

def scanned(prop, pid, yaw=180, wall=False, scale=1.0, copies=((0, 0, 0, 0),), drop=(), arrange=None):
    """Imports ArtSource/Downloads/PolyHaven/<pid>, faces it to +Y (the prop front), puts the origin on the floor
    (wall=True: on the wall plane at the item's centre) and exports it as <prop>.fbx. copies: (dx, dy, dz, yaw deg) stack.
    scale: one number, or (sx, sy, sz) on the scan's own axes (yaw is 0/180 for every scan, so x stays width).
    drop: mesh-name fragments to leave out; arrange(meshes): re-poses the parts (all in world space) before export."""
    before = set(bpy.data.objects)
    bpy.ops.import_scene.gltf(filepath=str(SCANS / pid / (pid + '.gltf')))
    new = [o for o in bpy.data.objects if o not in before]
    meshes = [o for o in new if o.type == 'MESH']
    bpy.ops.object.select_all(action='DESELECT')
    for o in meshes: o.select_set(True)
    bpy.context.view_layer.objects.active = meshes[0]
    bpy.ops.object.parent_clear(type='CLEAR_KEEP_TRANSFORM')
    for o in new:
        if o.type != 'MESH': bpy.data.objects.remove(o, do_unlink=True)
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    for o in [o for o in meshes if any(d in o.name for d in drop)]:  # loose bits of a display layout
        meshes.remove(o); bpy.data.objects.remove(o, do_unlink=True)
    for o in meshes:
        for slot in o.material_slots:
            if slot.material: slot.material = scan_finish(pid, slot.material)
    if arrange: arrange(meshes)
    pieces = []
    for dx, dy, dz, rz in copies:
        for o in meshes:
            c = o.copy(); c.data = o.data.copy(); scene.collection.objects.link(c)
            c.rotation_mode = 'XYZ'; c.rotation_euler = (0, 0, math.radians(yaw + rz)); c.scale = scale if isinstance(scale, tuple) else (scale,) * 3; c.data.transform(Matrix.Translation((dx, dy, dz)))  # glTF import leaves quaternion mode on
            pieces.append(c)
    for o in meshes: bpy.data.objects.remove(o, do_unlink=True)
    bpy.ops.object.select_all(action='DESELECT')
    for o in pieces: o.select_set(True)
    bpy.context.view_layer.objects.active = pieces[0]
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    if len(pieces) > 1: bpy.ops.object.join()
    body = bpy.context.view_layer.objects.active; body.name = prop
    vs = [v.co for v in body.data.vertices]
    lo = Vector([min(v[k] for v in vs) for k in range(3)]); hi = Vector([max(v[k] for v in vs) for k in range(3)])
    if wall: shift = Vector((-(lo.x + hi.x) / 2, -lo.y, -(lo.z + hi.z) / 2))
    else: shift = Vector((-(lo.x + hi.x) / 2, -(lo.y + hi.y) / 2, -lo.z))
    body.data.transform(Matrix.Translation(shift))
    bpy.ops.object.select_all(action='DESELECT'); body.select_set(True)
    bpy.ops.export_scene.fbx(filepath=str(OUT / (prop + '.fbx')), use_selection=True, axis_forward='-Z', axis_up='Y',
                             apply_scale_options='FBX_SCALE_ALL', bake_space_transform=True, bake_anim=False,
                             path_mode='STRIP', mesh_smooth_type='FACE', add_leaf_bones=False)
    tris = sum(len(p.vertices) - 2 for p in body.data.polygons)
    body.name = prop + '_scan'
    EXPORTED.append((prop, [body], tris)); print('EXPORTED', prop, tris, 'tris (scan', pid + ')', 'size', tuple(round(x, 3) for x in (hi - lo)))

filing_cabinet(); desk_divider()
lecture_chair(); teacher_desk(); staff_desk('StaffDesk', 'A'); staff_desk('StaffDeskB', 'B'); staff_desk('StaffDeskC', 'C')
backpack('BackpackNavy', 'BagNavy'); backpack('BackpackGrey', 'BagGrey'); water_bottle(); paper_sheets(); snake_plant(); wall_calendar()
room_plate(); flag_sign(); exit_sign(); desk_nameplate()
sign_board('DeptSign', 1.5, .36, 'Dept', 'SignNavy'); sign_board('LevelSign', .6, .45); sign_board('DirectoryBoard', .9, .7, 'Directory')
sign_board('PatchChart', .6, .42, 'PatchChart'); sign_board('SmallSign', .2, .28)
poster('Poster', .297, .42); poster('PosterWide', .42, .297)
a4_notice('NoticeLights', 'Notice_Lights'); a4_notice('NoticeNoFood', 'Notice_NoFood'); a4_notice('NoticeDoor', 'Notice_Door')
office_chair('OfficeChair', 'FabricCharcoal'); office_chair('LabChair', 'FabricMaroon')
lab_workstation(); server_rack(); network_cabinet(); low_cabinet(); bookshelf()
whiteboard('Whiteboard480', 4.8); whiteboard('Whiteboard400', 4.0); chalkboard('Chalkboard480', 4.8, 'Chalk_1')
class_door(); phone(); wall_fan(); plastic_stool('StoolRed', 'PlasticRed'); plastic_stool('StoolBlue', 'PlasticBlue'); grass_broom(); water_cooler(); power_strip(); sandals('SandalsBlue', 'SandalBlue'); shrine_shelf(); poster('TapedA4', .21, .297); torn_notice('TapedA4Torn', .21, .297); ceiling_fan(); wall_ac(); notice_board(); corridor_table(); trash_bin(); water_dispenser()
# What someone leaves for the dead on the floor 4 landing: an offering tray and a pair of shoes. Meshy models only, there is no scripted version.
for _prop, _model in (('OfferingTray', 'OfferingTray'), ('LeatherShoes', 'LeatherShoes')):
    if not meshy_part(_model): raise RuntimeError('ArtSource/Meshy/' + _model + ' is missing')
    finish(_prop)
key_cabinet(); key_cabinet_door(); office_key(); demo_resistor(1); demo_resistor(2); demo_resistor(3); signal_lamp(); newspaper(); open_notebook()
old_leaflet('LeafletRollCall', 'Belief_RollCall', 3); old_leaflet('LeafletSubstitute', 'Belief_Substitute', 8); old_leaflet('LeafletDusk', 'Belief_Dusk', 5, wall=True)
folded_notice('TapedA4Folded', .21, .297); desk_file('RecordsFile', 'Records'); desk_file('MaintLogFile', 'MaintLog')
fire_extinguisher(); switch_conduit(); power_outlet(); class_table()
projector_screen(); projector(); curtains('CurtainsOpen', 'open'); curtains('CurtainsClosed', 'closed'); curtains('CurtainsHalf', 'half')
campus_road(); campus_road('CampusRoadB', 31); old_scooter('OldScooter'); old_scooter('OldScooterBlue', 'BluePaint'); spirit_house(); food_cart(); traffic_cone(); campus_forecourt(); campus_gate(); rain_tree('RainTree', 5); rain_tree('RainTreeB', 23); street_lamp(); guard_booth(); barrier_arm(); campus_block(); power_line(); pickup_truck()
corridor_bench(); folding_table(); locker_bank(); carton('Carton', .45, .35, .3); carton('CartonOpen', .5, .38, .32, True); mop_bucket(); fire_door()
scanned('WetFloorSign', 'WetFloorSign_01'); scanned('WallClock', 'wall_clock', wall=True)
scanned('PlasticChair', 'SchoolChair_01')
scanned('ChairStack', 'SchoolChair_01', copies=[(0, -k * .03, k * .085, 0) for k in range(5)])
scanned('MonoblocChair', 'plastic_monobloc_chair_01'); scanned('SteelDesk', 'metal_office_desk', scale=(.79, .835, .94))  # scan is 200 x 95 x 79 cm; a Thai 5-ft steel desk is ~158 x 79 x 74 (REFERENCE_BOARD #1)
scanned('FireAlarm', 'fire_alarm', wall=True); scanned('ElectricPanel', 'power_box_01', wall=True)
scanned('CrateRed', 'plastic_crate_01'); scanned('WaterGallon', 'plastic_bottle_gallon'); scanned('TrashBag', 'trashbag')
scanned('PushBroom', 'plastic_broom'); scanned('Clipboard', 'clipboard'); scanned('Notepads', 'office_notepads')
scanned('Stationery', 'stationery_supplies', arrange=pens_in_cup)
scanned('Stapler', 'vintage_stapler', drop=('_staples', '_staple_single'))  # the loose staple strip floats above the scan
scanned('Binders', 'binder_notebook')
scanned('MetalRack', 'worn_metal_rack'); scanned('PothosPot', 'potted_plant_02'); scanned('CleanerBottle', 'multi_cleaner_bottle')
scanned('BleachBottle', 'bleach_bottle'); scanned('TripodScreen', 'projector_screen'); scanned('CartonWorn', 'cardboard_box_01')
_spec = json.loads((OUT / 'PropMaterials.json').read_text())
(OUT / 'PropMaterials.json').write_text(json.dumps(_spec + list(SCAN_SPECS.values()), indent=1))
print('SCAN FINISHES', len(SCAN_SPECS))
# Models that are no longer built (e.g. the old modelled-text door plates) are removed with their import settings.
built = {p for p, _, _ in EXPORTED}
for old in OUT.glob('*.fbx'):
    if old.stem not in built:
        old.unlink(); meta = old.with_name(old.name + '.meta')
        if meta.exists(): meta.unlink()
        print('REMOVED', old.name)

# ---------------------------------------------------------------- review renders
# Wall items are lifted to a typical mounting height; ceiling items hang from 3.1 m.
LIFT = {'CeilingFan': 1.6, 'Projector': 2.4, 'ProjectorScreen': 2.6, 'NoticeBoard': 1, 'DirectoryBoard': 1.5, 'LevelSign': 1.6,
        'CurtainsOpen': 2.7, 'CurtainsClosed': 2.7, 'CurtainsHalf': 2.7, 'FlagSign': 2.3, 'ExitSign': 2.3}
OUTDOORS = ('CampusRoad', 'CampusForecourt', 'CampusGate', 'RainTree', 'RainTreeB', 'StreetLamp', 'GuardBooth', 'BarrierArm', 'CampusBlock', 'PowerLine', 'PickupTruck')
def lift(prop):
    if prop in LIFT: return LIFT[prop]
    if prop.startswith(('Whiteboard', 'Chalkboard')): return 1
    if prop in ('WallAC', 'WallClock', 'WallCalendar', 'DeptSign', 'RoomPlate', 'PatchChart', 'SmallSign', 'TapedA4', 'TapedA4Folded', 'TapedA4Torn', 'LeafletDusk', 'Phone') or prop.startswith(('Notice', 'Poster')): return 1.4
    if prop in ('WallFan', 'ShrineShelf'): return 2.0
    if prop in ('FireAlarm', 'ElectricPanel', 'SignalLamp'): return 1.4
    return 0
for i, (prop, objs, tris) in enumerate(EXPORTED):
    off = Vector(((i % 8) * 2.6, (i // 8) * -3.0, lift(prop)))
    if prop in OUTDOORS: off = Vector((200 + OUTDOORS.index(prop) * 70, 0, 0))   # far too big for the shelf of props
    for o in objs: o.location += off
world = bpy.data.worlds.new('Studio'); scene.world = world; world.use_nodes = True
bg = next(n for n in world.node_tree.nodes if n.type == 'BACKGROUND'); bg.inputs[0].default_value = (.55, .57, .6, 1); bg.inputs[1].default_value = .7
floor = bpy.data.meshes.new('Floor'); bm = bmesh.new(); bmesh.ops.create_grid(bm, x_segments=1, y_segments=1, size=30); bm.to_mesh(floor); bm.free()
fl = bpy.data.objects.new('Floor', floor); scene.collection.objects.link(fl)
fm = bpy.data.materials.new('Floor'); fm.use_nodes = True
next(n for n in fm.node_tree.nodes if n.type == 'BSDF_PRINCIPLED').inputs['Base Color'].default_value = (.62, .62, .6, 1); floor.materials.append(fm)
sun = bpy.data.objects.new('Sun', bpy.data.lights.new('Sun', 'SUN')); scene.collection.objects.link(sun)
sun.data.energy = 3.2; sun.rotation_euler = (math.radians(50), math.radians(10), math.radians(-35)); sun.data.angle = math.radians(8)
for engine in ('BLENDER_EEVEE_NEXT', 'BLENDER_EEVEE'):
    try: scene.render.engine = engine; break
    except TypeError: pass
scene.render.resolution_x, scene.render.resolution_y = 1600, 1000
scene.render.film_transparent = False; scene.render.image_settings.color_mode = 'RGB'
scene.view_settings.view_transform = 'AgX' if 'AgX' in [i.identifier for i in bpy.types.ColorManagedViewSettings.bl_rna.properties['view_transform'].enum_items] else 'Standard'
cam = bpy.data.objects.new('Camera', bpy.data.cameras.new('Camera')); scene.collection.objects.link(cam); scene.camera = cam

def shoot(path, target, distance, height, lens=45, yaw=-35):
    t = Vector(target); a = math.radians(yaw)
    cam.location = t + Vector((math.sin(a) * distance, -math.cos(a) * distance, height))
    cam.rotation_euler = (t - cam.location).to_track_quat('-Z', 'Y').to_euler(); cam.data.lens = lens
    scene.render.filepath = str(REVIEW / path); bpy.ops.render.render(write_still=True)

shoot('Props_Overview.png', (9, -12, .6), 26, 16, 32, -20)
for old in REVIEW.glob('Prop_*.png'): old.unlink()
bpy.context.view_layer.update()
for i, (prop, objs, tris) in enumerate(EXPORTED):
    off = Vector(((i % 8) * 2.6, (i // 8) * -3.0, lift(prop)))
    pts = [o.matrix_world @ Vector(c) for o in objs for c in o.bound_box]
    lo = Vector([min(p[k] for p in pts) for k in range(3)]); hi = Vector([max(p[k] for p in pts) for k in range(3)])
    size = max(max(hi - lo), .3)
    user_south = prop in ('TeacherDesk', 'StaffDesk', 'LabWorkstation', 'ClassTable')
    shoot('Prop_' + prop + '.png', (lo + hi) / 2, size * 1.9 + .3, size * .3 + .1, 50, -25 if user_south else 155)
(REVIEW / 'Props_Report.txt').write_text('\n'.join(f'{p}\t{t} tris' for p, _, t in EXPORTED))
bpy.ops.wm.save_as_mainfile(filepath=str(ROOT / 'ArtSource/Blender/AH_Props.blend'))
print('DONE', len(EXPORTED))
