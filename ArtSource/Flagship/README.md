# Living Gun — Flagship Asset Upgrade v0.2

An original, stylised low-poly 3D asset upgrade for the action roguelike. This pack contains three rebuilt flagship assets, not a replacement for the entire previous pack.

## Contents

| Model | Triangles | Bones | Meshes | Animation clips |
|---|---:|---:|---:|---|
| Scavenger | 7,107 | 16 | 1 | Idle, Move, Attack |
| Mutated Living Gun | 6,936 | 13 | 7 | Idle, Attack |
| Armoured Crab | 4,808 | 24 | 4 | Idle, Move, Attack |

- Blender/Flagship_Modeling_Source.blend: individually editable geometry, materials and part organization.
- Blender/Flagship_Rigged_Assets.blend: rigged assets with animation actions and NLA tracks.
- FBX/: three complete, skinned FBX models.
- FBX/Gun_Modules/: seven individually exported, skinned gun modules (Chassis, Jaw, Eye, BombSacs, Shell, Claws, Tongue). Each uses the gun's common coordinate system and armature.
- Previews/: actual Blender renders of these models, including retracted and extended tongue states.
- References/: original visual targets.
- Source/: reproducible Blender generation and verification scripts.
- manifest.json / validation.json: model names, bones, mesh counts, sockets and FBX reimport checks.

## Import into Unity

1. Copy the FBX directory into your project's Assets folder. Start with the three full FBXs rather than combining the module files.
2. Select each FBX in Unity's Project window. In the Rig import settings choose Generic (not Humanoid) and Create From This Model.
3. Enable Import Animation and inspect the clips; set the Idle and Move clips to loop if appropriate. Create an Animator Controller and assign attack transitions to your gameplay events.
4. Use the model's imported materials as a starting point. Check base colors and assign emission to the amber eye and bomb-sac materials in your chosen render pipeline. Blender's rendered lighting is not included in the FBXs.
5. Inspect transform orientations, scale and attachment points; use Socket_Weapon_R on the hero and Socket_Grip on the gun for alignment. Test in your project's controller before committing to collision dimensions.
6. Build gameplay prefabs, colliders, hitboxes, IK and VFX in Unity.

## Modular living gun

The complete gun contains seven independently controllable skinned meshes. For upgrades, keep one rig and toggle the corresponding SkinnedMeshRenderer GameObjects. The individual module FBXs are provided for editing/reuse; remap their renderers' bone references to the common rig if assembling from individual exports, rather than instantiating seven separate skeletons.

The tongue is not permanently extended. It is an independent mesh with a dedicated Tongue bone. Rest geometry sits inside the mouth. The Attack clip extends the tongue by scaling the Tongue bone along its length (from 1x to 6.25x and back); the jaw bones animate independently. Use the tip/socket and gameplay code to implement enemy grabbing or pulling. A fully flexible tongue can be made later by adding a multi-bone chain or procedurally deforming the mesh. The model also provides muzzle, grip, eye, side, top, claw and stock sockets.

The crab has independent eye, upper/lower leg, claw arm and pincer bones. It can move, attack and open/close its pincers without needing to deform the shell.

## Validation and limitations

All ten FBXs were exported from Blender 4.3.2 and successfully reimported into Blender. Main models passed triangle/mesh/bone, animation presence, armature and socket checks; each module passed single-mesh/shared-bone checks. Tongue scaling was checked on the reimported attack animation. This is not a Unity runtime validation.

These are stylized interpretations of the concept art, not exact reproductions. Geometry uses flat materials and low-poly surfaces; rigging uses mostly rigid one-bone weights, with basic prototype animation loops. No Humanoid avatar, production animation polish, physics, colliders, Unity prefabs, LODs, or game scripting is provided. Hero and crab meshes are more detailed than the first pass; a reduced LOD and measured rendering/animation budget are recommended for hundreds of enemies.

## Rebuild

With Blender 4.3.2 or newer installed, from the pack directory:
```sh
blender -b --python Source/build_flagships.py
blender -b --python Source/verify.py
```
The build regenerates the Blender scenes, FBXs, manifest and previews. It may overwrite these generated assets; keep a copy of custom edits.
