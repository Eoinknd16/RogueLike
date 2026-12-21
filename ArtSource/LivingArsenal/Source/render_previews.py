import bpy, math, os, json
from collections import defaultdict
from mathutils import Vector
P=os.path.abspath(os.path.join(os.path.dirname(__file__),'..'))
bpy.ops.wm.open_mainfile(filepath=os.path.join(P,'Blender','Living_Arsenal_Asset_Library.blend'))
scene=bpy.context.scene
groups=defaultdict(list)
manifest=json.load(open(os.path.join(P,'asset_manifest.json')))
for i in manifest:groups[i['category']].append(i['name'])
cam=scene.camera
scene.render.resolution_x=1500;scene.render.resolution_y=1000
scene.cycles.samples=36
scene.view_settings.exposure=-.85
for cat,names in groups.items():
    for item in manifest:bpy.data.collections[item['name']].hide_render=True
    cols=3 if cat in ['Characters','Weapons'] else 1 if cat=='Bosses' else 4
    rows=math.ceil(len(names)/cols)
    sx=3.0 if cat=='Characters' else 2.8 if cat=='Weapons' else 3.2 if cat in ['Enemies','Environment'] else 1.8
    sy=4.2 if cat in ['Characters','Enemies','Environment'] else 2.5
    for i,name in enumerate(names):
        c=bpy.data.collections[name];c.hide_render=False;root=next(o for o in c.objects if o.type=='EMPTY' and o.parent is None)
        root.location=(0,0,0);root.rotation_euler.z=math.radians(72 if cat=='Weapons' else 25 if cat!='Environment' else 12)
        bpy.context.view_layer.update()
        points=[o.matrix_world@Vector(v) for o in c.objects if o.type=='MESH' for v in o.bound_box]
        lo=min(v.z for v in points);cx=(min(v.x for v in points)+max(v.x for v in points))/2;cy=(min(v.y for v in points)+max(v.y for v in points))/2
        root.location=((i%cols-(cols-1)/2)*sx-cx,((rows-1)/2-i//cols)*sy-cy,-lo+.018)
        if cat=='Enemies' and name=='Shock_Jellyfish':root.location.z+=.28
    target=Vector((0,0,.65 if cat not in ['Bosses','Weapons','Mutations'] else 1.45 if cat=='Bosses' else .35))
    cam.location=(0,-13,10) if cat!='Bosses' else (5,-9,4.2)
    cam.rotation_euler=(target-cam.location).to_track_quat('-Z','Y').to_euler()
    cam.data.ortho_scale=max(cols*sx+.45,(rows*sy*.66+1.6)*1.5) if cat!='Bosses' else 5.9
    scene.render.filepath=os.path.join(P,'Previews',cat+'.png')
    bpy.ops.render.render(write_still=True)
    print('PREVIEW',cat,flush=True)
