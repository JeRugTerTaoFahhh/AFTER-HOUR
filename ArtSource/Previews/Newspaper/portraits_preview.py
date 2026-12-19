"""Preview-only portraits for the newspaper page (writes ArtSource/Previews/Newspaper/Portraits, never the game's
Portraits folder): the expert as a middle-aged man in shirt and tie, and the lecturer as a transparent cut-out
(as papers cut a person out of his ID photo to overlap a headline). Fictional MPFB people.

  $env:BLENDER_USER_RESOURCES="<project>\\ArtSource\\CharacterSource\\BlenderUser"
  blender -b --python ArtSource/Previews/Newspaper/portraits_preview.py      (WITHOUT --factory-startup)
"""
import math, pathlib, importlib
import bpy, addon_utils
from mathutils import Vector

ROOT = pathlib.Path(__file__).resolve().parents[3]
OUT = ROOT / 'ArtSource/Previews/Newspaper/Portraits'; OUT.mkdir(parents=True, exist_ok=True)
addon_utils.enable('bl_ext.user_default.mpfb', default_set=True)
importlib.import_module('bl_ext.user_default.mpfb')
from bl_ext.user_default.mpfb.services.humanservice import HumanService  # noqa: E402

PEOPLE = {
    # name: gender, age, weight, skin, hair, brows, clothes, hair tone, backdrop, cut-out
    'Nattawut_expert': (1.0, .74, .62, 'middleage_asian_male', 'short02', 'eyebrow005', 'male_elegantsuit01', .09, (.62, .66, .72), False),
    'Prasert_cutout': (1.0, .84, .40, 'old_asian_male', 'short02', 'eyebrow006', 'male_elegantsuit01', .3, (.42, .44, .47), True),
}


def human(name, gender, age, weight, skin, hair, brows, clothes):
    spec = {
        'name': name,
        'phenotype': {'gender': gender, 'age': age, 'muscle': .45, 'weight': weight, 'proportions': .55, 'height': .5,
                      'cupsize': .5, 'firmness': .5, 'race': {'asian': .95, 'caucasian': .05, 'african': 0.0}},
        'rig': '', 'eyes': 'high-poly/high-poly.mhclo', 'eyes_material_type': 'MAKESKIN',
        'eyebrows': f'{brows}/{brows}.mhclo', 'eyelashes': 'eyelashes02/eyelashes02.mhclo', 'teeth': '', 'tongue': '',
        'hair': f'{hair}/{hair}.mhclo', 'proxy': '', 'clothes': [f'{clothes}/{clothes}.mhclo'], 'clothes_material_type': 'MAKESKIN',
        'skin_mhmat': f'{skin}/{skin}.mhmat', 'skin_material_type': 'MAKESKIN', 'targets': [],
    }
    settings = HumanService.get_default_deserialization_settings(); settings['subdiv_levels'] = 1
    return HumanService.deserialize_from_dict(spec, settings)


def tint_hair(hair, amount):
    for o in bpy.data.objects:
        if o.type != 'MESH' or hair not in o.name: continue
        for s in o.material_slots:
            nt = s.material.node_tree if s.material and s.material.use_nodes else None
            if not nt: continue
            for n in [n for n in nt.nodes if n.type == 'BSDF_PRINCIPLED']:
                sock = n.inputs['Base Color']
                mix = nt.nodes.new('ShaderNodeMix'); mix.data_type = 'RGBA'; mix.blend_type = 'MULTIPLY'; mix.inputs[0].default_value = 1
                if sock.links: nt.links.new(sock.links[0].from_socket, mix.inputs[6])
                else: mix.inputs[6].default_value = sock.default_value
                mix.inputs[7].default_value = (amount, amount * .9, amount * .85, 1)
                nt.links.new(mix.outputs[2], sock)


for name, (gender, age, weight, skin, hair, brows, clothes, tone, backdrop, cut) in PEOPLE.items():
    bpy.ops.wm.read_homefile(use_empty=True)
    body = human(name, gender, age, weight, skin, hair, brows, clothes)
    tint_hair(hair, tone)
    scene = bpy.context.scene
    for engine in ('BLENDER_EEVEE_NEXT', 'BLENDER_EEVEE'):
        try: scene.render.engine = engine; break
        except TypeError: pass
    scene.render.resolution_x, scene.render.resolution_y = 600, 800
    scene.render.image_settings.file_format = 'PNG'; scene.render.image_settings.color_mode = 'RGBA'
    scene.render.film_transparent = cut
    scene.view_settings.view_transform = 'AgX'
    world = bpy.data.worlds.new('w'); scene.world = world; world.use_nodes = True
    world.node_tree.nodes['Background'].inputs[0].default_value = (.25, .25, .26, 1); world.node_tree.nodes['Background'].inputs[1].default_value = .15
    if not cut:
        bpy.ops.mesh.primitive_plane_add(size=4, location=(0, 1.1, 1.4), rotation=(math.pi / 2, 0, 0))
        m = bpy.data.materials.new('Backdrop'); m.use_nodes = True
        b = next(n for n in m.node_tree.nodes if n.type == 'BSDF_PRINCIPLED'); b.inputs['Base Color'].default_value = (*backdrop, 1)
        bpy.context.object.data.materials.append(m)
    for ln, loc, energy, size in (('Key', (.35, -1.6, 1.75), 38, 1.0), ('Fill', (-.9, -1.2, 1.5), 11, 1.4), ('Hair', (.0, .6, 2.3), 18, .6)):
        l = bpy.data.lights.new(ln, 'AREA'); l.energy = energy; l.size = size
        o = bpy.data.objects.new(ln, l); o.location = loc; scene.collection.objects.link(o)
        o.rotation_euler = (Vector((0, 0, 1.5)) - Vector(loc)).to_track_quat('-Z', 'Y').to_euler()
    cam = bpy.data.objects.new('cam', bpy.data.cameras.new('cam')); scene.collection.objects.link(cam); scene.camera = cam
    eyes = next(o for o in bpy.data.objects if o.type == 'MESH' and 'high-poly' in o.name)
    eye_z = sum((eyes.matrix_world @ v.co).z for v in eyes.data.vertices) / len(eyes.data.vertices)
    # Head and shoulders, a little wider than an ID photo so the cut-out has shoulders to sit on a panel edge.
    aim = Vector((0, 0, eye_z - .12)); cam.location = Vector((0, -1.75, eye_z - .05)); cam.data.lens = 85
    cam.rotation_euler = (aim - cam.location).to_track_quat('-Z', 'Y').to_euler()
    scene.render.filepath = str(OUT / f'{name}.png'); bpy.ops.render.render(write_still=True)
    print('PORTRAIT', name)
print('PORTRAITS DONE')
