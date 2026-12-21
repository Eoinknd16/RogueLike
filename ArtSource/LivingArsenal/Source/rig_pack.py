import bpy, math, os, json
from mathutils import Vector
from math import sin,pi
P=os.path.abspath(os.path.join(os.path.dirname(__file__),'..'))
bpy.ops.wm.open_mainfile(filepath=os.path.join(P,'Blender','Living_Arsenal_Asset_Library.blend'))
scene=bpy.context.scene
scene.render.fps=30
manifest=json.load(open(os.path.join(P,'asset_manifest.json')))
def base(n):return n.split('.')[0]
def side(x):return 'L' if x<0 else 'R'
def inv_side(n,x):
    return 'L' if '_L' in n else 'R' if '_R' in n else side(x)
def bone_spec(item,ob,center):
    n=base(ob.name); low=n.lower(); x,y,z=center; s=inv_side(n,x)
    cat=item['category']
    if 'tongue' in low:return ('Tongue','Body',None)
    if cat=='Characters':
        h=.92 if item['name'] in ['Scrapper','Demolitionist'] else 1.0;w=1.19 if item['name'] in ['Scrapper','Demolitionist'] else .86 if item['name']=='Stalker' else 1.0
        k=-1 if s=='L' else 1
        if low.startswith(('upper_arm',)):return ('UpperArm_'+s,'Body',(k*.30*w,0,1.08*h))
        if low.startswith(('forearm','cuff')):return ('Forearm_'+s,'UpperArm_'+s,(k*.49*w,-.015,.87*h))
        if low.startswith(('glove',)):return ('Hand_'+s,'Forearm_'+s,(k*.64*w,-.07,.69*h))
        if low.startswith(('trouser',)):return ('Thigh_'+s,'Root',(k*.20*w,0,.68*h))
        if low.startswith(('shin',)):return ('Shin_'+s,'Thigh_'+s,(k*.20*w,.015,.52*h))
        if low.startswith(('boot',)):return ('Foot_'+s,'Shin_'+s,(k*.20*w,0,.24))
        if any(k in low for k in ['hood','face_void','eye','goggle','helmet','hair','temple','forehead','antenna','pot_handle','patch']):return ('Head','Body',(0,0,1.18*h))
        if low=='scarf_tail':return ('Scarf','Body',(0,0,1.16*h))
        if 'wing' in low:return ('Wing_'+s,'Body',(x*.5,.15,1.03*h))
        return ('Body','Root',(0,0,.75*h))
    if cat in ['Weapons','Mutations']:
        if any(k in low for k in ['eye','pupil','glint','lens','lid']):return ('Eye','Body',(x,y,z))
        if 'tentacle' in low:return ('Tentacle_'+str(abs(round(x*20)))+'_'+str(round(z*20))+'_'+side(x),'Body',(x,y+.12,z))
        if 'claw' in low:return ('Claw_'+s,'Body',(x*.4,y,z+.10))
        if 'sac' in low or 'bladder' in low:return ('Sacs_'+s,'Body',(x*.70,y,z))
        if 'carapace' in low or 'shell' in low:return ('Shell','Body',(x,y,z))
        if any(k in low for k in ['muzzle','mouth','tooth','jaw']):return ('Muzzle','Body',(0,y,z))
        if 'rotor' in low:return ('Rotor','Body',(0,y,z))
        return ('Body','Root',(0,0,.25))
    # enemies / boss
    if item['name']=='Frog_Enemy':
        if low.startswith(('haunch','thigh','hind_foot','hind_toe')):return ('HindLeg_'+s,'Body',((-1 if s=='L' else 1)*.86,.24,.55))
        if low.startswith(('forearm','forefoot','fore_toe')):return ('ForeLeg_'+s,'Body',((-1 if s=='L' else 1)*.63,-.50,.50))
        if 'eye' in low:return ('Eye_'+s,'Body',((-1 if s=='L' else 1)*.63,-.44,1.53))
        return ('Body','Root',(0,0,.72))
    if 'old_hero' in low:return ('Puppet','Body',(0,-.34,1.10))
    if 'tentacle' in low:return ('Tentacle_'+str(round(x*10))+'_'+str(round(y*10)),'Body',(x,y,1.03))
    if 'leg' in low or 'knee' in low or 'thigh' in low or 'foot' in low or 'shin' in low or 'root_leg' in low:
        ix=int(round(y*3));return ('Leg_'+s+'_'+str(ix),'Body',(x*.6,y,z+.12))
    if 'claw' in low or 'mandible' in low:return ('Claw_'+s,'Body',(x*.5,y+.10,z+.08))
    if any(k in low for k in ['eye','pupil','glint','lens']):return ('Eye_'+s,'Body',(x,y,z))
    if 'arm' in low or 'fist' in low:return ('Arm_'+s,'Body',(x*.6,y,z+.15))
    if 'head' in low or 'beak' in low or 'neck' in low:return ('Head','Body',(0,y,z-.15))
    if 'fin' in low or 'wing' in low:return ('Fin_'+s,'Body',(x*.6,y,z))
    if 'fuse' in low or 'spark' in low:return ('Fuse','Body',(0,0,1.08))
    if 'shell_spiral' in low or low=='shell':return ('Shell','Body',(0,y,z))
    return ('Body','Root',(0,0,.6 if cat!='Bosses' else 2))
def center_world(o):
    pts=[o.matrix_world@Vector(v) for v in o.bound_box]
    return sum(pts,Vector())/len(pts)
def shrink_tongue(o):
    # Rest mesh is physically tucked into the mouth; clip scales it out around base.
    pts=[o.matrix_world@v.co for v in o.data.vertices]
    ymax=max(v.y for v in pts)
    near=[v for v in pts if v.y>ymax-.10]
    anchor=sum(near,Vector())/len(near)
    inv=o.matrix_world.inverted()
    for v in o.data.vertices:
        world=o.matrix_world@v.co
        v.co=inv@(anchor+(world-anchor)*.18)
    o['is_separate_tongue']=True
    return tuple(anchor)
def add_action(rig,clip,item):
    rig.animation_data_create()
    action=bpy.data.actions.new(item['name']+'_'+clip);rig.animation_data.action=action
    bones=rig.pose.bones
    for p in bones:p.rotation_mode='XYZ'
    duration=31 if clip!='Idle' else 41
    frames=[1,11,21,31] if clip!='Idle' else [1,11,21,31,41]
    for f in frames:
        phase=(f-1)/(duration-1)
        wave=sin(phase*2*pi)
        for b in bones:
            b.location=(0,0,0);b.rotation_euler=(0,0,0);b.scale=(1,1,1)
            n=b.name
            if clip=='Idle':
                if n=='Body':b.scale=(1+.025*wave,1-.025*wave,1+.025*wave)
                if n=='Head':b.rotation_euler.z=.04*wave
                if n.startswith(('Tentacle','Scarf','Fuse')):b.rotation_euler.x=.12*wave
            if clip=='Move':
                if n=='Root' and item['name']=='Frog_Enemy':
                    # local Y maps to global Z, jump in place.
                    b.location.y=.55*sin(pi*phase)
                if n=='Body' and item['category'] in ['Characters','Enemies','Bosses']:
                    b.location.y=.045*abs(wave)
                if n.startswith(('Thigh_','HindLeg_','Leg_','ForeLeg_','Foot_','UpperArm_','Arm_','Fin_')):
                    sign=-1 if '_L' in n else 1
                    if n.startswith(('UpperArm','ForeLeg')):sign=-sign
                    b.rotation_euler.x=.43*wave*sign
                if n.startswith('Shin_'):b.rotation_euler.x=.22*max(0,wave if '_L' in n else -wave)
                if n.startswith('Forearm_'):b.rotation_euler.x=.12*wave
                if n.startswith(('Scarf','Tentacle','Puppet')):b.rotation_euler.x=.17*wave
            if clip=='Attack':
                if n=='Tongue':
                    amount={1:1,11:5.5556,21:3.0,31:1}[f]; b.scale=(amount,amount,amount)
                if n.startswith(('Claw','Arm_','UpperArm','Tentacle','Muzzle')):b.rotation_euler.x=.32*sin(pi*phase)
                if n.startswith('Sacs'):b.scale=(1+.15*sin(pi*phase),)*3
                if n=='Body' and item['category']=='Weapons':b.location.z=.10*sin(pi*phase)
                if n=='Body' and item['category']=='Enemies':b.scale=(1+.09*sin(pi*phase),1-.07*sin(pi*phase),1+.09*sin(pi*phase))
            for path in ('location','rotation_euler','scale'):b.keyframe_insert(data_path=path,frame=f,group=n)
    rig.animation_data.action=None
    track=rig.animation_data.nla_tracks.new();track.name=clip
    strip=track.strips.new(clip,1,action);strip.name=clip;strip.extrapolation='NOTHING'
    return track
for item in manifest:
    if item['category']=='Environment':
        item.update(rig_type='static_transform',clips=[],bones=0);continue
    col=bpy.data.collections[item['name']]
    root=next(o for o in col.objects if o.type=='EMPTY' and o.parent is None)
    rootloc=root.location.copy();root.location=(0,0,0);root.rotation_euler=(0,0,0)
    bpy.context.view_layer.update()
    meshes=[o for o in col.objects if o.type=='MESH']
    groups={'Root':(None,(0,0,0)),'Body':('Root',(0,0,.65))}
    specs={}
    for o in meshes:
        center=center_world(o)
        name,parent,pivot=bone_spec(item,o,center)
        if name=='Tongue':pivot=shrink_tongue(o)
        if name=='Body' and pivot:groups[name]=(parent,pivot)
        elif name not in groups:groups[name]=(parent,pivot or tuple(center))
        specs[o]=name
    # armature in asset-local coordinates
    arm=bpy.data.armatures.new(item['name']+'_Skeleton');rig=bpy.data.objects.new(item['name']+'_Rig',arm);col.objects.link(rig);rig.parent=root;rig.show_in_front=True
    bpy.ops.object.select_all(action='DESELECT');rig.select_set(True);bpy.context.view_layer.objects.active=rig
    bpy.ops.object.mode_set(mode='EDIT')
    for n,(parent,p) in groups.items():
        b=arm.edit_bones.new(n);b.head=p;b.tail=Vector(p)+Vector((0,0,.18 if n!='Root' else .30));b.use_deform=True
    for n,(parent,p) in groups.items():
        if parent:arm.edit_bones[n].parent=arm.edit_bones.get(parent) or arm.edit_bones['Body']
    bpy.ops.object.mode_set(mode='OBJECT')
    # Preserve the individual mesh groups; collapse main rigid segments for characters/enemies
    for o in meshes:
        v=o.vertex_groups.new(name=specs[o]);v.add(list(range(len(o.data.vertices))),1.0,'REPLACE')
        mw=o.matrix_world.copy();o.parent=rig;o.matrix_world=mw
    # combine skin, keep tongue always as an independent skinned mesh and modular weapons independent.
    if item['category'] in ['Characters','Enemies','Bosses']:
        combine=[o for o in meshes if specs[o]!='Tongue']
        if len(combine)>1:
            bpy.ops.object.select_all(action='DESELECT')
            for o in combine:o.select_set(True)
            bpy.context.view_layer.objects.active=combine[0];bpy.ops.object.join();combine[0].name=item['name']+'_SkinnedMesh'
    meshes=[o for o in col.objects if o.type=='MESH']
    for o in meshes:
        mod=o.modifiers.new('Skin','ARMATURE');mod.object=rig
    clips=['Idle','Move','Attack'] if item['category'] in ['Characters','Enemies','Bosses'] else ['Idle','Attack']
    tracks=[add_action(rig,clip,item) for clip in clips]
    scene.frame_set(1)
    # export canonical socket names (master retains unique names)
    sockets=[o for o in col.objects if 'socket_name' in o]
    for o in sockets:o.name=o['socket_name']
    bpy.ops.object.select_all(action='DESELECT')
    for o in col.objects:o.select_set(True)
    bpy.context.view_layer.objects.active=rig
    bpy.ops.export_scene.fbx(filepath=os.path.join(P,item['file']),use_selection=True,object_types={'EMPTY','MESH','ARMATURE'},axis_forward='-Z',axis_up='Y',apply_unit_scale=True,bake_anim=True,bake_anim_use_all_actions=False,bake_anim_use_nla_strips=True,bake_anim_use_all_bones=True,add_leaf_bones=False,bake_anim_simplify_factor=0.0)
    for o in sockets:o.name=item['name']+'__'+o['socket_name']
    for t in tracks:t.mute=True
    scene.frame_set(1)
    root.location=rootloc
    item.update(rig_type='generic_rigid_skin',bones=len(arm.bones),clips=clips,mesh_objects=len(meshes),tongue_separate=any('Tongue' in o.vertex_groups for o in meshes))
    print('RIGGED',item['name'],item['bones'],clips,'mesh',len(meshes),flush=True)
json.dump(manifest,open(os.path.join(P,'asset_manifest.json'),'w'),indent=2)
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(P,'Blender','Rigged_Asset_Library.blend'))
print('RIGGING COMPLETE')
