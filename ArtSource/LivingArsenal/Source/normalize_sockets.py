import bpy, json, os
P=os.path.abspath(os.path.join(os.path.dirname(__file__),'..'))
master=os.path.join(P,'Blender','Living_Arsenal_Asset_Library.blend')
bpy.ops.wm.open_mainfile(filepath=master)
manifest=json.load(open(os.path.join(P,'asset_manifest.json')))
for item in manifest:
    if not item['sockets']:continue
    col=bpy.data.collections[item['name']]
    for obj in col.objects:
        if obj.type=='EMPTY' and obj.name.startswith('Socket_'):
            canonical=obj.name.split('.')[0]
            obj['socket_name']=canonical
            obj.name=item['name']+'__'+canonical
for item in manifest:
    if item['category']!='Characters':continue
    for o in bpy.data.collections[item['name']].objects:
        n=o.name.split('.')[0]
        if n=='Belt':o.scale.y*=1.63;o.scale.x*=1.08
        elif n=='Buckle':o.location.y=-.44
        elif n=='Harness':o.location.y-=.09
        elif n=='Satchel':o.location.y-=.09
        elif n=='Apron':o.location.y=-.43
        elif n in ('Cross_vertical','Cross_horizontal'):o.location.y=-.472
for item in manifest:
    if not item['sockets']:continue
    col=bpy.data.collections[item['name']]
    root=next(o for o in col.objects if o.type=='EMPTY' and o.parent is None)
    old=root.location.copy();root.location=(0,0,0)
    oldrot=root.rotation_euler.copy();root.rotation_euler=(0,0,0)
    sockets=[o for o in col.objects if 'socket_name' in o]
    for o in sockets:o.name=o['socket_name']
    item['sockets']=[o.name for o in sockets]
    bpy.ops.object.select_all(action='DESELECT')
    for o in col.objects:o.select_set(True)
    bpy.context.view_layer.objects.active=root
    bpy.ops.export_scene.fbx(filepath=os.path.join(P,item['file']),use_selection=True,object_types={'EMPTY','MESH'},axis_forward='-Z',axis_up='Y',apply_unit_scale=True,bake_anim=False)
    for o in sockets:o.name=item['name']+'__'+o['socket_name']
    root.location=old;root.rotation_euler=oldrot
json.dump(manifest,open(os.path.join(P,'asset_manifest.json'),'w'),indent=2)
bpy.ops.wm.save_as_mainfile(filepath=master)
print('Normalized sockets and refined character accessories')
