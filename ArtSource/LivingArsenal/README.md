# Living Arsenal - Starter Asset Pack v0.1
Original low-poly game asset library built in Blender 4.3.2. 48 FBX models: 36 dynamic models with rigs, 12 static environment models.

## Contents
- Blender/Living_Arsenal_Asset_Library.blend: editable static modelling library, all original pieces in named collections. Move any root to (0,0,0) to work at the origin.
- Blender/Rigged_Asset_Library.blend: animation-ready copy, armatures, weighted meshes and editable NLA clips for all characters, enemies, weapons, mutations and boss.
- Blender/Demo_Arena.blend: static arena showcase assembled from reusable collection instances; not a playable Unity level.
- FBX/: individual exports by category; dynamic models include armatures, weights and baked clips.
- Previews/: actual Blender renders; category previews depict original static pieces; the frog animation previews and arena depict the updated rig.
- Source/: procedural build scripts and the approved frog source FBX.
- asset_manifest.json: named asset files, triangle counts, meshes, attachment sockets, skeletons and clips.
- validation.json: FBX re-import checks.

## Unity import
1. Extract the archive and copy FBX into your project's Assets/LivingArsenal folder.
2. Select an FBX and inspect its model importer. Exports use metres, Y-up / -Z forward FBX conversion. Check directional orientation and scale in a test scene.
3. For dynamic models choose Generic in the Rig tab, not Humanoid, and Apply. In Animation, choose the supplied Idle, Attack and (for characters/enemies/boss) Move clips. Enable Loop Time for Idle/Move only. Leave Attack nonlooping. These are basic starter clips, not final authored locomotion.
4. Extract/import materials from the model. FBX contains material definitions, but Blender shader nodes do not transfer. Recreate emissive effects in your render pipeline.
5. Drag models into a scene and create prefabs. Add colliders and gameplay components as needed.
6. For weapons, use Socket_Muzzle / Socket_Top / Socket_Left / Socket_Right / Socket_Stock as attachment transforms, and Socket_Grip as the hold point. Individual mutation prefabs have their origin at their mounting point. Rotate/offset as needed; not every combination has been snap-tested.
7. For characters, use Socket_Weapon_R, Socket_Backpack and Socket_Head.
8. For hordes, consolidate static mesh parts, share Unity materials, build lower-detail LODs, and pool enemies. The rigged enemy main meshes are consolidated with separate tongues where applicable. Profile actual performance.

## Animation specifics
- Frog: separate skinned Tongue mesh weighted to a dedicated Tongue bone. Rest geometry is tucked into the mouth. The Attack stack scales the tongue from 1.0 to 5.5556 and back to 1.0 on frames 1, 11 and 31 (30 fps). Full extension is only in the clip; the same setup is used for the Frog Blaster, tongue module and Dead Gun boss.
- Frog Move is an in-place hop, with vertical root motion and swinging limb bones. Idle is a subtle squash/stretch. The two skinned mesh objects are the main frog and tongue.
- Character skeletons have arm, forearm, hand, thigh, shin, foot, head and body controls. Move and Attack are simple procedural in-place starting animations.
- Enemy and boss rigs have named body, limbs and appropriate movable parts; weapons and modules have rigged eyes, mouths, sacs, claws, tentacles etc. where present.
- Environment props are static but their normal object transforms can be animated.
- In the rigged Blender library NLA tracks are muted for the neutral rest pose. Select a rig, open the NLA Editor, unmute the desired track only and play. Alternatively assign the corresponding action in the Action Editor. The static Blender library retains separate original modelling pieces and the extended tongue as a design reference.
- Rigs use rigid bone weights, not smoothly weighted skin deformation. Unity import was not executed in this environment; skeletons, mesh skinning and clips were checked by re-importing the FBX into Blender. Test and tune in Unity before production.

## Regeneration
Run these commands from the extracted pack folder in order with Blender on your PATH:
    blender --background --python Source/build_pack.py
    blender --background --python Source/normalize_sockets.py
    blender --background --python Source/render_previews.py
    blender --background --python Source/rig_pack.py
    blender --background --python Source/build_demo.py
    blender --background --python Source/render_frog_animation.py
    blender --background --python Source/verify_pack.py
    blender --background --python Source/verify_tongues.py
These overwrite generated files in the pack.

## Status
Editable vertical-slice models, with prototype animation rigs for dynamic assets. No UV texture atlases, runtime animation controllers, Unity scenes, combat scripts, colliders, prefabs, or tested runtime performance included. The frog retains the approved geometry except that its separate tongue is tucked in its rigged rest pose. Other figures are procedural interpretations of the designs, not exact reconstructions of the generated concept art.
