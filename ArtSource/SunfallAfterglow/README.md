# Sunfall Basin • Afterglow edition

Open CameraStudy.blend in Blender 4.3 or later and use the active camera to see the Sun Gate approach. Shoulder.png is its rendered frame. The scavenger and weapon are posed for scale. Open Sunfall.blend for the environment alone. Keep Sand.png beside both files.

Concept.png and ShoulderConcept.png are the art references. Routes.png is a schematic. Other PNG views are actual Blender renders. The 800 by 640 metre footprint includes the canyon perimeter. Vault doors and tents are decorative exteriors. Water, foliage and sky are static.

## Ground and planting

The valley uses a 2 m terrain grid with a 0.5 m grid across the central junction. Sand.png and Relief.npy share the same trail curves. Keep the terrain, cliff, monument and collision exports together. Older meshes and the older ground texture do not line up with this version.

Check the fork from Shoulder.png, VaultClimb.png, LowerTrail.png and Return.png. The larger east trail climbs to the sealed vault. The west trail passes under the aqueduct. The direct route dips before the plaza stairs. Banks shelter smaller leaves and flowers, and the aqueduct and plaza use individual trailing shoots rooted along selected cornices.

## Unity

Use a fresh folder and scene, or back up your project before replacing the previous edition. Keep only one copy of the Sunfall editor scripts in Assets. The setup command searches for the first matching FBX pair.

1. Copy Sunfall.fbx, SolidProps.fbx, Sand.png, SunfallSky.shader, SunfallMotes.shader and Editor into the same new folder under Assets. Preserve the Editor subfolder. Use file units and scale 1, keep the hierarchy and disable automatic colliders on both FBXs. Use a 4096 maximum texture size for Sand.png.
2. In an empty scene choose Tools > Sunfall > Create map instance. This adds the environment and hidden prop collision meshes. Terrain under the plaza handles the four stair approaches. If your render pipeline needs material conversion, use its lit shader with the imported base colours and Sand.png as the SunfallSand base map.
3. Place your controller near Trailhead, raycasting down onto the ground. Use the other eight district markers and Vault_0 to Vault_7 as location guides. Suggested camera starting point is 6.16 m back, 2.55 m right and 3.31 m above foot level, pitched down 6.0 degrees with a 57.1 degree vertical FOV at 16:9. Use your camera's collision sweep.
4. In a separate test scene, Tools > Sunfall > Apply late afternoon lighting sets the directional light, ambient colours, sky and fog. This changes scene lighting and may need adjustments for your render pipeline. The included gradient sky shader targets the Built-in pipeline. Its _Disc vector is adjustable if your import orientation differs. The Blender clouds and custom distance haze are preview settings. In Unity start with warm directional light from the upper right, cool lavender ambient fill and peach distance fog. Use the FBX chunks for culling. Profile on target hardware before adding hordes.
5. Optionally select your scene camera and run Tools > Sunfall > Add drifting dust to selected camera. This creates a removable child particle system with a soft transparent Built-in shader. The particles drift in world space. Remove the child to disable it.

## Verification

validation.json records the Blender reimport of the visible map. route_checks.json records a 1 m grid search near the 16 main links then the eight vault branches in layout.json. It checks proximity to cliff, ruin, monument and solid prop surfaces at three heights, with a 0.58 m test radius and arrival zones. It rejects ground samples steeper than 28 degrees. It does not simulate full capsules, camera collisions, step offset, animation or controller physics. These are models and setup utilities. No gameplay, enemy AI or runtime navigation is included. Unity was not available for playtesting.

fork_profiles.json records the length, net climb and steepest sampled grade for three representative lines at the fork. These were sampled at intervals of 0.5 m or less on the height surface. The trail schematic does not show every local bend.

## Rebuild on a working copy

The included files are already built. layout.py regenerates layout data and SVG. sand.py uses Python, Pillow, NumPy and SciPy to make the terrain atlas and elevation data. Run grades.py with NumPy to regenerate the trail profiles. Keep patina.py and height.py in the same folder. Run Blender with -b -P and each script in order, build.py, blockers.py, check.py, routes_check.py, districts.py, fork.py, preview.py. Only preview.py needs the unpacked Arsenal folder alongside Ember to regenerate the character study. The saved study already contains the models.
