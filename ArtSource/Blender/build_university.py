"""Run with the approved corridor blend open. Metres; +Y is the longitudinal axis."""
import bpy, math
from pathlib import Path
from mathutils import Matrix, Vector
root=Path.cwd()
source=root/'ArtSource/Blender'
out=root/'Assets/_Game/Art/Environment/UniversityKit'
master={o.name[6:]:o.data.copy() for o in bpy.data.collections["01 | Bay A - doorway"].objects}
for o in list(bpy.data.objects): bpy.data.objects.remove(o,do_unlink=True)
for c in list(bpy.data.collections): bpy.data.collections.remove(c)
scene=bpy.context.scene
groups={}
for g in ['CORRIDOR','ROOM','LOBBY','STAIR','ARCHITECTURAL_DETAILS']:
    c=bpy.data.collections.new(g);scene.collection.children.link(c);groups[g]=c

def begin(g,name):
    global collection,parts
    collection=bpy.data.collections.new(name);groups[g].children.link(collection);parts=[]
def use(key,offset=(0,0,0),scale=(1,1,1),angle=0):
    mesh=master[key].copy()
    mesh.transform(Matrix.Translation(offset) @ Matrix.Rotation(angle,4,'Z') @ Matrix.Diagonal(Vector((*scale,1))))
    o=bpy.data.objects.new(key,mesh);collection.objects.link(o);parts.append(o)
def box(label,x,y,z,w,d,h,mat):
    bpy.ops.mesh.primitive_cube_add(size=1)
    o=bpy.context.object;o.name=label
    o.data.transform(Matrix.Translation((x+w/2,y+d/2,z+h/2)) @ Matrix.Diagonal(Vector((w,d,h,1))))
    for c in list(o.users_collection):c.objects.unlink(o)
    collection.objects.link(o);parts.append(o);o.data.materials.append(bpy.data.materials[mat])
def slab(w,d,z=0,ceiling=False):
    box('Ceiling' if ceiling else 'Floor',0,0,z-(0 if ceiling else .15),w,d,.14 if ceiling else .15,'AH_Soffit' if ceiling else 'AH_Terrazzo')
    o=parts[-1];uv=o.data.uv_layers.active
    for loop in o.data.loops:
        p=o.data.vertices[loop.vertex_index].co;uv.data[loop.index].uv=(p.x/2,p.y/2)
def wall(d=4,x=0,y=0,turn=False):
    w,l=(d,.16) if turn else (.16,d)
    box('Plaster',x,y,0,w,l,3.10,'AH_Chalk')
    box('Skirting',x if turn else x+w,y+l if turn else y,0,w if turn else .012,.012 if turn else l,.128,'AH_Umber')
def glazing():
    for k in ['Pier','Spandrel','Sill','Reveal','WindowFrame','Mullions','Gaskets','Glass','Catches']:
        use(k,(-2.4325,0,0))
def door(right=False):
    for k in ['RoomWall','DoorLining']:
        use(k,(-2.4325 if right else 2.4325,4 if right else 0,0),angle=math.pi if right else 0)
def save(g,name):
    bpy.ops.object.select_all(action='DESELECT')
    for o in parts:o.select_set(True)
    folder=out/g;folder.mkdir(parents=True,exist_ok=True)
    path=folder/(name+'.fbx')
    bpy.ops.export_scene.fbx(filepath=str(path),use_selection=True,axis_forward='-Z',axis_up='Y',apply_scale_options='FBX_SCALE_ALL',bake_space_transform=True,bake_anim=False,path_mode='STRIP')
    # Arrange the source catalogue on a half-metre grid after exporting at origin.
    idx=len(groups[g].children)-1
    origin=(list(groups).index(g)*18,(idx//2)*12+(idx%2)*6,0)
    for o in parts:o.location=origin
catalogue={
'CORRIDOR':'Corridor_Straight_4m Corridor_Straight_2m Corridor_Window_4m Corridor_Wall_4m Corridor_Door_Left Corridor_Door_Right Corridor_Corner_90 Corridor_T_Junction Corridor_End Corridor_Wide_Transition',
'ROOM':'Room_Wall_4m Room_Wall_2m Room_Door Room_Window Room_Corner Room_Ceiling Room_Floor Room_EndWall',
'LOBBY':'Lobby_Floor Lobby_Ceiling Lobby_Wall Lobby_Window Lobby_Door Lobby_Column Lobby_To_Corridor_Transition',
'STAIR':'Stair_Flight Stair_Landing Stair_Railing Stair_Wall Stair_Window Stair_Door_Frame Stair_Floor_Transition',
'ARCHITECTURAL_DETAILS':'Baseboard_Straight Baseboard_InsideCorner Baseboard_OutsideCorner Window_Frame Window_Glass Door_Frame Fluorescent_Housing Fluorescent_Tube Ceiling_Trim Structural_Column'}
for g,names in catalogue.items():
    for name in names.split():
        begin(g,name)
        if name.endswith(('Window','Window_4m')):glazing()
        elif name in ('Stair_Door_Frame','Door_Frame'):use('DoorLining',(2.4325,-1.4,0))
        elif 'Door' in name:door(name.endswith('Right'))
        elif 'Straight_' in name and name.startswith('Corridor'):
            length=2 if '2m' in name else 4
            for k in ['Floor','Ceiling']:use(k,(2.7725,0,0),(1,length/4,1))
            wall(length)
        elif 'Baseboard' in name:
            box('Skirting',0,0,0,.012,4 if name.endswith('Straight') else .5,.128,'AH_Umber')
            if 'Corner' in name:box('Return',.012 if 'Inside' in name else -.5,0,0,.5,.012,.128,'AH_Umber')
        elif name in ('Corridor_Corner_90','Room_Corner'):
            if name.startswith('Corridor'):slab(5,5);slab(5,5,3.10,True)
            wall(4.84);wall(5,0,4.84,True)
        elif 'Transition' in name or 'Junction' in name:
            width=5 if 'Stair' in name else 8
            slab(width,4)
            if 'Stair' not in name:
                slab(width,4,3.10,True)
                wall(1.5,0,0,True);wall(1.5,width-1.5,0,True)
                if 'Junction' in name:wall(width,0,3.84,True)
        elif name=='Stair_Flight':
            for i in range(10):box('Tread',0,i*.30,0,2.5,.30,(i+1)*.18,'AH_Terrazzo')
        elif name=='Stair_Railing':
            for y in [.025,1,2.975]:box('Baluster',0,y-.025,0,.045,.05,1,'AH_Bronze')
            box('Handrail',-.008,0,1,.061,3,.055,'AH_Bronze')
        elif name=='Window_Frame':
            for k in ['WindowFrame','Mullions','Gaskets','Catches']:use(k,(-2.4325,0,0))
        elif name=='Window_Glass':use('Glass',(-2.4325,0,0))
        elif name=='Fluorescent_Housing':
            for k in ['Luminaire','Sockets']:use(k,(0,-2,-2.96))
        elif name=='Fluorescent_Tube':use('Tubes',(0,-2,-2.96))
        elif name=='Ceiling_Trim':box('Trim',0,0,0,.045,4,.04,'AH_Soffit')
        elif name.endswith('Column'):box('Column',0,0,0,.5,.5,3.10,'AH_Chalk');box('Plinth',-.01,-.01,0,.52,.52,.128,'AH_Umber')
        elif name.endswith('Ceiling'):slab(4,4,0,True)
        elif name.endswith(('Floor','Landing')):slab(4,4)
        else:wall(2 if name.endswith('2m') else 4)
        save(g,name)
bpy.context.preferences.filepaths.save_version=0
bpy.ops.wm.save_as_mainfile(filepath=str(source/'AH_University_ModularKit.blend'))
import bmesh
for file in sorted(out.glob('*/*.fbx')):
    bpy.ops.wm.read_factory_settings(use_empty=True);bpy.ops.import_scene.fbx(filepath=str(file))
    for o in bpy.context.scene.objects:
        assert len(o.data.vertices) and o.data.materials and o.matrix_world.translation.length<.0001,(file,o.name)
        bm=bmesh.new();bm.from_mesh(o.data)
        assert bm.calc_volume(signed=True)>0 and all(e.is_manifold for e in bm.edges),(file,o.name)
        bm.free()
print('UNIVERSITY VERIFIED',len(list(out.glob('*/*.fbx'))))
