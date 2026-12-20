"""AFTER HOURS - turn raw Meshy AI downloads into game-sized models, and render a comparison.

Run headless from the project root:
  blender -b --factory-startup --python ArtSource/Blender/meshy_prep.py
  ($env:AH_MESHY_ONLY = "Name,..." reduces only those)

Reads   ArtSource/Downloads/Meshy/<Name>/*.glb   (raw, millions of faces, 2K textures; git-ignored)
Writes  ArtSource/Meshy/<Name>/<Name>.glb         (reduced to a light game budget, real size, 512-1K textures)
        ArtSource/Meshy/Compare_*.png             (Meshy model next to our own for review)

Conventions match ArtSource/Handmade: origin at the base centre, front facing +Y, metres, real size.
Meshy exports face glTF +Z, which Blender imports as -Y, so every model is turned 180 degrees.
The generations were made on the owner's Meshy account with the Private licence (2026-12-18 and 2026-12-20).
"""
import bpy, bmesh, math, os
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
    'StudentBackpack': ('z', .46, 5000, 1024),
    'WornOfficeChair': ('z', .98, 7000, 1024),  # stands in rows in the labs and the office
    'NeglectedPlant':  ('z', .62, 6000, 1024),  # snake plant in a dirty pot
    'GrimyMopBucket':  ('z', .86, 8000, 1024),
    'FadedStool':      ('z', .45, 3000, 1024),
    'FullWasteBin':    ('z', .50, 5000, 1024),
    'OfferingTray':    ('x', .42, 8000, 1024),  # left for the dead on the floor 4 landing
    'LeatherShoes':    ('y', .30, 5000, 1024),
    # beside the campus road in the ending
    'OldScooter':      ('z', 1.02, 14000, 1024),
    'SpiritHouse':     ('z', 2.15, 8000, 1024),
    'FoodCart':        ('z', 1.75, 8000, 1024),
}

NEW = ('StudentBackpack', 'WornOfficeChair', 'NeglectedPlant', 'GrimyMopBucket', 'FadedStool', 'FullWasteBin', 'OfferingTray', 'LeatherShoes', 'OldScooter', 'SpiritHouse', 'FoodCart')


def bounds(objs):
    vs = [o.matrix_world @ v.co for o in objs for v in o.data.vertices]
    return Vector([min(v[k] for v in vs) for k in range(3)]), Vector([max(v[k] for v in vs) for k in range(3)])


def rebake(name, high, budget, TEX):
    """A light copy of a raw model with clean UVs, and everything the raw one shows (colour, roughness, metal, and its shape as
    a normal map) baked onto it. Reducing the raw mesh itself tears it open: its UV layout is hundreds of small pieces, and it is
    split along every one of them."""
    sc = bpy.context.scene; sc.render.engine = 'CYCLES'; sc.cycles.device = 'CPU'; sc.cycles.samples = 1
    lo, hi = bounds([high]); big = max(hi - lo)
    low = high.copy(); low.data = high.data.copy(); sc.collection.objects.link(low)
    while low.data.uv_layers: low.data.uv_layers.remove(low.data.uv_layers[0])
    for a in ('custom_normal', 'sharp_edge', 'sharp_face'):
        if a in low.data.attributes: low.data.attributes.remove(low.data.attributes[a])
    bm = bmesh.new(); bm.from_mesh(low.data); bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=big * 2e-5); bm.to_mesh(low.data); bm.free()
    bpy.ops.object.select_all(action='DESELECT'); low.select_set(True); bpy.context.view_layer.objects.active = low
    mod = low.modifiers.new('Reduce', 'DECIMATE'); mod.decimate_type = 'COLLAPSE'; mod.use_collapse_triangulate = True
    mod.ratio = min(1.0, budget / max(1, sum(len(p.vertices) - 2 for p in low.data.polygons))); bpy.ops.object.modifier_apply(modifier=mod.name)
    low.data.polygons.foreach_set('use_smooth', [True] * len(low.data.polygons))
    low.data.uv_layers.new(name='UVMap')
    bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT')
    bpy.ops.uv.smart_project(angle_limit=math.radians(66), island_margin=.003); bpy.ops.object.mode_set(mode='OBJECT')
    raw = high.data.materials[0]; nt = raw.node_tree
    bsdf = next(n for n in nt.nodes if n.type == 'BSDF_PRINCIPLED'); out = next(n for n in nt.nodes if n.type == 'OUTPUT_MATERIAL')
    colour = bsdf.inputs['Base Color'].links[0].from_socket
    split = next((n for n in nt.nodes if n.type in ('SEPARATE_COLOR', 'SEPARATE_RGB')), None)
    mat = bpy.data.materials.new(name); mat.use_nodes = True; low.data.materials.clear(); low.data.materials.append(mat)
    ln = mat.node_tree; target = ln.nodes.new('ShaderNodeTexImage'); ln.nodes.active = target
    glow = nt.nodes.new('ShaderNodeEmission')
    bpy.ops.object.select_all(action='DESELECT'); high.select_set(True); low.select_set(True); bpy.context.view_layer.objects.active = low
    maps = {}
    for kind in ('Normal', 'Colour', 'MR'):
        if kind == 'MR' and split is None: continue
        im = bpy.data.images.new(name + '_' + kind, TEX * 2, TEX * 2, alpha=False)
        if kind != 'Colour': im.colorspace_settings.name = 'Non-Color'
        target.image = im; maps[kind] = im
        if kind != 'Normal':
            nt.links.new(colour if kind == 'Colour' else split.inputs[0].links[0].from_socket, glow.inputs['Color']); nt.links.new(glow.outputs[0], out.inputs['Surface'])
        bpy.ops.object.bake(type='NORMAL' if kind == 'Normal' else 'EMIT', use_selected_to_active=True, cage_extrusion=big * .012,
                            max_ray_distance=big * .035, margin=12, use_clear=True)
        im.scale(TEX, TEX); im.pack()
    b = next(n for n in ln.nodes if n.type == 'BSDF_PRINCIPLED'); target.image = maps['Colour']; ln.links.new(target.outputs['Color'], b.inputs['Base Color'])
    t = ln.nodes.new('ShaderNodeTexImage'); t.image = maps['Normal']; nm = ln.nodes.new('ShaderNodeNormalMap')
    ln.links.new(t.outputs['Color'], nm.inputs['Color']); ln.links.new(nm.outputs['Normal'], b.inputs['Normal'])
    if 'MR' in maps:
        t = ln.nodes.new('ShaderNodeTexImage'); t.image = maps['MR']; sp = ln.nodes.new('ShaderNodeSeparateColor'); ln.links.new(t.outputs['Color'], sp.inputs[0])
        ln.links.new(sp.outputs[1], b.inputs['Roughness']); ln.links.new(sp.outputs[2], b.inputs['Metallic'])
    bpy.data.objects.remove(high, do_unlink=True); low.name = name; low.data.name = name
    return low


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

    if name in NEW: o = rebake(name, o, budget, TEX)
    else:
        # The first three: reduced as they are. Collapse keeps the UV layout, so the baked textures still fit.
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


ONLY = [n for n in os.environ.get('AH_MESHY_ONLY', '').split(',') if n]
for name, (axis, size, budget, tex) in MODELS.items():
    if not ONLY or name in ONLY: prep(name, axis, size, budget, tex)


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


if any(n in NEW for n in ONLY or NEW):
    # From the front (+Y) and from above: shows at once whether a model faces the right way.
    sc = studio(); sc.render.resolution_x = 2400; sc.render.resolution_y = 800
    for i, n in enumerate(NEW):
        if (OUT / n / (n + '.glb')).exists(): place(OUT / n / (n + '.glb'), (3.5 - i) * .78)
    bpy.ops.object.light_add(type='SUN', rotation=(math.radians(-40), 0, 0)); bpy.context.object.data.energy = 2
    shoot(sc, Vector((0, 0, .4)), 10.5, 3, OUT / 'Compare_Props.png')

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
