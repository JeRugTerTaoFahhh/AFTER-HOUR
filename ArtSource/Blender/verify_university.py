"""Reopen the catalogue and compare all exported components in module-local metres."""
from pathlib import Path
import bpy,bmesh
root=Path.cwd()
path=root/'Assets/_Game/Art/Environment/UniversityKit'
files=sorted(path.glob('*/*.fbx'))
def sig(o,export=False):
    points=[(o.matrix_world@v.co if export else v.co) for v in o.data.vertices]
    bounds=tuple(round(n,4) for i in range(3) for n in (min(v[i] for v in points),max(v[i] for v in points)))
    return (bounds,tuple(sorted(s.material.name for s in o.material_slots)))
expected={f.stem:sorted(sig(o) for o in bpy.data.collections[f.stem].objects) for f in files}
total=0
for f in files:
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=str(f))
    objs=[o for o in bpy.context.scene.objects if o.type=='MESH']
    assert sorted(sig(o,True) for o in objs)==expected[f.stem],f
    for o in objs:
        assert o.matrix_world.translation.length<.0001
        bm=bmesh.new();bm.from_mesh(o.data)
        assert all(e.is_manifold and e.is_contiguous for e in bm.edges)
        rest=set(bm.faces)
        while rest:
            stack=[rest.pop()];volume=0
            while stack:
                face=stack.pop()
                volume+=face.calc_center_median().dot(face.normal)*face.calc_area()/3
                for edge in face.edges:
                    for other in edge.link_faces:
                        if other in rest:rest.remove(other);stack.append(other)
            assert volume>0,(f,o.name)
        bm.free()
    total+=len(objs)
print('PASS',len(files),'modules;',total,'mesh components; pivots, bounds, materials and outward winding')
