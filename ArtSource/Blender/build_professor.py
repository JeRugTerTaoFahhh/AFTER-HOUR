"""The professor (the game's ghost), built on a MakeHuman base with MPFB 2.0.18. Base mesh, skins, clothes and hair are CC0
MakeHuman system assets plus the CC0 Skins 02 pack; MPFB itself is a GPL tool used only to build the model.

Run with the project-local Blender user folder, which holds MPFB and the asset packs (it leaves your own Blender untouched):
  $env:BLENDER_USER_RESOURCES="<project>\\ArtSource\\CharacterSource\\BlenderUser"
  & "C:\\Program Files\\Blender Foundation\\Blender 5.3\\blender.exe" -b --python ArtSource/Blender/build_professor.py -- [stage]
Stages: look (build, repaint, render stills), anim (also animate, render motion strips), kill (the kill only), all (default: everything + FBX export).
Writes Assets/_Game/Art/Characters/Professor/Professor.fbx and Textures/*.png; previews go to ArtSource/Blender/Professor.
"""
import sys, math, pathlib, importlib, random
import numpy as np
import bpy, addon_utils
from mathutils import Vector, Quaternion, Matrix

ROOT = pathlib.Path(__file__).resolve().parents[2]
PREVIEW = ROOT / 'ArtSource/Blender/Professor'
OUT = ROOT / 'Assets/_Game/Art/Characters/Professor'
TEX = OUT / 'Textures'
STAGE = sys.argv[sys.argv.index('--') + 1] if '--' in sys.argv and len(sys.argv) > sys.argv.index('--') + 1 else 'all'
for d in (PREVIEW, OUT, TEX): d.mkdir(parents=True, exist_ok=True)

addon_utils.enable('bl_ext.user_default.mpfb', default_set=True)
importlib.import_module('bl_ext.user_default.mpfb')
from bl_ext.user_default.mpfb.services.humanservice import HumanService  # noqa: E402
from bl_ext.user_default.mpfb.services.exportservice import ExportService  # noqa: E402

FPS = 30
rng = np.random.default_rng(1957)

# An older Thai lecturer: late fifties, thin and a little stooped, long-sleeved shirt and slacks, greying short hair.
HUMAN = {
    'name': 'Professor',
    'phenotype': {'gender': 1.0, 'age': 0.86, 'muscle': 0.36, 'weight': 0.34, 'proportions': 0.55, 'height': 0.52,
                  'cupsize': 0.5, 'firmness': 0.5, 'race': {'asian': 0.92, 'caucasian': 0.08, 'african': 0.0}},
    'rig': 'game_engine',
    'eyes': 'high-poly/high-poly.mhclo', 'eyes_material_type': 'MAKESKIN',
    'eyebrows': 'eyebrow006/eyebrow006.mhclo', 'eyelashes': 'eyelashes02/eyelashes02.mhclo',
    'teeth': 'teeth_base/teeth_base.mhclo', 'tongue': '', 'hair': 'short02/short02.mhclo', 'proxy': '',
    'clothes': ['male_casualsuit01/male_casualsuit01.mhclo', 'shoes04/shoes04.mhclo'], 'clothes_material_type': 'MAKESKIN',
    'skin_mhmat': 'onlytheghosts_old_eurasian_male/onlytheghosts_old_eurasian_male.mhmat', 'skin_material_type': 'MAKESKIN',
    'targets': [],
}
PARTS = {'body': 'Skin', 'high-poly': 'Eyes', 'eyebrow006': 'Eyebrows', 'eyelashes02': 'Eyelashes', 'teeth_base': 'Teeth',
         'short02': 'Hair', 'male_casualsuit01': 'Clothes', 'shoes04': 'Shoes'}


# ---------------------------------------------------------------- build
def build():
    bpy.ops.wm.read_homefile(use_empty=True)
    settings = HumanService.get_default_deserialization_settings(); settings['subdiv_levels'] = 0
    body = HumanService.deserialize_from_dict(dict(HUMAN), settings)
    # Bake MakeHuman's morph targets into the mesh and cut the body away under the clothes (no poke-through, fewer triangles).
    for o in [o for o in bpy.data.objects if o.type == 'MESH']:
        if o.data.shape_keys:
            bpy.context.view_layer.objects.active = o
            bpy.ops.object.shape_key_remove(all=True, apply_mix=True)
    ExportService.bake_modifiers_remove_helpers(body, bake_masks=True, remove_helpers=True)
    for o in [o for o in bpy.data.objects if o.type == 'MESH']:
        suffix = o.name.split('.', 1)[-1]
        if suffix in PARTS:
            o.name = 'Professor_' + PARTS[suffix]
            for s in o.material_slots: s.material.name = 'Professor_' + PARTS[suffix]  # Unity maps materials by these names
    print('NAMES', [o.name for o in bpy.data.objects])
    return bpy.data.objects['Professor']


def mesh(part): return bpy.data.objects['Professor_' + part]


def world_verts(o):
    co = np.zeros(len(o.data.vertices) * 3, np.float32); o.data.vertices.foreach_get('co', co)
    co = co.reshape(-1, 3); m = np.array(o.matrix_world)
    return co @ m[:3, :3].T + m[:3, 3]


def normals(o):
    n = np.zeros(len(o.data.vertices) * 3, np.float32); o.data.vertices.foreach_get('normal', n)
    return n.reshape(-1, 3) @ np.array(o.matrix_world)[:3, :3].T


# ---------------------------------------------------------------- texture painting helpers
def image_of(o, label='Diffuse Texture'):
    m = o.material_slots[0].material
    return next(n.image for n in m.node_tree.nodes if n.type == 'TEX_IMAGE' and n.image and (n.label or n.name) == label)


def pixels(img):
    a = np.zeros(img.size[0] * img.size[1] * 4, np.float32); img.pixels.foreach_get(a)
    return a.reshape(img.size[1], img.size[0], 4)  # rows bottom-up, like UV v


def uv_mask(o, weight, size):
    """Paint per-vertex weights into UV space (max blend), so 3D regions (eye sockets, the shirt) become texture masks."""
    me = o.data; uv = np.zeros(len(me.loops) * 2, np.float32); me.uv_layers.active.data.foreach_get('uv', uv)
    uv = uv.reshape(-1, 2) * size; lv = np.zeros(len(me.loops), np.int64); me.loops.foreach_get('vertex_index', lv)
    out = np.zeros((size, size), np.float32)
    for poly in me.polygons:
        L = list(range(poly.loop_start, poly.loop_start + poly.loop_total)); ws = weight[lv[L]]
        if ws.max() <= 1e-4: continue
        for k in range(1, len(L) - 1):
            t = [L[0], L[k], L[k + 1]]; p = uv[t]; w = weight[lv[t]]
            x0, y0 = np.floor(p.min(0)).astype(int); x1, y1 = np.ceil(p.max(0)).astype(int)
            x0, y0 = max(x0, 0), max(y0, 0); x1, y1 = min(x1, size - 1), min(y1, size - 1)
            if x1 < x0 or y1 < y0: continue
            gx, gy = np.meshgrid(np.arange(x0, x1 + 1) + .5, np.arange(y0, y1 + 1) + .5)
            (ax, ay), (bx, by), (cx, cy) = p
            den = (by - cy) * (ax - cx) + (cx - bx) * (ay - cy)
            if abs(den) < 1e-9: continue
            l1 = ((by - cy) * (gx - cx) + (cx - bx) * (gy - cy)) / den; l2 = ((cy - ay) * (gx - cx) + (ax - cx) * (gy - cy)) / den; l3 = 1 - l1 - l2
            inside = (l1 >= -.02) & (l2 >= -.02) & (l3 >= -.02)
            val = np.where(inside, l1 * w[0] + l2 * w[1] + l3 * w[2], 0)
            out[y0:y1 + 1, x0:x1 + 1] = np.maximum(out[y0:y1 + 1, x0:x1 + 1], val)
    return out


def blur(a, r):
    if r < 1: return a
    for axis in (0, 1):
        c = np.cumsum(np.pad(a, [(r + 1, r) if i == axis else (0, 0) for i in range(a.ndim)], mode='edge'), axis=axis)
        a = (np.take(c, range(2 * r + 1, c.shape[axis]), axis=axis) - np.take(c, range(0, c.shape[axis] - 2 * r - 1), axis=axis)) / (2 * r + 1)
    return a


def noise(size, cells, seed):
    g = np.random.default_rng(seed).random((cells, cells)).astype(np.float32)
    big = np.kron(g, np.ones((size // cells + 1, size // cells + 1), np.float32))[:size, :size]
    return blur(big, size // cells // 2)


def smooth(x, a, b):
    t = np.clip((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t)


def lum(rgb): return rgb[..., 0] * .3 + rgb[..., 1] * .59 + rgb[..., 2] * .11


def tint(rgb, mask, color, amount=1.0, keep_detail=True):
    color = np.array(color, np.float32)
    target = (lum(rgb) / max(float(lum(rgb).mean()), 1e-3))[..., None] * color if keep_detail else color
    m = (np.clip(mask, 0, 1) * amount)[..., None]
    return rgb * (1 - m) + target * m


def save(img_array, name):
    h, w = img_array.shape[:2]
    img = bpy.data.images.new(name, w, h, alpha=True); img.pixels.foreach_set(np.clip(img_array, 0, 1).astype(np.float32).ravel())
    img.filepath_raw = str(TEX / (name + '.png')); img.file_format = 'PNG'; img.save()
    return img


def segment_weight(v, a, b, radius, front=None, nrm=None):
    """Weight of vertices near the 3D segment a-b (soft edge), optionally only on surfaces facing -Y (the face)."""
    a, b = np.array(a), np.array(b); ab = b - a; t = np.clip(((v - a) @ ab) / (ab @ ab), 0, 1)
    d = np.linalg.norm(v - (a + t[:, None] * ab), axis=1); w = 1 - smooth(d, radius * .35, radius)
    if front is not None: w *= smooth(-nrm[:, 1], front, front + .25)
    return w


# ---------------------------------------------------------------- look development
def repaint():
    body = mesh('Skin'); bv = world_verts(body); bn = normals(body)
    eyes = world_verts(mesh('Eyes'))
    eye_l, eye_r = eyes[eyes[:, 0] > 0].mean(0), eyes[eyes[:, 0] < 0].mean(0)
    face_y = bv[(np.abs(bv[:, 0]) < .01) & (np.abs(bv[:, 2] - (eye_l[2] - .075)) < .01), 1].min()
    mouth = np.array([0, face_y + .006, eye_l[2] - .072])

    # Skin: drained, grey-green pallor with faint mottling; bruised, sunken eye sockets; grey lips; dark tear tracks and dried
    # blood from the nose and the corner of the mouth.
    img = image_of(body); px = pixels(img); size = px.shape[0]; rgb = px[..., :3]
    pale = lum(rgb)[..., None] * np.array([.86, .92, .88]) * .9
    rgb = rgb * .35 + pale * .65
    mott = noise(size, 48, 3); rgb *= (1 - .12 * smooth(mott, .5, .8))[..., None]
    rgb = tint(rgb, smooth(noise(size, 24, 4), .55, .9) * .5, (.55, .5, .62), .5)
    socket = np.maximum(1 - smooth(np.linalg.norm(bv - eye_l, axis=1), .014, .05), 1 - smooth(np.linalg.norm(bv - eye_r, axis=1), .014, .05))
    socket *= smooth(-bn[:, 1], -.2, .3)
    sock = blur(uv_mask(body, socket, size), 6)
    rgb = rgb * (1 - .85 * sock[..., None]) + np.array([.10, .055, .07]) * .85 * sock[..., None]
    lips = (1 - smooth(np.abs(bv[:, 0]) / .026 + np.abs(bv[:, 2] - mouth[2]) / .012, .7, 1.2)) * smooth(-bn[:, 1], .1, .5)
    rgb = tint(rgb, blur(uv_mask(body, lips, size), 3), (.42, .4, .48), .75)
    tears = np.zeros(len(bv), np.float32); blood = np.zeros(len(bv), np.float32)
    for e, side in ((eye_l, 1), (eye_r, -1)):
        start = e + np.array([0, -.012, -.016]); wob = side * .004
        pts = [start, start + [wob, -.004, -.03], start + [-wob, -.001, -.055], start + [wob * .5, .006, -.085]]
        for a, b in zip(pts, pts[1:]): tears = np.maximum(tears, segment_weight(bv, a, b, .0045, 0, bn))
    nose = np.array([.006, face_y - .012, eye_l[2] - .045]); corner = mouth + [-.022, .004, -.002]
    for path in ([nose, nose + [.002, .008, -.02], mouth + [.006, .0, .0]], [corner, corner + [-.003, .006, -.03], corner + [.004, .02, -.07], corner + [.01, .04, -.1]]):
        for a, b in zip(path, path[1:]): blood = np.maximum(blood, segment_weight(bv, np.array(a), np.array(b), .0065, -.3, bn))
    rgb = rgb * (1 - .8 * blur(uv_mask(body, tears, size), 2)[..., None]) + np.array([.05, .02, .02]) * .8 * blur(uv_mask(body, tears, size), 2)[..., None]
    bl = blur(uv_mask(body, blood, size), 2)[..., None] * (.6 + .4 * noise(size, 200, 9)[..., None])
    rgb = rgb * (1 - .9 * bl) + np.array([.22, .03, .025]) * .9 * bl
    px[..., :3] = rgb; skin = save(px, 'Professor_Skin_Albedo'); swap(body, 'Diffuse Texture', skin)

    # Eyes: clouded, milky irises; yellowed, bloodshot whites.
    eye = mesh('Eyes'); px = pixels(image_of(eye)); n = px.shape[0]; yy, xx = np.mgrid[0:n, 0:n]
    rgb = px[..., :3] * np.array([1, .93, .8])
    red = smooth(px[..., 0] - px[..., 1], .02, .12)[..., None]; rgb = rgb * (1 - red * .6) + np.array([.55, .08, .07]) * red * .6
    for cx, cy in ((722, n - 305), (297, n - 727)):
        r = np.hypot(xx - cx * n / 1024, yy - cy * n / 1024) / (n / 1024)
        iris = (1 - smooth(r, 100, 126))[..., None]; pupil = (1 - smooth(r, 30, 52))[..., None]
        cloud = .72 + .12 * noise(n, 64, 11)[..., None]
        rgb = rgb * (1 - iris * .88) + np.array([.78, .8, .79]) * cloud * iris * .88
        rgb = rgb * (1 - pupil * .5) + np.array([.42, .44, .45]) * pupil * .5
    px[..., :3] = rgb; swap(eye, 'Diffuse Texture', save(px, 'Professor_Eyes_Albedo'))

    # Hair: salt and pepper, thinning grey.
    hair = mesh('Hair'); px = pixels(image_of(hair)); L = lum(px[..., :3])[..., None]
    streak = (np.random.default_rng(5).random(px.shape[:2]) < .28).astype(np.float32); streak = blur(streak, 1)[..., None]
    px[..., :3] = L * np.array([.42, .42, .44]) * (1 - streak) + (L * .6 + .35) * np.array([.82, .82, .84]) * streak
    swap(hair, 'Diffuse Texture', save(px, 'Professor_Hair_Albedo'))
    for part in ('Eyebrows', 'Eyelashes'):
        o = mesh(part); px = pixels(image_of(o)); L = lum(px[..., :3])[..., None]; px[..., :3] = L * .7 + .12
        swap(o, 'Diffuse Texture', save(px, f'Professor_{part}_Albedo'))
    teeth = mesh('Teeth'); px = pixels(image_of(teeth)); px[..., :3] *= np.array([.82, .74, .55]); swap(teeth, 'Diffuse Texture', save(px, 'Professor_Teeth_Albedo'))

    # Clothes: the denim shirt becomes a worn, off-white lecturer's shirt and the jeans become charcoal slacks. Sweat and grime at
    # the collar and cuffs, and dried blood that ran from the chin down the collar and shirt front.
    cl = mesh('Clothes'); cv = world_verts(cl); cn = normals(cl)
    pelvis_z = bpy.data.objects['Professor'].data.bones['pelvis'].head_local.z
    img = image_of(cl); px = pixels(img); size = px.shape[0]; rgb = px[..., :3]
    shirt_w = smooth(cv[:, 2], pelvis_z + .04, pelvis_z + .09)
    pants_w = 1 - smooth(cv[:, 2], pelvis_z - .02, pelvis_z + .03)
    shirt = uv_mask(cl, shirt_w, size); pants = uv_mask(cl, pants_w, size)
    L = lum(rgb); ls = L / max(float(L[shirt > .5].mean()), 1e-3); lp = L / max(float(L[pants > .5].mean()), 1e-3)
    rgb = rgb * (1 - shirt[..., None]) + (np.clip(ls, .6, 1.3)[..., None] * np.array([.80, .79, .74])) * shirt[..., None]
    rgb = rgb * (1 - pants[..., None]) + (np.clip(lp, .5, 1.6)[..., None] * np.array([.075, .075, .085])) * pants[..., None]
    neck = bpy.data.objects['Professor'].data.bones['neck_01'].head_local
    collar = 1 - smooth(np.linalg.norm(cv - np.array(neck), axis=1), .05, .13)
    cuffs = 1 - smooth(np.minimum(*(np.linalg.norm(cv - np.array(bpy.data.objects['Professor'].data.bones[h].head_local), axis=1) for h in ('hand_l', 'hand_r'))), .03, .12)
    grime = uv_mask(cl, np.maximum(collar, cuffs), size) * (.5 + .5 * noise(size, 96, 12))
    rgb = tint(rgb, grime * shirt, (.58, .5, .32), .7)
    rgb = tint(rgb, smooth(noise(size, 40, 15), .4, .85) * shirt, (.66, .63, .55), .35)
    chest = np.zeros(len(cv), np.float32)
    top = np.array([.02, neck[1] - .07, neck[2] - .02])
    for a, b, r in ((top, top + [.01, -.01, -.12], .022), (top + [.01, -.01, -.12], top + [-.01, -.012, -.26], .012),
                    (top + [-.06, .01, .0], top + [-.055, .0, -.08], .012), (top + [.07, .02, .01], top + [.08, .015, -.05], .01)):
        chest = np.maximum(chest, segment_weight(cv, a, b, r, -.1, cn))
    stain = blur(uv_mask(cl, chest, size), 4) * (.55 + .45 * noise(size, 160, 13))
    rgb = tint(rgb, stain * shirt, (.3, .05, .04), .9, keep_detail=False)
    rgb *= (1 - .18 * smooth(noise(size, 32, 14), .55, .9))[..., None]
    px[..., :3] = rgb; swap(cl, 'Diffuse Texture', save(px, 'Professor_Clothes_Albedo'))
    for part, label, name in (('Clothes', 'Normalmap Texture', 'Professor_Clothes_Normal'), ('Shoes', 'Diffuse Texture', 'Professor_Shoes_Albedo'),
                              ('Shoes', 'Normalmap Texture', 'Professor_Shoes_Normal'), ('Clothes', 'AO Texture', 'Professor_Clothes_AO')):
        save(pixels(image_of(mesh(part), label)), name)


def swap(o, label, img):
    m = o.material_slots[0].material
    for n in m.node_tree.nodes:
        if n.type == 'TEX_IMAGE' and (n.label or n.name) == label: n.image = img


# ---------------------------------------------------------------- animation
# Rotations are given per bone, relative to the parent, in the armature's rest axes: +X is the character's left, -Y is forward,
# +Z is up. A thigh swinging forward is a negative X rotation; a knee bending is a positive one.
def rx(a): return Quaternion((1, 0, 0), math.radians(a))
def ry(a): return Quaternion((0, 1, 0), math.radians(a))
def rz(a): return Quaternion((0, 0, 1), math.radians(a))


def setup_rig(rig):
    rest = {b.name: b.matrix_local.to_quaternion() for b in rig.data.bones}
    hang = {}
    for side, sign in (('l', 1), ('r', -1)):
        b = rig.data.bones['upperarm_' + side]; d = (b.tail_local - b.head_local).normalized()
        target = Vector((sign * math.sin(math.radians(9)), .05, -1)).normalized()
        hang[side] = d.rotation_difference(target)
        # The A-pose forearm is not in line with the upper arm: straighten it to hang just ahead of the upper arm.
        lb = rig.data.bones['lowerarm_' + side]; fd = hang[side] @ (lb.tail_local - lb.head_local).normalized()
        hang['fore_' + side] = fd.rotation_difference(Vector((sign * math.sin(math.radians(4)), -.08, -1)).normalized())
    return rest, hang


def key_pose(rig, rest, frame, pose, loc=None):
    for pb in rig.pose.bones:
        D = pose.get(pb.name, Quaternion())
        B = rest[pb.name]; pb.rotation_mode = 'QUATERNION'
        pb.rotation_quaternion = B.inverted() @ D @ B
        pb.keyframe_insert('rotation_quaternion', frame=frame)
    pel = rig.pose.bones['pelvis']
    pel.location = rest['pelvis'].inverted() @ Vector(loc or (0, 0, 0)); pel.keyframe_insert('location', frame=frame)


def body_pose(hang, *, phase=0.0, stride=0.0, knee=0.0, arm_swing=0.0, lean=0.0, head_tilt=14.0, head_down=8.0, stoop=10.0,
              bob=0.0, twist=0.0, elbow=12.0, breath=0.0, limp=0.0, wrist=0.0):
    p = {}
    s = math.sin(phase); c = math.cos(phase)
    p['pelvis'] = rz(twist * s) @ rx(lean * .3)
    p['spine_01'] = rx(stoop * .3 + lean * .3) @ rz(-twist * .6 * s)
    p['spine_02'] = rx(stoop * .35 + lean * .4 + breath)
    p['spine_03'] = rx(stoop * .35 + lean * .3 - breath * .5) @ rz(-twist * .4 * s)
    p['neck_01'] = rx(head_down * .4 - stoop * .4)
    p['head'] = ry(head_tilt) @ rx(head_down * .6)
    for side, sign, ph in (('l', 1, phase), ('r', -1, phase + math.pi)):
        sw = math.sin(ph)
        p['clavicle_' + side] = ry(sign * -4) @ rx(3)
        p['upperarm_' + side] = rx(sw * arm_swing * -1 * -1) @ hang[side]
        p['lowerarm_' + side] = rx(-(elbow + max(0, -sw) * arm_swing * .35)) @ hang['fore_' + side]
        p['hand_' + side] = rx(-wrist)
        for f in ('index', 'middle', 'ring', 'pinky'):
            for j, amt in (('01', 14), ('02', 20), ('03', 14)): p[f'{f}_{j}_{side}'] = rx(-amt)
        # Legs: forward swing, knee bends most just after toe-off, foot keeps the sole near flat.
        thigh = -stride * sw
        bend = knee * max(0.0, math.sin(ph + math.pi * .55)) ** 2 + 4 + (limp if side == 'r' else 0) * max(0, -sw)
        p['thigh_' + side] = rx(thigh)
        p['calf_' + side] = rx(bend)
        p['foot_' + side] = rx(-(thigh + bend) * .55 + 4 * max(0, -math.cos(ph)))
    return p


GRIP = {'arm': 108, 'in': 8, 'elbow': 9, 'fore_in': 5, 'wrist': 16, 'hand_in': 10, 'curl': .8}   # degrees
VICTIM = .66   # metres from his root to the victim's eyes (DeathScene.Reach in Unity)


def animate(rig):
    rest, hang = setup_rig(rig)
    bpy.context.scene.render.fps = FPS
    rig.animation_data_create()
    leg = rig.data.bones['thigh_l'].head_local.z - rig.data.bones['foot_l'].head_local.z
    clips = {}

    def clip(name, frames, fn):
        act = bpy.data.actions.new(name); act.use_fake_user = True; rig.animation_data.action = act
        for f in range(frames + 1):
            pose, loc = fn(f / frames)
            key_pose(rig, rest, f, pose, loc)
        clips[name] = (act, frames)

    # Idle: stands too still, breathing slow and heavy, the head drifting and twitching sideways now and then.
    def idle(t):
        ph = t * 2 * math.pi
        tw = 9 * math.exp(-((t - .62) / .025) ** 2) - 5 * math.exp(-((t - .3) / .04) ** 2)
        pose = body_pose(hang, phase=0, head_tilt=14 + 3 * math.sin(ph) + tw, head_down=8 + 2 * math.sin(ph * 2), breath=2.2 * math.sin(ph * 2))
        return pose, (0, 0, -.004 + .004 * math.sin(ph * 2))
    clip('Idle', 120, idle)

    # Walk: slow, deliberate stalking steps with a slight drag of the right foot; head tilted, arms hanging heavy.
    def walk(t):
        ph = t * 2 * math.pi
        stride, knee = 22, 34
        pose = body_pose(hang, phase=ph, stride=stride, knee=knee, arm_swing=9, lean=3, twist=5, limp=6, head_tilt=16 + 2 * math.sin(ph))
        th = math.radians(stride * abs(math.sin(ph)))
        return pose, (0, 0, -leg * (1 - math.cos(th)) * .85 - .012 + .015 * abs(math.cos(ph)))
    clip('Walk', 30, walk)  # one stride (two steps) per second: ~1.4 m at patrol speed

    # Run: a lurching sprint, torso thrown forward, head low, arms flailing loosely.
    def run(t):
        ph = t * 2 * math.pi
        stride, knee = 42, 85
        pose = body_pose(hang, phase=ph, stride=stride, knee=knee, arm_swing=38, lean=24, twist=9, head_tilt=10, head_down=-6, elbow=30, stoop=4, wrist=10)
        return pose, (0, 0, -.06 + .05 * abs(math.sin(ph)))
    clip('Run', 14, run)

    # The kill. Both arms come up and close round a neck that is an arm's length ahead at his own chin height; then he holds on.
    # The victim's eyes are the camera (see victim_view), so the hands stay low and close and the face stays clear above them.
    def grip(reach, shake=0.0, squeeze=0.0, lean=0.0, tilt=0.0):
        """reach 0: arms hanging as in Idle; 1: hands round the neck."""
        p = body_pose(hang, phase=0, stoop=10 - 4 * reach, lean=lean, head_tilt=14 * (1 - reach) + tilt, head_down=8 * (1 - reach) - 4 * reach)
        for side, sign in (('l', 1), ('r', -1)):
            up = rz(-sign * GRIP['in'] * reach) @ rx(-(GRIP['arm'] + shake * 1.2 * sign) * reach) @ hang[side]
            p['upperarm_' + side] = up
            p['lowerarm_' + side] = rz(-sign * GRIP['fore_in'] * reach) @ rx(-(12 * (1 - reach) + (GRIP['elbow'] + squeeze * 5 + shake) * reach)) @ hang['fore_' + side]
            p['hand_' + side] = rz(-sign * GRIP['hand_in'] * reach) @ rx(GRIP['wrist'] * reach)
            p['clavicle_' + side] = ry(sign * (-4 - 5 * reach)) @ rx(3 + 4 * reach)
            for f, spread in (('index', 5), ('middle', 1), ('ring', -3), ('pinky', -7)):
                for j, amt in (('01', 30), ('02', 38), ('03', 26)):
                    p[f'{f}_{j}_{side}'] = rz(-sign * (amt + squeeze * 8) * reach * GRIP['curl']) @ rx(-14 * (1 - reach) + spread * .4 * reach)
        return p

    def ease(t): t = min(max(t, 0), 1); return t * t * (3 - 2 * t)

    def grab(t):
        r = ease(t / .42); over = math.sin(min(t / .55, 1) * math.pi) * 8
        return grip(r, lean=10 * r + over, squeeze=ease((t - .4) / .4), tilt=-5 * ease(t)), (0, -.03 * r, -.01)
    clip('Grab', 24, grab)

    def strangle(t):
        ph = t * 2 * math.pi; tremor = 1.3 * math.sin(ph * 9) + .8 * math.sin(ph * 14 + 1)
        return grip(1, shake=tremor, squeeze=1 + .35 * math.sin(ph * 2), lean=10 + 2.2 * math.sin(ph * 2), tilt=-5 + 9 * math.sin(ph) + .9 * tremor), (0, -.03, -.01)
    clip('Strangle', 60, strangle)
    rig.animation_data.action = clips['Idle'][0]
    return clips


# ---------------------------------------------------------------- previews
def setup_preview_scene():
    scene = bpy.context.scene
    for engine in ('BLENDER_EEVEE_NEXT', 'BLENDER_EEVEE'):
        try: scene.render.engine = engine; break
        except TypeError: pass
    scene.render.resolution_x, scene.render.resolution_y = 720, 960
    world = bpy.data.worlds.new('w'); scene.world = world; world.use_nodes = True
    world.node_tree.nodes['Background'].inputs[0].default_value = (.012, .013, .016, 1)
    for name, loc, energy, size in (('Key', (1.4, -2.2, 2.7), 420, 1.2), ('Fill', (-2.2, -1.6, 1.5), 60, 2.5), ('Rim', (-.6, 2.4, 2.5), 380, .8)):
        l = bpy.data.lights.new(name, 'AREA'); l.energy = energy; l.size = size
        o = bpy.data.objects.new(name, l); o.location = loc; scene.collection.objects.link(o)
        o.rotation_euler = (Vector((0, 0, 1.2)) - Vector(loc)).to_track_quat('-Z', 'Y').to_euler()
    cam_data = bpy.data.cameras.new('cam'); cam = bpy.data.objects.new('cam', cam_data); scene.collection.objects.link(cam); scene.camera = cam
    return scene, cam


def shoot(scene, cam, name, loc, target, lens):
    cam.location = loc; cam.data.lens = lens
    cam.rotation_euler = (Vector(target) - Vector(loc)).to_track_quat('-Z', 'Y').to_euler()
    scene.render.filepath = str(PREVIEW / (name + '.png')); bpy.ops.render.render(write_still=True)


def stills(rig, tag):
    scene, cam = setup_preview_scene()
    for shot, loc, target, lens in (('full', (.9, -4.2, 1.05), (0, 0, .9), 40), ('face', (.22, -.7, 1.52), (0, -.06, 1.52), 55),
                                    ('side', (4.2, -.6, 1.05), (0, 0, .9), 40), ('back', (-.8, 4.2, 1.1), (0, 0, .9), 40)):
        shoot(scene, cam, f'{tag}_{shot}', loc, target, lens)
    return scene, cam


def motion_strip(rig, clips, scene, cam):
    for name, (act, frames) in clips.items():
        rig.animation_data.action = act
        for k in range(4):
            scene.frame_set(int(frames * k / 4))
            shoot(scene, cam, f'anim_{name}_{k}', (4.2, -.9, 1.0), (0, 0, .9), 40)


def victim_view(rig, clips, scene, cam):
    """What the player sees while he kills them: the camera level with his eyes, VICTIM metres ahead of him."""
    for name, frame in (('Grab', 6), ('Grab', 10), ('Grab', 24), ('Strangle', 12), ('Strangle', 40)):
        rig.animation_data.action = clips[name][0]; scene.frame_set(frame); bpy.context.view_layer.update()
        eye = (rig.matrix_world @ rig.pose.bones['head'].head).z + .06
        shoot(scene, cam, f'kill_{name}_{frame}_eye', (0, -VICTIM, eye), (0, 0, eye - .02), 22)
        shoot(scene, cam, f'kill_{name}_{frame}_side', (2.4, -.45, 1.3), (0, -.3, 1.3), 50)


# ---------------------------------------------------------------- export
def export(rig, clips):
    for o in bpy.data.objects: o.select_set(o == rig or o.parent == rig)
    bpy.context.view_layer.objects.active = rig
    rig.animation_data.action = None
    for pb in rig.pose.bones: pb.rotation_quaternion = Quaternion(); pb.location = Vector()
    # Every action becomes one FBX take (Idle, Walk, Run, Grab, Strangle).
    bpy.ops.export_scene.fbx(filepath=str(OUT / 'Professor.fbx'), use_selection=True, object_types={'ARMATURE', 'MESH'},
                             axis_forward='-Z', axis_up='Y', apply_scale_options='FBX_SCALE_ALL', bake_space_transform=False,
                             add_leaf_bones=False, primary_bone_axis='Y', secondary_bone_axis='X', use_armature_deform_only=True,
                             bake_anim=True, bake_anim_use_all_actions=True, bake_anim_use_nla_strips=False, bake_anim_use_all_bones=True,
                             bake_anim_force_startend_keying=True, bake_anim_simplify_factor=0.0, path_mode='STRIP', mesh_smooth_type='FACE')
    tris = sum(len(p.vertices) - 2 for o in bpy.data.objects if o.type == 'MESH' for p in o.data.polygons)
    print('EXPORTED', OUT / 'Professor.fbx', 'triangles', tris, 'clips', {k: v[1] for k, v in clips.items()})


if __name__ == '__main__':
    rig = build()
    repaint()
    if STAGE == 'look':
        stills(rig, 'look'); print('PROFESSOR DONE look'); sys.exit(0)
    clips = animate(rig)
    rig.animation_data.action = clips['Idle'][0]; bpy.context.scene.frame_set(0)
    scene, cam = stills(rig, 'idle')
    if STAGE != 'kill': motion_strip(rig, clips, scene, cam)
    victim_view(rig, clips, scene, cam)
    if STAGE not in ('anim', 'kill'): export(rig, clips)
    print('PROFESSOR DONE', STAGE)
