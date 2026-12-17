"""Build the AFTER HOURS gallery module in a separate Blender background process."""
import bpy, math, os
from mathutils import Vector
from pathlib import Path

root=Path.cwd()
art=root/"Assets/_Game/Art/Environment/Corridor"
source=root/"ArtSource/Blender"
bpy.ops.wm.read_factory_settings(use_empty=True)
scene=bpy.context.scene
scene.unit_settings.system='METRIC'
scene.unit_settings.scale_length=1
def collection(name):
    c=bpy.data.collections.new(name); scene.collection.children.link(c); return c
kit=collection("01 | Bay A - doorway")
preview=collection("02 | Linked gallery bays")
stage=collection("03 | Preview lighting and backdrop")
def move(o,c):
    for old in list(o.users_collection): old.objects.unlink(o)
    c.objects.link(o)
def mat(name,rgb,rough,metal=0,glow=0,alpha=1):
    m=bpy.data.materials.new(name); m.use_nodes=True
    p=m.node_tree.nodes.get("Principled BSDF")
    m.diffuse_color=(*rgb,alpha)
    for k,v in {"Base Color":(*rgb,1),"Roughness":rough,"Metallic":metal,"Alpha":alpha,"Emission Color":(*rgb,1),"Emission Strength":glow}.items(): p.inputs[k].default_value=v
    return m
plaster=mat("AH_Chalk",(.72,.716,.67),.84)
ceiling=mat("AH_Soffit",(.79,.78,.735),.89)
skirt=mat("AH_Umber",(.066,.040,.028),.35)
metal=mat("AH_Bronze",(.033,.038,.037),.33,.67)
glass=mat("AH_Glazing",(.66,.79,.78),.12,0,0,.18)
shell=mat("AH_Enamel",(.73,.70,.58),.42,.18)
bulb=mat("AH_Phosphor",(1,.91,.72),.23,0,3)
def image_node(material, filename, data=False):
    image = bpy.data.images.load(str(art / filename), check_existing=True)
    if data:
        image.colorspace_settings.name = 'Non-Color'
    image.pack()
    node = material.node_tree.nodes.new("ShaderNodeTexImage")
    node.image = image
    return node

def normal_map(material, filename, strength):
    nodes = material.node_tree.nodes
    links = material.node_tree.links
    normal = nodes.new("ShaderNodeNormalMap")
    normal.inputs["Strength"].default_value = strength
    links.new(image_node(material, filename, True).outputs["Color"], normal.inputs["Color"])
    links.new(normal.outputs["Normal"], nodes.get("Principled BSDF").inputs["Normal"])

def terrazzo(name):
    material = mat(name, (.55,.54,.51), .30)
    links = material.node_tree.links
    shader = material.node_tree.nodes.get("Principled BSDF")
    links.new(image_node(material, name+"_Chips.png").outputs["Color"], shader.inputs["Base Color"])
    links.new(image_node(material, "AH_Terrazzo_Roughness.png", True).outputs["Color"], shader.inputs["Roughness"])
    normal_map(material, "AH_Terrazzo_NormalGL.png", .15)
    return material

stone = terrazzo("AH_Terrazzo")
strip = terrazzo("AH_Basalt")
normal_map(plaster,"AH_Paint_NormalGL.png",.48)
paint = image_node(plaster,"AH_Chalk_Paint.png")
mapping = plaster.node_tree.nodes.new("ShaderNodeMapping")
mapping.inputs["Scale"].default_value = (.25,1/3.12,1)
coords = plaster.node_tree.nodes.new("ShaderNodeTexCoord")
links = plaster.node_tree.links
links.new(coords.outputs["UV"],mapping.inputs["Vector"])
links.new(mapping.outputs["Vector"],paint.inputs["Vector"])
mix = plaster.node_tree.nodes.new("ShaderNodeMixRGB")
mix.blend_type = 'MULTIPLY'
mix.inputs[0].default_value = 1
mix.inputs[1].default_value = (.72,.716,.67,1)
links.new(paint.outputs["Color"],mix.inputs[2])
links.new(mix.outputs[0],plaster.node_tree.nodes.get("Principled BSDF").inputs["Base Color"])
porcelain = mat("AH_Socket",(.31,.27,.22),.46)
door_metal = mat("AH_DoorLining",(.26,.245,.216),.42,.22)
# Geometry is grouped by replaceable component. Every mesh shares the bay origin.
buckets={}
def box(group,x,y,z,w,d,h,m):
    bpy.ops.mesh.primitive_cube_add(size=1,location=(x,y,z));o=bpy.context.object
    o.dimensions=(w,d,h);bpy.ops.object.transform_apply(location=False,rotation=False,scale=True)
    o.data.materials.append(m);buckets.setdefault(group,[]).append(o)
    if group in {"Floor","Pier","Spandrel","RoomWall","WallInfill"}:
        uv=o.data.uv_layers.active
        for poly in o.data.polygons:
            for li in poly.loop_indices:
                v=o.data.vertices[o.data.loops[li].vertex_index].co+o.location
                if group == "Floor":
                    uv.data[li].uv=(v.x/2,v.y/2)
                elif abs(poly.normal.x) > .5:
                    uv.data[li].uv=(v.y,v.z)
                else:
                    uv.data[li].uv=(v.x, v.z if abs(poly.normal.y) > .5 else v.y)
    radius = {"Pier":.005,"Sill":.004,"Luminaire":.004,"Sockets":.003,"DoorLining":.003,"WindowFrame":.0025,"Mullions":.0018}.get(group)
    if radius:
        mod=o.modifiers.new("Highlight radius","BEVEL")
        mod.width=radius; mod.segments=3
        bpy.ops.object.modifier_apply(modifier=mod.name)
    return o
def tube(group,x,y,z,length,r,m):
    bpy.ops.mesh.primitive_cylinder_add(vertices=16,radius=r,depth=length,location=(x,y,z),rotation=(math.pi/2,0,0))
    o=bpy.context.object;o.data.materials.append(m);buckets.setdefault(group,[]).append(o)
    for face in o.data.polygons: face.use_smooth=len(face.vertices)==4
half=4.865/2
for lo,hi,m in [(0,.16,strip),(.16,4,stone)]:
    box("Floor",0,(lo+hi)/2,-.075,2*half+.68,hi-lo,.15,m)
box("Ceiling",0,2,3.17,2*half+.68,4,.14,ceiling)
# Doorway is 1.20 x 2.20, aligned to the level's existing opening.
for a,b in [(0,1.375),(2.625,4)]:
    box("RoomWall",-half-.08,(a+b)/2,1.55,.16,b-a,3.10,plaster)
    start,end=(0,1.348) if a==0 else (2.652,4)
    box("RoomWall",-half-.003,(start+end)/2,.064,.012,end-start,.128,skirt)
box("RoomWall",-half-.08,2,2.6625,.16,1.25,.875,plaster)
box("WallInfill",-half-.08,2,1.1125,.16,1.25,2.225,plaster)
box("WallInfill",-half-.003,2,.064,.012,1.304,.128,skirt)
box("Pier",half+.16,.20,1.55,.32,.40,3.10,plaster)
box("Pier",half-.003,.20,.064,.012,.40,.128,skirt)
back=half+.25
box("Spandrel",back,2.20,.46,.16,3.60,.92,plaster)
box("Spandrel",back-.081,2.2,.064,.014,3.60,.128,skirt)
for y in [.406,3.994]: box("Spandrel",half+.083,y,.064,.17,.012,.128,skirt)
box("Sill",back,2.20,.935,.20,3.6,.03,shell)
# Plaster returns around a recessed aluminium assembly.
rubber=mat("AH_Gasket",(.015,.018,.017),.87)
for y in [.427,3.973]:
    box("Reveal",back,y,2.015,.23,.054,2.13,plaster)
box("Reveal",back,2.2,3.09,.23,3.6,.02,plaster)
left,right=.454,3.946
face=back+.036
for y in [left+.029,right-.029]:
    box("WindowFrame",face,y,2.015,.094,.058,2.13,metal)
for z in [.979,3.051]:
    box("WindowFrame",face,2.2,z,.094,right-left-.116,.058,metal)
start,stop=left+.058,right-.058
pitch=(stop-start+.034)/5
box("Mullions",face,2.2,2.35,.077,stop-start,.046,metal)
for i in range(5):
    a=start+i*pitch
    b=a+pitch-.034
    if i<4:
        for lo,hi in [(1.008,2.327),(2.373,3.022)]:
            box("Mullions",face,b+.017,(lo+hi)/2,.065,.034,hi-lo,metal)
    for lo,hi in [(1.008,2.327),(2.373,3.022)]:
        for y in [a+.005,b-.005]:
            box("Gaskets",face+.009,y,(lo+hi)/2,.014,.010,hi-lo,rubber)
        for z in [lo+.005,hi-.005]:
            box("Gaskets",face+.009,(a+b)/2,z,.014,b-a-.020,.010,rubber)
        box("Glass",face+.012,(a+b)/2,(lo+hi)/2,.006,b-a-.020,hi-lo-.020,glass)
    anchor=b+.017 if i<4 else right-.029
    depth=.0325 if i<4 else .047
    box("Catches",face-depth-.012,anchor,1.45,.024,.030,.061,metal)
    box("Catches",face-depth-.031,anchor-.036,1.433,.014,.100,.017,metal)
# Recessed steel tray, rolled edges, ceramic end sockets, and two separate tubes.
box("Luminaire",0,2,3.064,.236,1.30,.072,shell)
for x in [-.111,.111]:
    box("Luminaire",x,2,3.018,.014,1.28,.028,shell)
# Rebate on the room side of the wall preserves the 1.20 x 2.20 clear opening.
# Sweep a single metal profile around both jambs and the lintel.
# The facing folds back over each edge of the plaster opening.
import bmesh
profile=[(-.176,0),(.016,0),(.016,.052),(.0005,.052),(.0005,.024),
         (-.1605,.024),(-.1605,.052),(-.176,.052)]
vertices=[]
for corner in range(4):
    for x,r in profile:
        y=1.4-r if corner<2 else 2.6+r
        z=2.2+r if corner in (1,2) else 0
        vertices.append((-half+x,y,z))
n=len(profile)
faces=[tuple(reversed(range(n))),tuple(range(3*n,4*n))]
for corner in range(3):
    for i in range(n):
        j=(i+1)%n
        faces.append((corner*n+i,corner*n+j,(corner+1)*n+j,(corner+1)*n+i))
mesh=bpy.data.meshes.new("Continuous folded lining")
mesh.from_pydata(vertices,[],faces)
bm=bmesh.new();bm.from_mesh(mesh);bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces));bm.to_mesh(mesh);bm.free()
lining=bpy.data.objects.new("Continuous folded lining",mesh)
scene.collection.objects.link(lining);lining.data.materials.append(door_metal)
bpy.context.view_layer.objects.active=lining
mod=lining.modifiers.new("Radiused folded edge","BEVEL");mod.width=.003;mod.segments=3
bpy.ops.object.modifier_apply(modifier=mod.name)
buckets["DoorLining"]=[lining]
for x in [-.074,.074]:
    tube("Tubes",x,2,2.986,1.205,.019,bulb)
    for y in [1.39,2.61]: box("Sockets",x,y,3.004,.053,.047,.083,porcelain)
parts={}
for name,objects in buckets.items():
    bpy.ops.object.select_all(action='DESELECT')
    for o in objects:o.select_set(True)
    bpy.context.view_layer.objects.active=objects[0];bpy.ops.object.join()
    o=bpy.context.object;o.name="SM_AH_"+name
    bpy.ops.object.transform_apply(location=True,rotation=True,scale=True);move(o,kit);parts[name]=o
bpy.ops.object.select_all(action='DESELECT')
for o in parts.values():o.select_set(True)
fbx=art/"AH_Corridor.fbx"
bpy.ops.export_scene.fbx(filepath=str(fbx),use_selection=True,axis_forward='-Z',axis_up='Y',apply_scale_options='FBX_SCALE_ALL',bake_space_transform=True,bake_anim=False,path_mode='RELATIVE')
for i in (1,2,3):
    for name,o in parts.items():
        if name=="DoorLining": continue
        dup=o.copy();dup.location.y=4*i;preview.objects.link(dup)
# Keep the infill on disk, but leave the first opening clear.
parts["WallInfill"].hide_render=True;parts["WallInfill"].hide_set(True)
def background_box(name,x,y,z,w,d,h,m):
    o=box(name,x,y,z,w,d,h,m);move(o,stage);o.name=name;return o
# Plain exterior architecture seen through the glass; preview collection only.
tile=mat("Courtyard limestone",(.44,.45,.41),.75)
beam=mat("Courtyard soffit",(.29,.31,.28),.83)
background_box("Court paving",7.4,10,-3.82,10,42,.25,beam)
background_box("Opposite facade",12,9,2,.30,35,11,tile)
for end in [-10,31]:
    background_box("Court return",8.5,end,3,10,.28,14,tile)
background_box("Stair tower",9.95,13.2,2,2.2,3.15,10,tile)
for level in [-1,0,1,2]:
    h=3.6*level
    background_box("Walkway deck",10.35,9,h-.14,3.4,34,.28,ceiling)
    background_box("Edge beam",8.9,9,h-.40,.40,34,.23,beam)
    background_box("Low parapet",8.9,9,h+.42,.16,34,.84,tile)
    for y in range(-8,25,4):
        background_box("Tiled pier",8.9,y,h+1.8,.38,.38,3.6,tile)
        background_box("Recessed pane",11.8,y-2,h+1.75,.08,2.48,1.4,metal)
        if y in (-4,8):
            background_box("Screen return",9.6,y,h+1.78,1.05,.17,3.56,tile)
background_box("Far return",0,16.1,1.55,5.4,.16,3.10,plaster)
background_box("Far skirting",0,16.01,.064,5.4,.015,.128,skirt)
def area(name,pos,target,power,size,color):
    data=bpy.data.lights.new(name,'AREA');data.energy=power;data.shape='RECTANGLE';data.size=size;data.size_y=size*.55;data.color=color
    o=bpy.data.objects.new(name,data);stage.objects.link(o);o.location=pos;o.rotation_euler=(Vector(target)-o.location).to_track_quat('-Z','Y').to_euler();return data
windows=[];lamps=[]
for y in (2,6,10,14):
    windows.append(area("Courtyard daylight",(4.1,y,2.6),(0,y,.6),450,3.70,(.90,.95,1)))
    lamps.append(area("Tube spill",(0,y,2.985),(0,y,0),48,1.15,(1,.91,.77)))
background_box("Room threshold and landing",-half-1.07,2,-.075,1.46,2,.15,stone)
background_box("Room inner return",-half-1.88,2,1.55,.16,3.60,3.10,plaster)
world=bpy.data.worlds.new("Courtyard sky");scene.world=world;world.use_nodes=True
bg=world.node_tree.nodes.get("Background");bg.inputs[0].default_value=(.77,.84,1,1);bg.inputs[1].default_value=.8
cam=bpy.data.cameras.new("Player 75 vertical");o=bpy.data.objects.new("Player view",cam);stage.objects.link(o);o.location=(-.72,.24,1.65);o.rotation_euler=(Vector((.05,11.7,1.50))-o.location).to_track_quat('-Z','Y').to_euler()
cam.sensor_fit='VERTICAL';cam.angle=math.radians(75);cam.clip_start=.04;scene.camera=o
scene.render.engine='CYCLES';scene.cycles.samples=12;scene.cycles.use_denoising=True;scene.render.resolution_x=960;scene.render.resolution_y=540;scene.render.resolution_percentage=100
for a in bpy.context.screen.areas:
    if a.type=='VIEW_3D':a.spaces.active.region_3d.view_perspective='CAMERA'
bpy.ops.object.select_all(action='DESELECT')
bpy.context.preferences.filepaths.save_version=0
bpy.ops.wm.save_as_mainfile(filepath=str(source/"AH_Corridor.blend"))
def render(name):
    scene.render.filepath=str(source/(name+".png"));bpy.ops.render.render(write_still=True)
render("Gallery_Day")
bg.inputs[1].default_value=.035
for w in windows:w.energy=8;w.color=(.31,.48,.82)
for i,l in enumerate(lamps):l.energy=[36,0,42,36][i]
dark=bulb.copy();dark.node_tree.nodes.get("Principled BSDF").inputs["Emission Strength"].default_value=0
for obj in preview.objects:
    if obj.name.startswith("SM_AH_Tubes") and abs(obj.location.y-4)<.01:
        obj.material_slots[0].link='OBJECT';obj.material_slots[0].material=dark
render("Gallery_Night")
