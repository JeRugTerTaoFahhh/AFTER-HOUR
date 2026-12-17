import bpy,bmesh
from mathutils import Vector
from pathlib import Path
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=str(Path.cwd()/"Assets/_Game/Art/Environment/Corridor/AH_Corridor.fbx"))
objects={o.name.removeprefix("SM_AH_"):o for o in bpy.context.scene.objects}
assert set(objects)==set("Catches Ceiling DoorLining Floor Glass Luminaire Sockets Pier RoomWall Sill Spandrel Tubes WallInfill WindowFrame Gaskets Mullions Reveal".split()), list(objects)
def bounds(o):
    v=[o.matrix_world@vert.co for vert in o.data.vertices]
    return tuple((min(p[i] for p in v),max(p[i] for p in v)) for i in range(3))
for name,o in objects.items():
    assert o.matrix_world.translation.length<.0001
    b=bmesh.new();b.from_mesh(o.data);assert all(e.is_manifold for e in b.edges)
    assert all(f.calc_area()>0 for f in b.faces)
    # Each closed primitive must have outward winding.
    unseen=set(b.faces)
    while unseen:
        stack=[unseen.pop()]; faces=[]
        while stack:
            f=stack.pop();faces.append(f)
            for e in f.edges:
                for n in e.link_faces:
                    if n in unseen:unseen.remove(n);stack.append(n)
        assert sum(f.calc_center_median().dot(f.normal)*f.calc_area() for f in faces)>0
    b.free()
floor=bounds(objects['Floor']); assert abs(floor[1][0])<1e-5 and abs(floor[1][1]-4)<1e-5 and abs(floor[2][1])<1e-5
# Check the installed floor across both joints. In this kit each top is a
# full-width rectangle, so sorted longitudinal intervals must tile exactly.
floor_object = objects['Floor']
top_intervals = []
for polygon in floor_object.data.polygons:
    points = [floor_object.matrix_world @ floor_object.data.vertices[i].co for i in polygon.vertices]
    if any(abs(p.z) > 1e-5 for p in points):
        continue
    corners = {(round(p.x, 5), round(p.y, 5)) for p in points}
    xs = sorted({x for x, y in corners})
    ys = sorted({y for x, y in corners})
    assert len(xs) == len(ys) == 2 and len(corners) == 4
    assert all(abs(x - edge) < 1e-5 for x, edge in zip(xs, floor[0]))
    for offset in (0, 4, 8):
        top_intervals.append((offset + ys[0], offset + ys[1]))
cursor = 0
for start, end in sorted(top_intervals):
    assert abs(start - cursor) < 1e-5 and end > start
    cursor = end
assert abs(cursor - 12) < 1e-5
for part in ('Pier','Luminaire','Tubes'):
    lo,hi=bounds(objects[part])[1];assert 0<=lo+1e-5<hi<=4 and hi-lo<4
assert abs(bounds(objects['Ceiling'])[2][0]-3.1)<1e-5
print("VERIFIED",list(objects),floor)
