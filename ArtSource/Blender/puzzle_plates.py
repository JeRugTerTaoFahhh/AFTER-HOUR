"""AFTER HOURS - the close-up pictures behind the puzzle screens (key cabinet lock, server console, patch panel).
Run headless from the project root:
  blender -b --factory-startup --python ArtSource/Blender/puzzle_plates.py [-- lock server patch] [-- draft]
Writes Assets/_Game/Resources/Puzzle/*.jpg|png. The HUD (PuzzleScreens.cs) lays its click areas over them, so when a
picture's layout changes, copy the pixel positions this script prints (HOT ...) into that file.
Units here are centimetres. The picture lies in the XY plane, +Z comes towards the viewer. Everything is modelled for this
project; wear comes from the same ambientCG (CC0) maps as the props.
"""
import bpy, math, random, sys
from pathlib import Path
from mathutils import Vector
from bpy_extras.object_utils import world_to_camera_view
import numpy as np

ROOT = Path.cwd(); OUT = ROOT / 'Assets/_Game/Resources/Puzzle'; OUT.mkdir(parents=True, exist_ok=True)
ACG = ROOT / 'ArtSource/Downloads/ambientCG'; FD = ROOT / 'ArtSource/Fonts'
ARGS = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []
DRAFT = 'draft' in ARGS; WANT = [a for a in ARGS if a != 'draft'] or ['lock', 'server', 'patch']
W, H = 1920, 1080
sc = bpy.context.scene
FONTS = {k: bpy.data.fonts.load(str(FD / f)) for k, f in dict(r='Sarabun-Regular.ttf', b='Sarabun-Bold.ttf', n='NotoSansThai-CondensedBold.ttf', hand='Mali-Regular.ttf').items()}


# ------------------------------------------------------------------ setup
def wipe():
    for o in list(bpy.data.objects): bpy.data.objects.remove(o, do_unlink=True)
    for block in (bpy.data.meshes, bpy.data.curves, bpy.data.lights, bpy.data.cameras):
        for d in list(block):
            if not d.users: block.remove(d)


def engine(samples):
    sc.render.engine = 'CYCLES'; c = sc.cycles; c.samples = 24 if DRAFT else samples; c.use_denoising = True
    prefs = bpy.context.preferences.addons['cycles'].preferences
    for t in ('OPTIX', 'CUDA'):
        try: prefs.compute_device_type = t; prefs.get_devices(); break
        except TypeError: continue
    for d in prefs.devices: d.use = d.type != 'CPU'
    c.device = 'GPU'
    c.max_bounces = 6; sc.render.resolution_x, sc.render.resolution_y = W, H; sc.render.resolution_percentage = 100
    sc.view_settings.view_transform = 'AgX'; sc.view_settings.look = 'AgX - Medium High Contrast'; sc.view_settings.exposure = 0
    w = sc.world or bpy.data.worlds.new('w'); sc.world = w; w.use_nodes = True
    bg = next(n for n in w.node_tree.nodes if n.type == 'BACKGROUND'); bg.inputs[0].default_value = (.35, .5, .75, 1); bg.inputs[1].default_value = .018


def camera(width, dist=60, shift=(0, 0)):
    cam = bpy.data.objects.new('cam', bpy.data.cameras.new('cam')); sc.collection.objects.link(cam); sc.camera = cam
    cam.location = (shift[0], shift[1], dist); cam.data.sensor_width = 36; cam.data.lens = 36 * dist / width; cam.data.clip_end = 500
    return cam


def px(p):
    bpy.context.view_layer.update(); v = world_to_camera_view(sc, sc.camera, Vector(p)); return round(v.x * W), round((1 - v.y) * H)


def render(name, quality=92):
    p = OUT / name; png = p.suffix == '.png'; s = sc.render.image_settings
    s.file_format = 'PNG' if png else 'JPEG'; s.color_mode = 'RGB'; s.quality = quality
    sc.render.filepath = str(p); bpy.ops.render.render(write_still=True); print('PLATE', name)


def pixels(border=None):
    """Render to a float array (rows top-down), optionally only a pixel box (x0, y0, x1, y1)."""
    sc.render.use_border = bool(border); sc.render.use_crop_to_border = bool(border)
    if border:
        x0, y0, x1, y1 = border; r = sc.render
        r.border_min_x, r.border_max_x, r.border_min_y, r.border_max_y = x0 / W, x1 / W, 1 - y1 / H, 1 - y0 / H
    tmp = Path(bpy.app.tempdir) / 'f.png'; s = sc.render.image_settings; s.file_format = 'PNG'; s.color_mode = 'RGB'
    sc.render.filepath = str(tmp); bpy.ops.render.render(write_still=True)
    img = bpy.data.images.load(str(tmp), check_existing=False); w, h = img.size; a = np.empty(w * h * 4, np.float32); img.pixels.foreach_get(a)
    bpy.data.images.remove(img); sc.render.use_border = sc.render.use_crop_to_border = False
    return a.reshape(h, w, 4)[::-1]


def save(name, a):
    h, w = a.shape[:2]; img = bpy.data.images.new('out', w, h, alpha=True); img.pixels.foreach_set(np.ascontiguousarray(a[::-1], np.float32).ravel())
    img.filepath_raw = str(OUT / name); img.file_format = 'PNG'; img.save(); bpy.data.images.remove(img); print('PLATE', name, w, h)


# ------------------------------------------------------------------ materials
def tex(nt, rel, tile, data=True, box=True, seed=0.0):
    t = nt.nodes.new('ShaderNodeTexImage'); t.image = bpy.data.images.load(str(ACG / rel), check_existing=True)
    if data: t.image.colorspace_settings.name = 'Non-Color'
    geo = nt.nodes.new('ShaderNodeNewGeometry'); m = nt.nodes.new('ShaderNodeMapping')
    m.inputs['Scale'].default_value = (1 / tile,) * 3; m.inputs['Location'].default_value = (seed, seed * 1.7, seed * .6); m.inputs['Rotation'].default_value = (0, 0, seed)
    nt.links.new(geo.outputs['Position'], m.inputs['Vector']); nt.links.new(m.outputs['Vector'], t.inputs['Vector'])
    if box: t.projection = 'BOX'; t.projection_blend = .2
    return t


def ramp(nt, src, lo, hi):
    r = nt.nodes.new('ShaderNodeMapRange'); r.inputs['From Min'].default_value = lo; r.inputs['From Max'].default_value = hi
    nt.links.new(src, r.inputs['Value']); return r.outputs['Result']


def mix(nt, fac, a, b):
    m = nt.nodes.new('ShaderNodeMix'); m.data_type = 'RGBA'; nt.links.new(fac, m.inputs[0]) if not isinstance(fac, float) else setattr(m.inputs[0], 'default_value', fac)
    for sock, v in ((m.inputs[6], a), (m.inputs[7], b)):
        if isinstance(v, tuple): sock.default_value = (*v, 1)
        else: nt.links.new(v, sock)
    return m.outputs[2]


_mats = {}


def worn(name, rgb, metal=0.0, rough=.45, wear=.0, under=(.30, .29, .28), dirt=.35, orange=.0, tile=14, seed=0.0, edge=0.0, scratch=.5, gloss=.06):
    """A real-life surface: base colour, hand grease and dust from scans, scratches, chipped edges showing what is underneath."""
    if name in _mats: return _mats[name]
    m = bpy.data.materials.new(name); m.use_nodes = True; nt = m.node_tree; L = nt.links
    b = next(n for n in nt.nodes if n.type == 'BSDF_PRINCIPLED')
    smear = tex(nt, 'Smear008/Smear008_1K-JPG_Roughness.jpg', tile * 1.3, seed=seed + .3).outputs['Color']
    grime = tex(nt, 'SurfaceImperfections003/SurfaceImperfections003_1K-JPG_Opacity.jpg', tile, seed=seed + .8).outputs['Color']
    scr = tex(nt, 'Scratches005/Scratches005_1K-JPG_Opacity.jpg', tile * .9, seed=seed + 1.9).outputs['Color']
    noise = nt.nodes.new('ShaderNodeTexNoise'); noise.inputs['Scale'].default_value = .22; noise.inputs['Detail'].default_value = 6
    geo = nt.nodes.new('ShaderNodeNewGeometry'); L.new(geo.outputs['Position'], noise.inputs['Vector'])
    dark = tuple(c * .55 for c in rgb)
    col = mix(nt, ramp(nt, noise.outputs[0], .35, .8), rgb, tuple(c * .86 for c in rgb))
    g = nt.nodes.new('ShaderNodeMath'); g.operation = 'MULTIPLY'; L.new(ramp(nt, grime, .25, .9), g.inputs[0]); g.inputs[1].default_value = dirt
    col = mix(nt, g.outputs[0], col, dark)
    chips = ramp(nt, scr, 1 - .55 * scratch, 1.15 - .3 * scratch)
    if edge:  # worn through on convex edges
        bev = nt.nodes.new('ShaderNodeBevel'); bev.samples = 6; bev.inputs['Radius'].default_value = .09
        dot = nt.nodes.new('ShaderNodeVectorMath'); dot.operation = 'DOT_PRODUCT'; L.new(bev.outputs[0], dot.inputs[0]); L.new(geo.outputs['Normal'], dot.inputs[1])
        inv = nt.nodes.new('ShaderNodeMath'); inv.operation = 'SUBTRACT'; inv.inputs[0].default_value = 1; L.new(dot.outputs['Value'], inv.inputs[1])
        fine = nt.nodes.new('ShaderNodeTexNoise'); fine.inputs['Scale'].default_value = 2.2; fine.inputs['Detail'].default_value = 8; L.new(geo.outputs['Position'], fine.inputs['Vector'])
        mul = nt.nodes.new('ShaderNodeMath'); mul.operation = 'MULTIPLY'; L.new(inv.outputs[0], mul.inputs[0]); L.new(ramp(nt, fine.outputs[0], .42, .62), mul.inputs[1])
        add = nt.nodes.new('ShaderNodeMath'); add.operation = 'MAXIMUM'; L.new(chips, add.inputs[0]); L.new(ramp(nt, mul.outputs[0], .03, .12 / max(edge, .05)), add.inputs[1]); chips = add.outputs[0]
    col = mix(nt, chips, col, under)
    L.new(col, b.inputs['Base Color'])
    mt = nt.nodes.new('ShaderNodeMath'); mt.operation = 'MAXIMUM'; mt.inputs[1].default_value = metal; k = nt.nodes.new('ShaderNodeMath'); k.operation = 'MULTIPLY'; k.inputs[1].default_value = .85
    L.new(chips, k.inputs[0]); L.new(k.outputs[0], mt.inputs[0]); L.new(mt.outputs[0], b.inputs['Metallic'])
    rr = nt.nodes.new('ShaderNodeMapRange'); rr.inputs['To Min'].default_value = max(.05, rough - gloss); rr.inputs['To Max'].default_value = min(1, rough + gloss * 1.4); rr.inputs['From Min'].default_value = .2; rr.inputs['From Max'].default_value = .8
    L.new(smear, rr.inputs['Value']); L.new(rr.outputs[0], b.inputs['Roughness'])
    bump = nt.nodes.new('ShaderNodeBump'); bump.inputs['Strength'].default_value = .25; bump.inputs['Distance'].default_value = .02
    h = nt.nodes.new('ShaderNodeMath'); h.operation = 'SUBTRACT'; h.inputs[0].default_value = 0; L.new(chips, h.inputs[1])
    if orange:  # orange-peel of cheap powder coat
        op = nt.nodes.new('ShaderNodeTexNoise'); op.inputs['Scale'].default_value = 7; op.inputs['Detail'].default_value = 2; L.new(geo.outputs['Position'], op.inputs['Vector'])
        ma = nt.nodes.new('ShaderNodeMath'); ma.operation = 'MULTIPLY_ADD'; ma.inputs[1].default_value = orange; L.new(op.outputs[0], ma.inputs[0]); L.new(h.outputs[0], ma.inputs[2]); L.new(ma.outputs[0], bump.inputs['Height'])
    else: L.new(h.outputs[0], bump.inputs['Height'])
    L.new(bump.outputs[0], b.inputs['Normal'])
    _mats[name] = m; return m


def plain(name, rgb, rough=.5, metal=0.0, emit=0.0, transmission=0.0):
    if name in _mats: return _mats[name]
    m = bpy.data.materials.new(name); m.use_nodes = True; b = next(n for n in m.node_tree.nodes if n.type == 'BSDF_PRINCIPLED')
    b.inputs['Base Color'].default_value = (*rgb, 1); b.inputs['Roughness'].default_value = rough; b.inputs['Metallic'].default_value = metal
    if emit: b.inputs['Emission Color'].default_value = (*rgb, 1); b.inputs['Emission Strength'].default_value = emit
    if transmission: b.inputs['Transmission Weight'].default_value = transmission
    _mats[name] = m; return m


# ------------------------------------------------------------------ shapes
def link(o, mat=None):
    sc.collection.objects.link(o)
    if mat: o.data.materials.append(mat)
    return o


def box(c, s, mat, bevel=.04, seg=3):
    x, y, z = (v / 2 for v in s); me = bpy.data.meshes.new('b')
    me.from_pydata([(i * x, j * y, k * z) for i in (-1, 1) for j in (-1, 1) for k in (-1, 1)], [], [(0, 1, 3, 2), (4, 6, 7, 5), (0, 4, 5, 1), (2, 3, 7, 6), (0, 2, 6, 4), (1, 5, 7, 3)])
    o = link(bpy.data.objects.new('b', me), mat); o.location = c
    if bevel:
        m = o.modifiers.new('bv', 'BEVEL'); m.width = bevel; m.segments = seg
        me.polygons.foreach_set('use_smooth', [True] * len(me.polygons)); w = o.modifiers.new('wn', 'WEIGHTED_NORMAL')
    return o


def cut(o, c, s):
    k = box(c, s, None, 0); k.hide_render = True; m = o.modifiers.new('cut', 'BOOLEAN'); m.object = k; m.operation = 'DIFFERENCE'; m.solver = 'EXACT'
    o.modifiers.move(len(o.modifiers) - 1, 0); return k


def cyl(c, r, depth, mat, axis='Z', seg=64, bevel=.05):
    bpy.ops.mesh.primitive_cylinder_add(vertices=seg, radius=r, depth=depth, location=c); o = bpy.context.object
    if axis == 'X': o.rotation_euler = (0, math.pi / 2, 0)
    if axis == 'Y': o.rotation_euler = (math.pi / 2, 0, 0)
    o.data.materials.append(mat)
    for p in o.data.polygons: p.use_smooth = len(p.vertices) == 4
    if bevel: m = o.modifiers.new('bv', 'BEVEL'); m.width = bevel; m.segments = 2; m.limit_method = 'ANGLE'
    return o


def text(body, size, mat, at, font='r', align='LEFT', depth=.0, rot=0):
    cu = bpy.data.curves.new('t', 'FONT'); cu.body = body; cu.font = FONTS[font]; cu.size = size; cu.align_x = align; cu.align_y = 'CENTER'; cu.extrude = depth; cu.space_line = 1.05
    o = link(bpy.data.objects.new('t', cu), mat); o.location = at; o.rotation_euler.z = rot; return o


def tube(pts, r, mat):
    cu = bpy.data.curves.new('c', 'CURVE'); cu.dimensions = '3D'; cu.bevel_depth = r; cu.bevel_resolution = 6; cu.resolution_u = 24
    s = cu.splines.new('BEZIER'); s.bezier_points.add(len(pts) - 1)
    for p, co in zip(s.bezier_points, pts): p.co = co; p.handle_left_type = p.handle_right_type = 'AUTO'
    return link(bpy.data.objects.new('c', cu), mat)


def lamp(kind, at, energy, rgb=(1, 1, 1), size=2.0, target=None, spot=None, blend=.6):
    d = bpy.data.lights.new('l', kind); d.energy = energy; d.color = rgb
    if kind == 'AREA': d.size = size
    else: d.shadow_soft_size = size
    if spot: d.spot_size = math.radians(spot); d.spot_blend = blend
    o = link(bpy.data.objects.new('l', d)); o.location = at
    if target is not None: o.rotation_euler = (Vector(target) - Vector(at)).to_track_quat('-Z', 'Y').to_euler()
    return o


def screw(x, y, z, r=.28):
    cyl((x, y, z + .06), r, .14, worn('screw', (.55, .55, .56), 1, .34, dirt=.5, tile=3), bevel=.05)
    a = random.Random(x * 7 + y).uniform(0, 3)
    for k in (0, math.pi / 2):
        o = box((x, y, z + .13), (r * 1.15, .07, .05), plain('slot', (.01, .01, .01), .9), 0); o.rotation_euler.z = a + k


def ties(o, *more): return (o,) + more


# ------------------------------------------------------------------ 1. the key cabinet's combination lock
def lock():
    wipe(); engine(160); cam = camera(15, 55)
    steel = worn('door cream', (.50, .48, .40), .0, .46, dirt=.5, orange=.22, tile=15, seed=.4, scratch=.42, under=(.22, .20, .18))
    body = worn('lock black', (.022, .022, .024), .0, .44, dirt=.25, orange=.16, tile=13, seed=1.3, edge=.8, under=(.36, .34, .31), scratch=.3)
    wheel = worn('wheel', (.030, .030, .032), 0, .40, dirt=.2, tile=7, seed=2.2, scratch=.3, under=(.10, .10, .10))
    chrome = worn('knob', (.34, .335, .325), .85, .34, dirt=.25, tile=11, seed=3.1, scratch=.25, under=(.4, .39, .38))
    ink = plain('wheel ink', (.80, .78, .70), .6)
    box((0, 0, -.5), (60, 60, 1), steel, 0)
    # pressed rim of the door leaf and the cabinet edge to the right, so it reads as a door and not a wall
    box((0, 4.05, .02), (60, .12, .25), steel, .05); box((0, -4.05, .02), (60, .12, .25), steel, .05)
    # printed label in a riveted holder
    paper = plain('label paper', (.70, .68, .60), .75)
    box((-.2, 3.05, .04), (6.4, .95, .07), worn('holder', (.5, .5, .5), 1, .4, dirt=.5, tile=5), .03); box((-.2, 3.05, .085), (6.0, .72, .03), paper, .01)
    text('ตู้กุญแจ  ภาควิชาวิศวกรรมไฟฟ้า  ชั้น ๕', .46, plain('print ink', (.02, .02, .03), .7), (-.2, 3.0, .105), 'b', 'CENTER')
    # lock body with three slots
    R, WX, KX = 1.72, (-3.35, -1.35, .65), 3.35
    b = box((0, -.25, .8), (10.4, 4.7, 1.6), body, .28, 5)
    for x in WX:
        cut(b, (x, -.25, 1.2), (1.56, 2.75, 3.2)); b.modifiers.move(0, len(b.modifiers) - 1)   # round the casting first, then punch the slots
    soft = b.modifiers.new('slot edge', 'BEVEL'); soft.width = .05; soft.segments = 2; soft.limit_method = 'ANGLE'; soft.angle_limit = math.radians(50)
    box((0, -.25, -.2), (9.6, 3.9, .2), plain('hole', (.004, .004, .004), .9), 0)
    for x in WX:  # chamfered frame round each slot, with a notch either side of the reading line
        for sx in (-1, 1):
            t = bpy.data.meshes.new('mark'); t.from_pydata([(0, .16, 0), (0, -.16, 0), (-sx * .2, 0, 0)], [], [(0, 1, 2)])
            o = link(bpy.data.objects.new('mark', t), plain('mark paint', (.62, .60, .52), .6)); o.location = (x + sx * 1.0, -.25, 1.606)
    for x in (-4.85, 4.85):
        for y in (1.72, -2.22): screw(x, y, 1.56, .2)
    wheels = []
    for wx in WX:
        pivot = link(bpy.data.objects.new('wheel', None)); pivot.location = (wx, -.25, 1.6 + .28 - R)
        verts, faces = [], []; n = 120; hw = .7
        for j, (xx, rr) in enumerate(((-hw, R - .12), (-hw + .1, R), (hw - .1, R), (hw, R - .12))):
            for i in range(n):
                a = 2 * math.pi * i / n; f = ((a / (2 * math.pi) * 10 + .5) % 1) - .5     # 0 at a digit, +-.5 at the groove between two
                r = rr - .2 * max(0, 1 - ((.5 - abs(f)) / .085) ** 2) * (1 if abs(f) > .41 else 0)
                verts.append((xx, r * math.sin(a), r * math.cos(a)))
        for j in range(3):
            for i in range(n): faces.append((j * n + i, (j + 1) * n + i, (j + 1) * n + (i + 1) % n, j * n + (i + 1) % n))
        faces.append(tuple(range(n))); faces.append(tuple(3 * n + i for i in reversed(range(n))))
        me = bpy.data.meshes.new('wheel'); me.from_pydata(verts, [], faces)
        for p in me.polygons: p.use_smooth = len(p.vertices) == 4
        o = link(bpy.data.objects.new('wheel', me), wheel); o.parent = pivot
        for k in range(10):
            a = -k * math.pi / 5; t = text(str(k), 1.12, ink, (0, 0, 0), 'b', 'CENTER', .004); t.parent = pivot
            t.location = (0, (R + .004) * math.sin(a) + .06 * math.cos(a), (R + .004) * math.cos(a) - .06 * math.sin(a)); t.rotation_euler = (-a, 0, 0)
        wheels.append(pivot)
    # turn knob: round base, winged lever
    cyl((KX, -.25, 1.66), 1.12, .3, body, seg=72, bevel=.08); knob = link(bpy.data.objects.new('knob', None)); knob.location = (KX, -.25, 1.8)
    for o in (cyl((0, 0, .12), .82, .34, chrome, seg=72, bevel=.1), box((0, 0, .62), (.46, 1.72, .9), chrome, .2, 5)): o.parent = knob
    dot = cyl((0, .62, 1.08), .09, .03, plain('red dot', (.45, .02, .02), .5), bevel=0); dot.parent = knob
    # a phone torch held just below the eye, its hot spot on the lock; a breath of corridor light
    lamp('SPOT', (5, -9, 34), 46000, (1, .94, .84), 1.6, (-.2, -.1, 0), 27, .95); lamp('AREA', (-3, 16, 24), 950, (1, .96, .9), 16, (0, 0, 1))
    lamp('AREA', (-30, 26, 26), 2600, (.45, .6, 1), 14, (0, 0, 0))
    render('Lock.jpg', 94)
    # every wheel position, rendered in place: 10 digits, 5 steps between neighbours
    half = (.98, 1.5)
    for i, p in enumerate(wheels):
        x0, y0 = px((WX[i] - half[0], -.25 + half[1], 1.6)); bw, bh = 248, 384
        print(f'HOT wheel {i} x {x0} y {y0} w {bw} h {bh}')
        atlas = np.ones((bh * 5, bw * 10, 4), np.float32)
        for f in range(50):
            p.rotation_euler.x = -f * math.pi / 25
            atlas[(f % 5) * bh:(f % 5 + 1) * bh, (f // 5) * bw:(f // 5 + 1) * bw] = pixels((x0, y0, x0 + bw, y0 + bh))
            if DRAFT and f > 5: break
        p.rotation_euler.x = 0; save(f'LockWheel{i}.png', atlas)
    x0, y0 = px((KX - 1.35, -.25 + 1.35, 1.9)); s = 360; angles = (0, 4, 8, 12, 25, 40, 58, 76, 90)
    print(f'HOT knob x {x0} y {y0} size {s}'); atlas = np.ones((s * 3, s * 3, 4), np.float32)
    for f, a in enumerate(angles):
        knob.rotation_euler.z = -math.radians(a); atlas[(f // 3) * s:(f // 3 + 1) * s, (f % 3) * s:(f % 3 + 1) * s] = pixels((x0, y0, x0 + s, y0 + s))
    save('LockKnob.png', atlas)


# ------------------------------------------------------------------ 2. the rack console: monitor, UPS
def rack_rails(width, ys):
    black = worn('rack black', (.016, .017, .019), .2, .5, dirt=.3, orange=.1, tile=30, seed=4.2, edge=.4, scratch=.4, under=(.2, .2, .2))
    for sx in (-1, 1):
        box((sx * (width / 2 + 1.6), 0, -.6), (3.2, 80, 1), black, .06)
        for k in range(-30, 30): box((sx * (width / 2 + 1.6), k * 1.48, -.08), (.9, .9, .12), plain('hole', (.004, .004, .004), .9), .02)
    return black


def server(on):
    wipe(); engine(128); camera(64, 120); cy = 33.75 / 64  # px per cm = 30
    rng = random.Random(8)
    black = rack_rails(48.2, None)
    box((0, 0, -30), (90, 60, 1), plain('deep', (.004, .004, .005), .9), 0)
    bez = worn('bezel', (.020, .020, .022), 0, .42, dirt=.35, orange=.05, tile=22, seed=5.1, scratch=.3, gloss=.015, under=(.06, .06, .065))
    # switch above the monitor
    box((0, 17.4, -1), (48.2, 4.0, 4), worn('switch', (.10, .12, .14), .3, .45, dirt=.3, tile=20, seed=6.0, scratch=.3, under=(.2, .2, .2)), .06)
    for k in range(26):
        x = -21 + k * 1.62; box((x, 16.35, 1.02), (1.25, 1.0, .1), plain('hole', (.004, .004, .004), .9), .03)
        if on and rng.random() < .7: box((x - .35, 17.15, 1.05), (.2, .12, .06), plain('led g', (.05, .9, .2), .4, emit=14), 0)
        elif on and rng.random() < .4: box((x - .35, 17.15, 1.05), (.2, .12, .06), plain('led a', (1, .45, .04), .4, emit=10), 0)
    # monitor: screen 48 x 27 cm at the picture centre (y +1.9)
    SW, SH, SY = 48, 27, 1.75
    frame = box((0, SY - .55, .4), (SW + 3.2, SH + 4.1, 3.6), bez, .35, 5); cut(frame, (0, SY, 3), (SW, SH, 4))
    glass = plain('screen on', (.46, .55, .62), .12, emit=1.6) if on else worn('screen off', (.006, .007, .009), 0, .16, dirt=.5, tile=40, seed=7.0, scratch=.05, under=(.02, .02, .02))
    box((0, SY, .9), (SW + .4, SH + .4, .2), glass, 0)
    # asset sticker like every piece of Thai state property carries
    tag = box((-18.9, SY - SH / 2 - 1.25, 2.22), (9.4, 1.25, .03), plain('asset', (.62, .60, .50), .6), .01); tag.rotation_euler.z = .012
    text('ครุภัณฑ์  วศ.ฟฟ.  7440-001-0417/58', .84, plain('asset ink', (.02, .02, .05), .7), (-18.9, SY - SH / 2 - 1.3, 2.25), 'r', 'CENTER', rot=.012)
    cyl((21.5, SY - SH / 2 - 1.2, 2.2), .35, .1, bez, seg=32, bevel=.04); cyl((23.2, SY - SH / 2 - 1.2, 2.2), .12, .06, plain('pwr on', (.05, .4, 1), .4, emit=12) if on else plain('pwr off', (.5, .16, .02), .4, emit=1.5), bevel=0)
    # UPS with a big rocker
    ups = worn('ups', (.055, .057, .062), .1, .45, dirt=.4, orange=.1, tile=24, seed=8.3, scratch=.45, gloss=.015, under=(.18, .18, .18), edge=.4)
    box((0, -17.0, -.6), (48.2, 5.0, 5), ups, .12)
    for k in range(22): box((6 + k * .72, -16.4, 1.9), (.34, 2.4, .12), plain('hole', (.004, .004, .004), .9), .08)
    text('เครื่องสำรองไฟ  UPS 1 kVA', .95, plain('ups print', (.55, .56, .56), .6), (-12.2, -15.65, 1.92), 'b')
    text('จ่ายเฉพาะตู้เครือข่าย', .68, plain('ups print', (.55, .56, .56), .6), (-12.2, -16.75, 1.92), 'r')
    box((-18.6, -16.35, 1.95), (5.6, 2.9, .5), bez, .18); rk = box((-18.6, -16.35, 2.2), (4.6, 2.1, .9), plain('rocker on', (.60, .03, .02), .3, emit=.55) if on else plain('rocker off', (.10, .012, .010), .32), .18)
    rk.rotation_euler.y = .14 if on else -.14
    for s, x in (('I', -19.9), ('O', -17.3)): text(s, 1.1, plain('rocker ink', (.75, .74, .7), .6), (x, -16.35, 2.9), 'b', 'CENTER', .01)
    for k, (m_on, m_off) in enumerate((('led g', None), ('led g', None), ('led a', 'led a'))):
        nm = m_on if on else m_off; c = dict([('led g', (.05, .9, .2)), ('led a', (1, .45, .04))])
        cyl((-14.0, -15.5 - k * .8, 1.95), .16, .1, plain(nm, c[nm], .4, emit=14 if nm == 'led g' else 10) if nm else plain('led dead', (.03, .04, .03), .4), bevel=0)
    lamp('SPOT', (16, -20, 78), 230000 if on else 260000, (1, .94, .84), 2.0, (-3, -3, 0), 38, .95)
    lamp('AREA', (-60, 60, 70), 22000, (.45, .6, 1), 40, (0, 0, 0))
    if on:  # the screen lights its own surround
        lamp('AREA', (0, SY, 10), 2200, (.62, .78, 1), 30, (0, SY, 40)); lamp('AREA', (0, -4, 22), 2600, (.62, .78, 1), 30, (0, -18, 0))
    render('Server_On.jpg' if on else 'Server_Off.jpg', 92)
    if on:
        a, b = px((-SW / 2, SY + SH / 2, 1)), px((SW / 2, SY - SH / 2, 1)); print('HOT screen', *a, *b); print('HOT rocker', *px((-21.4, -14.9, 2)), *px((-15.8, -17.8, 2)))


def glare():
    """What sits on the glass in front of the pixels: a soft reflection, dust and wiped fingerprints (alpha over the UI)."""
    w, h = 1024, 576; y, x = np.mgrid[0:h, 0:w]; u, v = x / w, y / h
    def scan(rel):
        img = bpy.data.images.load(str(ACG / rel)); img.scale(w, w); a = np.empty(w * w * 4, np.float32); img.pixels.foreach_get(a); return a.reshape(w, w, 4)[:h, :, 0]
    smear, dust = scan('Smear008/Smear008_1K-JPG_Roughness.jpg'), scan('SurfaceImperfections003/SurfaceImperfections003_1K-JPG_Opacity.jpg')
    band = np.exp(-(((u + v * .55) - .42) / .11) ** 2) * .5 + np.exp(-(((u + v * .55) - .68) / .035) ** 2) * .3
    light = band * (1 - v) * .085 + np.clip(smear - .5, 0, 1) * .10 + np.clip(dust - .55, 0, 1) * .16
    shade = np.clip(((2 * u - 1) ** 2 * .5 + (2 * v - 1) ** 2 * .5), 0, 1) ** 1.6 * .42
    alpha = np.clip(light + shade, 0, 1); a = np.zeros((h, w, 4), np.float32)
    for k, c in enumerate((.82, .9, 1)): a[..., k] = c * light / np.maximum(alpha, 1e-5)
    a[..., 3] = alpha; save('ScreenGlass.png', a)


# ------------------------------------------------------------------ 3. the patch panel: 34 ways to plug three leads into three ports
PITCH, X0 = 1.9, -10.45
PORTS = {0: 7, 1: 11, 2: 3}                                     # RecoveryRules: 0 = P07 workstations, 1 = P11 storage, 2 = P03 gateway
LEADS = (('R17', (.85, .26, .02), -8.2), ('D12', (.03, .13, .62), -3.4), ('S04', (.02, .34, .10), 1.4))
PY = 1.35


def port_x(n): return X0 + (n - 1) * PITCH


def plug(at, colour, seated):
    """RJ45 with its moulded boot. Seated: only the boot shows; loose: clear plug, gold contacts, pointing up."""
    x, y, z = at; boot = worn(f'boot {colour}', colour, 0, .42, dirt=.35, tile=5, seed=1.0, scratch=.15, under=tuple(c * .6 for c in colour))
    if seated:
        box((x, y, z + .55), (1.02, .82, 1.5), boot, .14, 4); box((x, y + .46, z + .2), (.5, .16, .9), plain('clear', (.8, .82, .8), .12, transmission=.9), .05)
        return
    clear = plain('clear', (.85, .87, .85), .12, transmission=.92)
    box((x, y, z), (1.02, 1.5, .8), boot, .16, 4); box((x, y + 1.5, z), (1.14, 1.75, .78), clear, .06)
    for k in range(8): box((x - .46 + k * .131, y + 2.05, z + .34), (.07, .55, .1), plain('gold', (.83, .58, .2), .25, 1), 0)
    box((x, y + 1.3, z), (.8, 1.0, .3), boot, .05)


def patch_scene():
    wipe(); engine(72); camera(24, 62)
    black = rack_rails(60, None); pan = worn('panel', (.020, .021, .023), .2, .48, dirt=.38, orange=.1, tile=18, seed=9.4, scratch=.5, under=(.22, .22, .22), edge=.3)
    hole = plain('hole', (.004, .004, .004), .9); white = plain('strip', (.66, .65, .58), .7); ink = plain('print ink', (.02, .02, .03), .7)
    sw = worn('switch', (.10, .12, .14), .3, .45, dirt=.3, tile=20, seed=6.0, scratch=.3, under=(.2, .2, .2))
    box((0, 6.9, -1), (70, 3.7, 4), sw, .08); box((0, 2.35, -1.2), (70, 5.1, 3.4), pan, .08); box((0, -6, -3.2), (70, 11, 3), black, .1)
    rng = random.Random(3)
    for k in range(16):
        x = -13 + k * 1.75; box((x, 5.75, 1.02), (1.3, 1.0, .1), hole, .04)
        if rng.random() < .75: box((x - .4, 6.5, 1.04), (.2, .13, .06), plain('led g', (.05, .9, .2), .4, emit=8), 0)
        if rng.random() < .3: box((x + .4, 6.5, 1.04), (.2, .13, .06), plain('led a', (1, .45, .04), .4, emit=7), 0)
    for n in range(0, 14):
        x = port_x(n); box((x, PY, .54), (1.62, 1.5, .12), worn('jack', (.05, .05, .055), 0, .5, dirt=.3, tile=6), .06); box((x, PY, .6), (1.2, .9, .06), hole, .02); box((x, PY + .5, .6), (.6, .22, .06), hole, .02)
        for k in range(8): box((x - .42 + k * .12, PY - .3, .62), (.05, .22, .03), plain('gold dim', (.35, .24, .09), .4, 1), 0)
        if n not in PORTS.values(): text(f'P{n:02d}', .5, plain('panel print', (.5, .5, .48), .6), (x, PY - 1.02, .51), 'b', 'CENTER')
    for n, a, c in ((3, 'P03  เกตเวย์', 'ขอบเครือข่าย · วง 10'), (7, 'P07  ห้องแล็บ', 'เครื่องลูกข่าย · วง 20'), (11, 'P11  คลัง', 'ที่เก็บข้อมูล · วง 30')):
        s = box((port_x(n), PY + 2.05, .53), (5.0, 1.75, .04), white, .02); s.rotation_euler.z = rng.uniform(-.012, .012)
        text(a, .86, ink, (port_x(n), PY + 2.42, .56), 'b', 'CENTER'); text(c, .6, ink, (port_x(n), PY + 1.62, .56), 'r', 'CENTER')
    for x in (-11.9, 11.9): screw(x, PY - 1.3, .5, .3)
    # other people's cables, left where they are
    old = worn('old cable', (.10, .105, .11), 0, .55, dirt=.4, tile=6, scratch=.1, under=(.2, .2, .2))
    for n, bx in ((1, -11.6), (12, 13.0)):
        x = port_x(n); box((x, PY, 1.1), (1.0, .8, 1.3), old, .14, 4); tube([(x, PY, 1.6), (x, PY - .7, 2.5), ((x * 2 + bx) / 3, PY - 3.6, 1.9), (bx, -9, -.6)], .24, old)
    # the cable register, taped to the blank panel
    card = box((8.2, -4.75, -1.62), (6.7, 3.8, .03), plain('card', (.70, .68, .58), .8), .01); card.rotation_euler.z = -.02
    for sx, sy in ((-1, 1), (1, 1)): t = box((8.2 + sx * 3.1, -4.75 + sy * 1.85, -1.58), (1.5, .55, .02), plain('tape', (.62, .56, .40), .35), 0); t.rotation_euler.z = sx * -.7
    text('ทะเบียนสาย', .78, ink, (5.15, -3.4, -1.59), 'b', rot=-.02)
    for k, (a, b) in enumerate((('R17', 'ออกอินเทอร์เน็ต นอกอาคาร'), ('D12', 'โต๊ะคอมพิวเตอร์ในแล็บ'), ('S04', 'แฟ้มข้อมูลนักศึกษา'))):
        text(a, .62, ink, (5.15, -4.35 - k * .85, -1.59), 'b', rot=-.02); text(b, .58, ink, (6.55, -4.38 - k * .85, -1.59), 'r', rot=-.02)
    lamp('SPOT', (7, -9, 42), 60000, (1, .94, .84), 1.4, (-.4, -.6, 0), 34, .95)
    lamp('AREA', (-32, 30, 34), 3600, (.45, .6, 1), 18, (0, 0, 0))


def patch():
    patch_scene(); tags = plain('tag', (.74, .73, .68), .6); ink = plain('print ink', (.02, .02, .03), .7)
    for i in range(3): print('HOT port', i, *px((port_x(PORTS[i]), PY, .6)))
    for i, (n, c, bx) in enumerate(LEADS): print('HOT tag', n, *px((bx, -5.0, 1.2)))
    states = [(a, b, c) for a in (-1, 0, 1, 2) for b in (-1, 0, 1, 2) for c in (-1, 0, 1, 2) if len({p for p in (a, b, c) if p >= 0}) == sum(p >= 0 for p in (a, b, c))]
    if DRAFT: states = [(-1, -1, -1), (2, 0, 1), (0, 1, 2)]
    for st in states:
        before = set(bpy.data.objects)
        for i, (name, colour, bx) in enumerate(LEADS):
            cable = worn(f'cable {name}', colour, 0, .45, dirt=.3, tile=5, seed=i * .7, scratch=.12, under=tuple(c * .55 for c in colour)); z = 1.0 + i * .75
            if st[i] < 0:   # hanging loose, hooked over the cable bar
                plug((bx + .25, -1.9, z + .3), colour, False)
                tube([(bx + .25, -2.5, z + .3), (bx + .1, -3.8, z + .2), (bx, -5.0, z), (bx - .2, -9, z - 1)], .28, cable)
            else:
                x = port_x(PORTS[st[i]]); plug((x, PY, .6), colour, True); d = x - bx; sag = -1.25 - abs(d) * .02
                tube([(x, PY, 1.7), (x - d * .03, PY - .75, 2.6 + i * .5), (x - d * .35, sag, 1.9 + i * .75), (bx + d * .05, -3.7, z + .2), (bx, -5.0, z), (bx - .2, -9, z - 1)], .28, cable)
                box((x - .55, PY + .62, .62), (.2, .13, .06), plain('led g', (.05, .9, .2), .4, emit=8), 0)
            t = box((bx + .9, -5.0, z + .34), (2.3, 1.15, .05), tags, .03); t.rotation_euler.z = .03 * (i - 1)
            text(name, .95, ink, (bx + .9, -5.05, z + .38), 'b', 'CENTER', rot=.03 * (i - 1))
        render('Patch_' + ''.join('x' if p < 0 else str(p) for p in st) + '.jpg', 88)
        for o in set(bpy.data.objects) - before: bpy.data.objects.remove(o, do_unlink=True)


if 'lock' in WANT: lock()
if 'server' in WANT: server(False); server(True); glare()
if 'patch' in WANT: patch()
print('PLATES DONE')
