"""NewspaperStack.glb: the folded newspaper of F5, modelled from the owner's reference picture (newspaper_reference.webp).
Run from the project root, then run build_props.py:

  blender -b --factory-startup --python ArtSource/Handmade/src/newspaper_stack.py            # add "-- render" for pictures

1. Straightens the front page out of the picture (perspective warp) -> NewspaperPage.png. prints.py turns it into the
   print 'Newspaper'; NewspaperBackPage.png (typeset by Previews/Newspaper/newspaper_back.py) becomes 'NewspaperBack'.
2. Builds three folded copies lying on each other, placed where the picture shows them: rounded fold on the left, loose
   leaves at the open edges, a crease across the middle, lifted corners, small wrinkles, uneven trim; the back page closes
   the underside, because the player can turn the paper over in the inspect view.
3. Writes NewspaperStack.glb without textures: its materials are named after the two prints.
"""
import bpy, math, random, sys
import numpy as np
from pathlib import Path
from mathutils import Vector, noise

HERE = Path.cwd() / 'ArtSource/Handmade/src'; SHOTS = Path.cwd() / 'ArtSource/Previews/Newspaper/Folded'
W, H = .38, .558                                   # front page, metres (x right, y up the page, z up)
# Page corners in the 864x1152 picture: top left, top right, bottom right, bottom left.
FRONT = ((113, 130), (751, 119), (769, 1057), (130, 1072))
PX = W / 638.2                                     # metres per picture pixel
TW, TH = 1392, 2048


# ------------------------------------------------------------------ the page texture
def load(path):
    img = bpy.data.images.load(str(path)); w, h = img.size
    a = np.empty(w * h * 4, np.float32); img.pixels.foreach_get(a)
    return a.reshape(h, w, 4)[::-1, :, :3].copy()                          # row 0 at the top


def save(a, path):
    h, w = a.shape[:2]; o = np.ones((h, w, 4), np.float32); o[..., :3] = np.clip(a, 0, 1)
    img = bpy.data.images.new(Path(path).stem, w, h); img.pixels.foreach_set(o[::-1].ravel())
    img.filepath_raw = str(path); img.file_format = 'PNG'; img.save(); bpy.data.images.remove(img)


def homography(src, dst):
    A, b = [], []
    for (x, y), (u, v) in zip(src, dst):
        A += [[x, y, 1, 0, 0, 0, -u * x, -u * y], [0, 0, 0, x, y, 1, -v * x, -v * y]]; b += [u, v]
    return np.append(np.linalg.solve(np.array(A, float), np.array(b, float)), 1).reshape(3, 3)


def cubic(t):
    t = np.abs(t); a = -.6
    return np.where(t < 1, (a + 2) * t ** 3 - (a + 3) * t ** 2 + 1, np.where(t < 2, a * t ** 3 - 5 * a * t ** 2 + 8 * a * t - 4 * a, 0))


def blur(a, r):
    k = np.exp(-.5 * (np.arange(-3 * r, 3 * r + 1) / r) ** 2); k /= k.sum(); n = len(k) // 2
    for ax in (0, 1):
        p = np.pad(a, [(n, n) if i == ax else (0, 0) for i in range(a.ndim)], 'edge'); q = np.zeros_like(a)
        for i, kv in enumerate(k): q += kv * np.take(p, range(i, i + a.shape[ax]), axis=ax)
        a = q
    return a


def page_texture():
    a = load(HERE / 'newspaper_reference.webp'); sh, sw = a.shape[:2]
    inset = 2.5; c = np.array(FRONT, float); m = c.mean(0); c += (m - c) / np.abs(m - c) * inset      # stay off the black
    M = homography(((0, 0), (TW, 0), (TW, TH), (0, TH)), c)
    v, u = np.mgrid[0:TH, 0:TW] + .5; d = M[2, 0] * u + M[2, 1] * v + M[2, 2]
    x = (M[0, 0] * u + M[0, 1] * v + M[0, 2]) / d - .5; y = (M[1, 0] * u + M[1, 1] * v + M[1, 2]) / d - .5
    ix, iy = np.floor(x).astype(int), np.floor(y).astype(int); out = np.zeros((TH, TW, 3), np.float32)
    for j in range(-1, 3):
        for i in range(-1, 3):
            w = (cubic(x - ix - i) * cubic(y - iy - j))[..., None]
            out += (w * a[np.clip(iy + j, 0, sh - 1), np.clip(ix + i, 0, sw - 1)]).astype(np.float32)
    out += .55 * (out - blur(out, 2))                                      # edge sharpness lost in the enlargement
    # Whatever black background still shows at the trim becomes the paper next to it.
    lum = out.mean(2); my, mx = int(TH * .012), int(TW * .018); ed = np.zeros((TH, TW), bool)
    ed[:my] = ed[-my:] = True; ed[:, :mx] = ed[:, -mx:] = True
    bad = ed & (lum < .50); good = (ed & ~bad)[..., None].astype(np.float32)
    fill = blur(out * good, 14) / np.maximum(blur(good, 14), 1e-3); out[bad] = fill[bad]
    print('trim pixels repaired', int(bad.sum()))
    # Newsprint fibre, finer than the picture could hold.
    rng = np.random.default_rng(7); g = rng.normal(0, 1, (TH, TW)).astype(np.float32); g = g * .5 + blur(g, 1) * 1.4
    out *= 1 + .020 * g[..., None]
    save(out, HERE / 'NewspaperPage.png')


# ------------------------------------------------------------------ the paper
def to_page(p):
    """Picture pixel -> metres on the front page, origin at its centre."""
    c = np.array(FRONT, float).mean(0); ang = math.radians(-1.0)
    dx, dy = (p[0] - c[0]) * PX, -(p[1] - c[1]) * PX
    return dx * math.cos(ang) - dy * math.sin(ang), dx * math.sin(ang) + dy * math.cos(ang)


def relief(x, y, seed, amp):
    """Height of a copy above its resting plane: crease, waves, handling wrinkles, lifted corners."""
    u, v = x / W + .5, y / H + .5
    yc = -.004 + .0022 * math.sin(x * 14 + seed)                           # the crease, just below the middle
    d = y - yc
    z = .0042 * math.exp(-abs(d) / .045) - .0046 * math.exp(-abs(d) / .0055)
    z += .0016 * (noise.noise((x * 7 + seed, y * 5, seed)) + .5) + .0007 * noise.noise((x * 22, y * 16 + seed, 3.1))
    r = 1 - abs(noise.noise((x * 11 + 4.7 * seed, y * 9, 8.3))); z += .0011 * max(0, r - .86) / .14  # sharp little ridges
    for (cx, cy, lift, rad) in ((1, 1, .0085, .075), (0, 1, .0030, .05), (1, 0, .0060, .07), (0, 0, .0035, .05)):
        t = max(0, 1 - math.hypot((u - cx) * W, (v - cy) * H) / rad); z += lift * t ** 1.8
    z += .0018 * max(0, 1 - (1 - u) * W / .05) * (.6 + .8 * noise.noise((y * 12, seed, 1)))                # open side floats
    return z * amp


verts, faces, uvs = [], [], []
back_faces = []                                                          # indices of faces that show the back page


def add(p, uv): verts.append(p); uvs.append(uv); return len(verts) - 1


def copy_(tl, rot, z0, seed, amp, nx, ny, leaves, thick):
    """One folded copy. tl: picture pixel of its top-left corner; rot: degrees against the front page."""
    ox, oy = to_page(tl); cr, sr = math.cos(math.radians(rot)), math.sin(math.radians(rot)); rnd = random.Random(seed)

    def place(x, y, z):                                                    # page coordinates -> stack coordinates
        a, b = x + W / 2, y - H / 2; return (ox + a * cr - b * sr, oy + a * sr + b * cr, z)

    def trim(s, side, k):                                                  # the knife was never quite straight
        return .0006 * noise.noise((s * 60, side * 5 + k, seed)) + .0005 * noise.noise((s * 260, side * 3 + k, seed + 9))

    def sheet(x, y, k):
        u, v = x / W + .5, y / H + .5
        x += trim(y, 1, k) * u + trim(y, 0, k) * (1 - u) * .4; y += trim(x, 2, k) * (2 * v - 1)
        for (cx, cy, r) in ((1, 1, .006), (0, 1, .003), (1, 0, .0045), (0, 0, .003)):                       # worn round corners
            dx, dy = abs(u - cx) * W, abs(v - cy) * H; q = max(0, 1 - (dx + dy) / r) * r * .30
            x += q * (1 if cx == 0 else -1); y += q * (1 if cy == 0 else -1)
        return x, y

    def top(x, y):                                                         # the fold rounds down at the left
        e = (x + W / 2) / .0075; drop = thick * .5 * (1 - math.sqrt(max(0, 1 - (1 - e) ** 2))) if e < 1 else 0
        return z0 + thick + relief(x, y, seed, amp) - drop

    # Columns crowd at the fold, rows crowd at the crease: that is where the paper bends.
    xs = sorted([0, .0012, .0035, .0075] + [.0075 + (W - .0075) * (i / (nx - 3)) for i in range(1, nx - 2)])
    yc = H / 2 - .004; cr_ = [yc + o for o in (-.018, -.007, -.0025, .0005, .0035, .008, .019)]
    ys = sorted([y for y in (H * j / ny for j in range(ny + 1)) if abs(y - yc) > .024] + cr_)
    grid = []
    for y in ys:
        row = []
        for x in xs:
            X, Y = x - W / 2, y - H / 2; a, b = sheet(X, Y, 0)
            row.append(add(place(a, b, top(X, Y)), (x / W, y / H)))
        grid.append(row)
    for j in range(len(ys) - 1):
        for i in range(len(xs) - 1): faces.append((grid[j][i], grid[j][i + 1], grid[j + 1][i + 1], grid[j + 1][i]))
    # Rim of the copy, ordered round: bottom, right, top, left (fold).
    def rim(sides):
        pts = []
        if 'b' in sides: pts += [(x, 0) for x in xs]
        if 'r' in sides: pts += [(W, y) for y in ys]
        if 't' in sides: pts += [(x, H) for x in reversed(xs)]
        return list(dict.fromkeys(pts))

    def uv_(x, y, m=.004): return (min(max(x, m), W - m) / W, min(max(y, m), H - m) / H)                  # blank margin only
    # Leaves inside the fold: narrow strips along the three open sides, each slipped a little further out or in.
    pts = rim('brt'); prev = 0.
    for k in range(1, leaves + 1):
        sx, sy = rnd.uniform(-.0012, .0030), rnd.uniform(-.0022, .0022); sag = k / leaves; last = None
        for (x, y) in pts:
            X, Y = x - W / 2, y - H / 2; a, b = sheet(X, Y, k * 7); gap = rnd.uniform(.0002, .0005)
            fx = x / W; z = z0 + thick * (1 - sag * .92) + relief(X, Y, seed, amp) * (1 - .75 * sag) - gap
            nx_, ny_ = (1 if x == W else 0), (1 if y == H else -1 if y == 0 else 0)
            o = place(a + sx * fx, b + sy * (1 if ny_ else 0), z); ix, iy = X - .014 * nx_, Y - .014 * ny_
            i_ = place(a - .014 * nx_, b - .014 * ny_, z0 + thick * (1 - sag * .92) + relief(ix, iy, seed, amp) * (1 - .75 * sag) - .0013)
            e = (add(o, uv_(x, y)), add(i_, uv_(x - .010 * nx_, y - .010 * ny_)), add((o[0], o[1], o[2] - .00035), uv_(x, y, .001)))
            if last: faces.extend([(last[0], e[0], e[1], last[1]), (last[2], e[2], e[0], last[0])])
            last = e
    # The fold's side, turning under to the table, and the skirt that closes the copy below the leaves.
    last = None
    for y in ys:
        X, Y = -W / 2, y - H / 2; a, b = sheet(X, Y, 0); t = top(X, Y)
        e = [grid[ys.index(y)][0]] + [add(place(a + dx, b, z0 + (t - z0) * f), (.003 + dx * 2, y / H)) for dx, f in ((.0006, .55), (.0030, .12), (.012, .02))]
        if last:
            for q in range(3): faces.append((last[q], e[q], e[q + 1], last[q + 1])[::-1])
        last = e
    last = None
    for (x, y) in pts:
        X, Y = x - W / 2, y - H / 2; a, b = sheet(X, Y, 0); a -= .0035 * (x == W); b += .0035 * (y == 0) - .0035 * (y == H)
        e = (add(place(a, b, min(top(X, Y), top(X - .0035 * (x == W), Y + .0035 * (y == 0) - .0035 * (y == H))) - .0022), uv_(x, y, .002)), add(place(a, b, z0), uv_(x, y, .002)))
        if last: faces.append((last[1], e[1], e[0], last[0]))
        last = e
    if z0 == 0:                                                            # the bottom copy's back page, seen from below
        g = []
        for y in ys:
            row = []
            for x in xs[1:]:
                X, Y = x - W / 2, y - H / 2; a, b = sheet(X, Y, 0)
                zz = -.0020 + .0008 * math.exp(-abs(y - yc) / .006) + .0006 * noise.noise((X * 9, Y * 7, 4.4))      # crease and soft waves
                row.append(add(place(a, b, zz), (1 - x / W, y / H)))
            g.append(row)
        for j in range(len(ys) - 1):
            for i in range(len(g[0]) - 1): back_faces.append(len(faces)); faces.append((g[j][i], g[j + 1][i], g[j + 1][i + 1], g[j][i + 1]))
    else:                                                                  # the copies above: plain paper where they stick out below
        q = []
        for x, y, m in ((0, 0, (.005, .2)), (0, H, (.005, .8)), (W, H, (.02, .8)), (W, 0, (.02, .2))):
            a, b = sheet(x - W / 2, y - H / 2, 0); q.append(add(place(a, b, z0), m))
        faces.append(tuple(q))

def page_material(name, file):
    m = bpy.data.materials.new(name); m.use_nodes = True; nt = m.node_tree
    b = next(n for n in nt.nodes if n.type == 'BSDF_PRINCIPLED'); t = nt.nodes.new('ShaderNodeTexImage')
    t.image = bpy.data.images.load(str(HERE / file)); nt.links.new(t.outputs['Color'], b.inputs['Base Color'])
    b.inputs['Roughness'].default_value = .88; b.inputs['Specular IOR Level'].default_value = .25; return m


def build():
    # Back copy, middle copy, front copy: corners and angles read off the picture.
    copy_((78, 138), 3.8, .0000, 3, .45, 12, 14, 1, .0026)
    copy_((108, 139), 1.9, .0042, 5, .60, 12, 14, 2, .0028)
    copy_(FRONT[0], 0.0, .0088, 1, 1.0, 26, 34, 3, .0034)
    me = bpy.data.meshes.new('Newspaper'); low = min(v[2] for v in verts); me.from_pydata([(x, y, z - low) for x, y, z in verts], [], faces); me.update()
    uv = me.uv_layers.new(name='UVMap')
    for l in me.loops: uv.data[l.index].uv = uvs[l.vertex_index]
    o = bpy.data.objects.new('Newspaper', me); bpy.context.scene.collection.objects.link(o)
    for p in me.polygons: p.use_smooth = True
    for mat, file in (('Print_Newspaper', 'NewspaperPage.png'), ('Print_NewspaperBack', 'NewspaperBackPage.png')): me.materials.append(page_material(mat, file))
    for i in back_faces: me.polygons[i].material_index = 1
    print('TRIS', sum(len(p.vertices) - 2 for p in me.polygons), 'SIZE', tuple(round(v, 3) for v in o.dimensions))
    return o


# ------------------------------------------------------------------ pictures
def render(o):
    sc = bpy.context.scene; sc.render.engine = 'CYCLES'
    try:
        pr = bpy.context.preferences.addons['cycles'].preferences; pr.compute_device_type = 'OPTIX'; pr.get_devices()
        for d in pr.devices: d.use = True
        sc.cycles.device = 'GPU'
    except Exception as e: print('CPU render:', e)
    sc.cycles.samples = 160; sc.cycles.use_denoising = True
    sc.view_settings.view_transform = 'Standard'
    sc.world = bpy.data.worlds.new('w'); sc.world.use_nodes = True
    bg = next(n for n in sc.world.node_tree.nodes if n.type == 'BACKGROUND'); bg.inputs[0].default_value = (0, 0, 0, 1)
    fm = bpy.data.materials.new('black'); fm.use_nodes = True
    fb = next(n for n in fm.node_tree.nodes if n.type == 'BSDF_PRINCIPLED'); fb.inputs['Base Color'].default_value = (.002, .002, .002, 1)
    fb.inputs['Roughness'].default_value = 1; fb.inputs['Specular IOR Level'].default_value = 0
    bpy.ops.mesh.primitive_plane_add(size=6, location=(0, 0, -.0005)); bpy.context.object.data.materials.append(fm)

    def area(loc, size, power):
        l = bpy.data.lights.new('a', 'AREA'); l.size = size; l.energy = power; ob = bpy.data.objects.new('a', l)
        ob.location = loc; ob.rotation_euler = (-Vector(loc)).to_track_quat('-Z', 'Y').to_euler(); sc.collection.objects.link(ob)
    area((-.9, 1.1, .62), .30, 36); area((.8, -.3, 1.6), 1.6, 15)

    def shot(name, loc, aim, lens, rx, ry, roll=0.):
        c = bpy.data.cameras.new(name); c.lens = lens; c.clip_start = .01; ob = bpy.data.objects.new(name, c); ob.location = loc
        q = (Vector(aim) - Vector(loc)).to_track_quat('-Z', 'Y'); ob.rotation_euler = q.to_euler(); ob.rotation_euler.rotate_axis('Z', roll)
        sc.collection.objects.link(ob); sc.camera = ob; sc.render.resolution_x, sc.render.resolution_y = rx, ry
        sc.render.filepath = str(SHOTS / f'{name}.png'); bpy.ops.render.render(write_still=True)
    shot('Newspaper3D_top', (0, -.0001, 2.0), (0, 0, 0), 102, 1296, 1728, math.radians(-1))
    shot('Newspaper3D_angle', (-.36, -.70, .56), (.01, -.035, 0), 42, 1600, 1100)
    shot('Newspaper3D_edge', (.36, -.46, .13), (.12, -.20, .006), 60, 1600, 900)
    bpy.data.objects['Plane'].location.z = -5; o.rotation_euler = (0, math.pi, 0)
    shot('Newspaper3D_back', (.25, -.62, 1.25), (0, 0, 0), 60, 1296, 1728)


for ob in list(bpy.data.objects): bpy.data.objects.remove(ob, do_unlink=True)
page_texture()
news = build()
news.select_set(True); bpy.context.view_layer.objects.active = news
bpy.ops.export_scene.gltf(filepath=str(HERE.parent / 'NewspaperStack.glb'), use_selection=True, export_image_format='NONE')
if 'render' in sys.argv: render(news)
print('NEWSPAPER 3D DONE')
