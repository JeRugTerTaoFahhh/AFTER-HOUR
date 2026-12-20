"""The professor (the game's ghost), built on a MakeHuman base with MPFB 2.0.18. Base mesh, skins, clothes and hair are CC0
MakeHuman system assets plus the CC0 Skins 02 pack; MPFB itself is a GPL tool used only to build the model.

Run with the project-local Blender user folder, which holds MPFB and the asset packs (it leaves your own Blender untouched):
  $env:BLENDER_USER_RESOURCES="<project>\\ArtSource\\CharacterSource\\BlenderUser"
  & "C:\\Program Files\\Blender Foundation\\Blender 5.3\\blender.exe" -b --python ArtSource/Blender/build_professor.py -- [stage]
Stages: look (build, repaint, burn, render stills), anim (also animate, render motion strips), kill (the kill only), all (default: everything + FBX export).
Writes Assets/_Game/Art/Characters/Professor/Professor.fbx and Textures/*.png; previews go to ArtSource/Blender/Professor.
"""
import sys, math, pathlib, importlib, random
import numpy as np
import bpy, addon_utils
sys.path.insert(0, str(pathlib.Path(__file__).resolve().parent))
import mocap  # noqa: E402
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
    # What the fire and two years left of him: starved, the jaw hanging open, limbs and fingers too long.
    'targets': [{'target': t, 'value': v} for t, v in (
        ('mouth-open', .85), ('chin-jaw-drop-incr', .9), ('mouth-scale-horiz-decr', .35), ('mouth-lowerlip-volume-decr', .8), ('mouth-upperlip-volume-decr', .8),
        ('l-cheek-volume-decr', 1), ('r-cheek-volume-decr', 1), ('l-cheek-inner-decr', .9), ('r-cheek-inner-decr', .9), ('l-cheek-bones-incr', .8), ('r-cheek-bones-incr', .7),
        ('head-fat-decr', .9), ('head-age-incr', .8), ('head-scale-vert-incr', .35), ('head-scale-horiz-decr', .25), ('chin-width-decr', .5),
        ('l-eye-bag-incr', .8), ('r-eye-bag-incr', .8), ('l-eye-push1-in', .6), ('r-eye-push1-in', .5), ('eye-left-opened-up', 1), ('eye-right-opened-up', .8), ('l-eye-scale-incr', .5), ('r-eye-scale-incr', .35),
        ('eyebrows-left-inner-up', .5), ('eyebrows-right-inner-up', .7), ('neck-scale-horiz-decr', .6), ('neck-scale-vert-incr', .5), ('neck-platysma', .8),
        ('measure-upperarm-length-incr', .55), ('measure-lowerarm-length-incr', .7), ('l-hand-fingers-length-incr', 1), ('r-hand-fingers-length-incr', 1), ('l-hand-fingers-diameter-decr', .8), ('r-hand-fingers-diameter-decr', .8),
        ('measure-wrist-circ-decr', .8), ('torso-scale-depth-decr', .4))],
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


# ---------------------------------------------------------------- what the fire did
# Worked out per texel from the point of the body it lies on, so nothing stops at a seam of the texture.
_hash = np.random.default_rng(417); _perm = _hash.permutation(256); _val = _hash.random((4, 256)).astype(np.float32)


def _h(ix, iy, iz, seed): return _perm[(_perm[(_perm[(ix + seed) & 255] + iy) & 255] + iz) & 255]


def vnoise(p, seed=0):
    i = np.floor(p).astype(np.int64); f = (p - i).astype(np.float32); u = f * f * (3 - 2 * f); out = 0
    for dx in (0, 1):
        for dy in (0, 1):
            for dz in (0, 1):
                w = (u[:, 0] if dx else 1 - u[:, 0]) * (u[:, 1] if dy else 1 - u[:, 1]) * (u[:, 2] if dz else 1 - u[:, 2])
                out = out + w * _val[0][_h(i[:, 0] + dx, i[:, 1] + dy, i[:, 2] + dz, seed)]
    return out


def fbm3(p, freq, octaves=4, seed=0):
    """0-1, mostly .25 to .75."""
    s = a = 0
    for o in range(octaves): s = s + vnoise(p * freq * 2 ** o, seed + o * 17) * .5 ** o; a += .5 ** o
    return s / a


def cells3(p, freq, seed=0):
    """Distance to the nearest edge between cells: 0 in a crack, growing towards the middle of a plate."""
    p = p * freq; i = np.floor(p).astype(np.int64); f1 = np.full(len(p), 9., np.float32); f2 = f1.copy()
    for dx in (-1, 0, 1):
        for dy in (-1, 0, 1):
            for dz in (-1, 0, 1):
                h = _h(i[:, 0] + dx, i[:, 1] + dy, i[:, 2] + dz, seed); q = np.stack([i[:, 0] + dx + _val[1][h], i[:, 1] + dy + _val[2][h], i[:, 2] + dz + _val[3][h]], 1)
                d = np.linalg.norm(p - q, axis=1).astype(np.float32); near = d < f1; f2 = np.where(near, f1, np.minimum(f2, d)); f1 = np.where(near, d, f1)
    return f2 - f1


def points_of(o, size):
    """The body point under every texel of o's texture: (index of used texels, their points)."""
    v = world_verts(o); lo = v.min(0) - .01
    field = np.stack([uv_mask(o, (v[:, k] - lo[k]).astype(np.float32), size) for k in range(3)], 2)
    used = field.min(2) > 0; idx = np.flatnonzero(used); return idx, field.reshape(-1, 3)[idx] + lo


def spread(img, used, steps=10):
    """Paint runs a little over the edges of the texture's islands, so no seam shows when it is seen from far away."""
    h, w = used.shape; img = img.copy(); known = used.copy()
    for _ in range(steps):
        for dy, dx in ((0, 1), (0, -1), (1, 0), (-1, 0)):
            k = np.roll(known, (dy, dx), (0, 1)) & ~known
            img[k] = np.roll(img, (dy, dx), (0, 1))[k]; known |= k
    return img


def normal_map(height, strength):
    gx = (np.roll(height, -1, 1) - np.roll(height, 1, 1)) * strength; gy = (np.roll(height, -1, 0) - np.roll(height, 1, 0)) * strength
    n = np.stack([-gx, -gy, np.ones_like(gx)], 2); n /= np.linalg.norm(n, axis=2, keepdims=True)
    return np.concatenate([n * .5 + .5, np.ones_like(gx)[..., None]], 2)


def lerp(a, b, t): t = np.clip(t, 0, 1)[..., None]; return a * (1 - t) + np.array(b, np.float32) * t


def burnt_at(p):
    """How deep the fire went at a point of the skin: 0 untouched, about .3 blistered, .6 raw, 1 and more charred. His left side took it."""
    rig = bpy.data.objects['Professor']; bones = rig.data.bones; head = np.array(bones['head'].head_local); wl, wr = np.array(bones['hand_l'].head_local), np.array(bones['hand_r'].head_local)
    n = fbm3(p, 26, 4, 3) * 2 - 1
    up = smooth(p[:, 2], head[2] - .12, head[2] - .02)                                   # head and neck
    face = (p[:, 0] - .004) / .042 + n * 1.5 + .25 * smooth(p[:, 2], head[2] + .12, head[2] + .20)
    left = 1.25 - np.linalg.norm(p - wl, axis=1) / .55 + n * .6; right = .55 - np.linalg.norm(p - wr, axis=1) / .6 + n * 1.1 + smooth(np.linalg.norm(p - wr, axis=1), .08, .2) * .5
    side = np.where(p[:, 0] > 0, left, right); return np.clip(side * (1 - up) + face * up, 0, 1.6).astype(np.float32)


def burn():
    body = mesh('Skin'); px = pixels(image_of(body)); size = px.shape[0]; flat = px.reshape(-1, 4)
    idx, p = points_of(body, size); rgb = flat[idx, :3]; b = burnt_at(p); fine = fbm3(p, 160, 3, 40)
    base = lum(rgb); detail = base - lum(blur(px[..., :3], 5)).reshape(-1)[idx]
    # The whole side: drained further, dark veins showing through.
    rgb = rgb * np.array([.80, .84, .82])
    vein = np.clip(1 - np.abs(fbm3(p, 38, 3, 60) * 2 - 1) * 9, 0, 1) * smooth(fbm3(p, 9, 2, 61), .42, .62); rgb = lerp(rgb, (.16, .13, .22), vein * .62)
    warp = p + np.stack([fbm3(p, 60, 3, 101 + k) - .5 for k in range(3)], 1) * .030                  # cracks wander: no two plates alike
    coarse, small = cells3(warp, 95, 5), cells3(warp, 235, 6); mixed = smooth(fbm3(p, 30, 2, 110), .42, .58); plates = np.minimum(coarse, small * .8 + mixed)
    fissure = (1 - smooth(plates, .02, .10)) * smooth(fbm3(p, 42, 3, 111), .40, .62)
    rgb = lerp(rgb, (.27, .075, .07), smooth(b, .04, .30) * (.45 + .5 * fine))             # angry rim
    blister = smooth(cells3(p, 210, 9), .10, .45) * smooth(b, .10, .22) * (1 - smooth(b, .38, .55)); rgb = lerp(rgb, (.42, .25, .19), blister * .4)
    raw = smooth(b, .30, .44); rgb = lerp(rgb, (.125, .014, .013), raw * .94)
    fat = smooth(fbm3(p, 95, 3, 70), .56, .68) * raw; rgb = lerp(rgb, (.28, .13, .075), fat * .5)
    strand = np.clip(1 - np.abs(fbm3(p * np.array([1, 1, .35]), 120, 2, 80) * 2 - 1) * 5, 0, 1) * raw; rgb = lerp(rgb, (.24, .035, .03), strand * .55)
    char = smooth(b, .62, .84); rgb = lerp(rgb, (.018, .015, .014), char * .97); rgb = lerp(rgb, (.06, .055, .05), char * smooth(fbm3(p, 22, 4, 112), .50, .70) * .7)   # ash on the plates
    rgb = lerp(rgb, (.17, .010, .008), char * fissure * .9)                                 # raw flesh in the cracks
    soot = smooth(fbm3(p, 14, 4, 90), .46, .70) * (1 - raw); rgb = lerp(rgb, (.07, .06, .055), soot * .5)
    rgb = lerp(rgb, (.030, .030, .034), 1 - smooth(p[:, 2], .30, .34))   # dark socks
    height = detail * 1.6 + blister * .10 - raw * (1 - char) * .16 + fat * .07 + strand * .05 + char * (smooth(plates, .02, .16) * .22 - .06) + (fine - .5) * .10 * (raw + .25) - vein * .02
    wet = .30 + .06 * fine; wet = wet * (1 - raw) + (.74 - .2 * fine) * raw; wet = wet * (1 - char) + (.07 + .16 * smooth(fbm3(p, 28, 3, 113), .5, .7) + .5 * fissure) * char

    # The open mouth: black behind the teeth, the gums and the inside of the lips the colour of old blood.
    tv = world_verts(mesh('Teeth')); mid = (tv.min(0) + tv.max(0)) / 2; half = (tv.max(0) - tv.min(0)) / 2
    q = (p - mid - np.array([0, .006, 0])) / (half + np.array([.003, .012, .005])); inside = (1 - smooth(np.linalg.norm(q, axis=1), .95, 1.12))
    bv = world_verts(body); out = bv - mid; out /= np.linalg.norm(out, axis=1, keepdims=True)           # only skin that faces into the mouth
    inside *= uv_mask(body, smooth(-(out * normals(body)).sum(1), -.15, .25), size).reshape(-1)[idx]
    rgb = lerp(rgb, (.035, .006, .006), inside * .96); wet = wet * (1 - inside) + .6 * inside
    flat[idx, :3] = np.clip(rgb, 0, 1); used = np.zeros(size * size, bool); used[idx] = True; used = used.reshape(size, size)
    px[..., :3] = spread(px[..., :3], used); swap(body, 'Diffuse Texture', save(px, 'Professor_Skin_Albedo'))
    hmap = np.zeros(size * size, np.float32); hmap[idx] = height; hmap = spread(hmap.reshape(size, size), used)
    nrm = save(normal_map(hmap, 7.5), 'Professor_Skin_Normal')
    mask = np.zeros((size * size, 4), np.float32); mask[:, 3] = .3; mask[idx, 3] = wet; mask = mask.reshape(size, size, 4); mask[..., 3] = spread(mask[..., 3], used); gloss = save(mask, 'Professor_Skin_Mask')
    preview_maps(body, nrm, gloss)

    # One eye boiled white in its socket, the other looking.
    eye = mesh('Eyes'); px = pixels(image_of(eye)); size = px.shape[0]; flat = px.reshape(-1, 4); idx, p = points_of(eye, size); left = p[:, 0] > 0; rgb = flat[idx, :3]
    n = fbm3(p, 180, 3, 12); cooked = np.array([.62, .58, .50]) * (.75 + .4 * n)[:, None]; cooked = lerp(cooked, (.34, .04, .03), np.clip(1 - np.abs(fbm3(p, 240, 2, 14) * 2 - 1) * 7, 0, 1) * .8)
    flat[idx, :3] = np.where(left[:, None], cooked, rgb * .9); yy, xx = np.mgrid[0:size, 0:size]; k = size / 1024
    d = np.minimum(np.hypot(xx - 722 * k, yy - (size - 305 * k)), np.hypot(xx - 297 * k, yy - (size - 727 * k))).reshape(-1)[idx] / k
    flat[idx, :3] = lerp(flat[idx, :3], (.012, .010, .010), (1 - smooth(d, 22, 34)) * ~left)   # a pupil drawn to a pinpoint
    flat[idx, :3] = lerp(flat[idx, :3], (.20, .20, .19), smooth(d, 92, 106) * (1 - smooth(d, 116, 138)) * ~left * .7); swap(eye, 'Diffuse Texture', save(px, 'Professor_Eyes_Albedo'))
    teeth = mesh('Teeth'); px = pixels(image_of(teeth)); px[..., :3] *= np.array([.62, .50, .34]); swap(teeth, 'Diffuse Texture', save(px, 'Professor_Teeth_Albedo'))

    # Hair, brows and lashes are gone where the skin is, and thin everywhere else.
    import bmesh
    # Singed down to the scalp: the hair lies on the skull instead of standing off it like a cap.
    hair = mesh('Hair'); to = body.matrix_world.inverted() @ hair.matrix_world; back = to.inverted()
    for v in hair.data.vertices:
        ok, at, n, _ = body.closest_point_on_mesh(to @ v.co)
        if ok: gap = (to @ v.co - at).length; v.co = back @ (at + n * min(gap, .0035 + gap * .18))
    for part, limit in (('Hair', .30), ('Eyebrows', .12), ('Eyelashes', .12)):
        o = mesh(part); bm = bmesh.new(); bm.from_mesh(o.data); m = o.matrix_world; faces = list(bm.faces)
        c = np.array([tuple(m @ f.calc_center_median()) for f in faces]); gone = burnt_at(c) > limit
        bmesh.ops.delete(bm, geom=[f for f, g in zip(faces, gone) if g], context='FACES'); bm.to_mesh(o.data); bm.free(); print('LEFT OF', part, int((~gone).sum()), 'of', len(gone))

    # What hair is left frays strand by strand towards the burn instead of ending in a line, with bare scalp between.
    hair = mesh('Hair'); px = pixels(image_of(hair)); size = px.shape[0]; flat = px.reshape(-1, 4); idx, p = points_of(hair, size)
    run = np.random.default_rng(8).random(size); strands = np.repeat(run[None], size, 0).reshape(-1)[idx] * .5 + fbm3(p * np.array([1, .25, 1]), 420, 2, 120) * .5
    thin = np.clip(burnt_at(p) / .30, 0, 1) * .55 + smooth(fbm3(p, 34, 3, 33), .44, .66) * .55
    flat[idx, 3] *= smooth(strands, thin - .06, thin + .06); flat[idx, :3] *= .55; swap(hair, 'Diffuse Texture', save(px, 'Professor_Hair_Albedo'))

    # The shirt: scorched from the left shoulder down, brown at the edges of the black, smoke all over.
    cl = mesh('Clothes'); px = pixels(image_of(cl)); size = px.shape[0]; flat = px.reshape(-1, 4); idx, p = points_of(cl, size); rgb = flat[idx, :3]
    bones = bpy.data.objects['Professor'].data.bones; sh = np.array(bones['upperarm_l'].head_local); hand = np.array(bones['hand_l'].head_local)
    ab = hand - sh; t = np.clip(((p - sh) @ ab) / (ab @ ab), 0, 1); sleeve = np.linalg.norm(p - (sh + t[:, None] * ab), axis=1)
    n = fbm3(p, 11, 5, 21) * 2 - 1; hot = np.maximum(1.15 - sleeve / .16, .95 - np.linalg.norm((p - sh) * np.array([1, 1, .62]), axis=1) / .27) + n * .75
    hot = np.maximum(hot, (fbm3(p, 7, 4, 22) - .60) * 4); grey = fbm3(p, 6, 4, 23)
    rgb = rgb * np.array([.66, .63, .57]); rgb = lerp(rgb, (.13, .115, .10), smooth(grey, .34, .72) * .72)
    rgb = lerp(rgb, (.20, .105, .045), smooth(hot, .06, .30) * .9); rgb = lerp(rgb, (.020, .017, .015), smooth(hot, .28, .46) * .97); rgb = lerp(rgb, (.11, .105, .10), smooth(hot, .46, .6) * smooth(fbm3(p, 120, 3, 24), .55, .7) * .7)
    flat[idx, :3] = np.clip(rgb, 0, 1); used = np.zeros(size * size, bool); used[idx] = True
    px[..., :3] = spread(px[..., :3], used.reshape(size, size)); swap(cl, 'Diffuse Texture', save(px, 'Professor_Clothes_Albedo'))


def preview_maps(o, nrm, gloss):
    nt = o.material_slots[0].material.node_tree; bsdf = next((n for n in nt.nodes if n.type == 'BSDF_PRINCIPLED'), None)
    if bsdf is None: return
    nrm.colorspace_settings.name = gloss.colorspace_settings.name = 'Non-Color'
    t = nt.nodes.new('ShaderNodeTexImage'); t.image = nrm; m = nt.nodes.new('ShaderNodeNormalMap'); nt.links.new(t.outputs['Color'], m.inputs['Color']); nt.links.new(m.outputs['Normal'], bsdf.inputs['Normal'])
    g = nt.nodes.new('ShaderNodeTexImage'); g.image = gloss; inv = nt.nodes.new('ShaderNodeMath'); inv.operation = 'SUBTRACT'; inv.inputs[0].default_value = 1
    nt.links.new(g.outputs['Alpha'], inv.inputs[1]); nt.links.new(inv.outputs[0], bsdf.inputs['Roughness'])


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
              bob=0.0, twist=0.0, elbow=12.0, breath=0.0, limp=0.0, wrist=0.0, claw=0.0, roll=0.0, head_turn=0.0):
    """claw: 0-1, the burnt left arm. It hangs like the other one, a little stiff, with the fingers hooked for good. (It used to be drawn up in
    front of the chest; the owner did not want his hand held out like that.)"""
    p = {}
    s = math.sin(phase); c = math.cos(phase)
    p['pelvis'] = rz(twist * s) @ rx(lean * .3) @ ry(roll * .5)
    p['spine_01'] = rx(stoop * .3 + lean * .3) @ rz(-twist * .6 * s)
    p['spine_02'] = rx(stoop * .35 + lean * .4 + breath) @ ry(-roll)
    p['spine_03'] = rx(stoop * .35 + lean * .3 - breath * .5) @ rz(-twist * .4 * s)
    p['neck_01'] = rx(head_down * .4 - stoop * .4)
    p['head'] = rz(head_turn) @ ry(head_tilt) @ rx(head_down * .6)
    for side, sign, ph in (('l', 1, phase), ('r', -1, phase + math.pi)):
        sw = math.sin(ph)
        k = claw if side == 'l' else 0; up = .13 * k
        p['clavicle_' + side] = ry(sign * -4 - 5 * up) @ rx(3)
        p['upperarm_' + side] = rx(sw * arm_swing * (1 - .5 * k) + 3 * k) @ ry(-14 * up) @ hang[side]
        p['lowerarm_' + side] = rz(-28 * up) @ rx(-(elbow + max(0, -sw) * arm_swing * .35 + 82 * up)) @ hang['fore_' + side]
        p['hand_' + side] = rx(-wrist + 10 * k)
        for f in ('index', 'middle', 'ring', 'pinky'):
            for j, amt in (('01', 14 - 6 * k), ('02', 20 + 26 * k), ('03', 14 + 24 * k)): p[f'{f}_{j}_{side}'] = rx(-amt)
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

    touch = [(b, rig.data.bones[b].head_local.z) for b in ('ball_l', 'ball_r', 'foot_l', 'foot_r')] + [(b, .022) for b in ('middle_01_l', 'middle_01_r', 'middle_03_l', 'middle_03_r', 'hand_l', 'hand_r')] + [(b, .06) for b in ('calf_l', 'calf_r')]

    def low(): return min(rig.pose.bones[b].head.z - z for b, z in touch)

    def clip(name, frames, fn, grounded=False):
        """grounded: the lowest point of him is on the floor in every frame; 'once': only in the lowest frame of the clip (he flies in between)."""
        act = bpy.data.actions.new(name); act.use_fake_user = True; rig.animation_data.action = act
        for f in range(frames + 1):
            pose, loc = fn(f / frames)
            key_pose(rig, rest, f, pose, loc)
            if grounded is True:   # whatever reaches lowest rests on the floor
                bpy.context.scene.frame_set(f); key_pose(rig, rest, f, pose, Vector(loc) - Vector((0, 0, low())))
        if grounded == 'once':
            drop = 9
            for f in range(frames + 1): bpy.context.scene.frame_set(f); drop = min(drop, low())
            for f in range(frames + 1): pose, loc = fn(f / frames); key_pose(rig, rest, f, pose, Vector(loc) - Vector((0, 0, drop)))
        clips[name] = (act, frames)

    def ease(t): t = min(max(t, 0), 1); return t * t * (3 - 2 * t)

    def snap(t, at, hold, size, quick=.012):
        """A tic: there in a frame or two, held, and let go more slowly."""
        return size * ease((t - at) / quick) * (1 - ease((t - at - hold) / (quick * 5)))

    # Idle: he stands too still, the head fallen to one side, the arms hanging. Then something jerks it, and it sinks back.
    # The claw never trembles: 'claw' bends the whole arm, so even a little of it shakes the hand by centimetres, for ever (it looked like a bug).
    def idle(t):
        ph = t * 2 * math.pi; shiver = (math.sin(ph * 37) + math.sin(ph * 53 + 1)) * .5
        tic = snap(t, .22, .05, 1) + snap(t, .31, .10, 1) + snap(t, .74, .04, 1)
        pose = body_pose(hang, phase=0, head_tilt=24 + 3 * math.sin(ph) - snap(t, .22, .05, 21) - snap(t, .31, .10, 40) + snap(t, .74, .04, 13), head_down=10 + 3 * math.sin(ph * 2) - snap(t, .31, .10, 16),
                         head_turn=snap(t, .31, .10, 24) - snap(t, .74, .04, 17) + .8 * shiver * tic, breath=2.6 * math.sin(ph * 2) + snap(t, .74, .04, 5), claw=1 + .012 * math.sin(ph), stoop=13, roll=3 + snap(t, .22, .05, 4))
        return pose, (.012 * math.sin(ph), 0, -.012 + .004 * math.sin(ph * 2))
    clip('Idle', 150, idle)

    # Walk and Run are people, not sums of sines: recorded walks (mocap.py) put on his bones. The take is a man with a limp, at the pace he
    # patrols at; three different strides in a row, so that he does not tick like a clock. On top of it only what is his: the fallen head,
    # the hooked hand. Both clips hold CYCLES strides and begin as the left heel comes down, so that the one can be blended into the other.
    CYCLES = 3
    MAP = {'pelvis': 'Hips', 'spine_01': 'LowerBack', 'spine_02': 'Spine', 'spine_03': 'Spine1', 'neck_01': 'Neck1', 'head': 'Head'}
    LIMBS = {'upperarm': ('Arm', 'ForeArm', 'lowerarm'), 'lowerarm': ('ForeArm', 'Hand', 'hand'), 'thigh': ('UpLeg', 'Leg', 'calf'), 'calf': ('Leg', 'Foot', 'foot')}
    bones = rig.data.bones

    def quat(m): return Matrix([list(r) for r in m]).to_quaternion()

    def recorded(name, take, start, stop, cycles, *, begin=None, arms=1.0, style):
        t = mocap.Take(take); k = leg / t.leg; span = stop - start; hips = t.pos['Hips'] * k
        way = hips[stop] - hips[start]; heading = math.atan2(way[0], -way[1]); home = rz(-math.degrees(heading)); speed = math.hypot(way[0], way[1]) / (span / t.fps)
        align = {}
        for side, full in (('l', 'Left'), ('r', 'Right')):
            for bone, (a, b, child) in LIMBS.items():
                mine = (bones[child + '_' + side].head_local - bones[bone + '_' + side].head_local).normalized(); theirs = Vector(t.rest_pos[full + b] - t.rest_pos[full + a]).normalized()
                align[bone + '_' + side] = mine.rotation_difference(theirs)
            # The sole lies flat in the middle of the step, however the recorded foot was calibrated.
            foot = t.pos[full + 'Foot'] * k; still = min(range(start, stop), key=lambda f: foot[f][2] - foot[start:stop, 2].min() + .5 * np.linalg.norm(foot[min(f + 4, t.frames - 1)] - foot[max(f - 4, 0)]))
            q = home @ quat(t.rot[full + 'Foot'][still]); flat = q @ Vector((0, -1, 0)); align['foot_' + side] = q.inverted() @ rz(math.degrees(math.atan2(flat.x, -flat.y)))
        frames = round(span / t.fps * FPS); first = round(((begin or start) - start) / span * frames); poses, locs = [], []
        for f in range(frames + 1):
            at = start + f / frames * span; g = {}
            def turn(joint):
                i = min(int(at), t.frames - 2); return home @ quat(t.rot[joint][i]).slerp(quat(t.rot[joint][i + 1]), at - i)
            for bone, joint in MAP.items(): g[bone] = turn(joint)
            for side, full in (('l', 'Left'), ('r', 'Right')):
                g['clavicle_' + side] = g['spine_03'] @ ry((1 if side == 'l' else -1) * -4)
                for bone, (a, b, child) in LIMBS.items(): g[bone + '_' + side] = turn(full + a) @ align[bone + '_' + side]
                g['hand_' + side] = g['lowerarm_' + side]; g['foot_' + side] = turn(full + 'Foot') @ align['foot_' + side]
            pose = {}
            for b in bones:   # from the turn in the world to the turn against the parent
                if b.name not in g: continue
                up = b.parent
                while up is not None and up.name not in g: up = up.parent
                pose[b.name] = (g[up.name].inverted() if up is not None else Quaternion()) @ g[b.name]
            for side in 'lr':   # his arms hang (the owner's wish): only a part of the recorded swing is left in them
                pose['upperarm_' + side] = hang[side].slerp(pose['upperarm_' + side], arms); pose['lowerarm_' + side] = (rx(-9) @ hang['fore_' + side]).slerp(pose['lowerarm_' + side], arms)
            i = min(int(at), t.frames - 2); h = hips[i] + (hips[i + 1] - hips[i]) * (at - i) - hips[start] - way * (f / frames)
            poses.append(pose); locs.append(home @ Vector(h))
        # The last frame is the first one: what is left between them is spread over the whole clip.
        gap = {b: (poses[-1][b].inverted() @ poses[0][b]) for b in poses[0]}; slip = locs[0] - locs[-1]
        for f in range(frames + 1):
            for b in poses[f]: poses[f][b] = poses[f][b] @ Quaternion().slerp(gap[b] if gap[b].w >= 0 else -gap[b], f / frames)
            locs[f] += slip * (f / frames); style(poses[f], f / frames)
            for side, k_ in (('l', .9), ('r', 0)):
                for finger in ('index', 'middle', 'ring', 'pinky'):
                    for j, amt in (('01', 14 - 6 * k_), ('02', 20 + 26 * k_), ('03', 14 + 24 * k_)): poses[f][f'{finger}_{j}_{side}'] = rx(-amt)
        middle = sum(locs[:-1], Vector()) / frames; repeat = CYCLES // cycles
        def play(t_):
            f = (round(t_ * frames * repeat) + first) % frames
            return poses[f], locs[f] - middle
        print(f'RECORDED {name} {take} {start}-{stop}: {frames * repeat} frames, {speed:.3f} m/s'); speeds[name] = speed
        return frames * repeat, play

    speeds = {}

    def limping(p, t):
        ph = t * 2 * math.pi
        p['head'] = p['head'] @ ry(17 + 2.5 * math.sin(ph)) @ rx(6 + 1.5 * math.sin(ph * 2 + 1)); p['spine_02'] = p['spine_02'] @ rx(5); p['spine_03'] = p['spine_03'] @ rx(6); p['neck_01'] = p['neck_01'] @ rx(5)
    frames, play = recorded('Walk', '91_16', 1251, 1595, 3, arms=.34, style=limping); clip('Walk', frames, play, grounded=True)

    def hunting(p, t): p['spine_02'] = p['spine_02'] @ rx(6); p['spine_03'] = p['spine_03'] @ rx(7); p['neck_01'] = p['neck_01'] @ rx(-8); p['head'] = p['head'] @ ry(13) @ rx(-8)
    frames, play = recorded('Run', '09_01', 2, 90, 1, begin=78, arms=.42, style=hunting); clip('Run', frames, play, grounded='once')

    # Peer: he stands before the desk; then folds down all at once until the face hangs sideways under the edge, looks, and goes up again.
    def peer(t):
        s = t * 2.3; d = ease((s - .30) / .42) * (1 - ease((s - 1.96) / .34)); q = math.sin(s * 34) * .8 * d; look = ease((s - .95) / .75) * d
        p = body_pose(hang, phase=0, stoop=13 * (1 - d), claw=1 - .25 * d, head_tilt=24 * (1 - d), head_down=10 * (1 - d), roll=3)
        p['pelvis'] = rx(30 * d); p['spine_01'] = rx(4 + 21 * d); p['spine_02'] = rx(5 + 21 * d) @ rz(7 * d); p['spine_03'] = rx(4 + 17 * d) @ rz(6 * d)
        p['neck_01'] = rx(-44 * d) @ ry(12 * d); p['head'] = rx(-44 * d) @ ry(24 + 14 * d + 20 * look + q) @ rx(6 * (1 - d)) @ rz(8 * d * (1 - 2 * look))
        for side, sign, out in (('l', 1, 15), ('r', -1, 20)):
            p['thigh_' + side] = rz(sign * out * d) @ rx(-(88 if side == 'l' else 72) * d); p['calf_' + side] = rx(4 + (104 if side == 'l' else 96) * d); p['foot_' + side] = rx(-38 * d)
        p['upperarm_l'] = rx(-58 * d) @ p['upperarm_l']   # hangs straight down from the bent back
        p['upperarm_r'] = rx(-(62 * d)) @ ry(13 * d) @ hang['r']; p['lowerarm_r'] = rx(-(12 + 20 * d)) @ hang['fore_r']; p['hand_r'] = rx(-55 * d)
        return p, (0, .20 * d, 0)
    clip('Peer', 69, peer, grounded=True)

    # Crawl: on hands and feet, elbows and knees out to the sides like something with too many joints, the face lifted.
    def crawl(t):
        ph = t * 2 * math.pi; p = body_pose(hang, phase=0)
        p['pelvis'] = rz(9 * math.sin(ph)) @ ry(6 * math.cos(ph)) @ rx(74); p['spine_01'] = rx(2) @ ry(-7 * math.sin(ph)); p['spine_02'] = rx(0) @ ry(-6 * math.sin(ph)); p['spine_03'] = rx(-4) @ rz(-5 * math.sin(ph))
        p['neck_01'] = rx(-38); p['head'] = rx(-36) @ ry(26 + 10 * math.sin(ph * 2 + .5)) @ rz(6 * math.sin(ph))
        for side, sign, a in (('l', 1, ph), ('r', -1, ph + math.pi)):
            s, lift = math.sin(a), max(0, math.cos(a))
            p['clavicle_' + side] = rx(-10 * s); p['upperarm_' + side] = ry(-sign * 34) @ rx(-(62 + 30 * s + 12 * lift)) @ hang[side]
            p['lowerarm_' + side] = ry(sign * 30) @ rx(-(22 - 10 * s + 34 * lift)) @ hang['fore_' + side]; p['hand_' + side] = rx(-52 + 30 * lift)
            for f in ('index', 'middle', 'ring', 'pinky'):
                for j, amt in (('01', -8), ('02', 26), ('03', 22)): p[f'{f}_{j}_{side}'] = rx(-amt)
            s, lift = math.sin(a + math.pi), max(0, math.cos(a + math.pi))
            p['thigh_' + side] = rz(sign * 34) @ rx(-(126 + 24 * s + 8 * lift)); p['calf_' + side] = rx(104 - 16 * s + 14 * lift); p['foot_' + side] = rx(-26 + 34 * lift)
        return p, (0, 0, 0)
    clip('Crawl', 12, crawl, grounded=True)

    # Write: face to the board, close enough to smell it. The same short line over and over, faster and slower.
    def write(t):
        ph = t * 2 * math.pi; across = (t * 3) % 1; up = math.sin(ph * 18) * (.6 + .4 * math.sin(ph * 5)); back = ease((across - .88) / .12)
        p = body_pose(hang, phase=0, stoop=15, claw=1, head_tilt=20 + 4 * math.sin(ph * 2), head_down=-4, roll=-4, breath=1.5 * math.sin(ph * 4), head_turn=-8 + 8 * across * (1 - back))
        side = -15 + 22 * across * (1 - back)
        p['upperarm_r'] = rz(side) @ rx(-(112 + 3.0 * up)) @ hang['r']; p['lowerarm_r'] = rx(-(44 - 6 * up)) @ hang['fore_r']; p['hand_r'] = rx(24 + 5 * up)
        for f in ('index', 'middle', 'ring', 'pinky'):
            for j, amt in (('01', 34), ('02', 46), ('03', 30)): p[f'{f}_{j}_r'] = rx(-amt)
        return p, (.02 * math.sin(ph), 0, -.01)
    clip('Write', 90, write)

    # The kill. Both arms come up and close round a neck that is an arm's length ahead at his own chin height; then he holds on.
    # The victim's eyes are the camera (see victim_view), so the hands stay low and close and the face stays clear above them.
    def grip(reach, shake=0.0, squeeze=0.0, lean=0.0, tilt=0.0):
        """reach 0: arms hanging as in Idle; 1: hands round the neck."""
        p = body_pose(hang, phase=0, stoop=10 - 4 * reach, lean=lean, head_tilt=14 * (1 - reach) + tilt, head_down=8 * (1 - reach) - 17 * reach)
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

    def grab(t):
        r = ease(t / .42); over = math.sin(min(t / .55, 1) * math.pi) * 8
        return grip(r, lean=10 * r + over, squeeze=ease((t - .4) / .4), tilt=-5 * ease(t)), (0, -.03 * r, -.01)
    clip('Grab', 24, grab)

    def strangle(t):
        ph = t * 2 * math.pi; tremor = .45 * math.sin(ph * 3) + .25 * math.sin(ph * 5 + 1)   # strain, not shaking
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
    for shot, loc, target, lens in (('full', (.9, -4.2, 1.05), (0, 0, .88), 68), ('face', (.16, -.8, 1.58), (0, -.06, 1.56), 62), ('burnt', (.62, -.52, 1.6), (0, -.04, 1.57), 62), ('torch', (-.12, -1.5, 1.6), (0, -.05, 1.38), 50),
                                    ('side', (4.2, -.6, 1.05), (0, 0, .88), 68), ('back', (-.8, 4.2, 1.1), (0, 0, .88), 68)):
        shoot(scene, cam, f'{tag}_{shot}', loc, target, lens)
    return scene, cam


def motion_strip(rig, clips, scene, cam):
    for name, (act, frames) in clips.items():
        rig.animation_data.action = act
        count = 12 if name in ('Walk', 'Run') else 4; part = 1 / 3 if count == 12 else 1   # every moment of one stride
        for k in range(count):
            scene.frame_set(round(frames * part * ((.08, .32, .55, .80)[k] if name == 'Peer' else k / count)))
            shoot(scene, cam, f'anim_{name}_{k}', (3.4, -2.4, 1.15), (0, -.1, .8), 60)


def victim_view(rig, clips, scene, cam):
    """What the player sees while he kills them: the camera level with his eyes, VICTIM metres ahead of him."""
    for name, frame in (('Grab', 6), ('Grab', 10), ('Grab', 24), ('Strangle', 12), ('Strangle', 40)):
        rig.animation_data.action = clips[name][0]; scene.frame_set(frame); bpy.context.view_layer.update()
        eye = (rig.matrix_world @ rig.pose.bones['head'].head).z + .06
        shoot(scene, cam, f'kill_{name}_{frame}_eye', (0, -VICTIM, eye), (0, 0, eye - .02), 22)
        shoot(scene, cam, f'kill_{name}_{frame}_side', (2.4, -.45, 1.3), (0, -.3, 1.3), 50)


def faces_view(rig, clips, scene, cam):
    """The new frights as the player meets them: from under the desk, down the aisle, and from behind at the board."""
    for name, frame, loc, target, lens in (('Peer', 32, (0, -1.25, .62), (0, 0, .62), 20), ('Peer', 54, (0, -1.25, .62), (0, 0, .62), 20), ('Crawl', 3, (.5, -2.2, 1.5), (0, -.3, .35), 30), ('Write', 20, (.9, 2.1, 1.6), (0, -.1, 1.35), 30),
                                           ('Idle', 20, (.1, -1.9, 1.62), (0, 0, 1.2), 32), ('Walk', 8, (.5, -2.8, 1.62), (0, 0, 1.0), 32), ('Run', 4, (.2, -2.6, 1.62), (0, -.3, 1.0), 32)):
        rig.animation_data.action = clips[name][0]; scene.frame_set(frame); shoot(scene, cam, f'meet_{name}_{frame}', loc, target, lens)


# ---------------------------------------------------------------- export
def export(rig, clips):
    for o in bpy.data.objects: o.select_set(o == rig or o.parent == rig)
    bpy.context.view_layer.objects.active = rig
    rig.animation_data.action = None
    for pb in rig.pose.bones: pb.rotation_quaternion = Quaternion(); pb.location = Vector()
    # Every action becomes one FBX take (Idle, Walk, Run, Grab, Strangle, Peer, Crawl, Write).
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
    burn()
    if STAGE == 'look':
        stills(rig, 'look'); print('PROFESSOR DONE look'); sys.exit(0)
    clips = animate(rig)
    rig.animation_data.action = clips['Idle'][0]; bpy.context.scene.frame_set(0)
    scene, cam = stills(rig, 'idle')
    if STAGE != 'kill':
        motion_strip(rig, clips, scene, cam)
        faces_view(rig, clips, scene, cam)
    victim_view(rig, clips, scene, cam)
    if STAGE not in ('anim', 'kill'): export(rig, clips)
    print('PROFESSOR DONE', STAGE)
