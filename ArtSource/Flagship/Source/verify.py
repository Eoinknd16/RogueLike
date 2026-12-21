import bpy, os, json, glob
P=os.path.abspath(os.path.join(os.path.dirname(__file__),'..'))
manifest=json.load(open(os.path.join(P,'manifest.json')))
results=[]
def clear():
    for o in list(bpy.data.objects):bpy.data.objects.remove(o,do_unlink=True)
    for a in list(bpy.data.actions):bpy.data.actions.remove(a)
def load(p):
    clear();bpy.ops.import_scene.fbx(filepath=p)
    return [o for o in bpy.context.scene.objects if o.type=='MESH'],[o for o in bpy.context.scene.objects if o.type=='ARMATURE']
for item in manifest:
    mesh,rigs=load(os.path.join(P,item['file']))
    for m in mesh:m.data.calc_loop_triangles()
    tri=sum(len(m.data.loop_triangles) for m in mesh)
    anims=[a.name for a in bpy.data.actions]
    rig=rigs[0]
    sockets=[o.name for o in bpy.context.scene.objects if o.type=='EMPTY']
    valid=tri==item['triangles'] and len(mesh)==item['mesh_objects'] and set(rig.data.bones.keys())==set(item['bones']) and all(any(c in n for n in anims) for c in item['clips']) and all(s in sockets for s in item['sockets']) and all(any(m.type=='ARMATURE' for m in o.modifiers) for o in mesh)
    rec={'name':item['name'],'triangles':tri,'mesh_objects':len(mesh),'bones':len(rig.data.bones),'actions':anims,'verified':valid}
    if item['category']=='Weapon':
        act=next(a for a in bpy.data.actions if 'Attack' in a.name and rig.name in a.name);rig.animation_data.action=act
        vals={}
        for f in [1,11,31]:
            bpy.context.scene.frame_set(f);vals[str(f)]=rig.pose.bones['Tongue'].scale.x
        rec['tongue_scale']=vals;rec['verified']=valid and abs(vals['1']-1)<.01 and abs(vals['11']-6.25)<.01 and abs(vals['31']-1)<.01
    results.append(rec);print('VERIFY',rec['name'],rec['verified'],flush=True)
for path in sorted(glob.glob(os.path.join(P,'FBX','Gun_Modules','*.fbx'))):
    meshes,rigs=load(path)
    good=len(meshes)==1 and len(rigs)==1 and any(x.type=='ARMATURE' for x in meshes[0].modifiers) and any('Attack' in a.name for a in bpy.data.actions)
    results.append({'name':'Module/'+os.path.basename(path),'mesh_objects':len(meshes),'bones':len(rigs[0].data.bones) if rigs else 0,'verified':good})
    print('VERIFY MODULE',os.path.basename(path),good,flush=True)
json.dump(results,open(os.path.join(P,'validation.json'),'w'),indent=2)
assert all(x['verified'] for x in results)
