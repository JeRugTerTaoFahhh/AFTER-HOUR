"""AFTER HOURS - the press photo of the EE-417 fire, rendered as a real night news photo (Cycles) for the newspaper print.
Run headless from the project root:
  blender -b --factory-startup --python ArtSource/Blender/press_photo.py
  (set AH_PHOTO_QUICK=1 for a small, low-sample test frame)
Writes ArtSource/Blender/PressPhotos/Fire_EE417.png (finished photo) and Fire_EE417_raw.png (straight from Cycles).

The building is a generic 1980s Thai faculty block (concrete frame, deep sunshade ledges with stained undersides, ribbon
windows with blinds, condenser units on the ledges, open ground floor full of parked motorbikes); nothing is copied from
a real campus. Shot from across the road by a reporter standing behind the crowd: one fourth-floor window burning, flames
rolling under the ledge, a smoke column lit orange from below, a fire engine with its ladder up and a hose stream, sodium
street lights, Thai power cables, red-and-white kerbs, a rescue pickup, onlookers holding up phones. The finish (bloom,
sensor noise, slight tilt, vignetting) is done in numpy after the render so it reads as a camera, not a CG frame.
"""
import bpy, bmesh, math, random, os
import numpy as np
from pathlib import Path
from mathutils import Vector, noise

ROOT = Path.cwd(); OUT = ROOT / 'ArtSource/Blender/PressPhotos'; OUT.mkdir(parents=True, exist_ok=True)
QUICK = os.environ.get('AH_PHOTO_QUICK', '') == '1'
for o in list(bpy.data.objects): bpy.data.objects.remove(o, do_unlink=True)
scene = bpy.context.scene; COL = scene.collection; rng = random.Random(417)


# ================================================================== node helpers (shader maths without the clutter)
def _in(nt, sock, v):
    if v is None: return
    if isinstance(v, (int, float, tuple)): sock.default_value = v
    else: nt.links.new(v, sock)


def M(nt, op, a, b=None, c=None, clamp=False):
    n = nt.nodes.new('ShaderNodeMath'); n.operation = op; n.use_clamp = clamp
    for i, v in enumerate((a, b, c)): _in(nt, n.inputs[i], v)
    return n.outputs[0]


def VM(nt, op, a, b=None):
    n = nt.nodes.new('ShaderNodeVectorMath'); n.operation = op; _in(nt, n.inputs[0], a); _in(nt, n.inputs[1], b)
    return n.outputs['Value'] if op in ('LENGTH', 'DOT_PRODUCT', 'DISTANCE') else n.outputs['Vector']


def XYZ(nt, v):
    n = nt.nodes.new('ShaderNodeSeparateXYZ'); _in(nt, n.inputs[0], v); return n.outputs['X'], n.outputs['Y'], n.outputs['Z']


def C3(nt, x, y, z):
    n = nt.nodes.new('ShaderNodeCombineXYZ')
    for i, v in enumerate((x, y, z)): _in(nt, n.inputs[i], v)
    return n.outputs[0]


def NOISE(nt, vec, scale=1., detail=4., rough=.5, dist=0., w=None):
    n = nt.nodes.new('ShaderNodeTexNoise')
    if w is not None: n.noise_dimensions = '4D'; n.inputs['W'].default_value = w
    _in(nt, n.inputs['Vector'], vec); n.inputs['Scale'].default_value = scale; n.inputs['Detail'].default_value = detail
    n.inputs['Roughness'].default_value = rough; n.inputs['Distortion'].default_value = dist
    return n.outputs['Fac'], n.outputs['Color']


def MR(nt, v, a, b, c=0., d=1.):
    n = nt.nodes.new('ShaderNodeMapRange'); n.clamp = True; _in(nt, n.inputs['Value'], v)
    for k, val in zip(('From Min', 'From Max', 'To Min', 'To Max'), (a, b, c, d)): _in(nt, n.inputs[k], float(val) if isinstance(val, (int, float)) else val)
    return n.outputs['Result']


def COORD(nt, kind='Object'): return nt.nodes.new('ShaderNodeTexCoord').outputs[kind]
def POS(nt): return nt.nodes.new('ShaderNodeNewGeometry').outputs['Position']


def bsdf_of(m): return next(n for n in m.node_tree.nodes if n.type == 'BSDF_PRINCIPLED')


# ================================================================== materials
_mats = {}


def mat(name, rgb, rough=.8, metal=0., emit=None, strength=0.):
    key = (name, tuple(round(c, 3) for c in rgb), rough, metal, emit, strength)
    if key in _mats: return _mats[key]
    m = bpy.data.materials.new(name); m.use_nodes = True; b = bsdf_of(m)
    b.inputs['Base Color'].default_value = (*rgb, 1); b.inputs['Roughness'].default_value = rough; b.inputs['Metallic'].default_value = metal
    if emit:
        b.inputs['Emission Color'].default_value = (*emit, 1); b.inputs['Emission Strength'].default_value = strength
    _mats[key] = m; return m


def concrete(name, rgb, streak=.6):
    """Tropical concrete: black mould streaks running down from every ledge, blotchy patches, a little bump."""
    m = mat(name, rgb, .93); nt = m.node_tree; b = bsdf_of(m); p = POS(nt)
    st, _ = NOISE(nt, VM(nt, 'MULTIPLY', p, (5., 5., .22)), 1, 5, .55)
    s = MR(nt, st, .42, .72)
    _, _, z = XYZ(nt, p); u = M(nt, 'FRACT', M(nt, 'DIVIDE', z, FL))
    under = MR(nt, u, .25, .98)                                   # dirtiest just under the ledge above
    mot, _ = NOISE(nt, p, .35, 6, .6)
    k = M(nt, 'MULTIPLY', M(nt, 'SUBTRACT', 1, M(nt, 'MULTIPLY', M(nt, 'MULTIPLY', s, under), streak)), MR(nt, mot, .3, .7, .78, 1.08))
    col = nt.nodes.new('ShaderNodeVectorMath'); col.operation = 'SCALE'; col.inputs[0].default_value = rgb; _in(nt, col.inputs['Scale'], k)
    nt.links.new(col.outputs['Vector'], b.inputs['Base Color'])
    bp = nt.nodes.new('ShaderNodeBump'); bp.inputs['Strength'].default_value = .25
    fine, _ = NOISE(nt, p, 14, 6, .7); nt.links.new(fine, bp.inputs['Height']); nt.links.new(bp.outputs['Normal'], b.inputs['Normal'])
    return m


def wet_road():
    """Asphalt soaked by the hoses: puddles mirror-smooth, the rest rough; fine aggregate bump."""
    m = mat('Asphalt', (.03, .03, .032), .5); nt = m.node_tree; b = bsdf_of(m); p = POS(nt)
    pud, _ = NOISE(nt, p, .18, 4, .5); r = MR(nt, pud, .42, .58, .55, .04)
    nt.links.new(r, b.inputs['Roughness'])
    bp = nt.nodes.new('ShaderNodeBump'); bp.inputs['Strength'].default_value = .08
    fine, _ = NOISE(nt, p, 60, 4, .7); nt.links.new(fine, bp.inputs['Height']); nt.links.new(bp.outputs['Normal'], b.inputs['Normal'])
    return m


def shutter():
    """Aluminium roller shutter on the engine's lockers: horizontal ribs from a wave texture bump."""
    m = mat('Shutter', (.62, .63, .65), .35, .85); nt = m.node_tree; b = bsdf_of(m)
    wv = nt.nodes.new('ShaderNodeTexWave'); wv.wave_type = 'BANDS'; wv.bands_direction = 'Z'; wv.inputs['Scale'].default_value = 9
    nt.links.new(COORD(nt, 'Object'), wv.inputs['Vector'])
    bp = nt.nodes.new('ShaderNodeBump'); bp.inputs['Strength'].default_value = .6; nt.links.new(wv.outputs['Fac'], bp.inputs['Height'])
    nt.links.new(bp.outputs['Normal'], b.inputs['Normal']); return m


def water():
    m = bpy.data.materials.new('Water'); m.use_nodes = True; nt = m.node_tree
    for n in list(nt.nodes):
        if n.type != 'OUTPUT_MATERIAL': nt.nodes.remove(n)
    out = next(n for n in nt.nodes if n.type == 'OUTPUT_MATERIAL')
    tr = nt.nodes.new('ShaderNodeBsdfTransparent'); em = nt.nodes.new('ShaderNodeEmission'); em.inputs['Color'].default_value = (.85, .9, 1, 1)
    em.inputs['Strength'].default_value = 1.2; mx = nt.nodes.new('ShaderNodeMixShader'); mx.inputs[0].default_value = .45
    nt.links.new(tr.outputs[0], mx.inputs[1]); nt.links.new(em.outputs[0], mx.inputs[2]); nt.links.new(mx.outputs[0], out.inputs['Surface'])
    return m


def volume_mat(name):
    m = bpy.data.materials.new(name); m.use_nodes = True; nt = m.node_tree
    for n in list(nt.nodes):
        if n.type != 'OUTPUT_MATERIAL': nt.nodes.remove(n)
    out = next(n for n in nt.nodes if n.type == 'OUTPUT_MATERIAL')
    vol = nt.nodes.new('ShaderNodeVolumePrincipled'); nt.links.new(vol.outputs[0], out.inputs['Volume'])
    return m, nt, vol


# ================================================================== geometry helpers
def mesh_obj(name, bm, m, loc=(0, 0, 0), smooth=False):
    if smooth:
        for f in bm.faces: f.smooth = True
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free()
    o = bpy.data.objects.new(name, me); COL.objects.link(o); o.location = loc
    if m: me.materials.append(m)
    return o


def box(name, c, s, m, rot=(0, 0, 0), bevel=0.):
    bm = bmesh.new(); bmesh.ops.create_cube(bm, size=1)
    for v in bm.verts: v.co = Vector((v.co.x * s[0], v.co.y * s[1], v.co.z * s[2]))
    o = mesh_obj(name, bm, m, c); o.rotation_euler = rot
    if bevel:
        bv = o.modifiers.new('Bevel', 'BEVEL'); bv.width = bevel; bv.segments = 2; bv.limit_method = 'NONE'
    return o


def cyl(name, a, b, r0, r1=None, m=None, seg=14, smooth=True):
    a, b = Vector(a), Vector(b); d = b - a
    bm = bmesh.new(); bmesh.ops.create_cone(bm, cap_ends=True, segments=seg, radius1=r0, radius2=r0 if r1 is None else r1, depth=max(d.length, 1e-3))
    o = mesh_obj(name, bm, m, (a + b) / 2, smooth); o.rotation_mode = 'QUATERNION'
    o.rotation_quaternion = Vector((0, 0, 1)).rotation_difference(d); return o


def ball(name, c, r, m, sc=(1, 1, 1), seg=14):
    bm = bmesh.new(); bmesh.ops.create_uvsphere(bm, u_segments=seg, v_segments=seg // 2 + 2, radius=r)
    for v in bm.verts: v.co = Vector((v.co.x * sc[0], v.co.y * sc[1], v.co.z * sc[2]))
    return mesh_obj(name, bm, m, c, True)


def wire(name, pts, r, m):
    cu = bpy.data.curves.new(name, 'CURVE'); cu.dimensions = '3D'; cu.bevel_depth = r; cu.bevel_resolution = 2
    sp = cu.splines.new('POLY'); sp.points.add(len(pts) - 1)
    for p, q in zip(sp.points, pts): p.co = (q[0], q[1], q[2], 1)
    o = bpy.data.objects.new(name, cu); COL.objects.link(o); cu.materials.append(m); return o


def light(kind, c, energy, rgb, size=.3, rot=(0, 0, 0), spot=None):
    d = bpy.data.lights.new('L', kind); d.energy = energy; d.color = rgb
    if kind in ('POINT', 'SPOT'): d.shadow_soft_size = size
    if kind == 'AREA': d.size = size
    if spot: d.spot_size = math.radians(spot); d.spot_blend = .6
    o = bpy.data.objects.new('L', d); COL.objects.link(o); o.location = c; o.rotation_euler = rot; return o


# ================================================================== palette
FL, BAY, BAYS = 3.6, 3.6, 13; X0 = -BAYS * BAY / 2; WID = BAYS * BAY
FB = 8; fx = X0 + BAY * (FB + .5); fz = 3 * FL           # the burning bay: floor 4 (index 3), x = 7.2
CONC = concrete('Concrete', (.60, .58, .54)); CONC_D = concrete('ConcreteDark', (.44, .43, .41), .4)
PAINT = concrete('Painted', (.70, .66, .58), .5)
GLASS = [mat(f'Glass{k}', (.012, .014, .018), r) for k, r in enumerate((.03, .08, .16))]
SOOTGLASS = mat('SootGlass', (.004, .004, .004), .5)
ROOMDARK = mat('Room', (.05, .05, .05), 1); CEIL = mat('Ceiling', (.25, .25, .24), 1)
BLIND = mat('Blind', (.62, .60, .55), .8); CURTAIN = mat('Curtain', (.25, .30, .42), .9)
FRAME = mat('Frame', (.30, .31, .32), .45, .7); SOOT = mat('Soot', (.015, .013, .012), 1)
TUBE = mat('Tube', (.9, .95, 1), 1, 0, (.82, .92, 1), 9)
ROAD = wet_road(); PAVE = mat('Pavement', (.32, .30, .27), .8)
KERB_R = mat('KerbRed', (.45, .05, .04), .6); KERB_W = mat('KerbWhite', (.70, .70, .66), .6)
LINE = mat('LinePaint', (.70, .62, .25), .6)
TRUCK = mat('TruckRed', (.42, .02, .02), .28, .0); TRUCK_D = mat('TruckDark', (.06, .06, .065), .5, .5)
ALU = mat('Ladder', (.75, .76, .78), .3, 1.); CHROME = mat('Chrome', (.8, .8, .82), .15, 1.); SHUT = shutter()
RUBBER = mat('Rubber', (.015, .015, .015), .85); HUB = mat('Hub', (.5, .5, .5), .4, .8)
REFL = mat('Reflective', (.85, .85, .7), .35); REFL_Y = mat('ReflectiveY', (.85, .75, .1), .35)
HEAD = mat('Headlight', (1, .95, .85), .2, 0, (1, .93, .8), 60); TAIL = mat('Tail', (1, .1, .05), .3, 0, (1, .05, .02), 25)
BEACON_R = mat('BeaconR', (1, .1, .1), .3, 0, (1, .04, .03), 160); BEACON_B = mat('BeaconB', (.2, .3, 1), .3, 0, (.1, .25, 1), 160)
BEACON_DIM = mat('BeaconDim', (.4, .05, .05), .3, 0, (1, .05, .03), 6); AMBER = mat('Amber', (1, .5, .05), .3, 0, (1, .45, .03), 120)
SODIUM = mat('Sodium', (1, .6, .25), 1, 0, (1, .50, .14), 45)
POLE = mat('PoleConcrete', (.35, .34, .32), .85); CABLE = mat('Cable', (.01, .01, .01), .5)
LEAF = mat('Leaf', (.012, .03, .014), .9); BARK = mat('Bark', (.03, .025, .02), .9)
HOSE = mat('Hose', (.55, .50, .40), .7); PICKUP = mat('PickupWhite', (.65, .65, .63), .3, .1)
CONE = mat('Cone', (.8, .2, .02), .5); WATER = water()
SKIN = [(.36, .23, .16), (.42, .28, .19), (.30, .19, .13)]
HAIR = mat('Hair', (.012, .01, .009), .45)


# ================================================================== the building: 5 floors x 3.6 m, front face y = 0
box('Mass', (0, 9.5, FL * 5 / 2 + .4), (WID + .6, 9, FL * 5 + .8), CONC_D)
LIT = {(1, 1): 'tube', (2, 11): 'tube', (4, 3): 'tube', (1, 9): 'tube', (2, 4): 'dim'}
for f in range(5):
    z = f * FL
    box(f'Slab{f}', (0, 2.6, z + .05), (WID, 5, .1), ROOMDARK); box(f'Ceil{f}', (0, 2.6, z + FL - .12), (WID, 5, .06), CEIL)
    box(f'Back{f}', (0, 5.0, z + FL / 2), (WID, .1, FL), ROOMDARK)
    box(f'Ledge{f}', (0, -.65, z + FL), (WID + .8, 1.3, .12), CONC)                 # sunshade ledge, 1.3 m deep
    box(f'LedgeLip{f}', (0, -1.27, z + FL + .1), (WID + .8, .1, .26), CONC)
    if f == 0: continue
    box(f'Spandrel{f}', (0, -.15, z + .55), (WID + .6, .3, 1.1), PAINT)
    for b in range(BAYS):
        cx = X0 + BAY * (b + .5); fire = (f, b) == (3, FB); near = f == 3 and abs(b - FB) == 1
        if not fire:
            box(f'Glass{f}_{b}', (cx, .25, z + 2.3), (BAY - .35, .03, 2.38), SOOTGLASS if near else rng.choice(GLASS))
        if (f, b) in LIT:                                                                # someone left the tubes on
            for k in range(3): box(f'Tube{f}_{b}_{k}', (cx - 1 + k, 2.4, z + FL - .2), (.06, 1.2, .04), TUBE)
            box(f'LitWall{f}_{b}', (cx, 4.9, z + 1.8), (BAY - .3, .05, 3), mat('LitWall', (.6, .62, .6), 1, 0, (.75, .85, .9), .25 if LIT[(f, b)] == 'tube' else .05))
        elif not fire and rng.random() < .6:                                            # venetian blinds at odd drops
            drop = rng.uniform(.4, 2.3); box(f'Blind{f}_{b}', (cx + rng.uniform(-.3, .3), .45, z + 3.45 - drop / 2), (BAY - .5 - rng.uniform(0, 1.2), .02, drop), BLIND if rng.random() < .7 else CURTAIN)
        for k in (-1, 0, 1):
            box(f'Mullion{f}_{b}_{k}', (cx + k * (BAY - .35) / 3, .2, z + 2.3), (.06, .07, 2.4), SOOT if fire else FRAME)
        box(f'Transom{f}_{b}', (cx, .2, z + 2.95), (BAY - .35, .07, .05), SOOT if fire else FRAME)
        if not fire and rng.random() < .22:                                             # condenser unit on the ledge
            ux = cx + rng.uniform(-1, 1); box(f'Cond{f}_{b}', (ux, -.85, z - .0 + .42), (.85, .32, .62), mat('Condenser', (.62, .62, .6), .6), bevel=.02)
            cyl(f'Fan{f}_{b}', (ux - .12, -1.02, z + .42), (ux - .12, -1.03, z + .42), .22, m=mat('Grille', (.05, .05, .05), .6))
for b in range(BAYS + 1):
    box(f'Column{b}', (X0 + BAY * b, -.2, FL * 2.5 + .4), (.4, .45, FL * 5 + .8), CONC)
box('Parapet', (0, -.2, FL * 5 + .55), (WID + .7, .5, .9), CONC)
box('RoofRoom', (-8, 4, FL * 5 + 1.8), (7, 5, 3.2), CONC_D); box('Tank', (9, 5, FL * 5 + 1.6), (3, 2.4, 2.4), mat('Tank', (.5, .5, .52), .5, .4))
cyl('Antenna', (-6, 3, FL * 5 + 3.4), (-6, 3, FL * 5 + 7), .03, m=FRAME)
# Open ground floor (pilotis), tubes on, motorbikes parked in rows.
for k in range(12): box(f'LobbyTube{k}', (X0 + 2 + k * 3.7, 2.5, FL - .25), (1.2, .08, .04), TUBE)
box('LobbyBack', (0, 7.5, FL / 2), (WID, .1, FL), mat('LobbyWall', (.55, .55, .5), .9))
for k in range(18):
    mx = X0 + 3 + k * 2.35 + rng.uniform(-.3, .3)
    if abs(mx - (fx - 7)) < 6: continue
    for s in (-1, 1): cyl(f'MbWheel{k}{s}', (mx, 1.6 + s * .62, .3), (mx + .1, 1.6 + s * .62, .3), .3, m=RUBBER)
    box(f'MbBody{k}', (mx, 1.6, .62), (.3, 1.2, .45), mat('Mb', rng.choice(((.05, .05, .06), (.4, .03, .03), (.6, .6, .62), (.05, .1, .3))), .3, .2), bevel=.05)
    box(f'MbSeat{k}', (mx, 1.45, .9), (.28, .6, .1), RUBBER)
box('Kerb', (0, -2.6, .09), (WID + 30, .3, .18), PAVE)
for k in range(int((WID + 30) / 1.0)):                     # Thai kerb paint: alternating red and white blocks
    box(f'KerbPaint{k}', (-WID / 2 - 15 + k + .5, -2.76, .1), (1.0, .02, .18), KERB_R if k % 2 else KERB_W)
box('Footpath', (0, -1.3, .1), (WID + 30, 2.6, .2), PAVE)

# ================================================================== the fire
FIRE_IN, nt, vol = volume_mat('FireRoom')
p = COORD(nt); x, y, z = XYZ(nt, p)
n1, _ = NOISE(nt, VM(nt, 'MULTIPLY', p, (1.5, 1.5, .6)), 1, 6, .6, .6, w=3.1)
h = MR(nt, z, -1.0, 2.4)                                                   # 0 = room floor, 1 = ceiling
f = M(nt, 'MULTIPLY', M(nt, 'ADD', M(nt, 'MULTIPLY', M(nt, 'SUBTRACT', n1, .4), 4.), M(nt, 'SUBTRACT', .8, M(nt, 'MULTIPLY', h, .9))), 1., clamp=True)
smk = MR(nt, h, .62, .95, 0, 4.)                                            # a hot smoke layer under the ceiling
nt.links.new(M(nt, 'ADD', M(nt, 'MULTIPLY', f, 1.2), smk), vol.inputs['Density'])
vol.inputs['Color'].default_value = (.05, .04, .03, 1)
bb = nt.nodes.new('ShaderNodeBlackbody'); nt.links.new(M(nt, 'MULTIPLY_ADD', f, 1100, 900), bb.inputs['Temperature'])
nt.links.new(bb.outputs[0], vol.inputs['Emission Color']); nt.links.new(M(nt, 'MULTIPLY', M(nt, 'POWER', f, 2.0), 40), vol.inputs['Emission Strength'])
fd = box('FireRoomDomain', (fx, .1, fz + 1.1), (1, 1, 1), FIRE_IN)
fd.data.vertices.foreach_set('co', [c for v in fd.data.vertices for c in (v.co.x * 3.3, .1 + (v.co.y + .5) * 3.8, -1.0 + (v.co.z + .5) * 3.4)])
fd.data.update()

# Flames rolling out of the window head, under the ledge, and licking up past its lip.
FIRE_OUT, nt, vol = volume_mat('FireOut')
p = COORD(nt); x, y, z = XYZ(nt, p)                                        # origin: window head on the facade plane
n2, _ = NOISE(nt, VM(nt, 'MULTIPLY', p, (2.2, 1.6, .9)), 1, 7, .65, 1.2, w=7.7)
ax = MR(nt, M(nt, 'ABSOLUTE', x), 1.0, 2.0, 1, 0)                          # the window's width, fading at the sides
under = M(nt, 'MULTIPLY', MR(nt, z, -.9, -.05), MR(nt, y, -1.45, .3, .5, 1))
above = M(nt, 'MULTIPLY', MR(nt, z, .1, 2.0, 1, 0), MR(nt, M(nt, 'ABSOLUTE', M(nt, 'ADD', y, 1.35)), .9, .15))
env = M(nt, 'MULTIPLY', M(nt, 'MAXIMUM', under, M(nt, 'MULTIPLY', above, .95)), ax)
f2 = M(nt, 'MULTIPLY', M(nt, 'ADD', n2, M(nt, 'SUBTRACT', M(nt, 'MULTIPLY', env, 1.0), 1.0)), 8., clamp=True)
nt.links.new(M(nt, 'MULTIPLY', f2, 1.6), vol.inputs['Density']); vol.inputs['Color'].default_value = (.03, .025, .02, 1)
bb = nt.nodes.new('ShaderNodeBlackbody'); nt.links.new(M(nt, 'MULTIPLY_ADD', f2, 800, 950), bb.inputs['Temperature'])
nt.links.new(bb.outputs[0], vol.inputs['Emission Color']); nt.links.new(M(nt, 'MULTIPLY', M(nt, 'POWER', f2, 1.6), 28), vol.inputs['Emission Strength'])
od = box('FireOutDomain', (fx, 0, fz + 3.5), (1, 1, 1), FIRE_OUT)
od.data.vertices.foreach_set('co', [c for v in od.data.vertices for c in (v.co.x * 4.2, -2.7 + (v.co.y + .5) * 3.2, -1.0 + (v.co.z + .5) * 3.3)])
od.data.update()

# Smoke: a column that pours off the ledge lip, leans away with the breeze and spreads, billowing.
SMOKE, nt, vol = volume_mat('Smoke')
p = COORD(nt)                                                              # origin: ledge lip above the fire
_, warp = NOISE(nt, VM(nt, 'MULTIPLY', p, (.13, .13, .13)), 1, 3, .5, 0, w=1.3)
_, warp2 = NOISE(nt, VM(nt, 'MULTIPLY', p, (.5, .5, .5)), 1, 2, .5, 0, w=6.1)
pw = VM(nt, 'ADD', p, VM(nt, 'MULTIPLY', VM(nt, 'SUBTRACT', warp, (.5, .5, .5)), (5.5, 5.0, 3.5)))
pw = VM(nt, 'ADD', pw, VM(nt, 'MULTIPLY', VM(nt, 'SUBTRACT', warp2, (.5, .5, .5)), (1.4, 1.4, 1.4)))
x, y, z = XYZ(nt, pw); zz = M(nt, 'MAXIMUM', z, 0)
xc = M(nt, 'ADD', M(nt, 'MULTIPLY', zz, .22), M(nt, 'MULTIPLY', M(nt, 'MULTIPLY', zz, zz), .018))
yc = M(nt, 'SUBTRACT', -.6, M(nt, 'MULTIPLY', zz, .16))
r = M(nt, 'ADD', 1.4, M(nt, 'MULTIPLY', zz, .36))
dx = M(nt, 'DIVIDE', M(nt, 'SUBTRACT', x, xc), r); dy = M(nt, 'DIVIDE', M(nt, 'SUBTRACT', y, yc), M(nt, 'MULTIPLY', r, .85))
d = M(nt, 'SQRT', M(nt, 'ADD', M(nt, 'MULTIPLY', dx, dx), M(nt, 'MULTIPLY', dy, dy)))
shape = MR(nt, d, 1.25, .2)
bil, _ = NOISE(nt, pw, .32, 8, .6, .25, w=4.2)                              # cauliflower billows
dens = M(nt, 'MULTIPLY', M(nt, 'ADD', M(nt, 'MULTIPLY', shape, 1.1), M(nt, 'SUBTRACT', M(nt, 'MULTIPLY', bil, 3.0), 1.75)), 2.6, clamp=True)
_, _, zr = XYZ(nt, p)
dens = M(nt, 'MULTIPLY', M(nt, 'MULTIPLY', dens, MR(nt, zr, -.3, .8)), MR(nt, zr, 12, 24, 1, .35))
nt.links.new(M(nt, 'MULTIPLY', dens, 2.0), vol.inputs['Density'])
vol.inputs['Color'].default_value = (.46, .43, .40, 1); vol.inputs['Anisotropy'].default_value = .25
nt.links.new(M(nt, 'MULTIPLY', M(nt, 'MULTIPLY', dens, M(nt, 'POWER', MR(nt, zr, -.5, 7, 1, 0), 2)), 1.4), vol.inputs['Emission Strength'])
vol.inputs['Emission Color'].default_value = (1, .33, .06, 1)
sd = box('SmokeDomain', (fx, -1.3, fz + FL + .2), (1, 1, 1), SMOKE)
sd.data.vertices.foreach_set('co', [c for v in sd.data.vertices for c in (-7 + (v.co.x + .5) * 24, -13 + (v.co.y + .5) * 13.4, -.6 + (v.co.z + .5) * 26)])
sd.data.update()
# What the flames throw on everything: the room glow, the window, the ledge underside and the base of the plume.
light('POINT', (fx, 2.0, fz + 1.4), 6000, (1, .42, .12), 1.2)
light('AREA', (fx, -.3, fz + 2.3), 2200, (1, .45, .14), 3.0, (math.radians(-90), 0, 0))   # faces the street (-Y)
light('POINT', (fx, -1.6, fz + 3.2), 1500, (1, .40, .10), 1.2)
light('POINT', (fx + .6, -2.0, fz + 4.8), 1800, (1, .42, .12), 1.5)
light('POINT', (fx + 1.0, -2.8, fz + FL + 1.8), 3500, (1, .40, .12), 3.0)   # glow scattered inside the plume
box('SootStain', (fx + .5, -.31, fz + FL + .7), (BAY + .4, .01, 1.25), SOOT)
box('SootLip', (fx + .3, -1.33, fz + FL + .1), (BAY + .6, .01, .27), SOOT)


# ================================================================== people (jointed, not beans)
def human(x, y, h, yaw, pose, shirt, pants, seed, skirt=False, helmet=None, bands=None, parent=None):
    r = random.Random(seed); s = h / 1.7; c, sn = math.cos(yaw), math.sin(yaw); skin = mat('Skin', r.choice(SKIN), .5)
    sh_m = mat('Cloth', shirt, .85); pa_m = mat('Cloth', pants, .85); objs = []
    def P(px, py, pz): return Vector((x + (px * c - py * sn) * s, y + (px * sn + py * c) * s, pz * s))
    def limb(a, b, r0, r1, m): objs.append(cyl('Limb', P(*a), P(*b), r0 * s, r1 * s, m, 10)); objs.append(ball('Joint', P(*b), r1 * s, m, seg=10))
    hip, shz = .92, 1.40
    sway = r.uniform(-.04, .04)
    for side in (-1, 1):                                                   # legs
        kx = side * .1 + (sway if side > 0 else 0)
        if skirt:
            limb((side * .08, 0, .5), (side * .09, .02, .27), .055, .045, skin); limb((side * .09, .02, .27), (side * .1, 0, .06), .045, .035, skin)
        else:
            limb((side * .09, 0, hip - .02), (kx, .03, .5), .085, .062, pa_m); limb((kx, .03, .5), (side * .11, -.01, .07), .06, .045, pa_m)
        objs.append(box('Shoe', P(side * .11, .06, .035), (.1 * s, .26 * s, .07 * s), RUBBER, (0, 0, yaw)))
    if skirt: objs.append(cyl('Skirt', P(0, 0, hip + .02), P(0, .0, .5), .17 * s, .22 * s, pa_m, 16))
    torso = cyl('Torso', P(0, 0, hip - .06), P(0, 0, shz - .02), .16 * s, .2 * s, sh_m, 16); torso.scale = (1, .62, 1)
    torso.rotation_mode = 'XYZ'; torso.rotation_euler = (0, 0, yaw); objs.append(torso)
    objs.append(ball('Pelvis', P(0, 0, hip - .02), .16 * s, pa_m if not skirt else sh_m, (1, .65, .6)))
    objs.append(ball('Shoulders', P(0, 0, shz - .04), .2 * s, sh_m, (1, .6, .45)))
    objs.append(cyl('Neck', P(0, .01, shz - .02), P(0, .02, shz + .1), .05 * s, .048 * s, skin, 10))
    hd = ball('Head', P(0, .03, shz + .21), .105 * s, HAIR, (.9, 1, 1.12)); hd.rotation_euler = (0, 0, yaw); objs.append(hd)
    if helmet: objs.append(ball('Helmet', P(0, .03, shz + .27), .135 * s, mat('Helmet', helmet, .35), (1, 1.15, .75)))
    arms = {'down': ((.24, -.02, 1.12), (.25, .06, .86)), 'phone': ((.22, .25, 1.18), (.07, .38, 1.48)),
            'hips': ((.34, -.08, 1.15), (.18, .0, .98)), 'cross': ((.22, .14, 1.12), (-.06, .2, 1.18)),
            'point': ((.28, .22, 1.45), (.34, .5, 1.68)), 'mouth': ((.2, .2, 1.18), (.05, .16, 1.5)), 'hose': ((.22, .3, 1.15), (.05, .55, 1.05))}
    for side in (-1, 1):
        if pose in ('cross', 'hips', 'hose', 'phone2'): key = 'phone' if pose == 'phone2' else pose
        else: key = pose if side > 0 else 'down'
        (ex, ey, ez), (hx, hy, hz) = arms.get(key, arms['down'])
        ex, hx = ex * side, hx * side
        limb((side * .19, 0, shz - .05), (ex, ey, ez), .052, .044, sh_m); limb((ex, ey, ez), (hx, hy, hz), .042, .036, skin)
        if key == 'phone' and side > 0:
            objs.append(box('Phone', P(hx - .02 * side, hy + .03, hz + .06), (.075 * s, .01 * s, .15 * s), mat('PhoneScreen', (1, 1, 1), .2, 0, (.8, .88, 1), 8), (math.radians(-12), 0, yaw)))
    if bands:                                                                    # reflective bands on a firefighter's coat
        for bz in (1.0, 1.25): objs.append(cyl('Band', P(0, 0, bz), P(0, 0, bz + .05), .205 * s, .205 * s, bands, 16))
    if parent:
        for o in objs: o.parent = parent
    return objs


CLOTHES = [(.80, .80, .78), (.82, .82, .80), (.05, .05, .06), (.12, .16, .30), (.35, .06, .06), (.20, .20, .18), (.45, .40, .30), (.07, .22, .16), (.6, .55, .5)]
crowd = []
for k in range(32):                                                              # onlookers on the far footpath, backs to us
    px = fx - 17 + rng.random() * 26; py = rng.uniform(-27.5, -15.0); hh = rng.uniform(1.52, 1.78)
    if abs(py + 18.5) < 1 and rng.random() < .5: continue
    student = rng.random() < .45
    shirt = (.84, .84, .82) if student else rng.choice(CLOTHES); pants = (.03, .03, .035) if student else rng.choice(CLOTHES[2:])
    pose = rng.choice(['down', 'down', 'phone', 'phone', 'phone2', 'cross', 'hips', 'point', 'mouth'])
    walk = k in (3, 11)
    par = None
    if walk:
        par = bpy.data.objects.new('Walker', None); COL.objects.link(par)
        par.location = (-.18, 0, 0); par.keyframe_insert('location', frame=0); par.location = (.18, 0, 0); par.keyframe_insert('location', frame=2)
    human(px, py, hh, math.radians(rng.uniform(-30, 30)), pose, shirt, pants, 1000 + k, skirt=student and rng.random() < .5, parent=par)
for k, (px, py) in enumerate(((fx - 3.6, -28.6), (fx - 7.9, -28.9), (fx + 1.2, -28.3))):   # heads right in front of the lens
    human(px, py, 1.72, math.radians(rng.uniform(-15, 15)), 'phone' if k == 1 else 'down', rng.choice(CLOTHES[2:6]), (.03, .03, .03), 2000 + k)
FF = (.10, .09, .07)
for k, (px, py, pose, yaw) in enumerate(((fx - 13.2, -10.4, 'hose', 20), (fx - 5.4, -10.6, 'point', -10), (fx - 1.0, -4.0, 'hose', 0), (fx + 1.5, -11.0, 'down', 160))):
    human(px, py, 1.72, math.radians(yaw), pose, FF, FF, 3000 + k, helmet=(.85, .72, .1) if k != 3 else (.9, .9, .88), bands=REFL_Y)
human(fx + 4.5, -13.6, 1.70, math.radians(200), 'point', (.36, .26, .16), (.36, .26, .16), 3100, helmet=None)   # police officer in khaki-brown


# ================================================================== the fire engine (cab-over, aerial ladder) and the street
tx, ty = fx - 7.5, -8.2
L = 9.6; cabx = tx + L / 2 - 1.2; bx = tx - 1.2; blen = L - 2.4
box('Chassis', (tx, ty, .78), (L - .4, 1.1, .32), TRUCK_D)
for wx in (3.3, -1.9, -3.25):
    for s in (-1, 1):
        cyl('Tyre', (tx + wx, ty + s * 1.02, .52), (tx + wx, ty + s * 1.32, .52), .52, m=RUBBER, seg=24)
        cyl('Hub', (tx + wx, ty + s * 1.33, .52), (tx + wx, ty + s * 1.34, .52), .28, m=HUB, seg=18)
box('Cab', (cabx, ty, 2.0), (2.4, 2.5, 2.2), TRUCK, bevel=.09)
box('Windscreen', (cabx + 1.2, ty, 2.55), (.06, 2.2, .95), GLASS[0]); box('CabWindow', (cabx + .35, ty - 1.26, 2.55), (1.1, .04, .8), GLASS[1])
box('CabDoor', (cabx - .35, ty - 1.26, 1.75), (.02, .03, 1.3), TRUCK_D)
box('Grille', (cabx + 1.22, ty, 1.5), (.04, 1.4, .45), TRUCK_D); box('Bumper', (cabx + 1.25, ty, .9), (.28, 2.55, .32), CHROME, bevel=.04)
for s in (-1, 1): box('Headlight', (cabx + 1.23, ty + s * .9, 1.2), (.05, .32, .2), HEAD)
box('CabStripe', (cabx, ty - 1.265, 1.15), (2.4, .02, .14), REFL); box('BodyStripe', (bx, ty - 1.265, 1.15), (blen, .02, .14), REFL)
box('LightBar', (cabx + .3, ty, 3.17), (.5, 2.0, .16), TRUCK_D)
for k in range(6): box('Beacon', (cabx + .3, ty - .85 + k * .34, 3.27), (.32, .26, .14), (BEACON_R if k < 3 else BEACON_B) if k in (0, 2, 4) else BEACON_DIM)
box('Body', (bx, ty, 2.0), (blen, 2.5, 2.25), TRUCK, bevel=.05)
for k in range(3):
    sx = bx - blen / 2 + .35 + (k + .5) * (blen - .7) / 3
    box('Shutter', (sx, ty - 1.255, 2.05), ((blen - .7) / 3 - .14, .02, 1.6), SHUT)
for k in range(4): box('Tail', (tx - L / 2 + .02, ty - .9 + k * .6, 1.3), (.04, .2, .14), TAIL if k in (0, 3) else AMBER)
box('PumpPanel', (bx + 2.3, ty - 1.27, 1.25), (.9, .03, .35), CHROME)
for s in (-1, 1):                                                             # outriggers planted on the road
    for ox in (bx - 2.4, bx + 1.8): box('Outrigger', (ox, ty + s * 1.6, .6), (.2, .9, .16), TRUCK_D); box('Jack', (ox, ty + s * 2.0, .3), (.16, .16, .6), TRUCK_D)
cyl('Turntable', (bx - 2.0, ty, 3.12), (bx - 2.0, ty, 3.5), .8, m=TRUCK_D, seg=24)
box('Cradle', (bx - 2.0, ty, 3.75), (.9, 1.1, .5), TRUCK, bevel=.05)
light('POINT', (cabx + .3, ty - 1.4, 3.5), 220, (1, .08, .05), .25); light('POINT', (cabx + .3, ty + .4, 3.6), 160, (.15, .3, 1), .25)
light('SPOT', (cabx + 1.5, ty, 1.2), 600, (1, .92, .8), .2, (0, math.radians(-80), 0), 70)   # headlights along +X, dipped
# The engine's mast floodlight, cool white, thrown up at the floors around the fire: a second colour temperature.
fl_ = light('SPOT', (bx + .5, ty - .6, 4.6), 9000, (.85, .92, 1), .25, spot=28)
fl_.rotation_euler = (Vector((fx - 3, 0, fz + 1)) - fl_.location).to_track_quat('-Z', 'Y').to_euler()
box('FloodHead', (bx + .5, ty - .6, 4.6), (.35, .25, .25), mat('FloodGlass', (1, 1, 1), .2, 0, (.9, .95, 1), 40))
for k, sx_ in enumerate((bx - 2.6, bx + 1.2)):                                 # scene lights along the engine's flank, aimed at the road
    light('AREA', (sx_, ty - 1.35, 3.0), 260, (1, .93, .82), .4, (math.radians(-35), 0, 0)); box('SceneLamp', (sx_, ty - 1.29, 3.0), (.4, .05, .12), HEAD)
cyl('FloodMast', (bx + .5, ty - .6, 3.1), (bx + .5, ty - .6, 4.45), .05, m=TRUCK_D)
# Aerial ladder: three nested truss sections from the turntable to the floor-4 window left of the fire.
base = Vector((bx - 2.0, ty, 3.9)); tip = Vector((fx - 4.0, -2.2, fz + 1.6)); dvec = tip - base; Ld = dvec.length; dn = dvec.normalized()
side = dn.cross(Vector((0, 0, 1))).normalized(); up = side.cross(dn).normalized()
for sec, (t0, t1, w_, hh_) in enumerate(((0, .42, .95, .55), (.36, .74, .82, .45), (.68, 1., .7, .38))):
    a0, a1 = base + dvec * t0, base + dvec * t1
    for sg in (-1, 1):
        cyl('Rail', a0 + side * w_ / 2 * sg, a1 + side * w_ / 2 * sg, .05, m=ALU, seg=6)
        cyl('Hand', a0 + side * w_ / 2 * sg + up * hh_, a1 + side * w_ / 2 * sg + up * hh_, .03, m=ALU, seg=6)
        n = int((t1 - t0) * Ld / .7)
        for k in range(n):
            q0 = a0 + dvec * ((t1 - t0) * k / n) + side * w_ / 2 * sg; q1 = a0 + dvec * ((t1 - t0) * (k + 1) / n) + side * w_ / 2 * sg
            cyl('Truss', q0, q1 + up * hh_, .018, m=ALU, seg=5); cyl('Post', q0, q0 + up * hh_, .018, m=ALU, seg=5)
    for k in range(int((t1 - t0) * Ld / .36)):
        c = a0 + dvec * ((t1 - t0) * k * .36 / ((t1 - t0) * Ld))
        cyl('Rung', c - side * w_ / 2, c + side * w_ / 2, .016, m=ALU, seg=5)
tipman = bpy.data.objects.new('TipMan', None); COL.objects.link(tipman); tipman.location = tip + up * .1
human(0, 0, 1.72, math.radians(-90), 'hose', FF, FF, 3500, helmet=(.85, .72, .1), bands=REFL_Y, parent=tipman)
# Hose stream from the ladder tip arcing into the burning window.
noz = tip + up * 1.5 + side * .1; tgt = Vector((fx - .6, .8, fz + 2.6)); arc = []
for k in range(25):
    t = k / 24; p_ = noz.lerp(tgt, t); p_.z += math.sin(t * math.pi) * 1.4; arc.append(p_)
wire('HoseStream', arc, .06, WATER)
spray = []
for k in range(12): spray.append(tgt + Vector((rng.uniform(-.6, .6), rng.uniform(-.8, 0), rng.uniform(-.5, .4))))
for k, s_ in enumerate(spray): ball('Spray', s_, rng.uniform(.06, .14), WATER, seg=8)
for k in range(3):                                                           # canvas hoses across the wet road
    pts = [Vector((bx + 2.3 + k * .3, ty - 1.3, .05))]
    for j in range(1, 14): pts.append(Vector((bx + 2.3 + k * .3 + math.sin(j * .9 + k) * .8 - j * .3 * (k - 1), ty - 1.3 + j * .45 * (1 if k != 1 else -1.2), .05)))
    wire(f'Hose{k}', pts, .045, HOSE)
for k, (cx_, cy_) in enumerate(((fx - 16, -12.2), (fx - 14, -12.4), (fx + 3, -12.6), (fx + 5.6, -12.3))):   # traffic cones
    cyl('Cone', (cx_, cy_, .03), (cx_, cy_, .72), .17, .03, CONE, 16); cyl('ConeBand', (cx_, cy_, .38), (cx_, cy_, .5), .12, .09, REFL, 16)
# Volunteer rescue pickup at the right with its amber light bar going.
px_, py_ = fx + 7.5, -9.8
box('PkBody', (px_, py_, .95), (5.2, 1.85, .9), PICKUP, bevel=.08); box('PkCab', (px_ - .9, py_, 1.75), (1.9, 1.75, .8), PICKUP, bevel=.12)
box('PkGlass', (px_ - .9, py_ - .88, 1.78), (1.6, .03, .55), GLASS[1])
for wx in (-1.6, 1.5): cyl('PkTyre', (px_ + wx, py_ - .95, .38), (px_ + wx, py_ - .7, .38), .38, m=RUBBER, seg=20)
for k in range(4): box('PkBar', (px_ - .9, py_ - .6 + k * .4, 2.22), (.25, .3, .1), AMBER if k % 2 == 0 else BEACON_DIM)
light('POINT', (px_ - .9, py_ - 1.0, 2.5), 300, (1, .45, .05), .2)
# Road, footpaths, lane paint.
box('Road', (0, -20, -.02), (260, 60, .04), ROAD)
for k in range(40): box('Lane', (-60 + k * 4, -8.5, .005), (2.2, .12, .01), LINE)
box('FarKerb', (0, -14.4, .09), (160, .3, .18), PAVE); box('FarPath', (0, -21, .1), (160, 13, .2), PAVE)
for k in range(160): box('FarKerbPaint', (-80 + k + .5, -14.24, .1), (1.0, .02, .18), KERB_R if k % 2 else KERB_W)
# Sodium street lights on concrete poles, and the cables that run along every Thai street.
for k, (lx, ly, arm) in enumerate(((fx + 10.5, -3.0, -1), (fx - 21, -3.0, -1), (fx + 5.2, -15.2, 1), (fx - 14.5, -15.2, 1))):
    cyl('LampPole', (lx, ly, 0), (lx, ly, 8.6), .11, .07, m=POLE)
    cyl('LampArm', (lx, ly, 8.4), (lx, ly + arm * 1.8, 8.9), .045, m=POLE)
    box('LampHead', (lx, ly + arm * 2.0, 8.85), (.32, .7, .14), mat('LampBody', (.3, .3, .3), .5, .3), bevel=.03)
    box('LampGlow', (lx, ly + arm * 2.0, 8.77), (.18, .34, .03), SODIUM)
    light('SPOT', (lx, ly + arm * 2.0, 8.7), 600 if k == 1 else 1300, (1, .56, .2), .3, (0, 0, 0), 105)
pa, pb = Vector((fx - 12.0, -19.6, 0)), Vector((fx + 22, -15.0, 0))         # power poles: one close at left, one far right
for P_ in (pa, pb):
    cyl('Pole', P_, P_ + Vector((0, 0, 10)), .2, .13, m=POLE); box('Crossarm', P_ + Vector((0, 0, 9.3)), (2.2, .12, .12), POLE)
for k in range(11):                                                            # sagging cables, a few bundled on the low ones
    a = pa + Vector((rng.uniform(-1, 1), 0, rng.choice((9.35, 9.35, 8.6, 7.9, 7.4)) + rng.uniform(-.1, .1)))
    b = pb + Vector((rng.uniform(-1, 1), 0, rng.choice((9.35, 8.6, 7.9)) + rng.uniform(-.1, .1))); sag = rng.uniform(.6, 1.6)
    wire('Cable', [a.lerp(b, t) - Vector((0, 0, sag * 4 * t * (1 - t))) for t in np.linspace(0, 1, 30)], rng.uniform(.008, .02), CABLE)
for k in range(3): box('CableDrum', pa + Vector((.25, .1, 6.6 + k * .45)), (.3, .25, .35), mat('Box', (.4, .4, .38), .7))


def crown(c, r, seed):
    """A rain-tree crown: lumpy clusters, dark, lit only where the street light reaches."""
    rr = random.Random(seed)
    for k in range(9):
        cc = Vector(c) + Vector((rr.uniform(-r, r) * .8, rr.uniform(-r, r) * .6, rr.uniform(-r * .2, r * .35)))
        bm = bmesh.new(); bmesh.ops.create_icosphere(bm, subdivisions=3, radius=r * rr.uniform(.45, .7))
        for v in bm.verts:
            v.co *= 1 + .35 * noise.noise(v.co * (2.5 / r) + Vector((seed, k, 0))); v.co.z *= .62
        mesh_obj('Crown', bm, LEAF, cc, True)


for k, (lx, ly, r) in enumerate(((fx - 26, -6, 6.0), (fx + 20, -5, 6.5), (fx - 18, -16.5, 4.5))):
    cyl('Trunk', (lx, ly, 0), (lx + .3, ly, r * 1.1), .35, .2, BARK, 10); crown((lx, ly, r * 1.45), r, 50 + k)

# ================================================================== sky, camera, render
world = bpy.data.worlds.new('Night'); scene.world = world; world.use_nodes = True; wt = world.node_tree
bg = next(n for n in wt.nodes if n.type == 'BACKGROUND')
_, _, wz = XYZ(wt, COORD(wt, 'Generated'))
mix = wt.nodes.new('ShaderNodeMix'); mix.data_type = 'RGBA'; nt_ = wt
_in(wt, mix.inputs[0], M(wt, 'POWER', MR(wt, wz, 0, .75), .6))
mix.inputs[6].default_value = (.060, .038, .022, 1); mix.inputs[7].default_value = (.006, .007, .011, 1)   # city glow at the horizon
wt.links.new(mix.outputs[2], bg.inputs[0]); bg.inputs[1].default_value = 1

cam = bpy.data.objects.new('Camera', bpy.data.cameras.new('Camera')); COL.objects.link(cam); scene.camera = cam
cam.location = (fx - 8.5, -33.5, 1.95); cam.data.lens = 35; cam.data.sensor_width = 36
cam.rotation_euler = (Vector((fx - 2.6, 0, 11.2)) - cam.location).to_track_quat('-Z', 'Y').to_euler()
cam.rotation_euler.rotate_axis('Z', math.radians(1.6))                       # handheld: horizon not quite level
cam.data.dof.use_dof = True; cam.data.dof.focus_distance = 32; cam.data.dof.aperture_fstop = 2.0

scene.render.engine = 'CYCLES'; cy = scene.cycles
cy.samples = 40 if QUICK else 224; cy.use_adaptive_sampling = True; cy.adaptive_threshold = .02 if QUICK else .015
cy.use_denoising = True
for attr, val in (('max_bounces', 8), ('diffuse_bounces', 3), ('glossy_bounces', 3), ('transmission_bounces', 4), ('volume_bounces', 1),
                  ('transparent_max_bounces', 12), ('volume_step_rate', 1.0 if not QUICK else 2.0), ('volume_max_steps', 512),
                  ('caustics_reflective', False), ('caustics_refractive', False), ('blur_glossy', 1.0), ('sample_clamp_indirect', 20.)):
    try: setattr(cy, attr, val)
    except Exception as e: print('CYCLES SETTING SKIPPED', attr, e)
try:
    prefs = bpy.context.preferences.addons['cycles'].preferences
    for dev in ('OPTIX', 'CUDA', 'HIP', 'ONEAPI'):
        try:
            prefs.compute_device_type = dev; prefs.get_devices()
            if any(d.type == dev for d in prefs.devices):
                for d in prefs.devices: d.use = d.type != 'CPU'
                cy.device = 'GPU'; break
        except Exception: pass
except Exception: pass
print('CYCLES DEVICE', cy.device)
for o in COL.objects:                                                          # lights are never seen by the lens, only their fixtures
    if o.type == 'LIGHT': o.visible_camera = False
scene.render.use_motion_blur = True; scene.render.motion_blur_shutter = .5; scene.frame_set(1)
scene.render.resolution_x, scene.render.resolution_y = (720, 480) if QUICK else (1680, 1120)
scene.render.resolution_percentage = 100
scene.view_settings.view_transform = 'AgX'
for look in ('AgX - Medium High Contrast', 'Medium High Contrast'):
    try: scene.view_settings.look = look; break
    except TypeError: pass
scene.view_settings.exposure = float(os.environ.get('AH_PHOTO_EXPOSURE', '-1.1'))
scene.render.image_settings.file_format = 'PNG'; scene.render.image_settings.color_depth = '8'   # 8-bit: pixels stay display-referred on reload
raw = OUT / 'Fire_EE417_raw.png'; scene.render.filepath = str(raw)
bpy.ops.render.render(write_still=True)
print('PRESS PHOTO RAW', raw)


# ================================================================== the camera, after the shutter (numpy)
def blur(m, r):
    for axis in (0, 1):
        pad = [(r + 1, r) if k == axis else (0, 0) for k in range(m.ndim)]
        c = np.cumsum(np.pad(m, pad, mode='edge'), axis=axis); n = m.shape[axis]
        m = (np.take(c, range(2 * r + 1, 2 * r + 1 + n), axis) - np.take(c, range(0, n), axis)) / (2 * r + 1)
    return m


def gblur(m, r): return blur(blur(m, max(1, r // 2)), max(1, r // 2))


img = bpy.data.images.load(str(raw)); W, H = img.size
a = np.empty(W * H * 4, np.float32); img.pixels.foreach_get(a); a = a.reshape(H, W, 4)
lin = np.clip(a[..., :3], 0, 1) ** 2.2; nr = np.random.default_rng(417); k = W / 1680
lum = lin @ np.array([.2126, .7152, .0722])
hi = np.clip(lin - .7, 0, None) * (lum > .7)[..., None]
glow = gblur(hi, int(5 * k)) * .35 + gblur(hi, int(22 * k)) * .22 + gblur(hi, int(70 * k)) * .14
lin = lin + glow * np.array([1, .82, .62])                                           # bloom with a warm halation fringe
yy, xx = np.mgrid[0:H, 0:W]; rr = np.hypot((xx - W / 2) / (W / 2), (yy - H / 2) / (H / 2))
lin = lin * (1 - .32 * np.clip(rr - .35, 0, 1) ** 1.6)[..., None]                    # wide-open lens vignetting
# Lateral chromatic aberration: red a hair larger than blue towards the corners.
for ch, s in ((0, 1.0016), (2, .9984)):
    sy = np.clip(((yy - H / 2) / s + H / 2).astype(int), 0, H - 1); sx = np.clip(((xx - W / 2) / s + W / 2).astype(int), 0, W - 1)
    lin[..., ch] = lin[sy, sx, ch]
# Sensor noise at high ISO: luminance grain plus blotchy chroma noise, strongest in the shadows.
lum = lin @ np.array([.2126, .7152, .0722])
sig = (.006 + .045 * np.sqrt(np.clip(lum, 0, 1)))[..., None]
grain = nr.normal(0, 1, (H, W))[..., None] * .8 + gblur(nr.normal(0, 1, (H, W, 3)), 2) * 1.6
lin = lin + grain * sig * .55
out = np.clip(lin, 0, 1) ** (1 / 2.2)
sharp = out + (out - gblur(out, 2)) * .35                                            # in-camera sharpening
a[..., :3] = np.clip(sharp, 0, 1); a[..., 3] = 1
img.pixels.foreach_set(a.ravel()); img.filepath_raw = str(OUT / 'Fire_EE417.png'); img.file_format = 'PNG'; img.save()
print('PRESS PHOTO DONE', OUT / 'Fire_EE417.png')
