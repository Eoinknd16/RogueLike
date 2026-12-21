import os,bpy,json,glob,math
P=os.path.abspath(os.path.join(os.path.dirname(__file__),'..'))
manifest=json.load(open(os.path.join(P,'manifest.json')))
out=[]
def load(path):
    for o in list(bpy.data.objects):bpy.data.objects.remove(o,do_unlink=True)
    for a in list(bpy.data.actions):bpy.data.actions.remove(a)
    bpy.ops.import_scene.fbx(filepath=path)
    return [o for o in bpy.context.scene.objects if o.type=='MESH'],[o for o in bpy.context.scene.objects if o.type=='ARMATURE']
for a in manifest:
    mesh,rigs=load(os.path.join(P,a['file']))
    for m in mesh:m.data.calc_loop_triangles()
    tri=sum(len(m.data.loop_triangles) for m in mesh)
    anims=[x.name for x in bpy.data.actions]
    valid=tri==a['triangles'] and len(mesh)==a['mesh_objects'] and all(s in bpy.data.objects for s in a['sockets'])
    if a['bones']:
        valid=valid and len(rigs)==1 and set(rigs[0].data.bones.keys())==set(a['bones']) and all(any(c in n for n in anims) for c in a['clips']) and all(any(m.type=='ARMATURE' for m in o.modifiers) for o in mesh)
        valid=valid and all(all(v.groups for v in m.data.vertices) for m in mesh)
    else:valid=valid and not rigs
    record={'name':a['name'],'category':a['category'],'triangles':tri,'meshes':len(mesh),'bones':len(rigs[0].data.bones) if rigs else 0,'verified':bool(valid)}
    if 'Tongue' in a['modules']:
        rig=rigs[0]
        action=next(x for x in bpy.data.actions if 'Attack' in x.name and rig.name in x.name)
        rig.animation_data.action=action
        vals={}
        for f in [1,11,31]:
            bpy.context.scene.frame_set(f);vals[str(f)]=rig.pose.bones['Tongue'].scale.x
        record['tongue_scale']=vals
        record['verified']=valid and abs(vals['1']-1)<.01 and abs(vals['11']-6.25)<.01 and abs(vals['31']-1)<.01
    print('VERIFY',a['name'],record['verified'],flush=True);out.append(record)
for path in sorted(glob.glob(os.path.join(P,'FBX','Modules','*','*.fbx'))):
    mesh,rigs=load(path)
    good=len(mesh)==1 and len(rigs)==1 and any(x.type=='ARMATURE' for x in mesh[0].modifiers)
    out.append({'name':os.path.relpath(path,P),'verified':good});print('VERIFY',os.path.basename(path),good,flush=True)
json.dump(out,open(os.path.join(P,'validation.json'),'w'),indent=2)
assert all(x['verified'] for x in out)
