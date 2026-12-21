import bpy, os
from mathutils import Vector
P=os.path.abspath(os.path.join(os.path.dirname(__file__),'..'))
bpy.ops.wm.open_mainfile(filepath=os.path.join(P,'Blender','Rigged_Asset_Library.blend'))
scene=bpy.context.scene
for c in scene.collection.children:
    if c.name!='Preview studio':c.hide_render=c.name!='Frog_Enemy'
c=bpy.data.collections['Frog_Enemy'];root=next(o for o in c.objects if o.type=='EMPTY' and o.parent is None);root.location=(0,0,0)
rig=next(o for o in c.objects if o.type=='ARMATURE')
for t in rig.animation_data.nla_tracks:t.mute=True
rig.animation_data.action=bpy.data.actions['Frog_Enemy_Attack']
cam=scene.camera;cam.location=(3.5,-6,3);cam.rotation_euler=(Vector((0,-.16,.83))-cam.location).to_track_quat('-Z','Y').to_euler();cam.data.ortho_scale=3.65
scene.render.resolution_x=850;scene.render.resolution_y=720;scene.cycles.samples=36
for frame,label in [(1,'Frog_Tongue_Retracted'),(11,'Frog_Tongue_Extended')]:
    scene.frame_set(frame)
    scene.render.filepath=os.path.join(P,'Previews',label+'.png');bpy.ops.render.render(write_still=True)
