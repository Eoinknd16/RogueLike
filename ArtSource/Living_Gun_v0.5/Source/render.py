import os,bpy
from mathutils import Vector
from math import pi
P=os.path.abspath(os.path.join(os.path.dirname(__file__),'..'))
bpy.ops.wm.open_mainfile(filepath=P+'/Blender/Gun_Rigged.blend')
s=bpy.context.scene;c=s.camera
s.cycles.samples=int(os.getenv("SAMPLES",16))
rig=next(o for o in s.objects if o.type=='ARMATURE')
s.world.node_tree.nodes.get('Background').inputs['Strength'].default_value=1.25
s.view_settings.exposure=-.38
def shoot(name,pos,w,h,scale=6.25):
 rig.pose.bones['Tongue'].scale=(scale,)*3
 c.location=pos;c.rotation_euler=(-Vector(pos)).to_track_quat('-Z','Y').to_euler() if pos[2]!=7 else (0,0,-pi/2)
 c.data.ortho_scale=w/100
 k=int(os.getenv('SIZE',2))
 s.render.resolution_x=w*k;s.render.resolution_y=h*k
 s.render.filepath=P+'/Previews/'+name+'.png';bpy.ops.render.render(write_still=True)
shoot('Profile',(-7,0,0),460,320)
shoot('Front',(0,-7,0),300,320)
shoot('Top',(0,0,7),460,250)
shoot('Rest',(-6,-4,2),450,345,1)
shoot('Original_Gun',(-6,-4,1.9),470,340)
