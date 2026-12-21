# Living Arsenal — Master Reference Asset Pack v0.4

The complete original 48-asset roster has been reauthored, with three additional living-gun growth stages. Previous asset packs are superseded by this standalone master pack. The original generated concept sheets are included unmodified in References/.

## Contents
- 6 playable characters: Scavenger, Scrapper, Stalker, Demolitionist, Hivekeeper, Alchemist.
- 12 weapons, including five stages of the original living gun (Starter_Gun, Frog_Blaster, Living_Gun_Stage3, Living_Gun_Stage4, Living_Gun_Stage5) and seven other reference weapons (Spore Thrower, Crab Shotgun, Bone Sniper, Puffer Launcher, Mantis Carbine, Squid Cannon, Mouth Minigun).
- 8 independent mutation components.
- 12 enemies: frog, walking bomb, armoured crab, mushroom crawler, sandworm, cactus hopper, shock jellyfish, acid beetle, razorbird, stone mimic, pufferbeast and armoured snail.
- 1 boss: dead gun, based on the same living gun body and detachable components with four giant crab legs and a separately rigged hanging scavenger.
- 12 desert environment assets.
- Independent FBX exports of Stage 5 living gun modules in FBX/Modules/Living_Gun_Stage5/.
- Editable modeling scene, rigged master scene, source scripts, full reference images, and actual rendered contact sheets.

## Living-gun stages
1. Small rusty receiver, sleepy eye optic and simple metal muzzle.
2. Hinged toothy mouth, independent retractable tongue and teal rear cloth.
3. Three glowing bomb sacs mounted along each visible side of the chassis, with articulated cage/hose module.
4. Red gripping claws and purple armour shell added.
5. The same parts enlarged; the huge jaw and sacs dominate the silhouette.

The orthographic sheet depicts the eye optic visible on both sides, so this pack uses two visible lenses in a shared Eye module; the earliest text concept described one big eye. The shell follows Stage 4 and boss references. For the late stage, turn off the Shell renderer if you prefer the silhouette shown without it in the progression concept.

## Blender and Unity
- Blender/ contains Master_Modeling_Source.blend (editable individual parts) and Master_Rigged_Assets.blend (skinned grouped meshes and prototype clips).
- FBX/ folders match original category names. Static environment props export as single meshes; all animateable assets export with Generic armatures.
- The FBX files use Y up, -Z forward. In Unity, select the model, Rig > Animation Type: Generic, Avatar Definition: Create From This Model.
- Enable animations. Idle and Move are intended as loops, Attack as a one-shot. Configure Animator Controllers, events, and gameplay. Do not select Humanoid for these custom skeletons.
- Tongues are separate skinned meshes sitting inside the mouth at rest. The Attack clip scales the tongue bone from 1 to 6.25 and back. The preview sheets show the extended position. A multi-bone tongue chain or procedural spline is recommended for gameplay grabbing and bending.
- Gun modules are grouped as independently selectable SkinnedMeshRenderers. Toggle the meshes on the shared rig to change appearance, or remap separate module exports onto the host bones. Independently scaling the stages changes grip placement, so align the Socket_Grip to the hero Socket_Weapon_R rather than using a fixed world offset.
- Standalone mutation exports use their associated source bone pivot as origin; these are compatible starting pieces rather than automatic gameplay prefabs. Bone remapping and attachment offsets need to be set in Unity.
- Assign emission and corresponding materials in the project's render pipeline; FBX imports are not identical to Blender shaders.
- Enemies have basic independently articulated anatomical parts (legs, claws, eyes, wings, tongues, tentacles, shells, drills, fuses). Add gameplay colliders and test animations in Unity.

## Model fidelity and validation
The orthographic concept sheets served as master targets for silhouettes, major colours and recognizable parts. These are original low-poly interpretations produced from editable geometry, not exact image-to-3D reconstruction. The 2D views differ in details/proportions and do not provide full geometry; no 100% pixel-perfect or geometric match is claimed. Some details are intentionally simplified, and the environment kit is interpreted from the arena rather than from an exact orthographic environment sheet.

manifest.json records all asset triangle counts, modules, bone names, clips and sockets. validation.json records reimport checks in Blender for exported FBXs. No Unity runtime test was performed. Basic prototype animation is mostly rigid part-weighting; armoured forms benefit from this, but cloth/flexible anatomy would benefit from refined weight painting. No production VFX, collision, physics, automatic Unity prefab setup or LOD meshes are included. For hundreds of monsters, optimize skinned mesh and material counts, bake atlas materials, add LODs and profile animation costs.

## Rebuild
Use Blender 4.3.2 or newer. From the pack root:
```sh
blender -b --python Source/build_master.py
blender -b --python Source/verify.py
blender -b --python Source/render_master.py
```
Scripts regenerate files; back up custom edits first.

## Contact-sheet order (left to right, then top to bottom)

- Character: Scavenger, Scrapper, Stalker, Demolitionist, Hivekeeper, Alchemist
- Weapon: Spore_Thrower, Crab_Shotgun, Bone_Sniper, Puffer_Launcher, Mantis_Carbine, Squid_Cannon, Mouth_Minigun
- Enemy: Armoured_Crab, Frog_Enemy, Walking_Bomb, Mushroom_Crawler, Sandworm, Cactus_Hopper, Shock_Jellyfish, Acid_Beetle, Razorbird, Stone_Mimic, Pufferbeast, Armoured_Snail
- Mutation: Mutation_Tongue, Mutation_Bomb_Sacs, Mutation_Crab_Claw, Mutation_Carapace, Mutation_Eye, Mutation_Venom_Sacs, Mutation_Shock_Tentacle, Mutation_Spore_Cap
- Environment: Wall_2m, Broken_Wall, Stone_Arch, Stone_Pillar, Rock_Cluster, Boulder, Desert_Succulent, Desert_Cactus, Clay_Urn, Supply_Crate, Ruined_Floor_Tile, Rubble_Pile
- Living_Gun_Evolution: Starter_Gun, Frog_Blaster, Living_Gun_Stage3, Living_Gun_Stage4, Living_Gun_Stage5.

The referenced individual concept names are preserved in the filenames in References/.
