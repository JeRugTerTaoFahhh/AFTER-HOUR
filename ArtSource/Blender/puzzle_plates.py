"""AFTER HOURS - the close-up pictures behind the puzzle screens (key cabinet lock, UPS breaker panel).
Run headless from the project root:
  blender -b --factory-startup --python ArtSource/Blender/puzzle_plates.py [-- lock panel] [-- draft]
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
DRAFT = 'draft' in ARGS; WANT = [a for a in ARGS if a != 'draft'] or ['lock', 'panel']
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


# ------------------------------------------------------------------ 2. the UPS breaker panel in the server room
# ServerPuzzle.Breakers keeps the same order, loads and names.
BREAKERS = (('ไฟห้องนี้', 3), ('สายไฟเบอร์', 2), ('แอร์', 5), ('เราเตอร์', 3), ('กล้องวงจรปิด', 2), ('พัดลมตู้', 2), ('แฟ้มนักศึกษา', 4), ('สวิตช์หลัก', 3))
BX, BY = [-27 + 6 * i for i in range(8)], -4.7
GAUGE, GS = (-23, 10), (12, 10)
NEEDLE = 31                                                   # frames: 0, .5, 1 ... 15 A


def panel(lit):
    """A grey steel distribution board. lit: the room's tubes are on; otherwise only the torch and the pilot lamps."""
    wipe(); engine(110); camera(64, 120)
    steel = worn('board', (.36, .37, .36), .1, .48, dirt=.5, orange=.2, tile=34, seed=2.4, scratch=.45, under=(.16, .15, .14))
    black = worn('bakelite', (.020, .020, .022), 0, .40, dirt=.35, tile=12, seed=5.1, scratch=.3, under=(.07, .07, .07), edge=.3)
    white = worn('moulding', (.60, .59, .54), 0, .42, dirt=.45, tile=12, seed=6.6, scratch=.25, under=(.35, .34, .30))
    hole = plain('hole', (.004, .004, .004), .9); ink = plain('print ink', (.02, .02, .03), .7); tape = plain('label tape', (.70, .69, .62), .6)
    box((0, 0, -.5), (90, 60, 1), steel, 0)
    for y in (17.2, 3.0, -14.4): box((0, y, .05), (90, .14, .3), steel, .06)
    for x in (-31, 31):
        for y in (16, 4.4, -15.6): screw(x, y, 0, .42)
    # ammeter: black case, cream face, red beyond ten
    gx, gy = GAUGE; box((gx, gy, .7), (GS[0], GS[1], 1.6), black, .35, 5); box((gx, gy + .55, 1.45), (GS[0] - 1.5, GS[1] - 2.9, .2), plain('dial', (.78, .75, .62), .6), .12)
    px0, py0, R = gx, gy - 2.6, 5.3
    def spoke(v, r): a = math.radians(142 - v / 15 * 104); return px0 + r * math.cos(a), py0 + r * math.sin(a), a
    for k in range(31):
        v = k / 2; x, y, a = spoke(v, R - (.28 if k % 2 == 0 else .16)); t = box((x, y, 1.57), (.56 if k % 2 == 0 else .3, .07 if k % 10 else .13, .02), plain('dial red', (.55, .03, .02), .6) if v > 10 else ink, 0); t.rotation_euler.z = a
        if k % 10 == 0: x, y, _ = spoke(v, R - 1.05); text(str(int(v)), .95, ink, (x, y, 1.57), 'b', 'CENTER')
    for k in range(40):
        x, y, a = spoke(10.1 + 4.9 * k / 39, R + .2); t = box((x, y, 1.565), (.22, .12, .02), plain('dial red', (.55, .03, .02), .6), 0); t.rotation_euler.z = a
    text('แอมป์', .85, ink, (gx, gy - .4, 1.57), 'b', 'CENTER'); text('โหลดเครื่องสำรองไฟ', .78, plain('case print', (.62, .62, .58), .6), (gx, gy - 4.1, 1.52), 'b', 'CENTER')
    cyl((px0, py0 + .1, 1.6), .55, .5, black, seg=40, bevel=.1)
    needle = link(bpy.data.objects.new('needle', None)); needle.location = (px0, py0, 1.78); n = box((R / 2 - .35, 0, 0), (R - .5, .1, .05), plain('needle', (.02, .02, .02), .5), 0); n.parent = needle
    # display: text is drawn over it by the HUD
    box((-4.7, 10.2, .5), (21, 10.8, 1.2), black, .3, 5); box((-4.7, 10.2, 1.05), (19.6, 9.4, .2), plain('display', (.006, .012, .010), .16), .05)
    # the technician's note
    nx, ny, rot = 19, 10.2, -.018; note = box((nx, ny, .1), (21.4, 13.6, .03), plain('note', (.72, .66, .44), .85), .01); note.rotation_euler.z = rot
    for sx in (-1, 1): t = box((nx + sx * 8.6, ny + 6.6 - sx * .15, .16), (3.4, 1.3, .02), plain('tape', (.62, .56, .40), .35), 0); t.rotation_euler.z = sx * .06
    pen = plain('pen', (.02, .05, .30), .7); red = plain('red pen', (.50, .03, .02), .7)
    text('เน็ตล่ม ทำตามนี้', 1.5, red, (nx - 9.7, ny + 4.9, .14), 'hand', rot=rot)
    for k, (t, col) in enumerate((('1. เปิด 4 ตัวนี้ให้ติดพร้อมกัน', pen), ('      สายไฟเบอร์', pen), ('      เราเตอร์', pen), ('      พัดลมตู้', pen), ('      สวิตช์หลัก', pen), ('2. ไฟสำรองจ่ายได้แค่ 10 แอมป์', pen), ('    ตัวอื่นปิดให้หมด  แล้วกดปุ่มเขียว', pen))):
        y = ny + 3.0 - k * 1.48; text(t, 1.34, col, (nx - 9.7 + (y - ny) * .018, y, .14), 'hand', rot=rot)
    text('ช่างวิทย์', 1.0, pen, (nx + 6.4, ny + 4.6, .14), 'hand', rot=rot + .05)
    # breakers on their rail
    box((-6, BY, .35), (49.5, 3.4, .7), worn('rail', (.5, .5, .5), .9, .4, dirt=.5, tile=9), .05); box((-6, BY, .1), (50.5, 13.6, .3), hole, .1)
    levers, pilots = [], []
    for i, (name, amp) in enumerate(BREAKERS):
        x = BX[i]; b = box((x, BY, 1.5), (5.5, 11.4, 2.6), white, .22, 4); m = box((x, BY + .5, 2.9), (5.5, 6.2, 1.6), white, .25, 4); cut(m, (x, BY + .5, 3.4), (2.3, 4.6, 2.4))
        box((x, BY + .5, 2.2), (2.3, 4.6, .1), hole, 0)
        for sx in (-1, 1): box((x + sx * 1.75, BY + .5, 3.73), (.12, 4.4, .04), plain('groove', (.22, .21, .19), .7), 0)
        text('เปิด', .72, ink, (x, BY + 3.02 + .95, 2.83), 'b', 'CENTER'); text('ปิด', .72, ink, (x, BY - 3.02 + .05, 2.83), 'b', 'CENTER')
        text(f'{amp} A', 1.55, ink, (x, BY - 4.35, 2.83), 'b', 'CENTER')
        for y in (BY + 5.1, BY - 5.1): cyl((x + 2.0, y, 2.8), .3, .1, worn('screw', (.55, .55, .56), 1, .34, dirt=.5, tile=3), seg=24, bevel=.03)
        piv = link(bpy.data.objects.new('lever', None)); piv.location = (x, BY + .5, 2.2); lev = box((0, 0, 1.5), (2.0, 1.5, 3.0), worn('lever', (.03, .07, .20), 0, .36, dirt=.25, tile=6, scratch=.2, under=(.1, .12, .2)), .22, 4); lev.parent = piv; levers.append(piv)
        pilots.append(cyl((x - 1.9, BY + 5.0, 2.86), .36, .3, plain('pilot off', (.03, .06, .03), .3), seg=28, bevel=.08))
        lx = x * 1.023; l = box((lx, -12.95, .12), (5.7, 1.9, .05), tape, .02); l.rotation_euler.z = random.Random(i * 5 + 2).uniform(-.012, .012); text(name, 1.02 if len(name) < 11 else .9, ink, (lx, -12.95, .17), 'b', 'CENTER')
    # start button
    bx, by = 25, BY + .4; box((bx, by, .3), (9.4, 10.6, .9), worn('button plate', (.48, .44, .05), .1, .45, dirt=.45, orange=.1, tile=16, scratch=.4), .2, 4)
    cyl((bx, by, 1.2), 3.5, 1.4, worn('collar', (.5, .5, .5), .95, .28, dirt=.35, tile=8), seg=96, bevel=.15); push = cyl((bx, by, 2.0), 2.9, 1.4, plain('push off', (.012, .10, .035), .3), seg=96, bevel=.3)
    text('เริ่มระบบ', 1.35, ink, (bx, by - 4.5, .78), 'b', 'CENTER'); l = box((bx, -12.95, .12), (8.6, 1.9, .05), tape, .02); text('กดเมื่อครบ 4 ตัว', 1.0, ink, (bx, -12.95, .17), 'b', 'CENTER')
    if lit: lamp('AREA', (8, 34, 70), 38000, (.90, 1, .93), 46, (0, 0, 0)); lamp('AREA', (-60, -20, 60), 6000, (.8, .9, 1), 40, (0, 0, 0)); lamp('SPOT', (14, -18, 78), 70000, (1, .94, .84), 2.0, (-2, 0, 0), 42, .95)
    else: lamp('SPOT', (14, -18, 78), 150000, (1, .94, .84), 2.0, (1, -.5, 0), 43, .98); lamp('AREA', (-60, 60, 70), 9000, (.45, .6, 1), 40, (0, 0, 0))
    green = plain('pilot on', (.05, .9, .2), .3, emit=9); ready = plain('push on', (.03, .75, .16), .3, emit=.8)
    def state(on):
        for p in levers: p.rotation_euler.x = -.5 if on else .5
        for p in pilots: p.data.materials[0] = green if on else plain('pilot off', (.03, .06, .03), .3)
        push.data.materials[0] = ready if on else plain('push off', (.012, .10, .035), .3)
    tag = 'Lit' if lit else 'Dark'
    def swing(v): needle.rotation_euler.z = math.radians(142 - v / 15 * 104)
    swing(0); state(False); render(f'Panel_Off_{tag}.jpg', 92); state(True); render(f'Panel_On_{tag}.jpg', 92); state(False)
    x0, y0 = px((gx - GS[0] / 2, gy + GS[1] / 2, 1.5)); w, h = 368, 308; x0 -= 2; y0 -= 2; atlas = np.ones((h * 4, w * 8, 4), np.float32)
    for f in range(NEEDLE):
        swing(f / 2); atlas[(f // 8) * h:(f // 8 + 1) * h, (f % 8) * w:(f % 8 + 1) * w] = pixels((x0, y0, x0 + w, y0 + h))
        if DRAFT and f % 10: continue
    save(f'Needle_{tag}.png', atlas)
    if lit:
        print('HOT gauge', x0, y0, w, h); print('HOT display', *px((-14.5, 14.9, 1.1)), *px((5.1, 5.5, 1.1)))
        for i in range(8): print('HOT breaker', i, *px((BX[i] - 3, BY + 6.2, 2.8)), *px((BX[i] + 3, BY - 6.2, 2.8)))
        print('HOT start', *px((bx, by, 2.6))); print('HOT ticks', [px((nx - 8.6 + (3.0 - k * 1.48) * .018, ny + 3.0 - k * 1.48 - .15, .14)) for k in (1, 2, 3, 4)])


if 'lock' in WANT: lock()
if 'panel' in WANT: panel(True); panel(False)
print('PLATES DONE')
