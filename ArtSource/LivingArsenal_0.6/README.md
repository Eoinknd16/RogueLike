# Living Arsenal 0.6
Open Blender/Master_Rigged_Assets.blend for the roster. Select a rig and unmute one NLA track for playback. Master_Modeling_Source.blend preserves individual construction parts. Preview images show the actual rigged meshes with tongues extended. Only the evolution row is shown at a common scale. The included reference art guided the designs.

Import FBX subfolders into a fresh Unity folder. Choose Generic for animated rigs, preserve hierarchy, enable animation import and loop Idle and Move. Attack is a single action. Use the complete stage five FBX for a single skeleton. Modules are optional standalone exports with their own skeletons. Mutations have attachment pivots and may need scaling for a specific host. Socket empties are placement guides under the root. Parent equipment to the corresponding animated bone to follow motion.

The 30 fps clips are starter motions. Tongues are separate skinned meshes and scale from a tucked base to a curved strike at frame 11 and back by 31. Target tracking, foot IK and gameplay logic are not included. Materials use flat colour. Configure emission and bloom for your render pipeline. Use static props for environment. Profile enemy draw calls and add LODs before large horde tests.

manifest.json lists meshes, triangles, bones, clips, and sockets. validation.json records Blender FBX reimport checks. Unity runtime not tested. Source contains Blender 4.3 scripts. Run build_master.py, verify.py and render_master.py in order via blender -b -P path on a working copy to overwrite generated files.
