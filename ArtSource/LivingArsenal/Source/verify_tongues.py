import bpy, json, os
P=os.path.abspath(os.path.join(os.path.dirname(__file__),'..'))
items=[x for x in json.load(open(os.path.join(P,'asset_manifest.json'))) if x.get('tongue_separate')]
results=[]
for item in items:
    for o in list(bpy.data.objects):bpy.data.objects.remove(o,do_unlink=True)
    for act in list(bpy.data.actions):bpy.data.actions.remove(act)
    bpy.ops.import_scene.fbx(filepath=os.path.join(P,item['file']))
    rig=next(o for o in bpy.context.scene.objects if o.type=='ARMATURE')
    act=next(a for a in bpy.data.actions if 'Attack' in a.name and rig.name in a.name)
    rig.animation_data.action=act
    scales={}
    for f in [1,11,31]:
        bpy.context.scene.frame_set(f); scales[str(f)]=list(rig.pose.bones['Tongue'].scale)
    good=abs(scales['1'][0]-1)<.01 and abs(scales['11'][0]-5.5556)<.01 and abs(scales['31'][0]-1)<.01
    results.append({'asset':item['name'],'frame_scale':scales,'verified':good})
    print(item['name'],good,flush=True)
json.dump(results,open(os.path.join(P,'tongue_validation.json'),'w'),indent=2)
assert all(x['verified'] for x in results)
