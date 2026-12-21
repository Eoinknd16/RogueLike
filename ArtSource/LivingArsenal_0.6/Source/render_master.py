import bpy,os,json,math
from mathutils import Vector
P=os.path.abspath(os.path.join(os.path.dirname(__file__),'..'))
bpy.ops.wm.open_mainfile(filepath=os.path.join(P,'Blender','Master_Rigged_Assets.blend'))
manifest=json.load(open(os.path.join(P,'manifest.json')))
scene=bpy.context.scene
scene.view_settings.exposure=-.87;scene.cycles.use_denoising=False;scene.cycles.samples=int(os.getenv('SAMPLES',8))
cam=scene.camera
# neutral warm cream like the supplied orthographic sheets
floor=next(o for o in bpy.data.collections['Studio'].objects if o.type=='MESH');floor.hide_render=True
names=[a['name'] for a in manifest]
roots={n:bpy.data.objects[n+'_Root'] for n in names}
for n in names:
    root=roots[n];root.location=(0,0,0)
    rig=bpy.data.objects.get(n+'_Rig')
    if rig:
        rig.animation_data.action=None
        for t in rig.animation_data.nla_tracks:t.mute=True
        for b in rig.pose.bones:b.matrix_basis.identity()
# render gun tongues in extended pose for comparison to concept; rest in FBX stays tucked.
def pose_tongue(n,value):
    rig=bpy.data.objects.get(n+'_Rig')
    if rig and 'Tongue' in rig.pose.bones:rig.pose.bones['Tongue'].scale=(value,)*3
def set_visibility(selected):
    for n in names:bpy.data.collections[n].hide_render=n not in selected
def bounds(n,right,up):
    bpy.context.view_layer.update()
    objs=[o.evaluated_get(bpy.context.evaluated_depsgraph_get()) for o in bpy.data.collections[n].objects if o.type=='MESH']
    pts=[o.matrix_world@v.co for o in objs for v in o.data.vertices]
    xs=[p.dot(right) for p in pts];zs=[p.dot(up) for p in pts]
    return (min(xs),max(xs),min(zs),max(zs))
def sheet(name,selected,cols,view=(0,-1,.16),cellw=3.0,cellh=2.6,equal=False):
    set_visibility(selected)
    v=Vector(view).normalized();right=(-v).cross(Vector((0,0,1))).normalized();up=right.cross(-v).normalized()
    rows=math.ceil(len(selected)/cols)
    for i,n in enumerate(selected):
        root=roots[n];root.location=(0,0,0);root.scale=(1,1,1)
        root.rotation_euler.z={'Sandworm':-.55,'Armoured_Snail':-.63,'Razorbird':-.49,'Armoured_Crab':.36,'Acid_Beetle':-.4}.get(n,0)
        pose_tongue(n,6.25)
        b=bounds(n,right,up)
        if not equal:
            factor=min((cellw*.86)/max(.01,b[1]-b[0]),(cellh*.84)/max(.01,b[3]-b[2]),2.1)
            root.scale=(factor,)*3;b=bounds(n,right,up)
        center_x=(i%cols-(cols-1)/2)*cellw;center_z=((rows-1)/2-i//cols)*cellh
        root.location=right*(center_x-(b[0]+b[1])*.5)+up*(center_z-(b[2]+b[3])*.5)
    cam.location=v*30;cam.rotation_euler=(-cam.location).to_track_quat('-Z','Y').to_euler()
    ratio=cols*cellw/(rows*cellh)
    scene.render.resolution_x=int(os.getenv('WIDTH',1600));scene.render.resolution_y=int(int(os.getenv('WIDTH',1600))/ratio)
    cam.data.ortho_scale=cols*cellw
    # lights stay near camera, enlarge size and reposition using camera basis for even contact-sheet illumination
    for o in bpy.data.collections['Studio'].objects:
        if o.type=='LIGHT':
            if 'Key' in o.name:o.location=v*10+up*7-right*6;o.data.energy=2600*max(1,cols/3);o.data.size=9
            elif 'Fill' in o.name:o.location=v*10+right*8;o.data.energy=1900*max(1,cols/3);o.data.size=8
            else:o.location=-v*6+up*8;o.data.energy=2200;o.data.size=8
            o.rotation_euler=(-o.location).to_track_quat('-Z','Y').to_euler()
    scene.render.filepath=os.path.join(P,'Previews',name+'.png');bpy.ops.render.render(write_still=True)
    print('RENDERED',name,flush=True)
    for n in selected:roots[n].location=(0,0,0);roots[n].scale=(1,1,1);pose_tongue(n,1)
stage=['Starter_Gun','Frog_Blaster','Living_Gun_Stage3','Living_Gun_Stage4','Living_Gun_Stage5']
sheets=[
('Living_Gun_Evolution',stage,5,(-1,0,.03),4.55,3.25,True),
('Living_Gun_Stage5',['Living_Gun_Stage5'],1,(-1,-.38,.22),5.5,4.0,True),
('Characters',[a['name'] for a in manifest if a['category']=='Character'],3,(.12,-1,.08),2.3,2.50,False),
('Weapons',[a['name'] for a in manifest if a['category']=='Weapon' and a['name'] not in stage],4,(-1,-.42,.19),3.6,2.2,False),
('Enemies',[a['name'] for a in manifest if a['category']=='Enemy'],4,(.43,-1,.14),2.8,2.5,False),
('Mutations',[a['name'] for a in manifest if a['category']=='Mutation'],4,(-1,-.22,.16),2.8,2.1,False),
('Boss',['Dead_Gun_Boss'],1,(-1,-.25,.12),6.7,5.3,False),
('Environment',[a['name'] for a in manifest if a['category']=='Environment'],4,(.3,-1,.38),3,2.6,False)]
only=os.environ.get('SHEETS')
for spec in sheets:
    if only and spec[0] not in only.split(','):continue
    sheet(*spec)
print('COMPLETE',flush=True)
