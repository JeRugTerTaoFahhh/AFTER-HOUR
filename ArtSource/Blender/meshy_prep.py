"""AFTER HOURS - turn raw Meshy AI downloads into game-sized models, and render a comparison.

Run headless from the project root:
  blender -b --factory-startup --python ArtSource/Blender/meshy_prep.py

Reads   ArtSource/Downloads/Meshy/<Name>/*.glb   (raw, millions of faces, 2K textures; git-ignored)
Writes  ArtSource/Meshy/<Name>/<Name>.glb         (reduced to a light game budget, real size, 512-1K textures)
        ArtSource/Meshy/Compare_*.png             (Meshy model next to our own for review)

Conventions match ArtSource/Handmade: origin at the base centre, front facing +Y, metres, real size.
Meshy exports face glTF +Z, which Blender imports as -Y, so every model is turned 180 degrees.
The generations were made on the owner's Meshy account with the Private licence (2026-12-18).
"""
import bpy, math
from pathlib import Path
from mathutils import Vector, Matrix

ROOT = Path.cwd()
RAW = ROOT / 'ArtSource/Downloads/Meshy'
OUT = ROOT / 'ArtSource/Meshy'
# Keep models light (owner's rule, 2026-12-18): small props <= 5k tris and 512 px textures,
# medium props <= 8k tris and 1024 px. Nobody sees more detail than that by flashlight.
# name: (size axis, size in metres, triangle budget, texture size)
MODELS = {
    'BuddhaMeshy':     ('z', .19, 8000, 1024),  # same height as ArtSource/Handmade/BuddhaSeated.glb
    'MarigoldGarland': ('z', .42, 12000, 512),  # phuang malai: hundreds of loose petals, which shred into confetti below ~10k
    'FruitOffering':   ('x', .30, 5000, 512),   # small steel tray with bananas and oranges
}


def bounds(objs):
    vs = [o.matrix_world @ v.co for o in objs for v in o.data.vertices]
    return Vector([min(v[k] for v in vs) for k in range(3)]), Vector([max(v[k] for v in vs) for k in range(3)])


def prep(name, axis, size, budget, TEX):
    raw = next((RAW / name).glob('*.glb'))
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=str(raw))
    meshes = [o for o in bpy.context.scene.objects if o.type == 'MESH']
    for o in list(bpy.context.scene.objects):
        if o.type != 'MESH': bpy.data.objects.remove(o, do_unlink=True)
    bpy.ops.object.select_all(action='DESELECT')
    for o in meshes: o.select_set(True)
    bpy.context.view_layer.objects.active = meshes[0]
    if len(meshes) > 1: bpy.ops.object.join()
    o = bpy.context.view_layer.objects.active; o.name = name; o.data.name = name
    o.rotation_mode = 'XYZ'
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    tris_in = sum(len(p.vertices) - 2 for p in o.data.polygons)

    # Reduce to the budget. Collapse keeps the UV layout, so the baked textures still fit.
    o.data.polygons.foreach_set('use_smooth', [True] * len(o.data.polygons))
    mod = o.modifiers.new('Reduce', 'DECIMATE'); mod.decimate_type = 'COLLAPSE'
    mod.ratio = min(1.0, budget / max(1, tris_in)); mod.use_collapse_triangulate = True
    bpy.ops.object.modifier_apply(modifier=mod.name)

    # Real size, front to +Y, origin at the base centre.
    lo, hi = bounds([o]); k = 'xyz'.index(axis)
    s = size / (hi[k] - lo[k])
    o.data.transform(Matrix.Rotation(math.pi, 4, 'Z') @ Matrix.Scale(s, 4))
    lo, hi = bounds([o])
    o.data.transform(Matrix.Translation(Vector((-(lo.x + hi.x) / 2, -(lo.y + hi.y) / 2, -lo.z))))
    lo, hi = bounds([o])

    for im in bpy.data.images:
        if im.size[0] > TEX: im.scale(TEX, TEX)
    for m in o.data.materials:
        if m: m.name = name
    (OUT / name).mkdir(parents=True, exist_ok=True)
    bpy.ops.object.select_all(action='DESELECT'); o.select_set(True)
    bpy.ops.export_scene.gltf(filepath=str(OUT / name / (name + '.glb')), use_selection=True, export_format='GLB',
                              export_image_format='JPEG', export_jpeg_quality=90)
    tris = sum(len(p.vertices) - 2 for p in o.data.polygons)
    print('MESHY', name, tris_in, '->', tris, 'tris, size cm', [round((hi[i] - lo[i]) * 100, 1) for i in range(3)])


for name, (axis, size, budget, tex) in MODELS.items():
    prep(name, axis, size, budget, tex)


# ---------------------------------------------------------------- comparison renders
def studio():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    sc = bpy.context.scene
    for eng in ('BLENDER_EEVEE', 'BLENDER_EEVEE_NEXT'):
        try: sc.render.engine = eng; break
        except TypeError: pass
    sc.render.resolution_x, sc.render.resolution_y = 1600, 1000
    w = bpy.data.worlds.new('W'); sc.world = w; w.use_nodes = True
    bg = next(n for n in w.node_tree.nodes if n.type == 'BACKGROUND'); bg.inputs['Color'].default_value = (.35, .36, .38, 1); bg.inputs['Strength'].default_value = .6
    bpy.ops.mesh.primitive_plane_add(size=6)
    fm = bpy.data.materials.new('Floor'); fm.use_nodes = True
    next(n for n in fm.node_tree.nodes if n.type == 'BSDF_PRINCIPLED').inputs['Base Color'].default_value = (.5, .5, .5, 1)
    bpy.context.object.data.materials.append(fm)
    bpy.ops.object.light_add(type='AREA', location=(.6, 1.2, 1.2)); L = bpy.context.object; L.data.energy = 60; L.data.size = 1
    L.rotation_euler = (math.radians(50), 0, math.radians(155))
    bpy.ops.object.light_add(type='AREA', location=(-1, .6, .6)); L = bpy.context.object; L.data.energy = 15; L.data.size = 1.5
    L.rotation_euler = (math.radians(70), 0, math.radians(-120))
    return sc


def place(path, x, rename=None):
    before = set(bpy.data.objects)
    bpy.ops.import_scene.gltf(filepath=str(path))
    objs = [o for o in bpy.data.objects if o not in before and o.type == 'MESH']
    for o in objs: o.location.x += x
    return objs


def shoot(sc, target, dist, height, out):
    cam = bpy.data.cameras.new('C'); cam.lens = 60
    c = bpy.data.objects.new('C', cam); sc.collection.objects.link(c); sc.camera = c
    c.location = Vector((target.x, target.y + dist, target.z + height))
    d = Vector(target) - c.location; c.rotation_euler = d.to_track_quat('-Z', 'Y').to_euler()
    sc.render.filepath = str(out); bpy.ops.render.render(write_still=True)
    print('RENDER', out.name)


sc = studio()
place(ROOT / 'ArtSource/Handmade/BuddhaSeated.glb', -.13)
gilt = next(m for m in bpy.data.materials if m.name.startswith('Gilt'))
b = next(n for n in gilt.node_tree.nodes if n.type == 'BSDF_PRINCIPLED')
b.inputs['Base Color'].default_value = (.78, .58, .18, 1); b.inputs['Metallic'].default_value = .9; b.inputs['Roughness'].default_value = .35
place(OUT / 'BuddhaMeshy/BuddhaMeshy.glb', .13)
shoot(sc, Vector((0, 0, .1)), .9, .12, OUT / 'Compare_Buddha.png')

sc = studio()
place(OUT / 'MarigoldGarland/MarigoldGarland.glb', -.2)
place(OUT / 'FruitOffering/FruitOffering.glb', .17)
shoot(sc, Vector((0, 0, .16)), 1.15, .22, OUT / 'Compare_Garland_Fruit.png')
print('MESHY DONE')
