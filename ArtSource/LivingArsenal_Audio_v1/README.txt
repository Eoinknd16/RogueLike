LIVING ARSENAL    /    SOUND PACK 01
312 clips • 48 kHz • 16-bit PCM WAV

Extract the entire ZIP, then open Sound_Library.html to browse, search and play clips offline. Clip_Index.csv lists paths, lengths, levels and approximate onsets. Onset uses the first sample above 6.5% of the clip peak.

UNITY
Copy Assets/LivingArsenal/Audio into the same path under your project's Assets folder. The audio files are ready to import. No scripts or scene changes are included. Keep stereo for the three ambience beds. All other clips are mono.

FOOTSTEPS
Sand, Stone, Gravel, Wood and Metal each have 10 Walk, 8 Run, 4 Land and 4 Scuff variations. Play one Walk or Run clip per actual foot contact with an animation event. Pick randomly, excluding the previous clip. Start at normal pitch. The sounds already have pitch variation. Use Scuff on braking or turning and Land once per jump landing. Fade in ScarfRustle or BackpackJingle separately when wanted.

The Loops folder provides an alternative for fixed-speed motion or cutscenes. Each loop has eight steps. Walk is 120 steps per minute and Run is 192. Enable looping on the AudioSource. Do not layer the loop over the corresponding foot contacts. For short one-shots and exact loops try PCM and Decompress On Load. Use 3D spatial blend on world objects and 2D for UI.

PIP
SeedShot is the launch. Trigger a separate impact on collision. TongueOut, TongueLatch, TongueRetract, Bite and Swallow are independent events. Time them from the animation and actual hit. MutationGain plays once when the upgrade is acquired. BombFuse, PufferInflate and VenomBugBuzz are finite cues. Only filenames containing Loop are built to repeat.

The full pack includes 130 surface contacts, 10 gait loops, 20 movement clips, 55 Pip clips, 28 mutations, 32 enemies, 20 impacts, 14 interface sounds and 3 stereo ambience loops. See Sources.txt for recording credits.
