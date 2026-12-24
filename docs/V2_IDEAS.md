# V2 ideas

Ideas that aren't in the plan in `HANDOFF.md`. Nothing here gets built until Eoin moves it into the plan.

## Co-op modes

- Decided 2026-12-21: solo is the main mode; co-op appears in other modes.
- Open: which modes, how many players, online or local, and how the dead-gun boss works with more than one gun.
- The concept art `dead-gun-boss.png` (an old hero dangling from the gun while a new hero faces it) could double as a co-op "rescue your teammate" moment.

## Friends' dead guns

- From HANDOFF section 2: friends' dead guns invading your runs through a small shared save file. No live connection needed.

## Gun growth stages

- Living Arsenal v0.4 ships five gun stages (Starter_Gun, Frog_Blaster, Living_Gun_Stage3/4/5). The gun could swap to a bigger stage mesh as total mutation levels rise, on top of the module toggles and the growth scale. The current stage 1 gun only toggles modules and scales up.

## Tongue control

- 2026-12-21: Eoin chose to keep the tongue automatic for now, but may revisit it. Options discussed: a manual button on a cooldown (lets the player choose grabs, e.g. pulling a bomb in for the combo), or a hybrid where it stays automatic and a button fires it early.

## Spore Thrower: clouds set off painted ground

A cloud that opens over painted ground could set the patches off, so painting first and throwing second pays more than either alone. *Claude's idea, not in the campaign plan. Not built (2026-12-22).*

## Living gun mutation system (design doc pasted by Eoin, 2026-12-21)

**Adopted 2026-12-21:** the 12 families with their level behaviours, and Pip's hunger (now in HANDOFF sections 2 and 3). **Still V2:** the rare creatures and the eating rules (balance rules section). The text below is kept as the source design. Notes on how it fits what's built are in *italics*.

**The gun has a name: Pip.** *Nothing in the game uses a name yet.*

### Families and mutations (12)

| Creature | Part on the gun | Ability | Level 1 / 2 / 3 |
|---|---|---|---|
| Fat Frog | Long pink tongue | Grabs weakened enemies and eats them from a distance | Single tongue / longer, faster tongue / three independent tongues |
| Walking Bomb | Glowing orange bomb sacs | Every fifth shot is explosive | Explosive shots / cluster bombs / chain explosions |
| Armoured Crab | Crab legs and pincers | Slashes enemies that get too close | Melee defence / grabs nearby enemies / throws captured enemies |
| Pufferbeast | Retractable spikes | 360° spike burst when surrounded | Defensive spikes / periodic bursts / continuous rotating barrage |
| Acid Beetle | Green venom sacs | Stacking poison, acid puddles | Poison shots / acid puddles / poison spreads between enemies |
| Armoured Snail | Spiral shell | Rechargeable shield | Small shield / regenerating shield / reflects projectiles |
| Mushroom Crawler | Mushroom caps | Kills release spore clouds | Spore clouds / larger clouds / infected enemies become temporary allies |
| Shock Jellyfish | Electric tentacles | Chain lightning | Chain lightning / electrified enemies stun / electrical storms |
| Razorbird | Feathered wings | Double jump and air dash | Double jump / air dash / temporary flight |
| Cactus Hopper | Thorn growths | Shots split into needles on impact | Splitting shots / ricocheting needles / fragmentation volleys |
| Sandworm | Circular toothed jaws | Eat bigger enemies at higher health | Improved eating / eat several at once / vacuum nearby enemies in |
| Stone Mimic | Rocky armour plates | Damage resistance, knockback immunity | Resistance / knockback immunity / ground slam |

*Built today: Frog, Bomb, Crab, Pufferbeast, Shock Jellyfish, Mushroom Crawler and Acid Beetle (7). New here: Snail, Razorbird, Cactus Hopper, Sandworm, Stone Mimic. That's 12, four over the cap of 8.*
*Several built behaviours differ: Bomb Sacs make every bullet explode (not every fifth), Crab Plates are damage reduction plus contact claws, and Puffer Spikes fire spines from each bullet hit (not a burst when surrounded).*

**Thresholds:** 1, 5 and 15 eaten per species, adjusted for rarity. *The current tune is 10 to 15 / 30 / 80, set for main mode by the pacing bot today. 1/5/15 would mean far fewer, far more meaningful kills, and probably fewer enemies.*

### Combinations (12)

| Combo | Name | Effect |
|---|---|---|
| Frog + Bomb | Suicide Delivery | The tongue grabs an enemy, stuffs it with explosives and launches it back. *A version is built: grabbed enemies explode at the gun's mouth.* |
| Puffer + Poison | Toxic Porcupine | Every spike injects venom. *Close to built: venom already applies on any bullet hit, spines included.* |
| Bomb + Cactus | Shrapnel | Explosions release dozens of piercing needles |
| Frog + Jellyfish | Live Wire | The tongue electrocutes everything it touches |
| Mushroom + Poison | Plague | Poisoned enemies infect nearby enemies on death |
| Crab + Razorbird | Air Strike | Grab enemies, carry them up and drop them |
| Sandworm + Bomb | Organic Mortar | Eaten enemies become explosive ammunition |
| Snail + Jellyfish | Tesla Shell | A breaking shield releases an electric shockwave |
| Puffer + Crab | Meat Grinder | Pincers hold enemies against extending spikes |
| Mushroom + Sandworm | Brood Mother | Digested enemies produce friendly mini creatures |
| Razorbird + Cactus | Death From Above | Airborne shots rain needles |
| Mimic + Bomb | Meteor | Ground slams cause huge explosions |

### Rare creatures (10), to reward exploring

Vampire Bat (fangs: lifesteal), Chameleon (skin: invisibility after dodging), Gecko (sticky feet: wall running), Fire Salamander (furnace stomach: flamethrower), Ice Slug (frozen glands: freeze and shatter), Spider (spinnerets: webs and traps), Rock Gorilla (arms: charged punches, throwing enemies), Magnet Beetle (horns: pull pickups, deflect metal projectiles), Slime (gelatinous stomach: bouncing projectiles), Scorpion (tail: independent ranged attacks behind the player).

*Rares would be on top of the 12 families, so this is the biggest break from the cap.*

### Balance rules

- At most **6 active mutations**. Eating a new species when full means choosing which mutation to replace.
- 3 levels per mutation. Eating a species you have levels it up.
- Enemies can only be eaten **below 20% health**, with a **3 s eating cooldown**. *Today every kill by the player drops a morsel to slurp, and the tongue eats anything it grabs.*
- Combos switch on automatically.
- Eating heals **2% of max health**. *Nothing heals today.*

### Pip's hunger (corruption)

The stronger Pip gets, the less control the scavenger has over him. Higher hunger means more damage, attack speed and eating power, and Pip acts more on his own.

| Stage | Hunger | Behaviour |
|---|---|---|
| Docile | 15% | Obeys the player completely |
| Hungry | 35% | Sometimes reaches for nearby enemies |
| Aggressive | 55% | Attacks nearby threats on his own |
| Feral | 78% | Eats enemies without permission |
| Dominant | 100% | Starts wrapping around the scavenger |

*This fits the built game well. Auto-aim and auto-fire are already planned as earned upgrades (`GunSim.AutoAim`, `AutoFire`), and hunger stages could be how they arrive: "Aggressive" is auto-fire at nearby threats. It also serves the villain lore.*

### The dead gun as a boss

The exact mutated gun becomes a boss in a later run, with the old scavenger's body dangling under it. *Already in HANDOFF section 2 (behaviour copied, health and damage capped); stage 3 or later.*

### Visual benchmark

Use the original concept art in `docs/concept/` as the visual benchmark. *Already the rule in HANDOFF.*

## Small things on the roads

*Claude's ideas while building the plan's road encounters (2026-12-23). Not in the plan, not built.*

- **A shooting gallery:** somebody has lined jugs up on a wall. Break all of them in ten seconds. The models are there already (what the Pack Thief throws).
- **A frog with a bucket on its head,** walking into things. Shoot the bucket off. It looks at you, and then it screams.
- **A picnic:** creatures round a small fire who run when they see you. There's soup left, and it fills the flask. They were having a nice time.

## Egg Heist (party game)

2v2: steal the Mother Toad's eggs and carry them home while she chases whoever has one. *Claude's idea, 2026-12-23. Eoin left it out of the first three party games.* It would need carrying, two camps, teams, and the toad as a boss outside the campaign.

## More for the party games

*Claude's ideas after the first playtest (2026-12-24). Not built.*

- **The Full Works:** five rounds, Hot Pip and Organ Grinder by turns, with points for each place. Whoever's last picks the twist. The last round counts double.
- **Hats you've earned,** looks only: a saucepan for reaching night 6, a bowler for ripping ten parts, the thief's mask for killing a boss.
- **The arena turns:** the ring of rocks is somewhere different each match, and spring caps throw you across it.
- **Gentle, Nasty and Cruel,** with a best night kept for each.
- **Mum's Here:** a Hot Pip twist where the Mother Toad thinks he's one of hers and chases whoever has him.
