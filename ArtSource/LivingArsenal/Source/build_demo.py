import bpy, math, os, random, json
from mathutils import Vector
P=os.path.abspath(os.path.join(os.path.dirname(__file__),'..'))
random.seed(77)
bpy.ops.wm.open_mainfile(filepath=os.path.join(P,'Blender','Rigged_Asset_Library.blend'))
scene=bpy.context.scene
manifest=json.load(open(os.path.join(P,'asset_manifest.json')))
library={i['name']:bpy.data.collections[i['name']] for i in manifest}
# Unlink the asset collections from the scene while retaining them as instance sources.
for name,c in library.items():
    root=next(o for o in c.objects if o.type=='EMPTY' and o.parent is None)
    root.location=(0,0,0);root.rotation_euler=(0,0,0);c.hide_render=False;c.use_fake_user=True
    scene.collection.children.unlink(c)
studio=bpy.data.collections.get('Preview studio')
if studio:
    for o in list(studio.objects):bpy.data.objects.remove(o,do_unlink=True)
    bpy.data.collections.remove(studio)
arena=bpy.data.collections.new('Demo arena - collection instances');scene.collection.children.link(arena)
def inst(name,p,scale=1,angle=0,label=None):
    o=bpy.data.objects.new(label or name,None);arena.objects.link(o);o.instance_type='COLLECTION';o.instance_collection=library[name];o.location=p;o.scale=(scale,)*3;o.rotation_euler.z=angle;return o
def mat(n,c):
    m=bpy.data.materials.new(n);m.diffuse_color=(*c,1);m.use_nodes=True;m.node_tree.nodes['Principled BSDF'].inputs['Base Color'].default_value=(*c,1);return m
bpy.ops.mesh.primitive_plane_add(size=200,location=(0,0,-.04));plane=bpy.context.object;plane.name='Desert floor';plane.data.materials.append(mat('Arena sand',(.62,.31,.12)))
inst('Scavenger',(0,3.8,0),1.25,0,'Player');inst('Frog_Blaster',(.83,3.53,1.08),1.15,0,'Living weapon')
enemy=['Frog_Enemy','Walking_Bomb','Armoured_Crab','Mushroom_Crawler','Cactus_Hopper','Acid_Beetle','Pufferbeast']
for j in range(7):
    for k in range(9):
        x=(k-4)*1.8+random.uniform(-.42,.42);y=-.3-j*2.15+random.uniform(-.38,.38)
        n=random.choice(enemy);scale=.62 if n=='Frog_Enemy' else random.uniform(.82,1.12)
        inst(n,(x,y,0),scale,math.atan2(-x,-(3.8-y))+random.uniform(-.35,.35))
for s in [-1,1]:
    for j in range(6):
        x=s*(10.2+random.uniform(-.8,1.2));y=3-j*3.1
        inst(random.choice(['Broken_Wall','Stone_Pillar','Wall_2m','Boulder']),(x,y,0),random.uniform(1,1.65),random.uniform(-.2,.2))
        inst('Desert_Succulent',(x-s*1.6,y-.9,0),random.uniform(.9,1.6),random.random()*6)
    for j in range(5):inst('Rock_Cluster',(s*random.uniform(5.5,8.5),random.uniform(-13,4),0),random.uniform(.5,1.2),random.random()*6)
for x in [-7,0,7]:inst('Stone_Arch',(x,-18,0),2.1,0)
for x in [-4,4]:inst('Stone_Pillar',(x,-15.5,0),1.7)
# sun and ambient illumination
scene.world.color=(.32,.32,.32)
bpy.ops.object.light_add(type='SUN',location=(0,0,10));sun=bpy.context.object;sun.rotation_euler=(math.radians(33),math.radians(-38),math.radians(-25));sun.data.energy=3.0;sun.data.color=(1,.76,.49);sun.data.angle=math.radians(8)
bpy.ops.object.light_add(type='AREA',location=(1,3,8));fill=bpy.context.object;fill.data.energy=700;fill.data.size=8;fill.data.color=(.67,.82,1);fill.rotation_euler=(Vector((0,-4,0))-fill.location).to_track_quat('-Z','Y').to_euler()
bpy.ops.object.camera_add(location=(0,10.5,5.75));cam=bpy.context.object;cam.rotation_euler=(Vector((0,-2.5,.9))-cam.location).to_track_quat('-Z','Y').to_euler();cam.data.lens=28;scene.camera=cam
scene.render.resolution_x=1440;scene.render.resolution_y=810;scene.cycles.samples=36;scene.cycles.use_denoising=False;scene.view_settings.view_transform='AgX';scene.view_settings.exposure=.55
scene.render.filepath=os.path.join(P,'Previews','Demo_Arena.png')
for scr in bpy.data.screens:
    for ar in scr.areas:
        if ar.type=='VIEW_3D':ar.spaces.active.region_3d.view_perspective='CAMERA';ar.spaces.active.shading.type='MATERIAL'
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(P,'Blender','Demo_Arena.blend'))
bpy.ops.render.render(write_still=True)
