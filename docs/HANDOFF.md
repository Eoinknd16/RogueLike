# Handoff: 3D action roguelike (working title "Roguelike")

This is the full plan agreed in planning so far. Read it before writing any code. The concept art is in `docs/concept/`. Open the images; they are the art target.

## 0. Direction change: the campaign (2026-12-22)

Eoin's **campaign plan** is now the main track: `docs/Living_Arsenal_Campaign.pdf` (54 pages; a text copy is in `docs/Living_Arsenal_Campaign.txt`). It describes an open-world campaign from the Sun Gate to the First Nest for 1 to 4 players: eight surface wardens and the Nest, surgery tables, research per species, frames, firing patterns, cores, gear, death and husk recovery, and co-op rules. Its numbers are proposals to test.

Eoin's decisions on 2026-12-22:
- **The campaign is the main track.** The roguelike stays as a separate mode, **Survival**, and must keep working (the plan's "freeze"). Campaign power never carries into Survival. The 12-family cap in section 3 and the stage plan in section 5 now apply to Survival only.
- **Solo first, but net-ready.** Co-op comes later. Campaign state is kept in plain records with stable string IDs, and every change goes through one place (`CampaignSession`), so a host can own it later.
- **Networking, when it comes:** Netcode for GameObjects, host-authoritative, with Steam P2P (Facepunch.Steamworks) for friend invites.
- **Build order is the plan's:** Milestone 0 Freeze, 1 Movement, 2 First surgery, 3 Complete Basin, 4 Prove openness, 5 Expand in pairs, 6 Release.

**Milestone 0 (built 2026-12-22):**
- **Modes:** the main menu offers **Campaign** and **Survival** (`GameSession.Mode`). Picking the other mode rebuilds the world; picking the same one just starts.
- **Basin fork:** `Data/CampaignBasinMap.asset` is a copy of `SunfallMap` with the same art. Campaign-only layers (interiors, tables, lifts, NPCs, return paths) go on top of the copy, never into Survival's map.
- **Campaign rules:** `Data/Campaign.asset` (`CampaignConfig`, on GameConfig > Campaign) holds the map, the save folder, the autosave interval (60 s), waves (off: creatures only live in their dens and roam) and research per kill (1) and per eat (2).
- **Saves** (`Scripts/Campaign/`):
  - `CharacterRecord`: one player. Durable `characterId`, level, xp, research per species, unlocks and play time.
  - `WorldRecord`: one world, owned by a character. Flags are keyed `region/object` (for example `basin/dry_lock_open`), and each change bumps a version.
  - `SaveStore`: JSON under `persistentDataPath/campaign/`. Writes go to a temp file, the previous save becomes a `.bak`, and a corrupt save falls back to its backup.
  - `CampaignSession`: loads or creates the latest character and its world, earns research, sets flags, and saves on autosave, restart and quit.
- **Species IDs:** every family has a stable `speciesId` (frog, bomb, crab, pufferbeast, shock_jellyfish, mushroom_crawler, acid_beetle, armoured_snail, razorbird, cactus_hopper, sandworm, stone_mimic). Never change them once players have saves.
- **Debug:** the F1 overlay shows "Campaign research N over M species, played X min", or "Survival".
- **Tests:** `Tests/EditMode/CampaignSaveTests.cs` covers round trips, flag versions, backup fallback, continuing a session and research from kills and eating.

**Milestone 1, Movement: built, solo exit test met (2026-12-22).** Campaign only; Survival's movement, dash and camera are unchanged. Values are in `CampaignPlayer.asset` and `CampaignCamera.asset`.

- Run 6 m/s, sprint 9 m/s. Stamina 100: sprinting drains it, a dodge costs 25, and it refills after a short pause. The start of a dodge avoids all damage and knockback.
- Controls: sprint Shift or L3 (toggle); dodge right mouse, Alt, B or RB; shoulder swap Q or R3.
- The camera sweeps ahead of the scavenger and eases in before it reaches a wall. A hard stop still snaps it in if a wall arrives too fast.
- Route test: press **L** in the campaign. A bot (`RouteLapper`) runs laps between the Trailhead and the Sun Gate and reports snags and camera jumps (over 0.75 m in one frame). Run it at normal speed; a higher time scale exaggerates the jumps.
- Ten laps at normal speed: 0 hard snags, 0 camera jumps (worst step 0.54 m) and 1 snag cleared by jumping at (-5.3, 2.6, 21.5).
- The two camera spots were fixed by a slimmer camera ball (0.15 m) with a nearer clip plane (0.08 m), and by gliding in fast, not snapping, when only the view is blocked. It still snaps if the camera would be inside something.
- Still open: fading leaves in front of the camera isn't built. Two players seeing the same hit waits for networking.

**Milestone 2, First surgery: built, needs a playtest (2026-12-22).** The plan's exit test is a new player choosing a trait and changing route within 20 minutes, which only people can check. "Save and rejoin cannot lose a part" is covered by `SurgeryTests` and was checked in play.

- **Research to parts:** in the campaign, eating no longer grows Pip. A kill gives 1 research, eating 2 more and a specimen 10 (once). **Since the first playtest (2026-12-24)** ranks I, II and III are at 10, 75 and 150, and ordinary creatures only teach the first 45: see "Power" below.
- **Table:** press E (Y on a pad). Edit a draft, see it on Pip, then confirm. Nothing is saved until then. Undo swaps back to the build before the last surgery. It can't be used while something awake is within 14 m.
- **Range:** tries a draft, locked parts included, on the flat arena. No research, damage or loot. Leaving puts the player back at the table.
- **Data:** each part is a `GraftConfig` asset with a stable ID. Mounts, room, research, table, vault, starter dens and range are in `Campaign.asset`.
- **Saves:** `CharacterRecord` is version 2 (build, previous build, revision, one-time receipts). `CampaignSession.CommitBuild` checks everything together and writes one file in one step, or rolls back. A part this version doesn't know stays in the save.
- **Vault:** the walls stop a single jump. A second jump (Frog Tendons) goes over; a blast (Bomb Sacs, a dodge mine or a live bomb) opens the cracked panel for good.
- **Hunger:** survival's hunger is off here (`survivalHunger`), because the plan says Pip never spoils aiming.
- **Simplified from the plan:** no tissue or material costs, no rank III branches, no presets, no load handling bands, and one body slot.

**Milestone 3, Complete Basin: started with the parts that don't need the map (2026-12-22).** Everything is placed by markers in the map files, never by typed positions.

- **Frames:** Scrapframe (40 biomass: mouth, gland, flank, inside), Scout (55: mouth, gland, flank, tail) and Ironjaw (72: mouth, gland, shell, belly, inside). The frame is part of the build. Changing it takes off parts it has no mount for, and they go back on if you change back before confirming.
- **Frames are won (2026-12-24):** the Scout from the Pack Thief and the Ironjaw from the Brassback. `unlockResearch` -1 means that, and `wonFrom` is what the table says about it.
- **Weapon parts for all 12 Basin species.** They reuse the survival mutations, with the plan's biomass costs where the part matches. Crab Claws moved to the shell mount, as planned, so they need the Ironjaw. Razor Wings sit on the flank (16), because the plan's eye trait is a different power.
- **Map markers:** empties in the map model place things. `Surgery_Table*` (any number), `Specimen_Vault`, `Den_frog`, `Den_crab`, `Den_bomb`, plus `Trailhead` and `Sun Gate`. Without them the positions in `Campaign.asset` are used.
- **Evolution 02 art pack (2026-12-22):** `Art/LivingArsenal/Evolution/` holds eight modular guns and five heroes, from `Living_Arsenal_Evolution_02.zip`.
  - **Pip is now `Guns/Living_Gun.fbx` in both modes.** Its parts are separate meshes named `Living_Gun__<Part>_Mesh`. `GunConfig` > *Module Prefix* finds them, *Base Modules* always show, and *Growth Modules* (hood, tail, flask) appear at 2, 4 and 6 total mutation levels.
  - **Built-in parts in use:** tongue, bomb sacs, venom glands, barbs (Puffer Spikes), crab legs, and the crab shell from level 2. Snail Shell, Stone Plates, Razor Wings, Sandworm Jaws and Cactus Thorns are still code-made placeholder shapes; Shock Tentacle and Spore Cap use the older mutation models.
  - **Grip:** it's part of the model, so Pip grows around the hand. Growth is gentler than before: 3% per level, up to 1.4x (was 6%, up to 1.7x).
  - **All eight are in play.** All were tried in the running game.
  - **Left out:** the pack's own scripts (our gun code does the same job), and its older separate bases and chassis, because the new guns have both built in.
- **The opening (Eoin's design, 2026-12-22):** the player starts with no gun. They find a chassis near camp, explore and find Pip, and join the two at a surgery table. After that, killing or eating creatures unlocks parts to fit at a table.
  - **Steps:** `OpeningStep` on the character record (Start, HasChassis, FoundPip, Joined), changed only by `CampaignSession.AdvanceOpening`, in order, saved each time. Characters from before this count as Joined.
  - **Placing:** `Campaign.asset` > Opening. The chassis is 16 m ahead of `Trailhead`; Pip waits by the Nursery door (`Way_1_Back`), about 140 m away.
  - **Creatures stay calm until Pip is in the gun** (`HordeSim.Peaceful`), then hunt as normal. It keeps an unarmed player safe and fits the story: what they object to is the surgery.
  - **Pip as a creature** is a real model sculpted from the cutscene (`PartModelBuilder.Pip.cs`, menu *Roguelike > Build Loose Pip Models*). `LoosePip` moves him: he breathes, blinks, watches you, fidgets with his seed, wags when he's pleased, and shakes when he's on the table. Set in `opening.pipLook`; the old shapes (`pipParts`) only show if that's empty.
  - **Before the gun (2026-12-24):** Eoin asked for things to do that make it feel like a cute little game, until the gun. `Data/Before.asset` (`BeforeConfig`) has every word, place and number; `CampaignSite.Before.cs` runs it; tests in `BeforeTests`. All of it's optional, and none of it exists in a friend's world.
    - **Petting (E):** every species has its own prompt and reaction (`Petting.Pose`, sums only, so it starts and ends exactly as it was). Nine of the twelve come along afterwards, five at most. The camera comes round to the side (`ThirdPersonCamera.Beside`). Moving gets them up early.
    - **Coming along:** `Trail` is where the player's walked, and each `Tagalong` walks down it, so there's no path finding and they stay in a line. The creatures are real ones from the dens, led (`HordeSim.Befriend`, `Lead`).
    - **Flowers** grow in three places. Anybody who comes along can have one.
    - **Four lost toadlets** (`Ducklings`) on the way to Pip. They go in the pen by the camp, which stands from the start now. Their mum's the Mother Toad: she has another line when she wakes if you've got them (*Mum Line*), and they're still in the pen afterwards. The Crown's 430 m from the start, which is why they go to the pen and not to her.
    - **Pip can be petted too,** when you stand still beside him on the way to the table. He has a page of his own in the notebook.
    - **The notebook (J)** is "My friends" until there's a gun. After that a page stays friendly until you kill one of them, and then it's crossed out in red over the field note.
    - **The turn:** the moment Pip's in the gun the fireflies go out, everything's silent for nine seconds, whoever came along backs away staring, and then they come for you: the ones wearing flowers first. The flower's left where it falls. The toadlets run for the pen, and keep to the far side of it from then on.
    - The words are mine: rewrite them freely.
  - **An empty chassis leaves things out** (`GunConfig.bareGaps`): two guns have an iron ball behind Pip's eye that looked like a stray part with nobody in there.
- **Characters:** a new campaign starts with a choice of six (`Campaign.asset` > Heroes). They all play the same for now; Eoin wants each to play differently later. The choice is saved as `heroId`. Survival always uses the scavenger.
- **Campaign menu:** Continue (the most recent character) or New campaign. Older characters stay on disk, but there's no list to pick them from yet.
- **Cutscene:** Pip_Splice plays when Pip is joined to the chassis, not at launch (`MenuConfig` > *Intro At Launch*). The step is saved before it plays, so skipping or quitting can't lose it.
- **Body parts for all 12 species (2026-12-22).** The body now has five sites instead of one slot: legs, skin, back, organs and senses. Stability (30) is what limits them, to about three at once. Old saves move their one body part to the right site.
  - Legs: Frog Tendons 8, Bomb Legs 10, Cactus Legs 7 (high jumps off slopes). Skin: Crab Skin 10, Jellyfish Skin 11 (a dodge stuns), Stone Skin 8 (stand still to hide). Back: Puffer Quills 9 (quills when hurt), Snail Back 10 (guards the rear). Organs: Beetle Stomach 8 (biters are poisoned, poisoned kills heal), Mushroom Heart 10 (heals when left alone). Senses: Razorbird Eyes 6 (aim bends, more damage from the air), Sandworm Spine 9 (see creatures through walls, surprise damage).
  - Each is a `GraftConfig` with one `BodyTrait`; the behaviour is in `BodyGraftSim`, and any mix works together.
  - **Changed from the plan:** Beetle Stomach was "filter venom", but nothing poisons the player yet. Razorbird Eyes was "track airborne prey"; it rewards *you* being airborne instead.
  - **Count:** 37,105 legal builds by which parts are fitted, before ranks. The numbers are first guesses and need a playtest.
- **Tone (Eoin, 2026-12-22): it looks cute and cuddly, and it's actually brutally gory.** That contrast is the point. Keep creatures cute and what happens to them awful.
- **Blood and gore (both modes):** `Data/Gore.asset` (`GoreConfig`). `GoreSim` is plain C# with fixed limits, `GoreRenderer` draws it, and `RunController.Gore.cs` decides what bleeds: hits along the shot, bursts with chunks, bone and pools on kills, splashes on nearby walls, Pip's mouth when he eats, and drops on the screen when you're hurt. Looks only; it never changes a fight. Settings has a *Blood and gore* switch.
- **Surgery scene:** `SurgeryStage` builds an operating room 300 m under the map (`Data/Surgery.asset`: set, lamp, camera, timings, amounts of blood). `GameMenu.Surgery` holds the cards, input and rules.
  - **Staples** (`GunController.Seams`) go only where a part's edge meets the gun, all the way round, and there are none where the join can't be seen (a tongue) or there isn't one (spines).
  - **Parts on sockets** can slide until they rest on the gun (*Settle* and *Feet* on a mutation part). The Spore Cap uses it, because its socket sits higher on some guns than on others.
  - **The Shock Tentacle uses a repaired copy** (`Mutations/Shock_Tentacle.prefab`). The original FBX has its collar on the wrong side and its middle in the wrong place. Don't point the mutation back at the FBX.
  - **Blood stays on the bench** (`GoreSim.StainRoom`), long guns are shown a little smaller (*Longest Gun*), and the clamp moves to touch whatever is on it.
  - Drag a card onto the patient: it's drawn back, slammed in and stapled. Grab a fitted part and pull: it stretches on strands of flesh, then tears off. Let go early and it slaps back. Clicking a card, or A on a pad, does it for you. Drag empty space or use the right stick to turn the patient. Tab or LB swaps between Pip and yourself.
  - **Every operation saves at the moment it lands.** There's no confirm step any more; Undo still puts back the last one. The best unlocked rank that fits is used. A part going onto a taken mount rips the old one out first.
  - Pip's fear and pain (`GunController.Fear`, `Hurt`, `Watching`; numbers in `GunConfig`) make him shake, chatter his teeth, pull his tongue in and stare at your cursor or whatever you're holding.
  - The first operation uses the same scene: drag Pip onto the empty chassis, then the cutscene plays.
  - **Stand-ins:** body parts are held as lumps of flesh in the creature's colour. Screams, whimpers and wet sounds are existing clips at other pitches.
- **Lamps now light the toon shader** (they did nothing before).
- **Guns to find (the plan's firing patterns): the Crab Shotgun is the first (2026-12-22).** `Campaign.asset` > Patterns. Each has its own `GunConfig` (model, parts, firing), a map marker where it lies, and a stable ID saved in the build (`pattern`) and in the character's `unlocks`.
  - **Where:** the Dry Lock vault (`Reward_2`), guarded by a den of five crabs. The plan's bomb-and-cradle puzzle for that room isn't built.
  - **Firing** (`GunSim`, *Spread* in `GunConfig`): 9 pellets of 5 damage. Tap and it fires a 13 degree cone on letting go. Hold for 0.55 s and it squeezes to 3.5 degrees and carries 1.9 times as far. The crosshair shows the cone. Only the first pellet sets off Bomb Sacs and the like, and pellets shove what they hit.
  - **At the table:** the *Gun* row. Pip is torn out of one gun and forced into the other, and his parts come across. Any gun works with any frame.
  - **Adding the next gun:** copy a `GunConfig`, set its model, idle clip, prefix, body mesh and base/chassis modules, then add a pattern with a marker. If its model lacks a part (Pip's eye, the claw shell), set *Spare Model* and *Spare Prefix* and the part is borrowed from that gun. A test checks that every part exists in one or the other.
- **The Spore Thrower is the second gun to find (2026-12-22).**
  - **Where:** at the foot of the purple mushroom about 50 m before the Root Clinic's surgery table, on the Basin side (the clinic is west of camp, through Spore Hollow; on this map west is +X and north is -Z), with a den of six Mushroom Crawlers. It's the first fight placed outside the Basin; random dens still stay inside it.
  - **Firing** (`SporeFeedSim`, `Data/SporeFeed.asset`): **hold** to spray, up to 9 m. Globs hurt a little; where they land, the ground is painted for 7 s and slows (to 55%) and hurts (7 a second) whatever stands in it. Overlapping patches don't stack. Spraying fills the sac in 2.4 s. **Tap** (under 0.17 s) to throw all of it as a cloud up to 17 m away: radius 2.2 to 4.4 m and 12 to 24 damage a second, by how full the sac was. Under 30% it only clicks. The bar by the crosshair shows the sac, with a notch at 30%.
  - **Parts change the feed:** Venom Sacs poison whatever stands in spores, Puffer Spikes burst out of a cloud as it opens, Bomb Sacs go off where it opens, and a Spore Cap gives it a chance to turn creatures.
  - **Look:** `SporeRenderer` and the `Roguelike/Puff` shader. The sac under the barrel swells with pressure. Sounds are existing clips at other pitches.
  - **Not balanced by a person yet.**
- **The Bone Sniper is the third gun to find (2026-12-22).** The plan's line is "Time a breath for penetration. Walk slowly while charging."
  - **Where:** on the road from the Crown to The Wake, at the top end of the giant ribcage, with a den of six Razorbirds. The plan says "Bonefields ridge"; The Wake is the plan's Bonefields hunt and the only part of that region on the map. The Wake's surgery table is about 65 m further on.
  - **Firing** (`BreathSim`, `Data/Breath.asset`): **hold** to draw a breath (0.9 s). The view narrows and you walk at 40%, with no sprinting. It's held for 0.4 s: the brackets shut, turn gold and chirp. **Let go then** for a timed shot: 1.6 times the damage, through up to 6 creatures (85% left after each), ignoring armour. Let go early and it's weaker and wobbles by up to 3 degrees. Hold too long and the breath runs out over 0.7 s, then starts again. It never fires by itself.
  - **Numbers:** 40 damage, 90 m reach, 160 m/s. A full breath plus recovery is about 1.6 s a shot, so it loses ground to swarms, as planned.
  - **Parts:** every creature a timed shot goes through sets off Bomb Sacs, Venom and the like. The tongue pulls in while a breath is drawn.
  - **Shared code this added:** bullets can go through creatures and ignore armour, and fast ones move in short steps so they can't jump over anything (`BulletSim`, both modes). `ThirdPersonCamera.ZoomTo`, `PlayerMotor.Pace` and *Bullet Streak* in `GunConfig` are there for later guns.
  - **Not balanced by a person yet**, and the sounds are existing clips at other pitches.
- **The Mantis Carbine is the fourth gun to find (2026-12-22).** The plan's line is "Burst in threes. Release on the third round to shorten recovery."
  - **Where:** among the giant cacti on Bloom Mesa, in the Basin, with a den of six Cactus Hoppers. The plan gives it to the "Bloom runner" (Tern, rescued there); that rescue isn't built, so the gun lies where it would happen.
  - **Firing** (`BurstSim`, `Data/Burst.asset`): three rounds 0.075 s apart, then 0.6 s of recovery. Let go of the trigger from 0.06 s before the third round to 0.17 s after it and the recovery is 0.2 s. A burst always finishes once started, and a pull during recovery is remembered. The three marks under the crosshair go out as rounds leave, the third flashes when it's time, and all turn green when it was right.
  - **Numbers:** 5 damage a round, 30 m reach. In play, five seconds of holding the trigger fired 21 rounds and perfect timing 39.
  - **Not balanced by a person yet**, and the sounds are existing clips at other pitches.
- **The Mouth Minigun is the fifth gun to find (2026-12-22).** The plan's line is "Heavy. Spin up behind cover. Heat persists between bursts."
  - **Where:** under the first gantry on the road from the Basin to Kiln Nine, with four Stone Mimics among the rocks. The plan says "Kiln rail yard"; the map has no rails, and the gantry is the nearest thing. Kiln Nine's surgery table is about 100 m further on.
  - **Firing** (`SpinSim`, `Data/Spin.asset`): **hold** and it spins up, fires after 0.55 s at 6 rounds a second and reaches 13 at full speed. Letting go leaves it turning for 1.3 s. Each round adds 0.014 heat; it starts cooling after half a second, slowly (0.13 a second). Rounds scatter from 1 degree cold to 4.2 hot. At full heat it **locks** until it's down to a quarter. In play that was about 6 s of solid fire and then 3 s of waiting.
  - **Heavy** means half walking speed at full spin and no sprinting. The plan also says heavy guns need an Ironjaw or bigger frame. That isn't enforced, because none of the frames' special rules are built yet; do it with them.
  - **Numbers:** 3.5 damage a round, 26 m reach. One round in four sets off Bomb Sacs and the like.
  - **Look:** the ring of mouths turns and glows with heat, and steams while it's locked. The bar by the crosshair is the heat, and the thin line beside it the spin. *Socket Shifts* in `GunConfig` move parts out of the rotor's way.
  - **Not balanced by a person yet**, and the sounds are existing clips at other pitches.
- **The Puffer Launcher is the sixth gun to find (2026-12-22).** The plan's line is "Heavy. Bounce a timed payload or detonate on direct hit."
  - **Where:** beside the oasis pool at the Shade Exchange, with six Pufferbeasts. The plan says "Salt Widow den"; the Widow is a hunt in that region and isn't built.
  - **Firing** (`PayloadSim`, `Data/Payload.asset`): lobs a live pufferfish at whatever angle reaches the crosshair, up to 23 m, every 1.15 s. **Hitting a creature before it bounces** sets it off at once: 40 damage around it, and 1.9 times that to the one it hit. **Otherwise** it bounces off ground and walls, ignores creatures, and bursts after 1.7 s, from 2.4 m wide at first to 4.2 m fully swollen. Each burst throws 12 spines. At most 6 are out at once. You aim at 65% walking speed.
- **The Squid Cannon is the seventh, and the last with a model (2026-12-22).** The plan's line is "Living feed. Knock foes back or use recoil for a jump."
  - **Where:** by the stall on the lake shore at Bell Quay (the plan's "dock"), with seven Shock Jellyfish.
  - **Firing** (`JetSim`, `Data/Jet.asset`): a cone of ink 7.5 m long. 14 damage up close, throws creatures back into whatever is behind them for 12 more, and slows them. **Aimed down** the kick is a jump: about 2.6 m in play, against 1.4 m for an ordinary one.
- **Both:** Venom Sacs poison everything a burst or blast catches, and Bomb Sacs and Puffer Spikes go off once each time. The part of the gun that holds the charge shrinks on firing and refills. Not balanced by a person yet, and the sounds are existing clips at other pitches.
- **All eight guns with models are now in play.** The plan's other four patterns (Spur revolver, Ember jet, Tendon harpoon, Jaw blade) have no models.
- **Effects land on the real ground now** (`FxSim.Ground`). Before, flying bits were stopped at height 0, so anywhere below that they jumped into the air.
- **Creatures can walk in the vault rooms** (`roomMarkers` and `floorsUnderRoofs` on the campaign map). The full ground check takes the campaign map's load from about 3.3 s to 5.3 s in the editor. Survival's map doesn't use it.
- **Visual pass over everything (2026-12-22, Eoin: "closely inspect all animations and literally all visuals").** The shader was left alone on purpose; it's next.
  - **Parts that were boxes and balls now have models:** snail shell, razor wings, worm jaws and stone plates. `Editor/PartModelBuilder.cs` (menu *Roguelike > Build Gun Part Models*) makes them, in the creatures' own materials, and the Crown's banners too. *Hug* on a mutation part scales one that wraps round the gun to fit it.
  - **Effects:** `FxRenderer` draws flying bits as lumps, spills as ragged patches with bubbles, and clouds as soft puffs. Explosions have hot fire and smoke, lightning is jagged (`BoltRenderer`), extra tongues are wet straps (`TongueRenderer`), dodge mines are little bombs (`MineRenderer`), the snail shield is circling shells (`ShieldRenderer`), and what you eat is meat on the bone.
  - **Elder slams:** a dashed ring marks exactly where it lands and a second one runs out to meet it (`SlamWarningRenderer`). The old red splat looked like blood. Only a bomb elder slams with fire (`HordeSim.BlastIsSlam`).
  - **Places** (`CampaignSite.Props.cs`, models and stains in `Campaign.asset`): the vault is brick with a rock-filled archway and creatures in jars; found guns lie on crates; surgery tables have old blood, bones and urns; the range's ledges are brick; room doors have a brick step, because their slabs stop short of the sand.
  - **Map repairs** (`MapConfig.swaps`): pieces of the map model to take out as it loads, and what to put there. Used for the Crown's banners and two cones that floated in the sky.
  - **Lakes:** the water is only a sheet, so `waterMaterials` and `wadeDepth` put a floor 0.35 m under it. Everyone wades instead of walking unseen along the bottom.
  - **Hero:** running backwards no longer crushes them, the body leans the way it moves, scarves, wings and antennae move, boots stand on slopes (`PlantFeet`), the arms hang when there's no gun, and big guns are held further out.
  - **Menus and HUD:** settings, pause and death use the main menu's panel, and the HUD (`Hud.Look.cs`) has the same fonts, gold and purple.

- **Body parts show on the hero (2026-12-22, Eoin asked).** All twelve, on all six heroes, in play, at the table, in your hand and on the cards. Each is made from its creature, set in raw flesh and stapled, and rides the hero's bones.
  - **Data:** *Worn* on each `GraftConfig`: model, bone, both sides or one, where it's aimed and the way it's pressed until it touches the body, the raw edge's width, growth per rank and its motion.
  - **Code:** `HeroFit` measures the places once per hero and part on a copy at rest, so one set of numbers fits every hero. `WornParts` puts them on and moves them (a heart beats, tentacles sway, quills and crab plates jump when they do their job).
  - **At the table** the hero turns round when a part goes on their back. A new body part needs a *Worn* entry; without one it falls back to a lump, and `WornPartsTests` fails.
  - **Models:** also from *Roguelike > Build Gun Part Models*.
- **Pip's body (2026-12-22, Eoin: "if an item is attached it should feel like a part of the gun", and it was overanimated).** All in `Data/PipBody.asset` (`PipBodyConfig`), shared by every gun.
  - **Nothing attached moves by itself.** The whole gun shares one slow breath. Each part has a *Loose* value (0 bolted on, 1 a tentacle) and hangs on a spring (`Jiggle`), so it swings when the gun does. Don't bring back per-part pulsing. The heart is the one thing that beats.
  - **The tongue is a rope** (`LivingTongue`), drawn in place of the model's stiff one, which is only measured for where it grows. It lies on the jaw, hangs over the lip, whips round late in a spin and flaps at a run. When all is calm it now and then blows a raspberry, licks his face or slurps it in. `PipBodyTests` fails if it moves while the gun is still.
- **Camera:** looks from 65 degrees up to 70 down (it was 5 up). Looking up, it comes in close over the shoulder (*Look Up* values on the camera configs).
- **Look styles (2026-12-23): nine versions of the look to choose between,** plus the original. **F2** (Shift+F2 goes back) or Settings > *Look* flips them live, and the choice is saved. Picture: `docs/look-styles.png`. Data: `Data/Looks/`, listed on `GameConfig` > *Looks*; the first is the default. **Eoin likes Saturday Cartoon most so far,** so it's the default, and asked for more drastic ones to compare.
  - **Bright:** *Saturday Cartoon* (flat colour, crisp shade, thick ink), *Comic Book* (dots in the shade and sky, heavy brushed ink), *Sky Kingdom* (cream stone, big blue sky, thin lines), *Storybook* (golden light, brushed stone), *Toybox* (soft, glossy).
  - **Drastic:** *Midnight Carnival* (night, stars, glowing eyes and lamps), *Bubblegum Planet* (the scenery's colours turned round the wheel), *Ink and Blood* (pen on paper), *Rubber Hose* (a 1930s reel). In the last two only what's *vital* keeps its colour: blood, tongues, eyes, glowing sacs, shots and attack warnings (`_Vital` in `Toon.shader`, set by `MaterialFactory`).
  - **Anything new that warns of danger must be made with `mats.Glow` or `MaterialFactory.Vital`,** or it goes grey in the drained looks.
  - **How:** a `LookStyle` is laid over the map's look by `LookSwitcher` as shader globals (`_Style...` in `Toon.shader`), plus the sky, air, ink and a post volume of its own. The map's look is never changed, so going back is exact.
  - **Low-poly models are shaded round** (`SmoothMeshes`): a second normal in the tangent, marked by w = 2. Corners over 66 degrees stay sharp. Scenery keeps its facets.
  - **Water** is its own shader (`Water.shader`): webs of light, depth, glints, and foam round the shore and anything standing in it.
  - **For every look:** noise on stone no longer looks like pixels, near things fade more finely, and hairline gaps in models no longer get inked.
  - **Cost:** up to about 1 ms a frame on Eoin's RTX 4070. Not measured on the GTX 1080 target.
- **Levels and attributes (2026-12-23).** `Data/Levels.asset` (`LevelConfig`): the plan's curve (100 XP, then 20 more each level; level 10 is 1,620, level 60 is 40,120), 3 points a level and 2 health.
  - **The Basin's budget (2026-12-23).** The plan gives 600 for the opening and 1,200 for the first region, 480 of it to the warden. By the time everything was in, the Basin held 4,040 (level 17), so the one-off payments were cut to 2,065 in all: everything done is level 11, the main road alone level 8. `TheWholeBasinIsWorthAboutTenLevels` fails if new things push it past that.
  - **XP is only ever paid once for each thing** (`CampaignSession.Award`, receipts `xp/...`): the opening's three steps, places found (`Campaign.asset` > Places, all the map's named districts), the first of each species and each elder, guns, specimens, vaults, wardens. Killing the same thing again gives research, not XP, as the plan wants. A character from before this is paid for what they'd done when it loads.
  - **Eight attributes:** Vitality, Endurance, Strength, Agility, Ingenuity, Biology, Fortune, Symbiosis. **Tab** (up on the pad) or the pause menu opens the screen. Points past 20 count for half, past 40 for a quarter. All of them can be taken back for free below level 15, unless a fitted part needs the room.
  - **Changed from the plan:** Strength eases heavy guns and knockback (there's no equipment load yet), Ingenuity shortens the wait between shots (nothing reloads), Fortune can double a kill's research (there are no materials).
  - **A choice at 20 points** in each attribute: one of two, listed on the right of the character screen, changed whenever you like. `Levels.asset` > each attribute's *Choices*; the timed ones run in `PerkSim`, tests in `PerkTests`. Vitality: take 60% less when nearly dead, or a swig for every elder. Endurance: another jump in mid-air, or free sprint starts. Strength: not shoved when slow, or heavy guns weigh nothing. Agility: longer slides that turn, or a longer safe part of a dodge. Ingenuity: double damage after a pause, or a kill readies the gun. Biology: longer stuns and poison, or Pip eats from further off. Fortune: the map shows what you haven't found, or one kill in ten teaches five times as much. Symbiosis: a longer tongue, or more health per meal.
  - Where the plan's own choice had nothing to work on (reloading, materials, rescuing friends), it's the nearest thing that does something here.
- **The Mother Toad, the Basin's warden (2026-12-23).** She sleeps in the middle of the Crown. Everything about her is in `Data/MotherToad.asset` (`ToadConfig`); `Campaign.asset` > Wardens points to it.
  - **The fight** (`ToadSim`, plain C#, tested headless in `ToadTests`): a tongue lash down a marked strip, which sticks for 2.2 s; a leap to a marked ring; a croak that hatches two of her eight eggs. From half health she also sweeps her tongue round (jump it or dodge through) and leaps three times running, and the last leap winds her. **Her hide lets 70% through, her open throat 200%**: while the tongue's stuck, when she's winded, or when a bell stuns her. The three bells work if you shoot one while she's getting ready for something, once each per 16 s.
  - **Numbers (before the difficulty pass; see *How hard it is*):** 3,000 health. A test bot took 140 to 200 s with a bare gun and 75 to 105 s with Bomb Sacs and tongue at rank II. Only 30% of a blast gets through to her, because blasts are made for crowds. Leaving the arena for 4 s puts her back to sleep, whole. **Not balanced by a person yet.**
  - **How it works:** the horde holds her body (`HordeSim.SpawnDriven`), so every gun and part can hit her, and nothing can carry, turn, stun or shove her. The next warden can use the same thing. `ToadView` draws her: the frog's rig in her own colours, posed in code. Models: *Roguelike > Build Mother Toad Models*.
  - **It pays once:** 480 XP, 50 frog research and a lit socket at the Sun Gate (`CampaignSession.BeatWarden`, world flags `warden/...`). Her crown stays in the arena.
  - **High water (2026-12-23),** the plan's *Choose the water level*. A wheel by the arena's south arch fills it, once the pump at the High Aqueduct is running; E again lets it out, but not while she's awake. Saved as the world flag `crown/water`. `CrownPool` draws it, `CampaignSite.Crown.cs` has the wheel, the numbers are in `MotherToad.asset` > High water, models from *Roguelike > Build Crown Models* (the kerb's radius is a constant there and has to match *Pool Radius*).
    - **What changes:** three rafts. Her tongue stops at one, sticks for 3.6 s instead of 2.2 and breaks it, and there's another after 14 s. You can stand on one to miss sweeps and waves, but not the tongue. Every landing sends out a wave (16 damage) to jump, and wading is 20% slower. Her landing mark settles a little earlier.
    - **Balance:** a test bot takes about as long and as much damage wet as dry (140 to 200 s bare, 75 s with parts), so it's a choice, not a cheat. The first version was far too safe.
  - **The sorting belt (2026-12-23),** the plan's *Stop the sorting belt*, is a road sight (`BeltRoad`) outside the same arch: numbered eggs go under a stamp, and the latch is behind it, so it can only be shot while the stamp's up. It costs her three of her eight eggs for good, and they can be taken home to the pen, even before she's dead (`camp/basket`).
  - **Attack warnings are red and white dashes now,** for elders too, because salmon didn't show on orange sand.
- **Dying, the husk, resting and the flask (2026-12-23).** `Data/Husk.asset` (`HuskConfig`) and `Campaign.asset` > Dying and resting.
  - **Dying:** if anything was fitted, Pip walks off in the player's body with the whole build (`CharacterRecord.husk`, save version 5) and the player wakes at the last table they used with a bare gun. Research, levels, guns and unlocks are kept. Parts and the gun he's wearing can't be fitted until they're back, but any others can. There's only ever one husk; dying again leaves him where he is.
  - **What you see (2026-12-23):** `CharacterAnimator` falls (`IMover.Fallen`: knees, then face, the gun dropped), then `CampaignSite.GetUp` sends Pip to the neck and swaps the body for a `HuskSim` in `Rising`. `ThirdPersonCamera.Mourning` puts the body clear of the menu. Numbers: *Falling down dead* in `CharacterAnimConfig`, *Getting up* in `Husk.asset`, *Over a body* in the camera config. The same component does hits (`Jolt`), the flask, `Reach`, kneeling over a friend and `Wake`.
  - **The husk** (`HuskSim`, `HuskView`): the hero's own model with Pip where the head was, wearing what was sewn on. He fights with their gun (`Fire`, one entry for each pattern) and a few of their parts: Bomb Sacs or Puffer Spikes make his shots burst, Frog Tongue lets him pull, shells and plates make him tougher. At 35% health he kneels for 5 s and can have Pip ripped off with E. Beating him either way gives everything back and heals. After two more deaths a table offers *Call him home*.
  - **He gets up** where the player fell, but outside a warden's arena, and outside the door of a vault room. A marker shows him.
  - **Resting:** using a surgery table heals, fills the flask, and sets where the player wakes (also after *Continue* and *Back to the last table*).
  - **Flask:** F, or down on the pad. Two swigs of 45% health, a second each, at 55% walking speed. It's the only healing besides parts and tables.
  - **`HostileShots`** is there for anything that shoots at the player: straight shots, or lobbed ones with a warning ring.
  - **Changed from the plan:** no 20-second rescue window or self-revive, no salvage to lose, and he doesn't grow. **Not balanced by a person yet.**
- **The vault rooms (2026-12-23).** Seven of the eight rooms have a puzzle and a keepsake; the Dry Lock already has the Crab Shotgun. `Data/Vaults.asset` (`VaultConfig`): one entry for each room, then every puzzle's numbers.
  - **Rules** are plain C# in `VaultSim.cs`, one small class each, and `VaultTests` plays every room through. **Looks** are in `VaultView.cs`; models from *Roguelike > Build Vault Models*.
  - Lung Room: spores while it breathes in, except in three still spots; shoot the three fans while it breathes out. Nursery: 4, 6 and 8 frogs. The Cask: cross turning beams of light, with a mimic by the plinth. Spill Room: jump the rings, shoot four chains. Surgery Six: line up three rings; an outer one drags the middle one. Bone Choir: shoot back tunes of 3, 4 and 5 notes. Furnace Mail: carry a canister that overheats in 6.5 s, by way of two pools, with bombs after you.
  - Leaving for 3 s starts a room over. A solved room stays solved (world flag `vault/<id>`) and pays 20 XP.
  - **Keepsakes** (`Levels.asset`): stamina, luck, a flask swig, cheaper dodges, biomass, health, fire rate. They add to attributes and are listed on the character screen. They stand in for the plan's gear.
  - **`Strikes`** knows everywhere the player's shots, blasts, spores and ink went, so anything in the world can be shot at with any gun. The Mother Toad's bells use it too.
  - **Shortcuts:** solving a room opens a second way through it for good: a ladder in its entrance hall and a hatch in a district, both ways (`CampaignSite.Shortcuts.cs`, `Campaign.asset` > Shortcuts). The plan's own places: the Nursery comes up at the Trailhead, the Spill Room's drain at Springwell, the Bone Choir behind the Crown's seats, and so on.
  - **No person has played these yet.**
- **The Brassback, the Basin's optional boss (2026-12-23).** An old crab at Springwell who wears an upturned brass bathtub. `Data/Brassback.asset` (`BrassbackConfig`), rules in `BrassbackSim`, looks in `BrassbackView`, models from *Roguelike > Build Brassback Models*, tests in `BrassbackTests`.
  - **Where he's soft depends on where you stand:** the tub lets 10% through (55% once it cracks at half health), his face 22% behind raised claws and 110% while they're down (after a slam, before a charge, blowing bubbles), and his belly 210%.
  - **Moves:** a claw slam ahead of him; a charge that follows you, then runs until something stops him, which flips him onto his back for 4.2 s; bubbles, one in three aimed where you're running. Cracked, he also spins after you in the tub and ends up dizzy.
  - **Numbers (before the difficulty pass):** 2,700 health. A test bot took 130 to 195 s with a bare gun and 60 to 85 s with parts. **Not balanced by a person yet.**
  - **He pays once:** 80 XP, 50 crab research, the Ironjaw frame (also still earned at 120 research) and the guard plate, a keepsake with +20 health.
- **The Pack Thief, the second optional boss (2026-12-23).** A sandworm in a mask and a striped jersey who lives under the plaza. `Data/PackThief.asset` (`PackThiefConfig`), rules in `PackThiefSim`, looks in `PackThiefView`, what he does to the player's build in `CampaignSite.Thief.cs`, models from *Roguelike > Build Pack Thief Models*, tests in `PackThiefTests`.
  - **He only comes if you ask:** a pack lies at the foot of the plaza steps on the Crown side. Reaching for it (E) starts the fight, so the road past stays safe.
  - **He steals.** A lunge down a marked strip takes a random part off Pip (or a swig of the flask, with no parts on). It's gone from the gun and in his teeth until he's lost 5% of his health, gets dazed, dies, or you leave. The saved build never changes. Missed or dodged, his drill's stuck for 3 s and the pack takes 210%.
  - **Under the sand nothing hurts him,** but shooting the lump he makes for 2.6 s brings him up dizzy, whatever the gun.
  - **From half health** the pack splits: he comes up three times running, and ploughs across the ground three times and ends up dizzy.
  - **Numbers (before the difficulty pass):** 2,500 health. A test bot took 125 to 295 s with a bare gun and 60 to 165 s with parts. **Not balanced by a person yet.**
  - **He pays once:** 80 XP, 50 sandworm research, the Scout frame (also still earned at 60 research) and the second pocket, a keepsake that makes the flask 60% quicker and hardly slows you down. In the plan it's a pocket for a second tool, but there are no tools.
  - `HostileShots.Lob` can throw *things* now: give it a number and draw them yourself.
- **The camp keeps what you've done (2026-12-23),** from the plan's "Give the camp a physical record of decisions". `CampaignSite.Camp.cs`, numbers and places in `Campaign.asset` > Camp, models from *Roguelike > Build Camp Models*. It rebuilds itself within a second of anything changing.
  - **A rack** with pegs for all eight guns: the ones you've found hang on it, but for the one in use.
  - **The Mother Toad's crown** on a post, **the Pack Thief's pack** with everybody's things round it, and **the Brassback's tub** as a hot bath. Getting in heals you.
  - **Her eggs:** any that hadn't hatched when she died stay in their nests, in later sessions too. E takes them home, and that many toadlets grow up in a pen at the camp (`ToadletPen`). The plan's choice was the nursery or Mara, and Mara isn't built.
  - World flags `camp/eggs_left` and `camp/eggs_home`; the rest is worked out from what's already saved.
- **Made-up sounds (2026-12-23).** `Editor/SoundMaker.cs` (menu *Roguelike > Make Sounds*) works out 62 clips from sums, the same every time, into `Audio/Made/`: bells, clangs, springs, water, sand, a drill, a raspberry, a chuckle. The roads, the Pack Thief, the Brassback's metal, the toad's bells and the bath use them. They were checked by spectrogram and by watching which clips play, but **nobody has listened to them**. To go back to a recorded clip, change the sound set in the data asset. The other new sounds are still existing clips at other pitches.
- **Day, night and weather (2026-12-23), campaign only.** `Data/Sky.asset` (`SkyConfig`) has all of it: which look is night, day, dawn and dusk, how long a day is, where the sun and moon go, and every kind of weather. Looks and sounds only: nothing here changes a fight.
  - **Eoin's rule: the campaign starts at night,** in *Midnight Carnival*, and the clock stops at 02:30 until Pip's in the gun, so the opening and the first surgery are always in the dark. After that a day is 40 real minutes, and nothing rough blows in for the first 8.
  - **The day look isn't chosen.** *Saturday Cartoon* stands in for it. To change it, drag another look from `Data/Looks` onto *Day* on `Sky.asset`. *Dawn* and *Dusk* were made for this and aren't on the F2 list.
  - **Every look is kept.** `LookSwitcher.Current.Hold(style)` puts one up for a cutscene and `Hold(null)` gives the sky back; `Find(name)` gets one by name. F2 still flips through them all, with *Day and night* as one of the choices, and in the campaign it isn't saved.
  - **How:** `SkyClock` (plain C#) keeps the hour and the weather in `WorldRecord.sky`, so it's saved, and the host owns it in co-op. `LookMixer` blends two `LookStyle`s field by field, new fields included, and lays the weather on top. `WeatherView` draws rain, splashes, dust and lightning round the camera and plays the loops; it stops behind a door.
  - **Weathers:** clear, cloudy, mist, rain, thunderstorm, sandstorm, each with its own odds by day and by night. Add one by adding an entry. The map screen says the time and the weather.
  - **To test:** **End** is an hour later and **Delete** is the next weather (editor and development builds). About 1 ms a frame at worst on the RTX 4070. The sounds come from *Roguelike > Make Weather Sounds* and nobody has judged them.
- **Co-op, stages 1 and 2 (2026-12-23): up to four players in one campaign world, fighting the same creatures.** `Data/Coop.asset` (`CoopConfig`), code in `Scripts/Net/`, `Core/Coop.cs`, `Render/FriendView.cs`; tests in `CoopTests`. Survival has none of it.
  - **Three layers.** `ILink` gets bytes to somebody: `NetcodeLink` (Netcode for GameObjects 2.14 over Unity Transport), `MemoryLink` (pretend, with lag and loss, for tests and the robot), and Steam later. `CoopSession` (plain C#) is who's here and what they tell each other. `Coop` ties it to the running game and outlives each world.
  - **Netcode is only used to connect and to send.** Nothing's a NetworkObject: creatures live in arrays, and the world's rebuilt on every death. Keep it that way, and keep Netcode out of everything but `NetcodeLink`. 3.x needs Unity 6.7.
  - **Who owns what:** the host owns the world (`WorldRecord`: flags, the time, the weather). Everybody owns their character. A guest's session is `CampaignSession.Visit`, which never saves a world, so a friend's world can't end up in theirs. Flags are passed on as they change.
  - **A friend is a puppet:** the same hero, gun, parts and animation as the player's own, moved by poses (20 a second, 34 bytes), shown 0.11 s late so they glide. Their shots are only drawn here; what they hit comes separately.
  - **Time never stops** while somebody else is in the world, so menus don't pause and there's no slow motion. Nothing can hurt you at the surgery table.
  - **No Steam for now (Eoin, 2026-12-23): friends connect straight to the host.** Joining is by a 16-character room code (`RoomCode`, the idea is Misfire's): the host's internet address, home address and port. A friend in the same house is sent to the home address. `FrontDoor` asks the router to open UDP 7777 while a game's open and shuts it again after; it checks first, and never touches a way in somebody made by hand. Typing an address still works.
  - **Everything from another machine is checked** (`Unpacker`): a guest that sends nonsense is thrown out. Raise `CoopSession.Protocol` whenever a message changes. Both ends need the same game version.
  - **Creatures are shared (stage 2, 2026-12-23).** The host's are the real ones. `HordeSim.Shared.cs` has both sides, `HerdHost`/`HerdGuest` carry the messages, tests in `HerdTests`.
    - **On the host** each creature goes for whoever's nearest (`HordeSim.Quarries`) and remembers who's hurt it.
    - **On a guest** they're *echoes*: copies in the same arrays as any other creature (`EchoOf`), so drawing, sounds, aiming and every part work on them unchanged. Doing something to an echo makes a `Claim`, which the host carries out as that player (`Attacker`). **Any new way of affecting a creature has to go through a `HordeSim` method that asks first (`Ask`), never by writing to its arrays.**
    - **Kills, food and research are personal:** everybody who had a hand in one gets it as if they'd killed it alone, so nobody loses by helping.
    - **Dodging counts on your own screen:** the host says something bit you, and your machine checks you were still there.
    - A guest only hears about creatures within 115 m: about 12 times a second up close, less far off. Under 30 KB a second with 120 round them.
  - **Bosses, road events and vault rooms are shared (stage 3, 2026-12-23).** `Sim/SharedSim.cs` is the base of all three; `Sim/Fight.cs` (`ToadSim`, `BrassbackSim`, `PackThiefSim`), `RoadSim` and `VaultSim` build on it; `Net/FightHost.cs` carries them; tests in `FightTests`, two machines at a time.
    - **Every machine runs the whole fight.** Each decides only whether its own player was hit (`Me`), so dodging is fair whatever the delay. What comes next, who it's after (`Prey`), waking, giving up and dying are the host's: everything that decides starts with `if (Following) return;`.
    - **`SimState` copies a fight field by field, by reflection,** so a new field is sent without anybody remembering to. Mark a field `[Own]` if each machine keeps its own, `[AtStart]` if it's counted here once a move's begun, `[Body]` for a creature's number. A type it can't copy fails `EverythingInAFightCanBeSent`. Use `Dice`, not `System.Random`, so both roll the same.
    - Something a guest does to it that isn't damage is an `Ask`, and arrives at the host in `Told`.
    - **In a road or a room,** `s.player` is the player here, who can be hurt, and `s.prey` is whoever it's after, who may not be. Use the right one. A road marked `[Own]` on its class (the caps, the plume, the bell) isn't shared: there's nothing in it that two people could disagree about.
    - Anything a room or a road spawns is the host's, and everybody else sees it as an echo. Never spawn when `Following`.
    - `Coop.asset`: 60% more health for each friend, and 30% of the time it goes for somebody who isn't the nearest.
  - **Live world:** what a friend opens, solves or finishes happens here at once (`CampaignSite.Friends.cs`), and pays this player too.
  - **Down, not dead:** `PlayerHealth.Down` with `DownSim`. Everything treats somebody who's down as dead. Helping is a flag in the helper's pose, and the one who's down counts it on their own machine. Waking with friends about moves you to the table (`Bootstrap.Wake`) and leaves the world alone. Alone, the world's still built again.
  - **Not shared yet, and it shows:** elites' tricks, wanted creatures, and other people's husks. Each machine runs its own.
  - **Builds (2026-12-23):** *Roguelike > Get Ready For A Build* (`Editor/BuildReady.cs`) keeps the shader kinds, fog and post-processing that this game only switches on as it runs. Unity would have left them out: no fog, no weather, maybe no bloom. A test fails if they go missing. **Eoin made the first build since the campaign started on 2026-12-23 (`Builds/beta01`), and it's out as v0.2.0.** It says 0.1.0 inside, because the version in Player Settings wasn't raised first. **v0.2.1 (`Builds/beta02`) replaced it the same day**: opened on a 2560 x 1440 screen, it was sharp and full size, even with 1280 x 720 remembered, and it went to a window and back. **v0.2.3 (`Builds/beta04`, 2026-12-26) is the latest**, with everything up to `ad2a5e3`: the two outer regions, the harder Basin, the one-book menus and the party games' twists. It was built through the open editor with the Windows profile. It opened sharp, carried on a real campaign save with a clean log, and the public download matches it file for file. Player Settings is still on 0.2.3 on purpose: a game only lets in the same version, so the editor can join the build for testing on one PC. **Raise it to 0.2.4 just before the next build.** To start a build from a script while Unity's in the background, hang it on `EditorApplication.update`: `delayCall` never runs there, and the build waits until somebody clicks on Unity.
  - **Next:** two real PCs, before anything else is built on this. Steam invites only once the game's registered there.
  - **Testing:** **B** brings a robot friend over a pretend 100 ms connection, with a different hero and gun each time, and B again sends it home.
- **Party games (2026-12-23): Hot Pip, Organ Grinder and Last Camp.** Eoin asked for "an addictive multiplayer mode we can build now" and picked these three of four; Egg Heist is in `V2_IDEAS.md`. A mode of its own, `GameMode.Party`: no campaign character, no saves, nothing leaks either way.
  - **Where:** the coliseum (`The Crown` marker) on Survival's map, so starting one from the main menu doesn't load a map. `Data/Party.asset` (`PartyConfig`) has every number, the cover, the creatures and each game's look.
  - **The rules** are `Sim/PartySim.cs`, plain C#, tested in `PartyTests`. The host's is the real one (`Tick`, `Grab`, `Fell`, `Rip`...). Everybody else's is read off it (`Read`) and only runs its clocks (`Coast`). `Sim/PartyHerd.cs` brings the creatures, on the host only.
  - **`Core/PartySite.cs`** is the game in the world, one per world, on every machine: being put back, the gun and parts the rules say you have, diving, ripping. `PartySite.Show.cs` is the arena, Pip on the loose, the fire, and what each `PartyNews` looks and sounds like. `Hud.Party.cs` and `GameMenu.Party.cs` are the rest.
  - **Hurting other players:** each has a *rival* body in your horde (`HordeSim.Rivals`), driven like a boss's and never drawn, so every gun and part works on them with no code of its own. What's done to it is noted, sent to the host, passed on, and lands in `RunSim.Strike` on their own machine. So shells, bracing and dodging work, and dodging counts on your own screen. `perGun` in the asset says how much each gun hurts people.
  - **Messages:** `HerdWord.Party` (how it all stands, about 4 times a second and on any change), `PartyNews`, `PartyWants` (a guest asking) and `PartyHurts`. `CoopSession.Protocol` is 8.
  - **After the first playtest (2026-12-24)** they got something to decide, something to fear and something different every time:
    - **Twists** (`Party.asset` > *Twists*, `PartyTwist`): three are drawn before a match and everybody votes (`PartyPhase.Picking`). Twenty of them, each a row of numbers, some with a look of their own. In Last Camp they're what the nights are, and tomorrow's is shown the night before. A new one that only changes numbers needs no code.
    - **The next match starts by itself** after 20 seconds. A match against robots starts straight away.
    - **Hot Pip:** a warm spot that moves, where he counts three times over. Diving into a creature kicks it where you're looking, and a bomb is still a bomb. A dive on somebody who's just been floored still hurts them.
    - **Organ Grinder:** something big every 50 seconds that pays everybody who hurts it. The monster is bigger, with 150 more health, and heals for each player it kills. Helping to kill it pays. Three parts at most come off one body.
    - **Last Camp:** waves from one side at a time, no healing to full at dawn, and a night that's hidden from pays nothing. One card makes something you have better, one's new, and one's a rank higher at a price. **Every fourth night is a boss:** the Mother Toad, then the Brassback, made from a copy of the campaign's (`PartySite.Boss.cs`). Every machine knows what night it is, so nothing's sent about which one, and the fight's shared as it is in the campaign.
  - **Robots** (`Net/PartyBot.cs`) join as guests over `MixedLink` (the network and memory at once), and only ask for what a player could.
  - **The crown and the titles (2026-12-24):** whoever's won more than anybody else that session wears the Mother Toad's crown, in every game, and nobody does while it's level (`PartyAwards.Champion`). At the end everybody's called something, from *Awards* in `Party.asset`: "Organ donor" for dying the most. Both are worked out on each machine from numbers it already had, so no messages changed.
  - **Why Pip gets hot:** without it whoever had him snowballed. A bot with perfect aim held him for the whole 90 seconds. With it he changes hands about every 10 seconds.
  - **Checked:** as host with three robots, and as a guest of a pretend host over real Netcode on one PC: all three games, both ways, no errors, 150 fps in the editor on the main PC. **Not checked: two real PCs, or anybody's opinion.** Balance is guesses.
- **The first playtest (Eoin, 2026-12-24, v0.2.2).** "The campaign is super nice so far", and: too easy to get overpowered, not nearly long enough, they never met a boss, the menus are clunky, some of the words are boring or weird, the party games are fun but empty and not replayable, and the map should be at least four times bigger one day, maybe with other regions. Their save: 13 minutes, 207 kills, one part at rank III and three at rank II.
- **Power (2026-12-24), campaign only.** Good parts come from doing hard things, not from farming. Tests in `PowerTests`.
  - **Research:** ordinary creatures teach 3 each up to 30, then 1, and nothing past 45. The trial (30) makes rank II. The elder (75, once) makes rank III. Three jobs from the board (25 each) do instead of an elder. `Campaign.asset` and `Hunts.asset`.
  - **Elders matter now:** every one takes 3,000 damage (`Threat.asset` > *Elder Takes*), whatever it's made of. The map lists them as mini-bosses once you've passed the species' trial, and the notebook says where each lives.
  - **Elders reach you wherever you stand (2026-12-25).** Measured, the crab, pufferbeast and snail elders couldn't touch anybody who kept back. Each species now has one or two moves in `Threat.asset` > *Elder Moves* (`HordeSim.Elder.cs`): it throws, fires, or leaps on you (a low leap is a charge). They go out as `Spat`, so the rings, the damage and co-op needed nothing new. At half health it calls three of its own, once, and rests less. Its bite rears for 0.6 s, a burrowing one comes up more, and nothing can stun one in mid-air. The party games' big ones do it too. Survival's don't (`Threat` is null).
  - **What an elder costs, with its whole den** (*Roguelike > Difficulty Report* does them alone): a level 6 bot with two rank I parts dies about a third of the time to most, and with Eoin's playtest build hardly ever, but it loses most of a health bar and needs a drink. It takes 65 to 100 seconds.
  - **Whatever's sent after somebody has to be woken with `HordeSim.Rouse`,** not `WakeUp`: stone mimics would sooner sit there passing for a rock.
  - **Dens stay empty for 7 minutes** and only refill with everybody 90 m away. Three dens by the camp used to refill each other every 30 seconds.
  - **The Frog Tongue only swallows what's small or hurt enough** (15, 22 and 30 health). It used to swallow anything that wasn't a boss, whole. Bomb Sacs go off at most every 0.28 s, however fast the gun is.
  - **`campaignShare` on each mutation** is how much of its damage it does in the campaign. Survival and the party games get all of it. Nothing can be stunned again within 4 s of a stun.
  - **Rank II and III parts take more room,** and Symbiosis, Beetle Stomach and Mushroom Heart heal less.
  - **Fear** (`Threat.asset` > *Fears*, `CampaignSite.Fear.cs`): the more ranks you're wearing, the more attack at once (4 to 7), the more live in each den, and the harder ordinary ones are to kill. From 7 ranks, hunting parties come looking for you. It goes by what's fitted, never by kills, so taking parts off calms it. Elders and bosses aren't affected: being strong still counts there.
  - **Old saves** keep whatever they're wearing (`KeepWhatsFitted`), and somebody carrying more than fits can still take things off one at a time (`Surgery.Lightens`).
  - **What it measures as** (a bot, at 250 m): Eoin's playtest build used to lose 16% of its health to two dens at once, and never died. Now it's 66%, and one time in seven.
- **What to do next is always on the screen (2026-12-24).** `CampaignSite.Goal.cs`, words in `Campaign.asset` > *Goals*: talk to Mara, fit a part, then boss 1, 2 and 3 of 3 with a marker, then the socket, then elders. Following a lead on the map takes its place, and is saved (`CharacterRecord.following`).
- **Menus (2026-12-24).** The map, the character and the notebook are one book with tabs (`GameMenu.Book.cs`): Q and E or the shoulder buttons turn them, and M, Tab and J go straight to one. The surgery table has the same tabs. *Continue* is on the front page, *Campaign* lists every character, and one can be deleted (it's only moved to `characters/deleted`). `Ask` checks before anything that can't be taken back. Going back keeps your place (`Return`). Words must be drawn with `GameMenu.Ink`: left alone, Unity draws whatever's under the mouse twice, in grey.
- **How the words should sound (Eoin, 2026-12-24): clear first, funny second, never cryptic.** Each person has one joke and wants one thing: Mara fibs and then blurts out the truth, the spore picker shrieks, the bootmaker's a pompous genius, the keeper won't let you leave, and Tern takes the credit for everything. Menus are plain. Never write a riddle where somebody needs an instruction.
- **How hard it is, and how creatures attack (2026-12-23), campaign only.** `Data/Threat.asset` (`ThreatConfig`), rules in `HordeSim.Spring.cs`, tests in `ThreatTests`. Survival has none of it: `HordeSim.Threat` is null there, and they walk up and bite as before.
  - **Why:** measured, no den in the game could hurt anybody who kept moving. Creatures walked at 1.3 to 3.4 m/s against your 6, and bit only what was in reach a quarter of a second later.
  - **Springs:** each species rears up (0.6 s or more, as the plan asks), follows you, sets its line for the last fifth of that, then leaps to where you'll be. Backing straight off doesn't save you; stepping aside or dodging does. Then it gets its breath back and hops away.
  - **Fairness:** four at most go for one player at once (*Most At Once*). The rest keep a ring (*Keeps Off*). Packs come round your sides instead of in a line.
  - **From a distance:** puffers fire a fan of five spines, and acid beetles lob, with a ring on the ground first. Both are the plan's own tells. `HostileShots` flies them; co-op guests get their own copies.
  - **Packs** are 1.45 times Survival's. Creatures get tougher the further they live from the Trailhead: health from 0.8 to 3.6 times, damage 0.8 to 1.8.
  - **Shooting slows your feet** to three quarters (`CampaignPlayer.asset` > *Firing Pace*).
  - **Bosses** have about half as much health again and hit harder: 4,600 for the Mother Toad and the Brassback, 4,200 for the Pack Thief. The husk's tougher too.
  - **Measuring it:** *Roguelike > Difficulty Report* has a bot that plays like a person fight every den, and writes `docs/DIFFICULTY_REPORT.md`. Run it after changing any of these numbers. What it's tuned to: one den costs a decent player 20 to 60% of their health, and two at once kill them about one time in four, all the way through the Basin. **No person has played it.**
- **On the HUD:** claw marks round the crosshair on the side a hit came from, and a faint tick for anything about to spring from out of sight (`FeelConfig` > *Scratch*, *Tick*).
- **Road lamps (2026-12-23):** `Data/Lamps.asset` (`LampConfig`), `NightLamps`. 102 jars of fireflies on bent posts along fourteen roads, lit at night only, and kept out of the bosses' arenas. *Roguelike > Place Road Lamps*, while the campaign's running, works out the places again. They cost about 0.1 ms.
- **Close up:** when a wall pushes the camera right up to the player, their body's hidden and the gun isn't (`BodyHider`, `CameraConfig` > *Hide Body Within*). It used to turn into a see-through ghost.
- **Field notes (2026-12-23),** the plan's journal: J, right on the pad, or the pause menu. All twelve species with an ink drawing (`PosterPrinter` again), a line or two on how each behaves, where most of its dens are, research, the parts it teaches and at what rank, and its trial. Ones not met yet are only an outline. `CampaignSite.Notes.cs`, `GameMenu.Notes.cs`; the lines are *Note* on each species in `Hunts.asset`.
- **The end of the chapter (2026-12-23).** Once the Mother Toad's dead, the lit socket at the Sun Gate takes a hand (E) and opens the chapter's last page: time, kills, meals, deaths, and how much of everything's done. Then the first lead on the map becomes the next road, east to the salt. `Campaign.asset` > Chapter for the words, `CampaignSite.Chapter.cs`, `GameMenu.Chapter.cs`. The next region needs its own entry when there is one. The page's two lines about Pip and the road are mine: rewrite them freely.
- **Getting around while testing (2026-12-23):** in the editor and development builds, **Page Down / Page Up** step through everything there is to try (`CampaignSite.Stops`: add new things to it), and **Home** swaps to a test character with everything, saved in its own folder (`campaign_test`), and back. F1 lists the rest. The debug horde moved from F2, which is the looks, to Insert.
- **Models built by code:** `ModelTests` checks every one for faces pointing inwards and broken normals. Every box made with `Beam` was inside out until 2026-12-23 (the rack, the board, the pen, the carts). To look at one without playing, select its prefab.
- **Highlights bleach wide flat faces.** `matteNames` on the look asset lists materials that don't get one (wood, stone, straw). The campaign map uses `SunfallLook.asset`, not `VisualConfig.asset`: change both.
- **Menus at any resolution:** use `GameMenu.Turn` to rotate anything in a menu or the HUD, never `GUIUtility.RotateAroundPivot`, which is only right at 1080p. The map's arrow, the hit marker and the shotgun's spread were wrong at every other height until 2026-12-23.
- **Trials and the wanted board (2026-12-23),** the plan's answer to its "100-frog problem". `Data/Hunts.asset` (`HuntConfig`), rules in `TrialSim`, the rest in `CampaignSite.Hunts.cs`, models from *Roguelike > Build Hunt Models*, tests in `TrialTests`.
  - **A trial for each of the twelve species,** open at 30 research (rank II), worth 30 once and 5 XP. Each asks for the one thing that species is about: frogs out of the air, one bomb taking three others, a mimic shot before it moves, four jellyfish in four seconds. The HUD shows it under the species you're hunting, the surgery table lists it, and the map counts them. All twelve can be done with any gun.
  - `HordeSim.LastDeath` says what a creature was up to when it died (hopping, rearing up, charging, just out of the sand), for anything else that wants to know.
  - **The board** at the camp has three printed posters: two species you know and have more to learn from, and one you haven't met. Taking one puts that creature in a den 50 to 420 m away, bigger, with five times the health and a hat on, and marks it. It pays 15 research (the plan's repeatable contract) and a flask swig, and then there are three new ones. The poster you've taken is saved; where it's hiding is worked out again each session.
  - `PosterPrinter` photographs the real model and letters it, so new species get posters for free. Names and crimes are lists in the asset.
  - Save version 6: `CharacterRecord.trials`, `contract` and `contractsDone`.
- **The Brood Reel (2026-12-23),** the Mother Toad's prize: G (LB on a pad) throws Pip's tongue at a brass ring and pulls you both up to it. `Campaign.asset` > Grapple, `CampaignSite.Grapple.cs`, tests in `GrappleTests`.
  - Ten rings hang off the tops of the rocks from the start, so they're seen long before they can be used. By each is a chest, once: 8 XP, 10 research in whatever you know least, and a full flask.
  - It's the keepsake `brood_reel`, given six seconds after she dies, or at load to a save that had already killed her. The map lists what's left as "Up on the rocks".
  - **Adding a ring:** give it a place on a flat top and a yaw (which edge). The height and the edge are worked out from the map. Check it can be seen from the ground: two of the first eight couldn't.
  - An automated check hauled the player up each ring from four places: 40 of 40 landed on top. Dodge lets go early.
- **Elites (2026-12-23),** the plan's two for the Basin. `Data/Elites.asset` (`EliteConfig`), rules in `EliteSim`, what they carry in `EliteView`, tests in `EliteTests`. Up to five of each stand in dens more than 60 m from the camp, and they're ordinary creatures between tricks: they bleed, drop food and teach 5 extra research.
  - **The Catcher:** a frog with a gramophone horn. While its mouth's open nothing hurts it from in front, and after five shots (or 2.8 s) it fires them back down a marked line. Hold your fire, get beside it, or kill it while it's full: it bursts and takes its friends with it.
  - **The Doorman:** a crab with a manhole cover who stands between you and somebody else. Whoever he's covering has little covers going round them and takes a fifth of the damage. Nothing gets through his front, and his back takes 220%.
  - A third rule would need the plan's say-so.
- **Things on the roads (2026-12-23),** from the plan's "Sixteen routes with a purpose". `Data/Roads.asset` (`RoadConfig`): one entry each, then every number. Rules in `RoadSim.cs`, one small class each, looks in `RoadView`, models from *Roguelike > Build Road Models*, tests in `RoadTests`. Each pays 10 XP and a flask swig the first time, and shows a hint as you get near.
  - **The fallen bell** (Trailhead to Gate): hit it with anything and every creature within 24 m is stunned for 2.8 s. Works again after 6 s, for good.
  - **The bomb convoy** (Ribs to Bloom): eleven bombs marching nose to tail under three pods. Shoot a pod, or any bomb, and they go off down the line. Within 7 m they break ranks and come for you. They're back when you've been away.
  - **Spring caps** (Hollow to Gate): five mushrooms, each throwing you onto the next, both ways: 160 m in nine seconds. `PlayerMotor.Fling` is exact, and a dodge gets out of it. Creatures that step on one get thrown too.
  - **The two caches** (Ribs to Gate): two mimics. Shoot one and it spits at the other, and they finish it between them.
  - **The puffer** (Gate to Bloom): fills up, fires three rings of spines, and is only soft while it's empty. Millstones to hide behind.
  - **The worm** (Trailhead to Ribs): a stretch of loose sand with something under it that feels feet, but not on the old paving. He's faster than a walk and slower than a sprint. Stand by the half-buried cart and he'll come up through that instead, and leave wearing it. Killing him opens it too. His trail (`BurrowTrail`) is the Pack Thief's.
  - **The choir** (Gate to Crown): six fat frogs singing in three parts, and each croak shakes its lane of the road. Cross in the rests, or in the air, and they applaud and sing you through from then on. Shoot all six and nobody's singing any more; the world remembers which (`road/choir`, 1 or 2). The parts are written in `Roads.asset`, one letter a beat.
  - **The pump** (High Aqueduct), the plan's test encounter: a crab with a manhole cover in front of a pump. The cover stops everything ahead of him, and there are four ways past it: Frog Tongue or Crab Claws pull it off (E), blasts go round it, he turns slower than you run, and he'll ram a wall and daze himself. *"At least three builds solve the pump"* is a real test now (`ThreeBuildsSolveThePump`): 24 s circling with a bare gun, 10 s with Bomb Sacs, 21 s after pulling. It pays 20 XP and a surgeon's kit, which brings your best species short of rank II up to it, and the pump fills your flask from then on.
  - **`HordeSim.SpawnLed`** is for ordinary creatures that something else walks about: they bleed, drop food and pay research like any other. `SpawnDriven` is for bosses.
  - **The belt** (outside the Crown): see the Mother Toad, above.
  - **The mirrors** (Bloom to Glass Reach): a razorbird and three reflections of it circle and dive together. Only the real one hurts or can be hurt, and only it has a shadow, which is drawn by the view because that canyon gets no sun. Each mirror takes four hits to break, and that's one reflection less. The dive only hurts inside its ring.
  - **The plume** (Spore Hollow to Springwell): a gully of spores between two grates. Stepping on one throws you over the lot, from either end. The lever shuts them, which settles the spores and stops the throwing, and can be pulled back. Saved as `road/plume_open`.
  - **Not built:** the other six or so routes. Some need the map changed. **No person has played these yet.**
- **The map (2026-12-23).** M, left on the pad, or the pause menu. `GameMenu.Map.cs` draws it; what's on it comes from `CampaignSite.Map.cs`.
  - The picture is the real map from above (`Art/Maps/Canopy/Map_Overview.png`, north at the top, so west, +X, is on the left). If the map changes, bake it again: an orthographic camera at height 700, size 720, with fog, vignette and shadows off and flat blue lakes.
  - **Fog** clears within 85 m of where the player walks, and is saved with the character in 64 by 48 squares. Tables, doors, places and bosses show once their square is clear. The husk always shows.
  - **Markers go round things (2026-12-23):** `Sim/Guide.cs` works out the walk to a goal with a `FlowField` on another thread, and points at the furthest place along it that can be walked straight to. The opening, the chosen lead and the husk use it (`CampaignSite.FindWays`). *Guide Ahead* and *Guide Within* are in `Campaign.asset`.
  - **Leads** are in three groups: bosses and hunts (the husk, the three bosses, elders, whoever's wanted), people, and things to find. Each has an ID (`Lead.id`), because titles have counts in them. Choosing one marks it in the world until the player gets there.
- **Frames have rules (2026-12-23),** in `Campaign.asset` > Frames and `FrameSim`, shown at the table. Scrapframe: every eighth shot does double damage. Scout: fires 35% faster for 2.5 s after a sprint. Ironjaw: Pip bites whatever comes within 2.6 m, 16 damage and a stun, every 3 s. They adapt the plan's rules, because nothing here jams or guards.
  - **Each looks like itself on every gun:** a frame's *Paint* recolours the metals and leathers all eight guns are made of, by material name, and its *Pieces* are bolted on from the middle of the barrel, which is in the same place on all of them. Scout is teal and cream with fins and a pennant; Ironjaw is black iron with toothed plates. `GunController.Dress` does it, also at the table and on the husk. Nothing that's part of Pip is painted (*Unpainted* on two guns, whose eye socket is iron). Models: *Roguelike > Build Frame Models*.
- **Tips and controls (2026-12-23).** The HUD shows a key and what it does the first time it matters (flask, dodge, map, sprint), once for each character (`CampaignSession.Once`). The pause menu has a *Controls* page for the mode being played (`GameMenu.Controls.cs`). Add new keys to both. **Never write a key's name in words on screen (2026-12-24):** use `Buttons.Name(Act.Interact)`, or `{take}` and `{fire}` in an asset's text with `Buttons.Fill`. It follows whichever of the keyboard and the pad was touched last, and says Triangle on a PlayStation pad. The `Controls` page lists both, so it's the exception.
- **Aiming with a stick (2026-12-24):** gentler near the middle (*Stick Curve*), and it turns slower while the crosshair's on or nearly on something hostile that can be seen (*Stick Slows*, `HordeSim.NearLine`), both on the camera assets. It never turns by itself and never bends a shot, because Eoin wants aiming by hand. *Controller aim help* in Settings switches the second one off. Tried with a pretend pad only.
- **Speed (2026-12-23):** creatures nobody can see aren't drawn any more (`HordeRenderer.Seen`, *Draw Distance* and *Shadow Margin* on `HordeConfig`). All 438 used to be, behind the camera and across the map, in every shadow pass: 9 ms of a 15 ms frame. In the editor on the RTX 4070, camp went from 15.3 to 9.5 ms, the Crown from 13.9 to 6.9 and a vault room from 13.4 to 4.4. The map itself is the next biggest cost (about 3 ms). Still not measured on the GTX 1080.
- **Pip minds things (2026-12-24).** `CampaignSite.Feelings.cs`, numbers in `Campaign.asset` > *Pip's feelings*. Carried near an operating table his eye goes wide and stays on it, his tongue goes in, his teeth chatter and he whimpers now and then. He watches Mara's hands (the plan's "a fed gun watches the surgeon's hands"), a dropped flower, the toadlets' pen, and whoever's talking. Standing about, he looks up at whoever's holding him. It uses the `Fear` and `Watching` the surgery screen already had. Looks only, and it stops with anything awake within 20 m, because the plan says he never spoils aiming.
- **People (2026-12-24),** the plan's "People worth returning to" and the last thing milestone 3 was missing. `Data/People.asset` (`PeopleConfig`) has who they are, every line, and the fires. `CampaignSite.People.cs`, `PersonView` (a hero's body in other colours, with the player's own animation), models from *Roguelike > Build People's Things*, tests in `PeopleTests`.
  - **Mara** the surgeon is by the camp's table from the start. She recognises the clamps, and gives enough frog research to fit Frog Tongue or Frog Tendons straight away (the plan's free fitting). **The spore picker** is stuck on a mushroom on the way to the Hollow, with four mushroom crawlers going round it (`RescueRoad`, a road like the others). Torn scarves lead there. Afterwards they work at the camp. **The bootmaker** on the causeway wants soft soles back from the Pack Thief: they're a keepsake that makes creatures notice you a fifth later (`AttributeEffect.Quiet`). **The keeper** has a fire on the road to Glass Reach.
  - **Talking (E):** a line says when it can be said (`SaidWhen`), so nobody has to be met in any order. New ones first, once each, saved as receipts (`once/said/...`: never change a line's *id*). A gold diamond means there's something new. *Chatter* is what's left when that's run out.
  - **Fires** at the camp and the keeper's: sit until morning, or until dark. It heals and fills the flask. Not in a friend's world, and not while something's hunting you.
  - **Known gap:** soft soles do nothing in a friend's world. The host judges what sees whom, and isn't told what a guest has on their feet. It needs a field in `PlayerLook` and a new `CoopSession.Protocol`.
  - **Tern,** the route runner, is up a stack of crates below Bloom Mesa with four cactus hoppers who want a hug. Then there are three flags to put up (`CampaignSite.Flags.cs`): Rib Flats, High Aqueduct and Glass Reach, in any order, before or after being asked. They pay with **the pin**: on a species' page in the notebook, Enter sticks it in, and its nearest dens that aren't empty show on the map, with a marker to the nearest. The plan has the flags at region borders, so move them when there are other regions.
  - **Adding somebody to rescue:** a `Rescue` road with a *Family*, *How Many* and a *Perch* of its own, and a person whose *Stuck On* is its ID. Hoppers go round in hops.
  - **Not from the plan yet:** Odo and Iri, who belong to later regions. The words are mine: rewrite them freely.
- **Not built:** two more gun bases. Still to come: the other routes.
- **The Canopy map is in (2026-12-22)** and replaces the Basin copy in `CampaignBasinMap.asset`. Files: `Art/Maps/Canopy/` (six FBXs, two textures) from `Canopy_Campaign_Unity.zip`. Survival keeps the Sunfall map.
  - **Size:** 1,920 x 1,440 m. The original 800 x 640 m Basin is in the middle, with seven regions around it (Root Clinic, Shade Exchange, Bell Quay, Kiln Nine, The Wake, Lantern Hospice, Quiet Scar) and southern ruins.
  - **Importing:** the pack's scripts and shaders were left out, because our loader does the same job. Two importer settings matter if the files are replaced: *sRGB Material Color* off (this export stores linear colours, so they come in far too dark otherwise) and *pre-bake triangle collision* on (keeps launch fast). Overwrite the FBXs and keep the `.meta` files.
  - **Doors:** `Way_0` to `Way_7` lead to eight vault rooms built about 1.5 km away. Press E at a door. `Way_8`, the First Nest at the Sun Gate, is locked in `Campaign.asset` > Passages. The rooms are scenery only: no puzzles, rewards or creatures.
  - **Creatures** find their own dens in the Basin (`denArea`). The Salt Flats and the Hollowroot have theirs placed by hand (`Regions.asset`). The other regions are empty until milestone 5.
  - **Tables:** eight, one at the camp and one per region.
  - **Falling out of the map** puts the player back where they last stood.
  - **Loading:** the walkable grid is 2.1 million cells and takes about 3.5 s in the editor.
  - **Unused markers for later:** district and landmark names, `Reward_0` to `Reward_7` (one per vault room) and 22 `Wayside_*` spots.
  - **Route test:** ten laps from the Trailhead to the Sun Gate at normal speed gave 0 snags and 0 camera jumps (worst step 0.63 m). A bot also walked between the regions. It stuck in three places by cutting corners off the trail, at (631, 11, 270), (-311, 32, -509) and (-688, 25, 247); a sidestep clears each one.
  - **Speed:** about 60 to 70 fps in the editor on the main PC, roughly 10% slower than Survival. Not measured on the GTX 1080.

**Milestone 4, Prove openness: the two regions are built (2026-12-25), no person has played them.** The Salt Flats (levels 5 to 15) and the Hollowroot (10 to 22) are open from the start and can be done in either order. Each has its own way of getting about, a story in steps, dens of the species there already are, a boss and a prize.

- **The plan's exit tests.** *Complete them in both orders:* neither waits for anything in the other (`EitherRegionCanBeDoneFirst`), and the goal at the top left goes with whichever region they're standing in. *Guests can separate, trade places, reconnect and finish without resetting the host:* `TheySplitUpTradePlacesDropOutAndFinishAndTheHostNeverStartsAgain` does exactly that with both bosses at once, over a bad connection. It hasn't been done by people on two PCs. *A low-detail Nest test room:* the map already had one, about 100 m across, behind the locked door at the Sun Gate. It's a Page Down stop now (*Test room: the First Nest*) and has no other way in. It runs at 128 fps in the editor.
- **What a region costs,** for deciding on milestone 5: about 1,900 lines of its own code (events, boss and looks), 16 or so models built by code, a dozen dens, 16 sails or flowers and one boss with a prize. The sharing, map, goals and prizes didn't need doing twice.
- **Not built:** the regions' own species (Brine Flea, Bell Wasp and so on in the plan's field guide). They use the Basin's.

- **Where a region is defined:** `Data/Regions.asset` (`RegionConfig`), one `RegionDef` each: its corners on the map, levels, dens placed by hand, pools, sails or flowers, and its story. Everything about being in one is `RegionSim` (plain C#). To add another: a new entry, its story's road events in `Roads.asset` and its boss. The map, the leads, the goal at the top left, dens and co-op read the list. The IDs are save IDs.
- **The Salt Flats dry you out** (`TravelRule.Dry`). 34 s from fresh to parched at noon, 52 s at night. Thirsty, stamina comes back at 40%; parched, it hurts. Shade, pools, a table, a meal and the flask all help. Sixteen fallen sails can each be put up for good. It stops counting during the boss.
  - **The caravan** (`CaravanRoad`): three go round, two of them mirages. The real one leaves tracks. **The mirrors** (`BeamRoad`): turn three until the light reaches the lamp. **Odo** turns up at the Shade Exchange afterwards.
  - **The Thousand-Legged King** (`KingSim`, `KingConfig`, `KingView`) walks a round of the region, and his shade is real shade. Pull his brake, then shoot the joints that glow. At 45% he makes a wall of legs, and at the end somebody very small runs off. His prize is the **walker legs**.
- **The Hollowroot listens** (`TravelRule.Hush`). Creatures see 55% as far and hear 1.9 times as far. Sixteen flowers count shots near them and scream at the seventh, which calls everything within 46 m. Pick one before then and it's gone for good.
  - **The singers** (`SongRoad`): one of them is Nell, and only she gets the tune wrong. **The beetle** (`EscortRoad`): walk it home and it opens the launch flowers, which are a shortcut. **The horns** (`HornsRoad`): shut two of three, and whichever's left open is what the boss fights with.
  - **The Hollow Shepherd** (`ShepherdSim`, `ShepherdConfig`, `ShepherdView`) hides in one of the mounds and works scarecrows, which throw back the shots they hear. From half health she's up a vine. Her prize is the **seedling whistle**.
- **Prizes you use:** `Data/Tools.asset` (`ToolConfig`), code in `CampaignSite.Tools.cs`. **V** (left trigger with no aim) uses the one in hand and **T** (View, or Create on a PlayStation pad) swaps. The walker legs stand the gun up to fire by itself; the whistle calls two seedlings that fight for you.
- **Models built by code:** *Roguelike > Build Salt Flats Models* and *Build Hollowroot Models*, into `Art/LivingArsenal/Outer/`.
- **Co-op:** both bosses and every road event are shared like the Basin's. Two simulated players over a link that loses packets can do all of it (`FightTests`, `RegionTests`). Nobody's tried it on two PCs.
- **Tests:** `RegionTests`, and both bosses are in `FightTests`. `docs/DIFFICULTY_REPORT.md` has a bot playing both at three levels. Its aim is at the middle of whatever's open, so when a boss's body moves, check it's still where it's drawn (`ShootingTheMiddleOfAGlowingJointHitsIt`).
- **Trying it in the editor:** Home for the test character, then Page Down (`CampaignSite.Stops`). The regions' road events come after the Basin's, then the two bosses, a sail and a flower.
- **Known gaps:** a guest's whistle only stuns in a friend's world. The bot has never walked between the regions' events. Nothing here is measured on the GTX 1080.



## 1. Project facts

- Solo project by Eoin. Target: a paid Steam game, around $10.
- Engine: **Unity 6 LTS**, **Universal Render Pipeline (URP)**, Windows first. Linux and Steam Deck later.
- Project root: `E:\Unity\FPS\RogueLike`. (Originally planned as `E:\Unity\Roguelike`; that folder only holds the first copy of these docs.)
- Test PCs:
  - Main: RTX 4070 + Ryzen 9800X3D (development).
  - Second: GTX 1080 + i5 8600K. **This is the minimum-spec target.** The game must hold 60fps here.
- Unity's AI package is installed in the project. Leave its files alone and don't write into folders it uses.
- Genre reference: Megabonk, a 3D Vampire Survivors-like made solo in Unity. Weapons fire automatically, the player moves, a run lasts 15-20 minutes, and you level up into absurd power.

## 2. The core idea: the gun eats

This is the hook. Every system serves it.

**During a run**
- The player's gun is a living creature. Kills feed it.
- Each enemy type belongs to a **family**. The gun keeps a separate "eaten" count per family.
- Reaching a family's threshold grows that family's **mutation** on the gun (a new visible part plus a behaviour).
- Mutations combine. Example: frog tongue + bomb sacs = the tongue yanks an enemy in and it detonates.
- So the player builds by choosing **who to hunt**, not only by picking from menus. The test of success: players chase specific enemies across the map without being told to.
- The gun visibly grows over the run (see `gun-growth-stages.png`). By minute 15 it should be huge and ridiculous.

**Between runs: the dead gun**
- When the player dies, the gun survives, takes over the body, and is saved as a boss with the player's exact mutations.
- It appears in a later run. Beating it lets the player rip off one of its parts to start the next run with.
- Stronger build = nastier boss = better prize. A loss still gives a reason to play again.
- The boss copies the gun's **behaviour**, not its raw numbers. Its health and damage are capped and scaled so a broken build can't make an unbeatable boss.
- Later idea (not now): friends' dead guns invading your runs via a small shared save file. No live multiplayer.

**Lore: the player is the villain** (Eoin, 2026-12-21)
- The gun is a sentient being. It was once a small, trusting creature. The scavenger (the player) found it and surgically turned it into a gun.
- Every other creature attacks the player because they're horrified by what was done. The player's greed for power has no limit: they keep mutating the gun and destroying more creatures for their own gain.
- The player **slowly realises they are the villain**. The reveal is gradual and never stated up front.
- Enemies are never framed as evil invaders. They are defending against the player.
- Gun animation, enemy behaviour, mutation text and later story beats should all serve this.

**Direction change: aiming and difficulty** (Eoin, 2026-12-21)
- **The player aims and fires by hand at the start of a run.** Auto-aim and auto-fire by the gun come later as upgrades the player earns. This replaces "the player never aims the base gun" in the stage 1 spec.
- **Main mode:** enemies are everywhere on the map and attack from anywhere, all the time. Exploring finds more creatures to eat. It should be very easy to get overwhelmed. **This is a hard game.**
- There will be a few modes. Which ones is still open.
- **Eoin's picks:**
  - An over-the-shoulder crosshair.
  - Hold to fire.
  - Main mode: each family has **territories** and **aggros on sight**. Creatures stay home until they see you or hear a fight, then the area swarms.
- **Built (manual aim):**
  - **Aiming:**
    - `RunController.BuildGunInput` casts a ray from the screen centre. It starts level with the player and runs the gun's `range`.
    - The aim point is the first map hit or enemy body (`HordeSim.Raycast`), whichever comes first.
    - `CameraConfig.shoulderOffset` is 0.8, so the scavenger sits left of the crosshair.
  - **Firing:**
    - Hold left mouse or the right trigger and `GunSim` fires from the muzzle to the aim point.
    - A click that captures the mouse doesn't fire.
  - **Facing:**
    - While firing, and for `aimFaceHold` (0.6 s) after, the scavenger faces the camera's direction and the gun points at the crosshair.
    - Otherwise the scavenger faces travel, as before.
    - Strafing still plays the forward run clip.
  - **Upgrades later:**
    - `GunSim.AutoAim` (picks the enemy nearest the player) and `AutoFire` (shoots whenever it has a target or an enemy under the crosshair) are ready for later upgrades.
    - `GunConfig.startAutoAim` and `startAutoFire` are off.
    - The pacing bot and the F11 autopilot switch both on, since they can't aim.
  - **Crosshair:** the HUD crosshair turns red over an enemy. It's hidden while the autopilot drives.
  - **Known gap:** bullets still pass through cliffs. They only die below the ground height.
- **Built (territories, main mode):** `Data/TerritoryConfig.asset` on GameConfig `territory`. Leave it empty for the old mode where everything hunts you.
  - **Placement** (`Sim/TerritorySim.cs`):
    - Each family gets `territoriesPerFamily` (3) territories, spread evenly over the whole map by farthest-point sampling.
    - None within `safeRadius` + half a territory of the start.
    - Each territory has `dens` (frogs 3, others 2) within `territoryRadius` (45 m), each with `residentsMin` to `residentsMax` creatures.
    - On Sunfall that's 45 dens and about 250 creatures. The nearest is about 85 m from the start.
  - **Calm residents** (`HordeSim.SpawnResident`) wander slowly near their den (`wanderSpeed` 0.35).
  - **Waking up:**
    - A calm resident wakes when the player is within `sightRange` (22 m) with a clear line of sight, when it's hit by the player, or when a shot is fired within `shotNoiseRadius` (18 m).
    - Line of sight uses `GroundMap.LineClear`: any cell under the eye line taller than the line blocks it.
    - Each creature that wakes wakes the calm ones within `alertRadius` (12 m) on the next tick, so a whole den swarms in a ripple.
    - A yellow flash pops over its head.
  - **Giving up:** an awake resident more than `loseRange` (70 m) from the player for `loseSeconds` (8 s) calms down and walks home.
  - **Regrowth:**
    - Dens regrow each lost resident after `refillSeconds` (30 s), only while the player is more than 40 m away.
    - Regrown residents get the spawner's health ramp.
  - **Hunters:** the old spawner still sends hunters from out of view at `hunterRateScale` (0.15) of its rate. They're always awake.
  - **Debug:** the F1 overlay shows the awake count and the den count.
  - **Pacing bot plays main mode too** (2026-12-21):
    - **Roguelike > Run Pacing Bot** still plays the arena styles, then plays Kite and Explore on the config's map with territories, dens and elders.
    - Outside play mode it builds the map in a throwaway scene to sample the ground (about 1 s). In play mode it reuses the running game's map.
    - The report gains a "Main mode" section with dens reached, elders slain and the time of the first elder kill.
    - **Bug fixed:** the headless bot never stood on the ground's height. Uphill, its gun was inside the hill and every bullet died in the dirt. It now follows `GroundMap.Height`.
    - **First main-mode numbers, before the tune below** (auto-aim and auto-fire on, so stronger than a player aiming by hand):
      - Kite near the start dies at a median of 5:54; Explore dies at 6:29 after reaching 9 dens. Every run died.
      - Most mutations reach level 1 between 1:45 and 4:30. Only the Tongue reaches level 2 (Explore, 5:13). No bot killed an elder.
      - Health holds near full for 4 to 5 minutes, then crashes within a minute, mostly from crabs once 40 to 70 creatures are awake around the player.
    - **First main-mode tune** (2026-12-21, from the bot; still needs a playtest):
      - Hunters halved: `hunterRateScale` 0.3 to 0.15. Before, out-of-view hunters made up about 65 of the 70 creatures awake around the bot at 5 minutes, since they never calm down.
      - Levels 2 and 3 come sooner, since main mode feeds the gun far less than the arena did: the Tongue is 15/55/150 (was 15/80/250), and the others are 10 or 12/30/80 (was 10 or 12/50/150).
      - Result: Kite and Explore both survive a median of 10:00, but 3 of 7 runs still die (the earliest at 3:46). Explore reaches about 17 dens, every mutation gets to level 2 between about 5 and 8 minutes, and it kills a median of 1 elder (the first at 5:49).
      - Left alone: the enemy health ramp. Lowering it to 3.5× made almost every bot run last the full 10 minutes, which is too easy for a gun that aims itself.
    - **The arena got much harder** at some point between the 11:10 report and the morsels and elders work: arena Kite now dies at about 2:11 (it was 8:39). The arena is the old mode, so it hasn't been retuned.
  - **Perf:** about 178 fps in the editor with 252 creatures.
- **Built (follow-ups):**
  - **Bullets stop at rock:**
    - `GroundMap.Solid(p)` treats an unwalkable cell as solid up to the top of whatever stands there. `BulletSim` kills bullets that go inside and raises `HitWall`.
    - A sand-coloured puff appears where they land (FeelConfig `wallHitColor` and `wallHitSize`).
  - **Hit markers:**
    - A white X flashes around the crosshair when a bullet lands (`hitMarkerDuration` 0.12 s).
    - On a kill by the player, the X is bigger and red (`killMarkerDuration` 0.25 s).
  - **The autopilot works on the map:**
    - `BotPlayer.AroundRocks` probes 16 directions (`BotConfig.mapProbe` 4 m) and takes the open one closest to where it wants to go. The square-arena walls only apply without a map.
    - F11 now cycles Kite, Casual, **Explore**, off.
    - Explore follows a flow field to the nearest unvisited den (`exploreRouteRadius` 220 m, visited within 16 m). It kites when creatures get close, then moves on.
    - Explore uses the gun's auto-aim and auto-fire, so it's stronger than a hand-aiming player.
    - In one Explore run it reached 6 dens and ate 68 creatures in 2:06, at 54 HP, with 3 mutations at level 1 by 2:24.
    - The headless pacing bot skips Explore, because it needs a map.

**Eating and bosses** (Eoin, 2026-12-21)
- **Eating is physical now** (`Data/EatingConfig.asset` on GameConfig `eating`; leave it empty for the old kill = eaten):
  - A kill by the player drops a **morsel**: a tumbling lump of meat in the family's colour (`Sim/MorselSim.cs`, `Render/MorselRenderer.cs`).
  - Any morsel within `slurpRadius` (2.5 m) of the gun's mouth is sucked in and eaten. Only eaten morsels count towards mutations.
  - Each Tongue level adds `slurpRadiusPerTongueLevel` (2.5 m) of reach.
  - Morsels rot after `lifetime` (7 s), blinking for the last 2 s.
  - The tongue's catches are swallowed whole and count straight away (`HordeSim.Kill(swallowed: true)`).
  - The gun gulps when something goes down its throat, not on the kill.
  - A morsel has a `worth`, so an elder's big morsel can count as many.
  - The bots walk to morsels within `BotConfig.morselSeekRadius` (12 m) when they're safe.
- **Bosses: an elder per family.** Each family has one huge elder guarding the heart of one of its territories. In the lore, it's the oldest creature defending its kin. Eating it gives a big jump in that family's mutation. It's built so the dead-gun boss can reuse the same boss system.
  - **Built:** `Config/ElderDef.cs`, listed in `TerritoryConfig.elders` (one per family, 7 in all).
    - Each elder lives in its family's territory furthest from the start (`TerritorySim.ElderIds`). It's calm until woken, like the residents.
    - It's `scale` times bigger (3, frog 3.5) with `healthMultiplier` times the health (40, crab 55). It hits `damageMultiplier` (2.5) times harder and moves at `speedMultiplier` (0.8). Elders never fuse.
    - **Ground slam:** in `slamRange` it stands still for `slamWindup` (0.9 s) while a red ring shows the blast (`slamWarningColor`). Then it slams for `slamDamage` (30) in `slamRadius` (6 m), with a `slamCooldown` of 4 s. Step out of the ring to dodge it.
    - **Boss bar:** the name and a health bar at the top centre, for the nearest awake elder within `elderBarRange` (45 m).
    - **The prize:** the tongue can't grab an elder. Its kill drops one big morsel that lasts `elderLifetime` (30 s). Eating it jumps that family's mutation `levelsGranted` (1) whole levels.
    - Tests: `ElderTests`.

**Pip's hunger** (Eoin, 2026-12-21; from his design doc). The gun is called **Pip**. The stronger Pip grows, the less the scavenger controls him. This serves the villain lore and is how auto-aim and auto-fire arrive.
- **Built:** `Data/HungerConfig.asset` on GameConfig `hunger` (leave it empty for a gun that always obeys). `Sim/HungerSim.cs` keeps the score; `RunSim.ApplyHunger` hands the current stage to the gun and the tongue.
- **Hunger** rises by `perEaten` (0.12) for each creature eaten and `perLevel` (2.5) for each mutation level, up to 100. It never falls.
- **Stages** (start, then what changes):

| Stage | Start | Stronger | Less obedient |
|---|---|---|---|
| Docile | 0 | - | Obeys completely |
| Hungry | 15 | Damage ×1.1, fire rate ×1.05, slurp +0.5 m | Shots bend to a creature within 6° of the crosshair |
| Aggressive | 35 | ×1.2, ×1.15, +1 m, tongue cooldown ×0.9 | With the trigger up, shoots awake creatures within 10 m on his own |
| Feral | 55 | ×1.35, ×1.25, +2 m, ×0.75 | Shoots within 16 m, calm creatures too (wakes dens); takes the player's shot for anything within 5 m |
| Dominant | 78 | ×1.5, ×1.4, +3 m, ×0.6 | Shoots within 22 m; takes the shot for anything within 9 m |

- **HUD:** "Pip" and the stage under the eaten counts, with a meter ticked at each stage. A banner in the stage's colour announces each new stage with its description. Banners now have a dark shadow so they read on red rock.
- **Bot timing** (Explore, auto-aim on, full runs): Hungry about 3:00, Aggressive 5:00, Feral 6:30, Dominant 8:30. A player aiming by hand eats less, so later.
- **Debug:** F12 jumps to the next stage.
- **Not built yet:** Dominant's look (Pip physically wrapping around the scavenger's arm).

**Polish pass** (Eoin, 2026-12-22):
- **The gun grows away from the player.** Everything but the grip now sits under a `Growth` node. `GunController.SetScale` shifts it as the gun scales, so the body's `growthAnchor` point stays put. That point is (-1.8, -1, -1.3) on the chassis box: left of it, to leave room for side parts, and at the bottom and back. The gun grows right, forward and up, never into the chest, and the grip stays in the hand. `maxScale` is now 1.7 (was 2).
- **Spikes sit on the gun.** Each Puffer spike is ray-cast from the body centre onto the real chassis mesh (`SurfaceHit`), leans toward the surface normal, and sinks `SpikeDef.sink` (0.2) of its length into it. Before, they sat on an ellipse fitted to the body's box and floated off the real shape.
- **Venom Sacs lie along the gun's lower flanks** (rotation 0 and 180, 6 cm in toward the body). Before, they stuck straight out sideways.
- **Creatures are animated** (`EnemyFamilyConfig.anim`, a `CreatureAnim`; drawn in `HordeRenderer.Animate`). Horde enemies have no skeletons, so the whole body moves, in shares of the radius so elders match:
  - **Walkers:** a step cycle from real ground speed, with bounce, waddle roll, scuttle twist (crab, beetle), foot-strike squash and forward lean. All of them lean into turns.
  - **Standing:** breathing and looking around, more while calm.
  - **Floaters (jellyfish):** sway and a squeeze-and-relax pulse.
  - **Hoppers (frog):** crouch before take-off, nose up then down through the hop, splat on landing.
  - **Reactions:** a startled jump when a creature wakes, rocking back when hit, frantic shaking while a fuse burns, and an elder rearing back while it winds up a slam.
- **Creatures move their limbs and faces** (Eoin: "the frog should be hopping with its legs", "their eyes and mouths don't do anything"). The enemy FBXs have real skeletons. `Editor/RigBaker.cs` (Assets > Roguelike > Bake Enemy Rigs) cuts each one into a rigid piece per bone, saved as `Art/LivingArsenal/Enemies/<name>_Rig.asset` (a `CreatureRig`), and hooks it to the family's `rig` field. Every vertex in these rigs follows exactly one bone, so the cut is clean. A mouth modelled into the body (frog: "mouth" and "gum" materials) and bodies with no eye bones (bomb, mushroom: "amber") get pieces of their own. `Render/RigDrawer.cs` still draws them instanced and turns each piece about its joint, recognised by bone name. Numbers are in `CreatureAnim` under Limbs, Face and Other parts:
  - **Legs:** walkers step in alternating sets, lifting each foot as it swings forward with a knee bend. Hoppers kick both back legs out behind in the air, reach the front paws for the landing, and fold up to crouch and land.
  - **Eyes:** blink, glance about, squint when hit, go wide on spotting the player.
  - **Mouths:** jaws, muzzles and the frog's gape chatter while hunting and open wide on every bite (`ContactCooldown` restarting). Tongues flick out now and then.
  - **Others:** crab claws rear up and pincers snap, arms swing against the legs, and tentacles wave and trail. Antennae, fuses, caps and flowers sway. The fuse spark flickers. Wings, tails, worm segments, the mimic's lid and the sandworm's drill are ready for the new families.
  - A family with no `rig` falls back to the one-piece baked mesh. Re-run the bake after changing an enemy FBX.
- **Legs drive the movement, and enemies have attacks** (Eoin: "it doesn't look like the legs are actually making the enemy move", "they also have no attack animations"):
  - **Stride-coupled walking:** the walk cycle now advances by distance travelled, not time. Each family's stride is worked out from its leg length and `legSwing`. The planted foot sweeps back at ground speed while the other foot lifts and swings forward, so feet don't slide.
  - **Attack wind-up** (`attackWindup` on the family, in seconds; 0 means an instant hit like before): a creature in touch range stops, faces the player and winds up, then strikes. The hit only lands if the player is still within reach plus `HordeConfig.attackLunge`, so stepping away during the wind-up dodges it. Current wind-ups: frog 0.25, crab 0.4, puffer 0.35, jellyfish 0.3, mushroom 0.35, beetle 0.3, bomb 0.
  - **Attack poses** (`CreatureAnim` > Attacks): the body rears back and squashes during the wind-up, then lunges and pitches forward. Jaws and mouths gape then snap shut, the tongue lashes, pincers open then clamp, claws rise then slam, tentacles curl then whip, and eyes glare then go wide.
- **Mutation levels 2 and 3 add new behaviours** (all numbers are per-level arrays on each mutation config). Tests are in `Tests/EditMode/MutationLevelTests.cs`.
  - **Tongue:** L2 lashes faster and further; L3 has three tongues.
  - **Bomb Sacs:** L2 kills scatter bomblets; L3 makes blasts chain into nearby enemies.
  - **Crab Plates:** L2 grabs an enemy, holds and squeezes it, then drops it; L3 grabs two and throws them, and they hit enemies where they land.
  - **Puffer Spikes:** L2 fires a spine burst on a timer and when surrounded; L3 adds a spinning two-stream barrage.
  - **Shock Tentacle:** L2 stuns enemies the chain hits; L3 adds a lightning storm that strikes enemies around the player.
  - **Spore Cap:** L3 clouds can charm enemies. Charmed enemies fight for the player for a while, then burst.
  - **Venom Sacs:** L2 poisoned kills leave acid puddles; L3 puddles spread poison to enemies nearby.
- **The last five families and their mutations** (2026-12-22). The cap of 12 is now full. Every number is in the family and mutation assets in `Data/`; tests are in `Tests/EditMode/NewFamilyTests.cs`. Debug keys 1 to 5 raise shell, wings, thorns, jaws and plates by one level (wrapping back to 0).
  - **Armoured Snail:** a slow, tough walker (60 HP, takes half damage, 0.5 s wind-up, heavy bite).
    - **Snail Shell:** a shield that soaks hits before health, shown as a faint bubble. L1 is 20 shield that refills only after 12 s without a hit; L2 is 30 that refills after 4 s; L3 is 40, and a bite that hits the shield is thrown back, hurting and hurling the biter.
  - **Razorbird:** flies high (2.8 m) and fast, then dives down to bite when it charges (`diveHeight`, `diveSpeed`).
    - **Razor Wings:** L1 gives a jump in mid-air; L2 adds an extra air dash; L3 lets you hold jump in the air to fly for 2.5 s. Each trip resets on landing.
  - **Cactus Hopper:** a hopper like the frog, slower and tougher.
    - **Cactus Thorns:** bullet hits split into a fan of needles that carry on through the crowd (3, then 4, then 5). L2 needles ricochet once to the nearest other creature, L3 twice, and every 6th shot also fires a fan of 9 needles from the muzzle. Needles are secondary bullets, so they never split again.
  - **Sandworm:** tunnels underground when far from the player and surfaces within 4 m (`burrows`, `surfaceRange`, `burrowTime`, `burrowDepth`). It can't be shot, bitten, blasted or targeted while underground, and sinks out of sight.
    - **Sandworm Jaws:** the gun swallows weakened creatures near the muzzle whole (below 25%, then 35%, then 45% of their health; 1, then 3, then 4 at once) and slurps morsels from further away. L3 adds a vacuum that pulls creatures within 7 m toward the mouth. Elders are never swallowed.
  - **Stone Mimic:** stands still like a rock until the player comes within 6 m or shoots it (`ambushRange`), then charges. Tough and armoured (70 HP, takes 0.6 damage).
    - **Stone Plates:** take 15%, then 20%, then 25% less damage. From L2 bites and blasts no longer knock you back. L3 adds a ground slam when you land hard (falling at 5 m/s or more): 35 damage within 4.5 m, throwing creatures away.
  - **Knockback is new:** bites now shove the player (`HordeConfig.biteKnockback`) and blasts throw them (`blastKnockback`, `blastKnockbackLift`), so Stone Plates' immunity means something.
  - The five creatures use the Living Arsenal models (rigged and animated like the others). Their gun parts are plain shapes for now (stage 1): a shell dome on the stock, two wing blades on the flanks, green spikes, a ring of teeth at the muzzle, and stone slabs on the top and sides.
  - They join the spawner later in the run, each has two dens of residents, and each has an elder.
- **Sound** (Eoin's Living Arsenal Sound Pack 01, 2026-12-22). This brings audio in early, at Eoin's request; HANDOFF had it out of scope for stage 1.
  - The 312 clips are in `Art/LivingArsenal/Audio/`. The pack's README, credits (`Sources.txt`, CC0 sources), clip index and offline browser are in `ArtSource/LivingArsenal_Audio_v1/`. `Editor/LivingArsenalAudioImport.cs` sets the import: effects are mono ADPCM, decompressed on load; ambience and gait loops are stereo Vorbis.
  - `Data/Sound.asset` (`SoundConfig`, on GameConfig > Sound) holds every sound. Each sound is a set of variations with volume, pitch, pitch jitter, 2D or 3D, a minimum gap and a voice cap. The gap and cap stop a horde from turning hits into noise. `Core/GameAudio.cs` plays them from a pool of 32 voices, never the same variation twice in a row.
  - **Footsteps:** one per foot contact from the scavenger's stride (`CharacterAnimator.Footstep`). Walk below 5 m/s, run above. A land sound plays on hard landings, and scuffs on dashes and slides. The surface comes from the name of the collider underfoot matched against each surface's keywords: Sand (the default, and the map's terrain), Stone, Gravel, Wood and Metal. A gear rattle plays on some running steps.
  - **Pip:** shots, swallows when it eats, the tongue going out, latching and retracting, a bite when the jaws swallow, a mutation-gain sting, a hungry or angry noise when the hunger stage changes, and idle chirps (angry ones from hunger stage 3).
  - **World:** flesh or armour hits (armour for families that take reduced damage), ricochets for spines and needles, stone hits on walls, a pop on every death, explosions, lit fuses, elder slam wind-ups, and each family's wind-up (and hop) sound within 22 m. The pack only has frog, crab, bomb, puffer and bug sounds, so the other families reuse them at other pitches. That's all in `Sound.asset` > Creatures.
  - **Mutations:** crab snaps, spine bursts, needle volleys, venom puddles, spore drops, shock bolts, shield hits and breaks, and the ground slam.
  - **Menu:** navigate, confirm, back, pause, run start and run end sounds (`GameMenu.Cue`).
  - **Ambience:** SunGate plays on the menu and in the run. It's silent under the intro, which has its own soundtrack. Grove and Vault are imported for later maps.
  - **Settings:** Sound volume (master) and Ambience volume sliders, saved like the others.
  - Unused for now: the gait loops, Pip's DryFire and Reload, and UI Upgrade, since nothing in the game uses those moments yet.
- **Intro cutscene and main menu** (Eoin's mockup, 2026-12-22):
  - **Intro:** Eoin's `Pip_Splice.mp4` (43 s, 1080p) lives in `Art/Video/` and plays full screen on every launch (`MenuConfig` > Intro). The first press shows "Press again to skip"; a second press within `skipWindow` skips it, so a stray key doesn't. The menu then fades in from black. **Watch intro** on the main menu replays it. `Core/IntroVideo.cs` plays it into a render texture on its own clock, since the run is frozen under the menu.
  - **Menu panel:** a dark purple panel on the right with a curved gold edge and diamond, an eye-and-sun badge, "LIVING" over "ARSENAL", centred buttons with a gold banner on the selected one, and key hints. The art is drawn in code from `MenuConfig` > Main menu panel colours. Fonts are Anton (title) and Poppins SemiBold (text), both OFL, in `Art/Fonts/` with their licences. Pause, settings and run-over keep the old left-aligned layout in the new fonts.
  - **Menu scene:** `MenuStageConfig` (`Data/MenuStage.asset`) builds a scene at the player's spawn from the Living Arsenal environment pack: a path of ruined tiles to a stone gate, an aqueduct of arches on the left, agave, cacti and rocks, and a frog, crab, mushroom, bomb and puffer playing their idle clips and watching. The camera holds an over-the-shoulder shot with a slow drift. Every position, scale and camera value is in the asset. `Core/MenuStage.cs` hides it as a run starts.
  - The scavenger and Pip keep animating on real time while a menu freezes the run (`CharacterAnimator`, `GunController`).
  - The mockup's **Bestiary** button is left out until there's a bestiary to show.
- **Pip's eye has moods** (GunConfig > Eye moods and Crazed eyes):
  - Blinks, and quick glances about.
  - Winces when the scavenger is hit (`GunController.Flinch`). Pops wide on a level-up (`Startle`).
  - **Crazed** (0 to 1, from hunger; from total mutation levels without hunger): the eyes grow bigger and mismatched, twitch, dart wider and more often and stop looking the same way, blinks become nervous flutters, and the amber flushes toward red and glows.
  - The pupil is part of the eye mesh, so it can't shrink on its own. A pinprick pupil needs a model change.

## 3. Content cap and scope guard

The design must not sprawl. Rules:
- **12 enemy families maximum, one mutation each, three levels per mutation.** Eoin raised this from 8 on 2026-12-21, adopting his "living gun mutation system" design (full text in `docs/V2_IDEAS.md`):
  - All 12 are built: Frog (Tongue), Walking Bomb (Bomb Sacs), Armoured Crab (Crab Plates), Pufferbeast (Puffer Spikes), Shock Jellyfish (Shock Tentacle), Mushroom Crawler (Spore Cap), Acid Beetle (Venom Sacs), Armoured Snail (Snail Shell), Razorbird (Razor Wings), Cactus Hopper (Cactus Thorns), Sandworm (Sandworm Jaws), Stone Mimic (Stone Plates). The cap is full.
  - Each level adds a new behaviour from the design, not just bigger numbers (for example the Tongue: one tongue, then longer and faster, then three tongues).
  - The 10 rare creatures (Vampire Bat, Chameleon and so on) stay in V2.
  - Adopted from the same design: Pip's hunger (section 2). Not adopted: the eating rules (eat below 20% health, 6-mutation cap, healing on eating).
- About **12 hand-made special combos**. Everything else comes from effects stacking naturally.
- **Single-player is the main mode.** Eoin decided on 2026-12-21 that co-op will exist in other, secondary modes. Co-op is not part of stages 1-3; its details are parked in `docs/V2_IDEAS.md`. Don't build anything that only matters for co-op until Eoin says so.
- Any new idea that isn't on this page goes in `docs/V2_IDEAS.md`, not into the game. Ask Eoin before changing anything in this section.
- **All tunable numbers live in data** (ScriptableObjects or JSON), never hard-coded. Balancing must never require editing code.

## 4. What the concept art establishes

| File | What it shows |
|---|---|
| `horde-key-art.png` | Main gameplay target: third-person camera behind and above the hero, hundreds of enemies, desert ruins at golden hour. The three confirmed horde enemies: **green frogs, walking bombs with lit fuses, purple-shelled crabs**. |
| `gun-growth-stages.png` | The gun's growth from small plain gun to giant creature: tongue, then orange glowing sacs, then crab armour and claws. |
| `gun-family-sheet.png` | 8 gun variants, which suggest the 8 families: frog/tongue, crab, bone scope, pufferfish, insect wings, octopus tentacles, mushroom spores, many-mouthed gatling. |
| `character-lineup.png` | 6 playable characters, each holding a starter gun from one family: scavenger (frog), mechanic (crab), scope/bone, heavy (pufferfish), insect hood, medic (octopus). |
| `dead-gun-boss.png` | The dead-gun boss: the giant gun walking on crab legs with the old hero dangling from it, facing a new hero. |

Visual rules taken from the art:
- **Shared gun body:** rusty riveted brown barrel, glowing ammo window, wrapped grip. Every mutation is a separate part that **snaps onto set attachment points** on this body. Build the gun as a base plus sockets from day one.
- **Yellow slit eyes** on guns and creatures are the signature detail.
- Palette: warm sand-orange ground, purple-pink sky, teal agave plants, rust-brown metal, glowing orange ammo.
- Chunky stylised low-poly shapes, but with soft painted gradients, bevelled edges and surface wear. Needs a custom toon-style URP shader with soft shading and rim light, not flat unlit colour.
- Capes and scarves need a few extra bones with simple wobble physics so the characters don't look stiff.

**Settled 2026-12-21:** the families and their mutations now come from Eoin's design doc (section 3).

*Update 2026-12-21:* Eoin approved four more families, using Living Arsenal models. That makes 7 of the 8 allowed:
| Family | Mutation | What the mutation does |
|---|---|---|
| Pufferbeast | Puffer Spikes | Bullet hits burst into a ring of spines |
| Shock Jellyfish | Shock Tentacle | Lightning hits an enemy, then chains between nearby enemies |
| Mushroom Crawler | Spore Cap | Drops damaging spore clouds behind the player |
| Acid Beetle | Venom Sacs | Bullet hits poison enemies over time |

He also asked for game feel work: hit sparks, death bursts, screen shake and a hurt flash. Stage 1 playtesting waits until he has time.

*Built 2026-12-21:* all four are in the game with their mutations. They are optional fields in GameConfig, and their debug keys are F7 to F10. The spawner phases them in over the run. Jellyfish use a new **Float** movement type (hover plus bob), and beetles **charge** when close (`chargeRange`, `chargeSpeedMultiplier` on the family). Spines are "secondary" bullets, so they never make more spines or bomb blasts. Poison and spore damage don't flash the enemy. Game feel is built too, with every number in `FeelConfig`: hit sparks, death shards, screen shake (on hurt and explosions), hurt flash, dash FOV kick and a gun "gulp" when it eats. Damage numbers were left out as likely noise.

*Living Arsenal v0.4 (2026-12-21):* this master pack replaces v0.1. Its FBX files overwrote v0.1 in `Assets/Game/Art/LivingArsenal/`, keeping the .meta files so references held. Living_Gun_Stage3/4/5 are new in `Weapons/`. The Blender files, references, Stage 5 module FBX files and manifest are in `ArtSource/LivingArsenal_v0.4/`. All six regular enemies were rebaked from v0.4 at their old on-screen sizes. The crab, gun and player stay on the Flagship v0.2 models: side by side, Flagship was as good or better, and its gun is already rigged for the tongue. Gun module lookup now ignores Blender ".005"-style suffixes, so the v0.4 stage guns can be dropped in later.

*Pacing pass (2026-12-21):* Eoin hadn't playtested yet, so pacing was tuned with a bot.
- **Structure:** all gameplay now runs in plain C# `RunSim` (`Scripts/Sim/RunSim.cs`). `RunController` only feeds it the player and gun positions and draws the results. The gun's firing moved to `GunSim`, and `PlayerHealth` is plain C#.
- **Pacing bot:** lives in `Scripts/Bot/`; run it from the menu **Roguelike > Run Pacing Bot**. It plays 7 runs each of Idle, Casual and Kite headless in about 6 seconds and writes `docs/PACING_REPORT.md`. Its settings are in `Data/BotConfig.asset`. **F11** hands the live player to the same bot (Kite, then Casual, then off), so a run can be watched hands-off.
- **Before tuning:** a careful bot never got hit and maxed every mutation by 3:45.
- **Changes:**
  - Level 1 thresholds stay low; levels 2 and 3 are pushed out.
  - The spawn ramp runs over 10 minutes and ends at 10 spawns per second.
  - New enemy health ramp to 5× on a squared curve (`healthMultiplierEnd`, `healthRampPower` in SpawnerConfig).
  - Base fire interval went from 0.3 s to 0.25 s.
  - Gun growth is 0.06 per level, capped at 2× (`maxScale`). At 0.12 per level, 21 levels made the gun cover the player.
- **Result:** Casual dies at about 6 min, Kite at about 8.5 min. The first mutation comes at about 0:40, the rarer families reach level 1 between 1:50 and 2:20, and level 3s land between 4 and 8 min. These are bot numbers and need checking against a real playtest.

*Visuals pass (2026-12-21):* Eoin asked for a look pass ahead of stage 4, aimed at `horde-key-art.png`. Every number is in `Data/VisualConfig.asset` (optional on GameConfig; without it the old checker arena comes back).
- **Toon shader** `Shaders/Toon.shader`: a soft two-tone sun ramp with a purple-tinted shadow side, sky ambient, a rim light, emission for "glow" materials, and world-space noise for the sand. `MaterialFactory.Convert` swaps every imported model (player, gun, horde, mutation parts, scenery) onto it at runtime. The source materials aren't touched. Untick **Use Toon** to compare against plain URP Lit.
- **Sky** `Shaders/SkyGradient.shader`: lavender overhead to a peach horizon, with a sun glow. Fog and ambient take their colours from the sky.
- **Arena dressing** (`Core/LookBuilder.cs`):
  - One sand slab out to the horizon.
  - The cube walls keep their colliders but are hidden behind a stone boundary built from the V4 environment kit.
  - Scenery in four bands from a fixed seed: pebbles and floor tiles inside, rocks, agaves, cacti and urns just outside, arches and pillars further out, and giant silhouettes on the horizon.
  - Scenery colliders are removed, so the arena itself is unchanged.
  - `sceneryColorSwaps` retints the kit's pale stone to terracotta, for scenery only.
  - Scenery within 7 m of the camera dithers away (`sceneryNearFade`), so walls never hide the player.
- **Post-processing:** a runtime volume with Neutral tonemapping, bloom, colour grading and a vignette, plus SMAA.
- **Cost:** about 4.8 ms a frame in the editor in a 4-minute fight. 38/38 tests still pass.
- **Not done:** the frog's source material is a yellow-lime (BFCD24), so frogs read more yellow than the key art's green. That's for the art pass.

*Cartoon pass and chase camera (2026-12-21):* Eoin's feedback on the first pass: the arena is flat and nothing like the concepts, and the camera is too top-down. He wants a very cartoony look and a third-person camera at the concept's angle. He also wants movement that feels great with a high skill ceiling; that's still to be designed.
- **Camera:** a low chase view, 5.5 m back at 12°. Mouse Y and the right stick now tilt it between -5° and 50° (`minPitch`, `maxPitch`, `invertY` in CameraConfig). It never dips below the sand.
- **Cel shading:** hard two-tone bands with hard shadow edges, a crisp cartoon highlight on characters, enemies and the gun (never on scenery), and a hard rim band.
- **Ink outlines:** `Shaders/Outline.shader` runs as the "Toon Outline" Full Screen Pass feature on PC_Renderer and Mobile_Renderer. Lines come from depth (silhouettes) and normals (creases), are tinted by the colour under them and fade with distance. All the settings are in VisualConfig's Outlines section. With toon shading off, the strength is 0, so nothing is drawn.
- **Scenery fade:** the near-camera fade is now 3 m to suit the closer camera.
- **Gun:** now Living Gun V5 (`Art/LivingArsenal/Gun_v0.5/Living_Gun_Stage5.fbx`, sources in `ArtSource/Living_Gun_v0.5/`). The chassis, eye, jaws and teal tail always show; the sheet's base frog-mouth gun has the tail.
  - Mutations switch on built-in meshes: Tongue → `Tongue_Mesh`, Bomb Sacs → `BombSacs_Mesh` (the glowing honey sacs), Crab Plates → `CrabLegs_Mesh`.
  - The other mutations still attach their socket parts.
  - The Flagship gun's Shell and Claws entries were replaced, because V5 has crab legs instead.

*Movement, animation and gun pass (2026-12-21):*
- **Movement** (Eoin's pick: slide, slide cancels and chaining, slide with momentum):
  - The rules are in plain C# `Player/PlayerMotor.cs`, with 9 EditMode tests. `PlayerController` just feeds it input.
  - **Slide** is on Left Ctrl, C or the gamepad's west button. It starts from a run (at least `slideMinSpeed`) or out of a dash. It gets a speed boost on a cooldown, so spamming it doesn't stack speed, then slowly loses speed and can be steered a little.
  - **Cancels:** jump out of a slide (keeps its speed), dash out of a slide, slide out of a dash (capped at `slideMaxSpeed`), slide again to stand up.
  - **Momentum:** speed above run speed bleeds off gradually, slowly on the ground and very slowly in the air. A slide pressed just before landing is buffered.
  - All the numbers are in PlayerConfig's Slide and Momentum sections.
- **Animation** (`Player/CharacterAnimator.cs`, numbers in `Data/CharacterAnimConfig.asset`): the Animator clips are switched off and replaced by procedural cartoon animation:
  - A bouncy hop-run with squash and stretch on a spring, leaning into speed and turns.
  - Leg tuck in the air, a stretch on take-off, a squash on landing scaled by fall speed, a scissor stretch for the dash and a lean-back slide pose.
  - A flapping scarf, and a head that nods and looks towards the aim.
  - The torso twists towards the aim, up to 75°. The gun is carried in front of the torso, riding the bob and swinging on a spring. Two-bone IK puts the right hand on `Socket_Grip` and the left hand on the side of the gun.
- **Tongue fix:** the V5 tongue bone's +Y points backwards, so the old "stretch along Y" code shot the tongue out of the back of the gun and stretched it to absurd lengths. The rig now finds the tongue's real direction and base from its vertices and stretches it from an aim pivot at the base. It works for any rig, and the tongue wiggles a little while it's out.
- **Gun look:** `modelColorSwaps` in VisualConfig gives the gun and player a warmer, more saturated palette: warm brown wood, bright teal, hot pink tongue, crimson mouth. Gun scale is now 0.32, the "honey" sacs glow, and outlines are 2 px.
- **Debug:** `PlayerController.InputOverride` lets tests and debug scripts drive the player.

*Look, living mouth and waiting tongue (2026-12-21):* Eoin said the game looked harsh and pixely next to the concept, the sprint animation was too fast, and the gun's mouth was static.
- **Why it looked harsh:**
  - **Fog was per vertex.** The ground is one ~860 m slab, so its far corners' full fog was smeared over the whole floor. Even the sand at your feet was washed out, with a seam. `Toon.shader` now does fog per pixel.
  - **The rim light lit the ground.** On a big flat surface, a hard rim band lights everything past one view angle, which drew a sharp ellipse across the floor. Ground and scenery now use `sceneryRimStrength` (0).
  - **Light levels:** sun plus sky ambient pushed lit surfaces past 1.0, so tonemapping bleached them. The sun is now 1.05 and ambient 0.5.
  - **Edges and shading:**
    - 4× MSAA is on, alongside SMAA.
    - Outlines are softer, lighter and warmer (strength 0.55), since the concept has hardly any ink lines.
    - Cel bands are softer (`shadeSoftness` 0.2).
    - The toon shader takes SSAO.
    - Shadow maps are 4096.
  - The chase camera is closer (distance 4.3, pivot 1.7), so the character is bigger in frame, as in the concept.
  - Also check the Game view: scale 1x at 1080p or higher. A zoomed or small Game view looks pixely whatever the settings.
- **Sprint cadence:** the stride is now 2.6 m, and `maxStrideRate` (2.3 strides/s) caps the legs at dash and momentum speeds.
- **Living mouth** (GunConfig > Mouth animation; `GunSim.Fired` drives the spit):
  - **Spit:** each shot flicks the jaw open on a spring, and the gun jolts back and squashes.
  - **Tongue strike:** the jaw gapes while the tongue flies out, and the gun lurches forward when the tongue sticks. The tongue thins as it stretches.
  - **Swallow:** a gulp chomps the jaw 3 times, tips the gun's head back and squints its eyes. The eyes widen while the tongue is out.
  - `maxJaw` stops stacked shots and chomps from tearing the mesh.
- **Waiting tongue** (GunConfig > Waiting tongue):
  - Once you own Tongue, it hangs out of the mouth instead of hiding until a strike.
  - It drifts on a slow spring and trails the mouth's movement: it streams back when you run, swings out on turns, droops on a jump and floats up when you fall.
  - It gets longer with each Tongue level, and grows back out after each strike.
- **No more gun through the body:** past the 75° twist limit, the hips turn to follow the aim (`twistSpeed` is now the hip turn speed). The gun always sits in front of the torso, and moving backwards relative to the hips plays the run cycle backwards (a backpedal).

*Living Arsenal 0.6 and the concept hold (2026-12-21):*
- **Pack 0.6:**
  - All 51 FBX files were copied over the old ones in `Assets/Game/Art/LivingArsenal/`, keeping their `.meta` files, GUIDs and import settings. Stage 5 also replaced `Gun_v0.5/Living_Gun_Stage5.fbx`, the one in use.
  - Blender files, scripts, previews, references, README and manifest are in `ArtSource/LivingArsenal_0.6/`. The pack's standalone gun modules are in `ArtSource/LivingArsenal_0.6/FBX/Modules/`; they're unused, because the game uses the single-skeleton Stage 5.
  - The player is now 0.6 `Characters/Scavenger.fbx`: the same skeleton and size as the Flagship Refined one, with the concept's yellow scarf.
  - All 7 horde enemies were re-baked from 0.6, at their old on-screen sizes. The crab moved to 0.6 `Enemies/Armoured_Crab.fbx` (6,040 tris; it still needs an LOD before stage 2).
  - Material names are unchanged, so `modelColorSwaps` still applies.
- **Held like the concept** (the "running away, gun out to the right" image):
  - The right hand is at `holdOffset` (0.47, 0.9, 0.3), level with the shoulder.
  - `GunConfig.bodyOffsetFromHand` slides the gun body to the right of and above the hand, so the hand holds its lower-left side.
  - The gun scales about the hand, so growth from mutations and gulps pushes it outwards, never into the player. At growth 1.33, the gun's nearest point was 2 cm inside the hand line, clear of the torso.
  - The model scale is 0.24, so the gun is about the size of the head and shoulders, as in the concept.
- **Hard no-clip rule:** the hips are never more than `maxTwist` from the aim, even when the aim swings faster than the hips turn, so the gun always sits in the same place relative to the torso.
- **Free arm:** `supportHandOnGun` is off. The other arm hangs at its side and swings with the run (`freeArmSwing`, `freeArmSpread`, `freeArmElbow`), flings up in the air and back on a dash.
- **Waiting tongue to match the concept:** it's thicker (4.5), longer (7.5× rest length, +1 per level), sticks straight out (droop 2°) and curls, with the mouth open 0.6.

*Sunfall map (2026-12-21):* Eoin asked for the Sunfall Trails map to be ported in and to look good, then swapped it for the **Sunfall Afterglow** edition and asked for high-quality lighting close to its Blender render, a bit more cartoony and vibrant.
- **Files:** `Art/Maps/Sunfall/` holds the Afterglow `Sunfall.fbx`, `SolidProps.fbx` and `Sand.png`. The README, the pack's editor tools (`Tools/Sunfall` menus) and its Built-in shaders are in `ArtSource/SunfallAfterglow/`. They aren't used, because the game builds the map at runtime. `Editor/MapImport.cs` sets import settings for anything new in `Art/Maps/`: scale 1, no colliders, readable meshes and 4096 textures.
- **`Data/SunfallMap.asset` (MapConfig), set on GameConfig.map:** with a map set, the flat arena, its walls and its scenery aren't built. `Core/MapBuilder.cs` spawns the models and adds mesh colliders by name prefix (`Terrain_`, `Cliffs_`, `Monuments_`, `Ruins_`, `Paving_`, `Solid_`). It hides the `Solid_` proxies and makes only `Garden_`/`Wilds_` dither near the camera. The player starts at `Trailhead`, facing `Sun Gate`. Building takes about 1 s. The map outlives restarts and is reused.
- **Enemies walk the map** (`Sim/GroundMap.cs`, plain C#):
  - The build samples a 1.5 m grid and keeps the lowest flat-enough cell with room to stand. "Inside a rock" is found by an upward back-face ray, because mesh colliders don't report a capsule fully inside them.
  - Only cells connected to the Trailhead by steps of `maxStep` (1 m) or less count, so nothing spawns on a mesa top. `maxSlope` is 45°, because low-poly ground has steep little facets.
  - Enemies follow the ground height, slide along walls, and spawn only on walkable cells.
  - They path around rocks with `Sim/FlowField.cs`: Dijkstra over a 60 m window around the player, rebuilt every 0.25 s (HordeConfig > Pathfinding). Bullets stop at the ground.
- **Camera:** it sweeps a 0.3 m ball from the head and pulls in in front of walls, then eases back out (CameraConfig > Collision). Characters dither away within `modelNearFade` (1.2 m) so a squeezed camera never fills the screen with the hood. Scenery fade is now 4.5 m, so plants between the camera and the player dissolve.
- **Look:** MapConfig.look points at `Data/SunfallLook.asset`, a copy of VisualConfig, so the old arena look is untouched.
  - MapConfig sets the pack's palette: the sun from the upper right (1, −0.56, 0.48), colour (1, .88, .72); a lavender-to-rose sky; lavender, mauve and brown trilight ambient; peach fog.
  - The post stack gains split toning (lavender shadows, peach highlights) and white balance (−6 temperature, +14 tint).
  - Settings: exposure +0.38, contrast 2, saturation 0, ambient 0.85. The sand gets a slight cool tint via `sceneryColorSwaps`.
  - Outlines stay on for the cartoon feel.
- **Project-wide render changes:**
  - Shadows reach 140 m with 4 cascades split 5/16/40%, so cliffs throw long shadows across the canyon.
  - Colour grading is HDR.
  - SSAO is wider and stronger (radius 0.9, intensity 0.9), for the render's soft contact shading.
- **Known gaps:**
  - ~~The F11 autopilot bot still steers by the old square arena, so it walks into walls on the map.~~ Fixed: see the follow-ups in section 2.
  - Shaded canyon floors are flatter than in the render.
  - There are no drifting dust motes yet (the pack has a Built-in version that would need porting).
  - Frame time hasn't been profiled on the GTX 1080 (the editor ran about 250 fps here).

*Menus and the launcher (2026-12-21):* Eoin is sharing builds with friends through his ClashPoint launcher, so he asked for a build-ready pass and a main menu. Menus were out of scope for stage 1; this is Eoin's call.
- **Publishing:**
  - The repo `Eoinknd16/RogueLike` is public. The launcher's catalog (`Eoinknd16/ClashPointLauncher`, `catalog.json`) has a `roguelike` entry. It downloads `RogueLike-*-win64.zip` from this repo's latest release and runs `RogueLike.exe`.
  - `tools/publish-build.ps1 -Build <folder> -Version 0.1.1` zips a Windows build (without Unity's debug folders), adds a `.sha256`, and creates release `v<version>` marked latest.
  - **The window (2026-12-23)** is `Core/GameDisplay.cs`'s to look after, not Unity's: fullscreen is always the monitor's own resolution, and it's the default. Unity remembers whatever size a build last ran at, on every later launch, so never start one with `-screen-width` on a PC somebody plays on. Fullscreen came out blurry in v0.2.0 because of it. Text drawn in a box of exactly its own measured size must not wrap: the menu's title lost its last letter in v0.2.0 and v0.2.1 that way, and only at some resolutions.
  - Every publish needs a new version: the launcher offers Update when the newest tag differs from the installed one. Keep Player Settings > Version in step; the menu shows it.
- **`Core/GameMenu.cs`** (IMGUI, like the HUD; `Data/MenuConfig.asset` on GameConfig `menu`; leave it empty for the old straight-into-the-run behaviour):
  - **Main menu:** title, Play, Settings, Quit. The world is built and frozen behind it, and the camera slowly circles the scavenger (`orbit*`).
  - **Pause:** Esc or Start. Resume, Restart run, Settings, Main menu, Quit to desktop.
  - **Settings** (`Core/GameSettings.cs`, saved in PlayerPrefs): mouse and controller sensitivity (multiples of CameraConfig's values), invert Y, fullscreen.
  - **Run over:** `deathScreenDelay` (1.6 s) after dying, it shows time survived, best time, kills, eaten, elders slain and the mutations grown. Then Try again (or R), Main menu, Quit.
  - Mouse, keyboard (arrows/WASD, Enter/Space, Esc/Backspace) and gamepad (stick/d-pad, A, B, Start) all work.
- **While a menu is up:** time is frozen (except the run-over screen, where the creatures carry on). `GameInput.Blocked` makes every gameplay input read as idle, and it only lifts the frame after a menu closes, so the click on Play doesn't fire the gun. The HUD and debug overlay are hidden.
- **R** no longer restarts mid-run, only on the run-over screen.
- **Debug keys** (F1 to F11) only work in the editor and development builds (`GameInput.DebugAllowed`).
- `RunSim` counts `Kills` and `EldersSlain`.
- **The tongue is always out** (Eoin, 2026-12-21): it's part of the creature, as in every concept image. `GunConfig.tongueAlwaysOut` keeps the Tongue_Mesh module showing and the waiting tongue hanging from the start of a run, at `lollStretchLocked` (5). Eating 15 frogs unlocks the Tongue mutation: the lash starts grabbing enemies and the tongue grows to `lollStretch` (7.5), plus 1 per level.
- **Builds:** Graphics Settings > Instancing Variants is Keep All. Enemies, morsels and effects are drawn instanced with materials made at runtime, so "Strip Unused" removed their shader variants and they were invisible in builds. The gun's idle clip now runs through a hand-evaluated PlayableGraph, since `AnimationClip.SampleAnimation` only works in the editor.

*Gun held by a grip underneath (2026-12-21):* Eoin saw the gun floating beside the hand with no handle. A first fix hung it from the arch on top like a carried case, and Eoin rejected that: the concepts hold it by a grip under the body.
- **Cause:** the Stage 5 gun has no grip mesh. It only has a `Socket_Grip` marker under the back of the chassis.
- **The grip:** `GunConfig.grip` is a list of shapes built under the body: a dark leather capsule with three tan wraps, tilted 15° like a pistol grip. Offsets are from the hand, in gun space, so it grows with the gun.
- **The hold now:**
  - `bodyOffsetFromHand` is (0, 0.115, 0). It lifts the body so `Socket_Grip` is 11.5 cm above the fist, and the gun rides on top of the hand.
  - `holdOffset` is (0.42, 0.85, 0.3): the hand is at chest height, out to the right.
- **The hand never lets go:** the arm is about 0.43 m long. When the hips lag a fast aim swing, the hold point can be out of reach. `CharacterAnimator.SolveArms` pulls the gun to the farthest point the hand can reach. The hand-to-grip gap measured 0.000.
- **Sockets follow the body:** a socket with no `Socket_<name>` marker in the model is now placed from the centre of the body mesh (`GunConfig.bodyMesh`, "Chassis"), not from the hand. Before this, moving the body left parts like the Venom Sacs floating behind the gun.
- **Venom Sacs** are now two racks, one on each lower flank (`Left` and `Right` sockets; see the 2026-12-22 polish pass for their orientation).
- **Puffer Spikes** used the whole Pufferbeast enemy model as its part, so a pufferfish floated over the gun. It's now a coat of spikes made in code (`MutationPart.spikes`, a `SpikeDef`):
  - 26 pale orange cones stand out of the body, kept off the mouth (`maxForward`) and off the underside where the hand is (`minUp`).
  - The art pack has no puffer-spikes gun part; a real model can replace this later.

*Ancient atmosphere pass (2026-12-21):* Eoin wants the map to feel ancient, atmospheric and detailed, and hates how flat some surfaces look. All of this is procedural and set from VisualConfig. Every new value defaults to 0, so the old arena look is unchanged, and the numbers below are `SunfallLook`'s.
- **Less flat:**
  - `sceneryLitGradient` (0.35) and `modelLitGradient` (0.15) shade faces by their angle to the sun inside each toon band, so faceted rock reads as form.
  - `groundWeathering` (0.35) adds mottling to the sand.
  - `sandRipples` (0.7, 0.7 m spacing) adds wind ripple crests on flat sand. They fade out where they'd shimmer.
- **Ancient stone** (solid, untextured scenery only: ruins, cliffs, monuments and paving, not plants), all in world space:
  - `weathering` (0.6, scale 0.45/m): mottled patches and grain.
  - `strata` (0.85, 1.4 m): uneven sediment bands in patches on steep faces.
  - `settledDust` (0.7): sand on upward faces.
  - `grime` (0.35): darker undersides of arches and overhangs.
  - `cracks` (0.8): thin hand-drawn crack lines in patches.
- **Atmosphere:**
  - **Height haze:** global `_HeightFog`, thick on the canyon floor and thinning upwards (density 0.008, base −4 m, falloff 0.09, max 45%).
  - **Clouds:** procedural, crisp-edged and drifting, lit on the sun side (`cloudCoverage` 0.42).
  - **Dust motes:** 360 particles in a world-space box that follows the camera (`motes*`, URP Particles/Unlit, soft dot texture made at runtime).
- **Grading:** contrast 8, saturation 8, exposure +0.3, a little punchier than the first Afterglow tune.
- **Perf:** the editor ran at about 225 fps with everything on (it was about 250 before).
- **Next ideas:** wind sway on plants and hanging vines. The map's plants are merged chunks, so this needs per-vertex height data from the Blender export, or a sway mask painted in vertex colour.

*Gun and mutation feel (2026-12-21):* this pass makes each mutation read on the gun. Before it, levels 2 and 3 only changed the gun's overall size, and an unlock was just a HUD banner.
- **Living parts** (GunController, set per part in each mutation's `parts` list):
  - Every part rides a size spring (GunConfig `partStiffness` 170, `partDamping` 9).
  - `growthPerLevel` makes a part bigger at each level after it appears: 0.25 for the sacs, 0.15 for the crab legs and 0.2 for the rest.
  - `motion` sets how the part moves on its own:
    - Bomb and venom sacs breathe (`pulse`).
    - The tentacle and crab legs sway.
    - Puffer spikes bristle on each shot (`fireKick`).
    - Crab legs, the tentacle and the spore cap flinch when their mutation acts: a claw snap, a bolt, a spore drop (`actionKick`).
  - The built-in modules (BombSacs_Mesh, CrabLegs_Mesh) are skinned to the shared gun rig, so their motion goes on the bones named in `bones` (BombSacs, CrabUpper_*). A socket part moves its whole root.
- **Unlock moment** (RunController.OnMutationLevelChanged, FeelConfig "Mutation unlock"):
  - A new part grows in from nothing and overshoots. An existing part dips to `partLevelUpDip` (0.55) and springs past its new size.
  - The gun gulps hard (0.35, 0.45 s) and chomps.
  - A burst and 16 shards in the family's colour come off the part.
  - The camera shakes (0.35) and the FOV kicks (+5).
  - Slow-mo: 0.3× for 0.5 real seconds, easing back over the second half.
  - The unlock only fires when a level goes up, never on the first build or when a level drops (debug).

## 5. Build order

| Stage | What gets built | Move on when |
|---|---|---|
| **1. Toy** | Plain shapes only. Movement, auto-fire, 3 enemy families, eating and 3 mutations, flat arena. | Moving and eating is fun with no menus or upgrades. |
| **2. Horde test** | Performance work. | 500+ enemies hold 60fps on the GTX 1080 PC. |
| **3. One full run** | About 10 weapons/mutations, 20 items, 5 enemy families, 1 boss, balance bot. | Friends ask for another go. |
| **4. Steam page and demo** | Real art for the first map, trailer, store page, demo. | Strangers finish runs. |
| **5. Content** | 3 maps, 6 characters, achievements, cloud saves, Steam Deck. | The content list is done. Nothing gets added. |

**Steam timing:** aim for **Steam Next Fest, October 2027** (a game can only enter Next Fest once). The February 2027 edition is cancelled. The June 2027 registration deadline is 25 April, which is too tight. The store page goes up during stage 4 so wishlists build for months.

## 6. Stage 1 spec (start here)

Use primitives (capsules, cubes, spheres) with flat colours. **No art assets.**

*Update 2026-12-21:* Eoin is making models in Blender now and wants them in the game early. Every visual has an optional model slot; when the slot is empty, the primitives are used:
- **Enemies** (`EnemyFamilyConfig > Model`): drawn GPU-instanced. Right-click the FBX and pick **Roguelike > Bake Model For Instancing**, then assign the `_Baked` mesh and its materials.
- **Player, gun body, mutation parts** (`Model` on PlayerConfig, GunConfig and each mutation part): drag the FBX in directly. In the gun model, empties named `Socket_<name>` move the matching socket.
- Source `.blend` files go in `ArtSource/`, outside `Assets/`.
- **Living Arsenal pack v0.1** (Eoin's, 2026-12-21): FBX in `Assets/Game/Art/LivingArsenal/`, Blender files, previews, scripts and its README in `ArtSource/LivingArsenal/`. Import rules are in `Assets/Game/Editor/LivingArsenalImport.cs` (Generic rigs, Idle and Move loop). In use: Frog_Enemy, Walking_Bomb, Armoured_Crab, Scavenger (player, with `Assets/Game/Art/Characters/Player.controller`), Starter_Gun, and the Tongue, Bomb Sacs, Carapace and Crab Claw mutations. Gun sockets are named to match the pack: Muzzle, Top, Left, Right, Stock, plus Underside from data.
- **Flagship upgrade v0.2** (2026-12-21): FBX in `Assets/Game/Art/LivingArsenal/Flagship/`, everything else in `ArtSource/Flagship/`. In use: Scavenger_Refined (player), Armoured_Crab_Refined (crab, 4,808 tris, over the horde budget; needs an LOD before stage 2), and Living_Gun_Refined. The Living Gun's base is Chassis + Eye. Mutations switch its other modules on through **Body Module** on each mutation part: Tongue → Jaw_Mesh + Tongue_Mesh, Bomb Sacs → BombSacs_Mesh, Crab Plates → Shell_Mesh (level 1), Claws_Mesh (level 2). The gun's `Socket_Grip` is lined up with the hold offset automatically.
- **Gun rig** (GunConfig > Rig): the gun plays its Idle clip. While the tongue is out, the jaw bones swing open and the Tongue bone is aimed and stretched to the tongue tip in code, so it reaches any distance; the pack's fixed-length Attack clip isn't used. The tongue shoots out at `lashSpeed` (Tongue data) before it grabs.
- **Performance:** Eoin decided on 2026-12-21 not to hold back on detail for low-spec machines for now. A performance pass with lower-quality versions comes later, if any machine struggles.

**Player**
- Third-person character with the camera behind and above, matching the angle in `horde-key-art.png`.
- Move, dash with a cooldown, and jump.
- New Input System. **Keyboard/mouse and gamepad both work from the start.**
- Health, death, and a restart key.

**Gun**
- ~~Fires automatically at the nearest enemy in range. The player never aims the base gun.~~ *Changed 2026-12-21: the player aims and fires by hand. Auto-aim and auto-fire are later upgrades (see section 2).*
- Built as a **base body with named attachment sockets**. Mutations attach a visible primitive part to a socket.
- The gun scales up slightly with each mutation, so growth is visible.

**Enemies (3 families)**
- **Frog** (green): hops toward the player.
- **Bomb** (dark round body, lit fuse): walks to the player and explodes near them.
- **Crab** (purple/red): slower, tougher, armoured.
- A spawner that ramps up over time and spawns around the player, out of view.
- Use object pooling from the start. No Rigidbody per enemy. Simple steering with separation so enemies don't stack into one blob.

**Eating and mutations**
- Each kill adds to that family's eaten count. Show counts on screen.
- Thresholds unlock the mutation, with further thresholds giving levels 2 and 3. Values live in data.
- **Tongue** (frog): every few seconds, lashes out, yanks an enemy to the gun and eats it instantly.
- **Bomb sacs** (bomb): bullets explode in a small area.
- **Crab plates** (crab): damage reduction, plus claws that hit enemies that touch the player.
- One combo to prove combos work: **tongue + bomb sacs** = yanked enemies detonate at the gun's mouth, damaging everything nearby.

**Debug overlay** (toggle with F1)
- FPS, active enemy count, eaten counts per family, active mutations.
- Keys to spawn 100 enemies, grant each mutation, and toggle invincibility.

**Out of scope for stage 1:** level-up card menus, items, meta progression, the dead-gun boss, art, audio, menus, saves and Steam.

**Done when** Eoin can play a 5-minute session, the gun visibly changes, and he finds himself chasing a specific enemy type to unlock a mutation.

## 7. Technical direction

- Keep the gameplay simulation (spawning, movement, damage, eating, mutation logic) separate from rendering and MonoBehaviours where reasonable. The **balance bot** in stage 3 needs to run hundreds of runs headless and fast through Unity's batch mode, and flag items or mutations that are broken or useless.
- Plan for horde scale: pooled enemies, a spatial hash or grid for neighbour and target queries, and no per-enemy physics. Jobs/Burst and GPU instancing are expected in stage 2, so don't design anything that blocks them.
- Horde enemies won't use skinned skeletons. They animate with shader or transform wobble, hops and squash and stretch.
- Folder layout: `Assets/Game/Scripts`, `Assets/Game/Data`, `Assets/Game/Prefabs`, `Assets/Game/Scenes`, `Assets/Game/Editor`.
- Add Unity Test Framework edit-mode tests for the eating, threshold and combo logic.
- **Unity's batch mode can't open the project while the editor has it open.** Ask Eoin to close the editor before running command-line builds or tests, or work file-only while it's open.

## 8. Art pipeline (stage 4, not now)

Recorded so it's not lost:
1. Generate a clean four-view model sheet per asset from the concept art (GPT image generation), in an orthographic neutral pose.
2. Convert to 3D with **Tripo or Meshy on a paid plan**. Free-tier output has attribution or ownership limits.
3. **Don't use downloadable Hunyuan3D weights.** The licence excludes the EU, and Eoin is in Ireland.
4. Clean up in Blender with scripts: scale, pivots, poly count, and snapping colours to one shared palette.
5. Look-dev in Unity: shared toon shader, golden-hour lighting, fog, colour grading, bloom. Recreate the key-art shot with the same camera and compare side by side.
6. Rocks, ruins and effects are built in Unity with editor tools, not generated.

Budgets: horde enemy 500-1,500 tris, hero 5,000-8,000, gun part 1,000-2,000.

**Steam:** AI-generated art that players see must be declared in the Steamworks Content Survey, and the store page will show a note.

## 9. Working rules

- **Git:** Eoin must be the only contributor. Every commit is authored as `Eoinknd16 <42419154+Eoinknd16@users.noreply.github.com>`. **No Claude author, no `Co-Authored-By` or Claude-Session trailers, no bot identities.** Set this in the repo's local git config before the first commit.
- Use a Unity `.gitignore` (Library, Temp, Logs, obj, Build, UserSettings). Use Git LFS for art and audio files later.
- The GitHub repo will be private on the Eoinknd16 account. Ask for the name.
- Copy in games and on the store page: plain, descriptive headings. No dramatic slogan formats like "Not just X, it's Y".
- Work in small steps. After each one, tell Eoin exactly what to press in Unity to test it.

## 10. Open questions for Eoin

- Game name.
- GitHub repo name.
- Gun-part models for the five newest mutations (shell, wings, thorns, jaws, plates). They are plain shapes on the gun until then.
- Whether level-up card picks exist alongside eating. Stage 1 tests eating alone.
