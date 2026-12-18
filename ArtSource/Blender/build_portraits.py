"""Photographs for the printed story papers: ID-style portraits of the (fictional) people in AFTER HOURS, built on the
same CC0 MakeHuman base as the professor (MPFB 2.0.18) and rendered like a cheap studio / student-card photo.

prints.py drops them onto the merit notice, the missing-student poster and the incident file, where the photocopier
and newspaper screens finish them. Nobody here is a real person.

Run with the project-local Blender user folder (as build_professor.py), WITHOUT --factory-startup:
  $env:BLENDER_USER_RESOURCES="<project>\\ArtSource\\CharacterSource\\BlenderUser"
  & "C:\\Program Files\\Blender Foundation\\Blender 5.3\\blender.exe" -b --python ArtSource/Blender/build_portraits.py
Writes ArtSource/Blender/Portraits/<Name>.png (600 x 800).
"""
import math, pathlib, importlib
import bpy, addon_utils
from mathutils import Vector

ROOT = pathlib.Path(__file__).resolve().parents[2]
OUT = ROOT / 'ArtSource/Blender/Portraits'; OUT.mkdir(parents=True, exist_ok=True)
addon_utils.enable('bl_ext.user_default.mpfb', default_set=True)
importlib.import_module('bl_ext.user_default.mpfb')
from bl_ext.user_default.mpfb.services.humanservice import HumanService  # noqa: E402

BLUE = (.16, .33, .62); GREY = (.42, .44, .47)
# name: gender, age (MakeHuman: .5 = 25 years), weight, skin, hair, eyebrows, clothes, shirt colour, backdrop
PEOPLE = {
    'Prasert': (1.0, .84, .40, 'old_asian_male', 'short02', 'eyebrow006', 'male_elegantsuit01', None, GREY),
    'Phuri': (1.0, .43, .45, 'young_asian_male', 'short04', 'eyebrow010', 'male_casualsuit03', (.86, .87, .86), BLUE),
    'Ton': (1.0, .42, .58, 'young_asian_male', 'short01', 'eyebrow003', 'male_casualsuit03', (.86, .87, .86), BLUE),
    'Mint': (0.0, .41, .42, 'young_asian_female', 'ponytail01', 'eyebrow001', 'female_casualsuit01', (.88, .88, .87), BLUE),
    'Kaew': (0.0, .40, .50, 'young_asian_female', 'bob02', 'eyebrow002', 'female_casualsuit01', (.88, .88, .87), BLUE),
    # Guest speaker on the seminar poster.
    'Nattawut': (1.0, .62, .55, 'middleage_asian_male', 'short03', 'eyebrow005', 'male_casualsuit02', None, (.86, .87, .9)),
}
HAIR_TONE = {'Prasert': .3, 'Kaew': .04, 'Nattawut': .08}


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


def tint_clothes(shirt):
    """Student uniform: the casual suit's shirt recoloured to a plain white uniform shirt."""
    if not shirt: return
    for o in bpy.data.objects:
        if o.type != 'MESH' or 'suit' not in o.name: continue
        for s in o.material_slots:
            nt = s.material.node_tree if s.material and s.material.use_nodes else None
            if not nt: continue
            for n in nt.nodes:
                if n.type == 'BSDF_PRINCIPLED':
                    for l in list(n.inputs['Base Color'].links): nt.links.remove(l)
                    n.inputs['Base Color'].default_value = (*shirt, 1); n.inputs['Roughness'].default_value = .7


def tint_hair(hair, amount):
    """MakeHuman hair ships light brown/blonde: multiply it down to Thai black (or grey-black for the professor)."""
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


def studio(backdrop):
    scene = bpy.context.scene
    for engine in ('BLENDER_EEVEE_NEXT', 'BLENDER_EEVEE'):
        try: scene.render.engine = engine; break
        except TypeError: pass
    scene.render.resolution_x, scene.render.resolution_y = 600, 800
    scene.render.image_settings.file_format = 'PNG'
    for vt in ('AgX', 'Filmic', 'Standard'):
        try: scene.view_settings.view_transform = vt; break
        except TypeError: pass
    world = bpy.data.worlds.new('w'); scene.world = world; world.use_nodes = True
    world.node_tree.nodes['Background'].inputs[0].default_value = (.25, .25, .26, 1); world.node_tree.nodes['Background'].inputs[1].default_value = .15
    # Paper backdrop behind the sitter.
    bpy.ops.mesh.primitive_plane_add(size=4, location=(0, 1.1, 1.4), rotation=(math.pi / 2, 0, 0))
    m = bpy.data.materials.new('Backdrop'); m.use_nodes = True
    b = next(n for n in m.node_tree.nodes if n.type == 'BSDF_PRINCIPLED'); b.inputs['Base Color'].default_value = (*backdrop, 1); b.inputs['Roughness'].default_value = .9
    bpy.context.object.data.materials.append(m)
    # On-camera flash softened by an umbrella, a weaker fill and a little hair light: the look of a photo-shop ID picture.
    for name, loc, energy, size in (('Key', (.35, -1.6, 1.75), 38, 1.0), ('Fill', (-.9, -1.2, 1.5), 11, 1.4), ('Hair', (.0, .6, 2.3), 18, .6)):
        l = bpy.data.lights.new(name, 'AREA'); l.energy = energy; l.size = size
        o = bpy.data.objects.new(name, l); o.location = loc; scene.collection.objects.link(o)
        o.rotation_euler = (Vector((0, 0, 1.5)) - Vector(loc)).to_track_quat('-Z', 'Y').to_euler()
    cam = bpy.data.objects.new('cam', bpy.data.cameras.new('cam')); scene.collection.objects.link(cam); scene.camera = cam
    return scene, cam


def head_top(body):
    return max((body.matrix_world @ v.co).z for v in body.data.vertices)


for name, (gender, age, weight, skin, hair, brows, clothes, shirt, backdrop) in PEOPLE.items():
    bpy.ops.wm.read_homefile(use_empty=True)
    body = human(name, gender, age, weight, skin, hair, brows, clothes)
    tint_clothes(shirt)
    tint_hair(hair, HAIR_TONE.get(name, .1))
    scene, cam = studio(backdrop)
    # Frame on the eyes: ID photos put them about 40% down from the top.
    eyes = next(o for o in bpy.data.objects if o.type == 'MESH' and 'high-poly' in o.name)
    eye_z = sum((eyes.matrix_world @ v.co).z for v in eyes.data.vertices) / len(eyes.data.vertices)
    aim = Vector((0, 0, eye_z - .095))
    cam.location = Vector((0, -1.55, eye_z - .03)); cam.data.lens = 85
    cam.rotation_euler = (aim - cam.location).to_track_quat('-Z', 'Y').to_euler()
    scene.render.filepath = str(OUT / f'{name}.png'); bpy.ops.render.render(write_still=True)
    print('PORTRAIT', name, round(eye_z, 3))
print('PORTRAITS DONE', len(PEOPLE))
