"""Seated Buddha statuette (Maravijaya pose, Sukhothai-style flame) for the office shrine shelf.
Sculpted as a union of volumes, voxel-remeshed and smoothed like a cast brass figure.
Run from the project root:
  blender -b --factory-startup --python ArtSource/Handmade/src/buddha_seated.py
Writes ArtSource/Handmade/BuddhaSeated.glb (origin: base centre, front +Y, metres, material 'Gilt')
and preview renders to ArtSource/Handmade/src/BuddhaSeated_*.png.
Modelled at unit height (1.0), scaled to SCALE metres on export."""
import bpy, bmesh, math, random
from mathutils import Vector, Matrix, Euler
from pathlib import Path

ROOT = Path.cwd()
OUT = ROOT / 'ArtSource/Handmade'
SRC = OUT / 'src'
SCALE = .19          # finished height in metres
TARGET_TRIS = 16000

bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene

# ---------------------------------------------------------------- volume helpers (all go into one bmesh, then union by remesh)
def ellipsoid(bm, c, h, rot=(0, 0, 0), seg=20, rings=12):
    m = Matrix.Translation(Vector(c)) @ Euler([math.radians(a) for a in rot]).to_matrix().to_4x4() @ Matrix.Diagonal((*h, 1))
    bmesh.ops.create_uvsphere(bm, u_segments=seg, v_segments=rings, radius=1, matrix=m)

def limb(bm, pts, radii):
    """Tapered tube through pts as a chain of overlapping spheres."""
    for (a, ra), (b, rb) in zip(zip(pts, radii), zip(pts[1:], radii[1:])):
        a, b = Vector(a), Vector(b)
        n = max(2, int((b - a).length / (min(ra, rb) * .3)))
        for k in range(n + 1):
            t = k / n; r = ra + (rb - ra) * t
            ellipsoid(bm, a.lerp(b, t), (r, r, r), seg=12, rings=8)

def to_object(bm, name):
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free()
    o = bpy.data.objects.new(name, me); scene.collection.objects.link(o); return o

def apply_mods(o):
    dg = bpy.context.evaluated_depsgraph_get()
    me = bpy.data.meshes.new_from_object(o.evaluated_get(dg))
    o.modifiers.clear(); old = o.data; o.data = me; bpy.data.meshes.remove(old)

def remesh(o, voxel, smooth=0.0, iters=0):
    m = o.modifiers.new('Remesh', 'REMESH'); m.mode = 'VOXEL'; m.voxel_size = voxel; m.use_smooth_shade = True
    if iters:
        s = o.modifiers.new('Smooth', 'SMOOTH'); s.factor = smooth; s.iterations = iters
    apply_mods(o)

# ---------------------------------------------------------------- lotus pedestal (z 0 .. .2)
bm = bmesh.new()
SY = .72                                            # oval footprint
bmesh.ops.create_cone(bm, cap_ends=True, segments=48, radius1=.43, radius2=.40, depth=.05,
                      matrix=Matrix.Translation((0, 0, .025)) @ Matrix.Diagonal((1, SY, 1, 1)))
def petal(c, t, tilt, w, l, th, down):
    """Low-relief pointed petal lying on a sloped surface: a body plus a narrower tip along its long axis."""
    rot = Euler((math.radians(tilt), 0, t - math.pi / 2)).to_matrix()
    axis = rot @ Vector((0, 0, -1 if down else 1))
    ellipsoid(bm, c, (w, th, l), (tilt, 0, math.degrees(t) - 90), 14, 10)
    ellipsoid(bm, Vector(c) + axis * l * .95, (w * .45, th * .85, l * .55), (tilt, 0, math.degrees(t) - 90), 10, 8)
# inverted lotus bell (petals point down), then the upturned lotus cup
bmesh.ops.create_cone(bm, cap_ends=True, segments=48, radius1=.41, radius2=.32, depth=.07,
                      matrix=Matrix.Translation((0, 0, .085)) @ Matrix.Diagonal((1, SY, 1, 1)))
bmesh.ops.create_cone(bm, cap_ends=True, segments=48, radius1=.29, radius2=.37, depth=.065,
                      matrix=Matrix.Translation((0, 0, .155)) @ Matrix.Diagonal((1, SY, 1, 1)))
N = 16
for k in range(N):
    t = 2 * math.pi * k / N
    petal((math.cos(t) * .375, math.sin(t) * .375 * SY, .095), t, 50, .055, .03, .011, True)
    t2 = 2 * math.pi * (k + .5) / N
    petal((math.cos(t2) * .335, math.sin(t2) * .335 * SY, .148), t2, -50, .058, .032, .012, False)
ellipsoid(bm, (0, 0, .19), (.36, .36 * SY, .03), seg=32, rings=12)

# ---------------------------------------------------------------- figure (z .2 .. 1.0); faces +Y, its right hand is +X
ellipsoid(bm, (0, .02, .27), (.37, .19, .075))                        # crossed legs / lap
for s in (-1, 1): ellipsoid(bm, (s * .35, .07, .265), (.08, .08, .07))  # knees
limb(bm, [(-.33, .09, .25), (.18, .15, .245)], [.07, .045])         # left shin, underneath
limb(bm, [(.33, .1, .29), (-.16, .14, .325)], [.072, .046])         # right shin, on top
ellipsoid(bm, (-.21, .13, .335), (.085, .04, .03), (0, 0, -8))      # right sole, upturned on the left thigh
def loft(sections, step=.006):
    """Continuous body through elliptical cross-sections (z, half-x, half-y, centre-y), no creases between them."""
    for (z0, *a), (z1, *b) in zip(sections, sections[1:]):
        n = max(1, int((z1 - z0) / step))
        for k in range(n + 1):
            t = k / n; t = t * t * (3 - 2 * t)
            hx, hy, yc = (p + (q - p) * t for p, q in zip(a, b))
            ellipsoid(bm, (0, yc, z0 + (z1 - z0) * k / n), (hx, hy, .022), seg=24, rings=8)
# torso: hips, slender waist, broad chest, shoulder line
loft([(.36, .15, .1, -.03), (.42, .12, .074, -.035), (.49, .15, .085, -.032), (.56, .18, .094, -.027), (.615, .17, .078, -.035)])
for s in (-1, 1): limb(bm, [(0, -.035, .645), (s * .19, -.035, .6)], [.07, .062])   # sloping shoulders
limb(bm, [(0, -.035, .63), (0, -.03, .69)], [.055, .052])           # neck
# robe sash (sanghati) from the left shoulder down to the navel, ending in a small fold
limb(bm, [(-.13, -.005, .66), (-.105, .065, .6), (-.07, .085, .5), (-.05, .08, .43)], [.022, .02, .02, .023])
ellipsoid(bm, (-.05, .075, .405), (.03, .012, .03))
# left arm: hand palm-up in the lap
limb(bm, [(-.2, -.035, .6), (-.25, .0, .45), (-.12, .1, .38)], [.058, .047, .036])
ellipsoid(bm, (-.04, .12, .378), (.08, .05, .019), (0, 0, 8))
# right arm: hand over the right knee, fingers pointing to the earth (Maravijaya)
limb(bm, [(.2, -.035, .6), (.26, .03, .44), (.335, .15, .31)], [.058, .047, .035])
ellipsoid(bm, (.35, .185, .255), (.038, .027, .072), (20, 0, 0))
# head: oval face, downcast eyelids, small nose and mouth, long ear lobes
HC = Vector((0, -.025, .775))
ellipsoid(bm, HC, (.083, .088, .104))
for s in (-1, 1):
    ellipsoid(bm, (s * .084, -.035, .745), (.017, .028, .08))
ellipsoid(bm, (0, .057, .765), (.008, .008, .016))                  # nose
ellipsoid(bm, (0, .056, .722), (.017, .006, .005))                  # lips
UC = Vector((0, -.025, .87))
ellipsoid(bm, UC, (.05, .052, .042))                                # ushnisha
body = to_object(bm, 'Body')
remesh(body, .006, .6, 4)

# ---------------------------------------------------------------- hair curls and flame, fused in a finer second pass
bm = bmesh.new(); bm.from_mesh(body.data)
def curls(c, h, n, keep, r):
    g = math.pi * (3 - math.sqrt(5))
    for i in range(n):
        z = 1 - 2 * (i + .5) / n; rr = math.sqrt(1 - z * z); a = g * i
        d = Vector((math.cos(a) * rr, math.sin(a) * rr, z))
        p = Vector((c.x + d.x * h[0], c.y + d.y * h[1], c.z + d.z * h[2]))
        if keep(p): ellipsoid(bm, p, (r, r, r * .8), seg=8, rings=6)
curls(HC, (.084, .089, .105), 320, lambda p: (p.z > .825 or (p.y < HC.y - .02 and p.z > .75)) and abs(p.x) < .078, .012)
curls(UC, (.051, .053, .043), 110, lambda p: p.z > UC.z - .015, .0105)
limb(bm, [(0, -.025, .895), (0, -.025, .945), (0, -.022, .985), (0, -.02, 1.02)], [.024, .014, .007, .003])  # flame (rasmi)
body.data.clear_geometry(); bm.to_mesh(body.data); bm.free()
remesh(body, .0035, .35, 1)

# flat underside at z = 0
bm = bmesh.new(); bm.from_mesh(body.data)
geom = bm.verts[:] + bm.edges[:] + bm.faces[:]
cut = bmesh.ops.bisect_plane(bm, geom=geom, plane_co=(0, 0, .002), plane_no=(0, 0, 1), clear_inner=True)
edges = [e for e in cut['geom_cut'] if isinstance(e, bmesh.types.BMEdge)]
bmesh.ops.holes_fill(bm, edges=edges)
bmesh.ops.translate(bm, verts=bm.verts, vec=(0, 0, -.002))
bm.to_mesh(body.data); bm.free()

# ---------------------------------------------------------------- reduce, scale, material
tris = sum(len(p.vertices) - 2 for p in body.data.polygons)
dec = body.modifiers.new('Decimate', 'DECIMATE'); dec.ratio = min(1, TARGET_TRIS / tris); apply_mods(body)
body.data.transform(Matrix.Scale(SCALE, 4))
for p in body.data.polygons: p.use_smooth = True
mat = bpy.data.materials.new('Gilt'); mat.use_nodes = True
bsdf = next(n for n in mat.node_tree.nodes if n.type == 'BSDF_PRINCIPLED')
bsdf.inputs['Base Color'].default_value = (.78, .58, .18, 1); bsdf.inputs['Metallic'].default_value = .9
bsdf.inputs['Roughness'].default_value = .35; mat.diffuse_color = (.78, .58, .18, 1)
body.data.materials.append(mat)
body.name = 'BuddhaSeated'
lo = [min(v.co[k] for v in body.data.vertices) for k in range(3)]; hi = [max(v.co[k] for v in body.data.vertices) for k in range(3)]
print('BUDDHA tris', sum(len(p.vertices) - 2 for p in body.data.polygons), 'size', [round(hi[k] - lo[k], 3) for k in range(3)], 'zmin', round(lo[2], 4))

bpy.ops.object.select_all(action='DESELECT'); body.select_set(True); bpy.context.view_layer.objects.active = body
bpy.ops.export_scene.gltf(filepath=str(OUT / 'BuddhaSeated.glb'), export_format='GLB', use_selection=True, export_apply=True)

# ---------------------------------------------------------------- previews (workbench: form check)
scene.render.engine = 'BLENDER_WORKBENCH'
sh = scene.display.shading; sh.light = 'STUDIO'; sh.color_type = 'MATERIAL'; sh.show_cavity = True; sh.cavity_type = 'BOTH'
scene.render.resolution_x = scene.render.resolution_y = 640
scene.world = bpy.data.worlds.new('W'); scene.world.color = (.05, .05, .055)
cam = bpy.data.objects.new('Cam', bpy.data.cameras.new('Cam')); scene.collection.objects.link(cam); scene.camera = cam
cam.data.lens = 85
target = Vector((0, 0, SCALE * .5))
for tag, d in (('front', (0, 1, .15)), ('three_quarter', (.75, .75, .3)), ('side', (1, 0, .1)), ('back', (0, -1, .2))):
    d = Vector(d).normalized(); cam.location = target + d * .85
    cam.rotation_euler = (target - cam.location).to_track_quat('-Z', 'Y').to_euler()
    scene.render.filepath = str(SRC / f'BuddhaSeated_{tag}.png'); bpy.ops.render.render(write_still=True)
print('DONE BuddhaSeated')
