# Original living gun • 0.5

The lower row of Scavenger_Living_Gun_Orthographic.png is the target. Each preview is a direct render of the rigged mesh. Profile, Front, Top and Original_Gun show an extended tongue in a neutral jaw pose. Rest shows the bind pose.

## Unity
Import FBX/Weapons/Living_Gun_Stage5.fbx into a new folder. Use Generic rig, Import Animation, and loop Idle only. Keep the hierarchy for the four Socket empties. Use the complete model for a single skeleton. Its eight skinned renderers can be toggled separately. Optional individual FBXs include their own skeletons. To swap meshes use matching bone names and bind poses. Avoid stacking multiple copies of the skeleton.

The tongue is a separate mesh scaled uniformly about its hidden base. Attack animates its scale from 1 to 6.25 and back to 1. This gives a curled strike with a changing thickness. It has no target tracking. The jaw, eyes, tail, sacs and paired claw joints have separate controls. For glow, enable emission on honey in your Unity pipeline. Check materials and adjust overall prefab scale against your hero before replacing a previous weapon.

## Blender 4.3
Gun_Source.blend preserves separate construction pieces. Gun_Rigged.blend contains the exported modules. Unmute one NLA track for playback. Idle runs from 1 to 33 and Attack runs from 1 to 31 at 30 fps.
Run blender -b --python Source/build.py then Source/verify.py and Source/render.py the same way to regenerate. The build overwrites generated assets in this folder.
validation.json records Blender FBX reimport checks. Unity runtime and project-specific material settings are untested.
