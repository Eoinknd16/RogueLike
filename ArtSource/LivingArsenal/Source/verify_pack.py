import bpy, os, json
from mathutils import Vector
P=os.path.abspath(os.path.join(os.path.dirname(__file__),'..'))
manifest=json.load(open(os.path.join(P,'asset_manifest.json')))
results=[]
for item in manifest:
    for o in list(bpy.data.objects):bpy.data.objects.remove(o,do_unlink=True)
    for act in list(bpy.data.actions):bpy.data.actions.remove(act)
    bpy.ops.import_scene.fbx(filepath=os.path.join(P,item['file']))
    meshes=[o for o in bpy.context.scene.objects if o.type=='MESH']
    for o in meshes:o.data.calc_loop_triangles()
    triangles=sum(len(o.data.loop_triangles) for o in meshes)
    sockets=[o.name for o in bpy.context.scene.objects if o.type=='EMPTY']
    rigs=[o for o in bpy.context.scene.objects if o.type=='ARMATURE']
    actions=[a.name for a in bpy.data.actions]
    expected=item.get('clips',[])
    actual_n=len(rigs[0].data.bones) if rigs else 0
    count_ok=actual_n==item.get('bones',0)
    clips_ok=all(any(c.lower() in a.lower() for a in actions) for c in expected)
    skin_ok=not expected or all(any(m.type=='ARMATURE' for m in o.modifiers) for o in meshes)
    tongue_objects=[o for o in meshes if 'Tongue' in o.vertex_groups]
    tongue_ok=not item.get('tongue_separate') or len(tongue_objects)==1
    good=triangles==item['triangles'] and len(meshes)==item['mesh_objects'] and all(s in sockets for s in item['sockets']) and count_ok and clips_ok and skin_ok and tongue_ok
    results.append({'asset':item['name'],'triangle_count':triangles,'mesh_count':len(meshes),'socket_count':len(item['sockets']),'bone_count':actual_n,'animations':actions,'separate_tongue':len(tongue_objects)==1,'verified':good})
    print('VERIFY',item['name'],good,actual_n,actions,flush=True)
json.dump(results,open(os.path.join(P,'validation.json'),'w'),indent=2)
if not all(x['verified'] for x in results):raise RuntimeError('Validation mismatch')
