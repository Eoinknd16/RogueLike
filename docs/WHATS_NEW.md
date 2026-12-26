# What's new, and how to try it

Built from 22 to 25 December 2026. This page covers what's in the Unity project. **It's all in v0.2.3 on the launcher,** apart from the Home, Page Down and other test keys, which only work in the editor. All 618 tests pass.

## Two new regions

You wanted a longer game and somewhere else to go. The **Salt Flats** and the **Hollowroot** now have creatures, a story in three or four steps, a boss each and a prize each. You can walk in from the start, but the Flats are meant for levels 5 to 15 and the Hollowroot for 10 to 22. Once the Basin's three bosses are done, the top left sends you there.

**To go there with your own character:** open the map (**M**), find *Outside the Basin* in the list, and pick something. A marker leads you to it.

**To see it all quickly in the editor:** press **Home** for the test character, then **Page Down** until you get to the stop you want. The new ones come after the other things on the roads, and then there's the King, the Shepherd, a sail and a flower.

**The Salt Flats**

- **The sun dries you out.** There's a bar for it. Stand in the shade or by water, eat something, or drink. At night it's slower.
- **Sixteen sails** are lying about. Press **E** and that one's shade for good.
- **Three caravans** are going round, and two aren't there. Look at the ground behind them.
- **Three mirrors** need turning until the light gets to the lamp.
- **The Thousand-Legged King** walks about with a palace on his back, and his shadow is the best shade there is. Pull his brake, then shoot whatever glows.
- **You win his legs.** Press **V** and Pip climbs onto them and shoots by himself, while you run about with your hands empty. **V** again picks him up.

**The Hollowroot**

- **Nothing sees well there, but everything hears you.** So do the flowers. Shoot too much near one and it screams for its friends. Pick it first and it can't.
- **Somebody's singing out of tune.** Find out which of them it is.
- **A pollen beetle** wants walking home. It opens the flowers along the way, and those throw you a long way.
- **Three horns** help the boss. You can shut two, so choose what you'd rather not fight.
- **The Hollow Shepherd** hides, and her scarecrows throw your own shots back at you if they hear them.
- **You win her whistle.** **V** calls two seedlings to fight for you, and **T** swaps between the two prizes.

A bot that plays like an average person beats the King 17 times in 20 at level 11, and the Shepherd 19 times in 20 at level 15 with one horn open. Either takes about three minutes and more than a full health bar. With all three horns open it only wins half the time, and at level 5 it loses to both more often than not.

**Tell me:** whether drying out is interesting or a chore, whether you worked out the caravans and the singers by yourself, and which boss is better. The numbers are in `Regions.asset`, `ThousandKing.asset`, `HollowShepherd.asset` and `Tools.asset`, all in `Assets/Game/Data`.

## Since your playtest

You said it was too easy to get overpowered, too short, that you never met a boss, that the menus were clunky, some of the words were boring or weird, and the party games got old. This is what I did about each. **Start a new campaign to feel the difference.** Your old characters keep whatever they're wearing.

**Getting strong takes doing hard things now**

- **Ordinary creatures only teach you the basics.** Rank II needs the species' **trial**, and rank III needs its **elder**: a mini-boss that's marked on the map once you've passed the trial. Jobs from the board work too.
- **Elders fight properly.** You could stand back and shoot most of them until they fell over. Now each has its own way of getting at you: frogs and snails come down on top of you, bombs and beetles lob, pufferbeasts and razorbirds fire spikes and feathers. Red and white rings show where it'll land. At half health it shouts for help.
- **The frog tongue only swallows what's small or nearly dead.** It used to eat anything that wasn't a boss, whole, which was most of the problem.
- **Dens stay empty for 7 minutes,** so there's no circling the camp.
- **Fear.** The more creature parts you're wearing, the more of them come at once, and in the end **hunting parties** come looking for you. It's on the left of the screen. Take parts off and it goes down.
- **The Scout and Ironjaw frames** are only won from bosses now.

**You always know what's next.** The top left says so, starting with *Boss 1 of 3*, with a marker to it. Pick something else on the map (M) and it leads you there instead.

**Menus.** *Continue* is on the front page. *Campaign* lists all your characters. The map, character and notebook are one book: **Q** and **E** turn the tabs. Pause has eight rows in groups and not ten in a heap, and it asks before it throws anything away.

**Everybody talks differently.** All the people, hints, signs and menus are rewritten. Talk to Mara, and to the keeper by the fire on the way to Glass Reach.

**The party games are different every time**

- **Vote on a twist** before each match: acid rain, one-hit dives, the walls closing in (stay inside the red and white line), everybody's parts swapping every 40 seconds, and sixteen more.
- **Hot Pip:** he counts three times as fast in a warm spot that moves. With no gun you can **kick creatures at people**.
- **Organ Grinder:** something big turns up every 50 seconds and everybody wants a piece of it. The monster is really a monster.
- **Last Camp:** every night has a name, and you can see tomorrow's. The best rewards have a price. **Every fourth night is a boss,** starting with the Mother Toad.
- The next match starts by itself, and a match against robots starts straight away.

**Try it in this order:**

1. *Multiplayer > Last Camp > With robots.* Try to get to night 4.
2. *Multiplayer > Hot Pip > With robots.* Dive into a bomb while you're looking at whoever has Pip.
3. *Campaign > New character,* and follow what the top left says until you've beaten the Brassback.

**Tell me:** how long it takes to get your first rank II and rank III part, whether an elder is a good fight or too much with its whole den around it, whether the hunting parties are exciting or annoying, and which twists are bad.

**Where the numbers are:** *Fears* and *Elder Moves* in `Threat.asset`, *Research For Rank* in `Campaign.asset`, and *Twists* in `Party.asset`. A twist is only a row of numbers, so you can make your own.

## Before the gun

You asked for the start to feel like a cute little game, and then carnage. Start a **new campaign** and take your time getting to Pip. You can run straight past all of this.

- **Pet anything (E).** All twelve species have their own reaction. Most of them come along behind you afterwards, up to five.
- **Pick a flower,** then give it to somebody. There are three patches: before the first frogs, further down the same road, and by Pip.
- **Pet Pip** as well, once you have found him: stand still beside him.
- **Four lost toadlets** are sitting along the road with a light over them, calling. They hop after you in a line. Take them to the pen by the camp and let them in.
- **J is a notebook about your friends** until there's a gun.

Then do the surgery **with everybody still behind you**, and stand still for a few seconds afterwards. After you've killed one of them, look at its page in the notebook again.

**Watch Pip's eye** when you carry him near the operating table, or past Mara. He hasn't forgotten.

**Tell me:** whether petting takes too long, whether anybody gets stuck behind you, and whether the turn lands. Every word and number is in `Assets/Game/Data/Before.asset`.

## People

There's somebody at the camp now. **E** talks to them, and a gold diamond over a name means they've something new to say.

- **Mara,** the surgeon, is next to the operating table. Talk to her before Pip, with Pip loose, and after. The third time after the surgery she gives you a frog's tongue or tendons to fit, for nothing.
- **The spore picker** needs rescuing. Follow the torn scarves east from the camp towards Spore Hollow. Then find them at the camp.
- **The bootmaker** is on the road from the Sun Gate to Springwell, and wants something back from the Pack Thief.
- **The keeper** has a fire on the road from the Crown to Glass Reach.
- **Tern** is up a pile of boxes below Bloom Mesa, with cactuses who want a hug. Get Tern down, put up three flags, and you're given a **pin**. Open the notebook (J), choose a species and press Enter, and the map shows where they live, with a marker to the nearest. It's for when you want one creature's parts.
- **Fires:** sit by the one at the camp, or the keeper's, to sleep until morning or until dark. It heals you and fills your flask.

In the editor, **Page Down** steps through them. **Tell me** what you think of the mumbling: it's in `Assets/Game/Data/People.asset` > *Mumble*, and turning its volume to 0 stops it. All the words are in there too.

## Multiplayer: three party games

*Multiplayer* on the main menu. Two to four of you in the old coliseum, for five minutes at a time. You don't need a campaign character, and nothing here touches your saves.

**On your own, right now:** press Play, choose *Multiplayer*, a game, then *With robots*. It starts by itself. **Esc** changes the game, adds robots or takes them away.

- **Hot Pip.** One gun, and everybody wants him. Grab Pip and jam him in your gun, and every creature comes for you. With no gun, **click to dive** at whoever has him: three hits and he's loose. He grows as he eats and keeps it all, whoever has him. But he gets hot. After 20 seconds he burns you, so press **E** to throw him away, or cook. 90 seconds altogether wins, and the last 45 count double.
- **Organ Grinder.** Kill creatures to grow parts. Kill a player, then hold **E** over the body to rip a part off and wear it. Wear eight, stay alive for 20 seconds while everybody comes for you, and you win.
- **Last Camp.** All of you against everything, round a fire that heals you. They come in waves, something big comes every third night and a boss every fourth. Each dawn you take one of three things with **1, 2 or 3**. The game remembers your best for each number of players.

**With friends:** everybody needs the same build. One of you picks a game and *With friends*. The code's on the screen, and in the pause menu to copy. The others choose *Multiplayer*, then *Join a friend*. The notes about routers and firewalls under *Playing together* go for this too.

**New: the crown.** Whoever's won the most matches wears it until somebody beats them, so everybody knows who to go for. And at the end of each match you're all called something. You can add your own to *Awards* in `Party.asset`, and your friends will get them if you build it.

**With a controller:** every prompt now shows the controller's button as soon as you touch it, and the key when you go back to the keyboard. PlayStation pads get their own names. Aiming with a stick is gentler in the middle now, and slows down as the crosshair passes over something. It never aims for you, and *Controller aim help* in Settings turns it off. I've only had a pretend controller, so please try a real one before the playtest.

**What to watch for:** who's having the most fun, and whether anybody's stuck with nothing to do. Every number is in `Assets/Game/Data/Party.asset`: how long to hold Pip, how fast he heats up, how much each gun hurts players, and how good the robots are.

## The quick way round

1. Press Play, choose *Campaign*, and carry on with your own save.
2. Press **Home**. That swaps to a test character at level 10 with every gun, part, frame and the grapple, and the pump already running. It has its own save folder, so yours isn't touched. Home again goes back.
3. Press **Page Down** to jump to the next thing to try, each of them in turn, and **Page Up** for the one before. **F6** makes you invincible.

These keys only work in the editor and development builds. To find things properly instead: north is the way you face when you start, M opens the map, and *Leads* on it can mark the way to most of these.

## It's hard now

I measured it, and nothing in any den could hurt you as long as you kept moving. So creatures attack differently in the campaign now:

- **They rear up, then they leap at where you're going.** Backing away in a straight line gets you caught. Step sideways or dodge as they let go.
- **Puffers fire a fan of spines** and **acid beetles lob** at a ring on the ground.
- **Packs are bigger** and come round your sides. Four at most attack at once. The rest circle.
- **Shooting slows you down,** so it's damage or distance. Sprinting gets you away.
- **They're tougher the further you get from the start,** and all three bosses take longer and hit harder.

What to expect, going by a bot that plays like an average person: one den costs you 20 to 60% of your health, and waking two at once can kill you. **Tell me if that's too much or too little.** It's all in one file, `Assets/Game/Data/Threat.asset`: *Packs*, *Most At Once*, and *Near* and *Far* health and damage move it the most. The full table is in `docs/DIFFICULTY_REPORT.md`.

Claw marks round the crosshair show where a hit came from, and a faint tick warns of something behind you.

## Dying

You'll do it a lot, so it's worth watching now. You go down on your knees, then on your face, and the gun lets go of you. If you had a part fitted, stay and watch: Pip goes for the neck, gets up in what's left, and tells you about it. **Enter** skips it. You wake lying by the last table you used.

## Also polished

- **Hits knock you back,** drinking uses an actual flask, and a hand goes out when you press E.
- **The red flash when you're hurt is round the edges now,** so you can still see what's biting you.
- **Doors fade to black** and back, and things you pick up fly into the bag.
- **Lamps along the roads at night:** jars of fireflies. Follow them and you'll get somewhere.
- **With your back to a wall** you see past your gun instead of through a ghost of yourself.
- **Jumping on the run is a proper leap.**
- **Glowing things don't burn out at night,** and pufferfish have eyes again.
- **The hero breathes slower,** and prompts sit beside them instead of across their back.

## Day, night and weather

The campaign now starts at night, in Midnight Carnival, and stays there until Pip's in the gun. After that the sun comes up: a whole day takes 40 minutes.

1. Press Play, choose *Campaign*, and carry on.
2. Press **End** to jump an hour ahead. Keep pressing for dawn, day, dusk and night again.
3. Press **Delete** for the next weather: cloudy, mist, rain, thunderstorm, sandstorm, clear. Each takes about 20 seconds to roll in.
4. The map (M) says what time it is.

**To choose the day look:** open `Assets/Game/Data/Sky.asset` and drag any look from `Assets/Game/Data/Looks` onto *Day*. It's Saturday Cartoon for now. *Minutes Per Day* is there too.

## Playing together

Two to four of you in one world, fighting the same creatures. They go for whoever's nearest, and everybody who helps kill one gets the research and the food.

- **Bosses are one fight.** You all see the same one, it picks who to go for, and it has 60% more health for each friend. Everybody gets paid when it dies.
- **Go down and a friend can get you up:** they stand over you and hold **E** for three seconds. You've 30 seconds, and less if you go down again soon after. Hold E yourself to give up. Your friends' world carries on, and you wake in it.
- **Road events and the rooms behind doors are the same for everybody:** one worm, one puzzle, and any of you can finish it. Whatever one of you opens is open for all of you.
- **Not shared yet:** wanted creatures, the ones that have learned a trick, and each other's bodies walking about.

**On your own:** press Play, carry on with the campaign, and press **B**. A robot joins as a different character with a different gun. It does what you did a second ago, shoots whatever's close, and gets bitten. B again sends it home. Look at how it moves and shoots, its name and health, the arrow when it's behind you, and the map (M). Then get yourself killed next to it: it'll get you up. It goes down as well, and waits for you.

**With a second PC:** both need the same build of the game (File > Build Profiles > Build). The launcher has v0.2.3. Everybody has to be on the same version, or the game won't let them in. I've fixed the settings that would have left out the fog, the weather and the glow, but have a look round it by yourself before inviting anybody.

1. On the first, pause and choose *Play with friends*, then *Open to friends*. Windows will ask about the firewall the first time: tick both boxes and allow it. It shows a code, and *Copy the code* puts it on the clipboard.
2. On the second, choose *Campaign*, then *Join a friend*, and type or paste that code. It needs a character of its own first.

From another house, your router has to let them in. The game asks it to, and says on that screen whether it did. If it won't, send **port 7777, UDP** to this PC in the router's settings (it's the same port Misfire used). Failing that, the Radmin VPN address works if you're both on it.

Host from a build, not from the Unity editor: Windows is set to block the editor on this network.

With a friend there, nothing stops while you're in a menu.

## Bosses

| Who | Where | How it starts |
|---|---|---|
| **The Mother Toad** | The Crown, the big arena north of the Sun Gate | Walk up to her |
| **The Brassback** | Springwell, west of the Sun Gate | Walk up to his bath |
| **The Pack Thief** | At the foot of the Sun Gate's north steps | Press E at the pack lying in the sand |

- **Change the Mother Toad's arena first.** Two things outside its south arch:
  - **A belt with numbered eggs on it.** Shoot the red target behind the stamp while the stamp's up. She has three fewer eggs, and you can take them home.
  - **A red wheel.** It's dry until you get the pump going at the High Aqueduct (north-west). Then E floods the arena. Stand behind a raft when her tongue comes, and jump the waves. Try the fight both ways and tell me which is better.
- **Pack Thief:** let him hit you with the lunge once, with a part fitted. He should have it in his teeth, the HUD should say *stolen*, and it should fly back when you hurt him. Then dodge one: his drill sticks and the pack is wide open. You can also shoot the lump he makes under the sand.
- **Mother Toad:** when she's dead, go to one of the eggs that didn't hatch and press E. Then look in the pen at the camp.
- **Her prize is a grapple.** There are ten brass rings on posts up on the rocks. Look at one from below and press **G** (LB on a pad). There's a chest at the top of each. The nearest to try is the one over the bell, on the road from Trailhead to the Sun Gate.
- **Then go to the Sun Gate.** The first of the five sockets is lit. Press E at it: that's the end of the chapter, with a page of what you did and what's left.

## On the roads

| What | Road | Try |
|---|---|---|
| A bell and some frogs | Trailhead to Sun Gate | Shoot the bell |
| Something under the sand | Trailhead to Rib Flats (east) | Keep to the stones, or stand by the cart until it comes for you |
| Five springy mushrooms | Spore Hollow to Sun Gate | Run into the first one and don't touch anything |
| Bombs on parade | Rib Flats to Bloom Mesa | Shoot a red pod as they pass under it |
| Two caches | Rib Flats to Sun Gate | Shoot one, then stand well back |
| A very large puffer | Sun Gate to Bloom Mesa | Hide behind a millstone, shoot when it's flat |
| A choir | Sun Gate to the Crown | Cross in the rests. Or shoot them |
| Four birds, one shadow | Bloom Mesa to Glass Reach (north-east) | Find the one with the shadow, or break the mirrors |
| A gully full of spores | Spore Hollow to Springwell (west) | Step on the grate. Then walk back and pull the lever instead |
| A crab with a manhole cover | High Aqueduct (north-west) | Get behind him, or press E with Frog Tongue fitted |

## In the dens

Two creatures have learned a trick. They're scattered about, so you'll run into them rather than find them.

- **A frog with a gramophone horn** catches your shots and fires them back. Stop shooting while its mouth's open, or burst it once it's full.
- **A crab with a manhole cover** stands in front of somebody else. Go round the back.

## Hunting

- **The board at the camp** has three wanted posters. Press E at one, and somebody in a hat is marked on the map. Bring them down and there are three new posters.
- **Trials:** at 30 research a species gets one, shown under its name on the left. *Shoot 5 frogs out of the air* is the easiest to try. Passing one unlocks rank II.
- **Elders:** once you've passed a trial, that species' elder is on the map. Killing it unlocks rank III.

- **J opens your notebook:** every species, what it does, where it lives, what it teaches and its trial. The ones you haven't met are only an outline.

## The camp

It keeps what you've done: a rack for every gun you've found, the toad's crown, the thief's pack, the Brassback's bath (E to get in), and the pen.

## Your character

- **Tab:** levels, eight attributes, and at 20 points in any of them a choice of two, on the right.
- **Frames look different now.** At a surgery table, change *Frame* to Scout or Ironjaw, once you've won them from the Pack Thief and the Brassback.
- **F** drinks from the flask. A table fills it, and so does the pump once it's running.
- **Dying:** Pip walks off in your body with your parts on. Go and take them back.

## Rooms behind doors

Each of the eight has a puzzle or a gun, and solving it opens a ladder to another district. The nearest is the Nursery, north-west of the camp.

## Also

- **F2** and **Shift+F2** flip through the ten looks. I still need your pick. Saturday Cartoon is the default until then.
- **Pip before the surgery** is a real model now, from the cutscene. Start a new campaign to meet him.
- Survival mode was checked and has none of this in it.

- **Fixed: F2 was also spawning 100 enemies.** The key for changing looks was still the old debug key for a horde, so every press in the editor did both. The horde's on **Insert** now.
- **Fixed:** a lot of the props I made last night were built inside out, so they looked hollow and washed out. They're solid now.
- **Fixed:** the map's arrow, the hit marker and the shotgun's crosshair were in the wrong place on any screen that isn't 1080 pixels tall.

- **Levelling is slow on purpose.** All the new things together would have made you level 17 by the end of the Basin. The plan says about 10, so each one now pays less: everything done is level 11, the main road alone about 8.

## Things I'd like you to judge

1. Difficulty, of the dens first and then the three bosses. A test bot takes about two minutes a boss with parts fitted and four with a bare gun.
2. Whether the roads are too busy. Any of them can be removed from the list in `Data/Roads.asset`.
3. The sounds. I made 62 new ones from scratch (a bell, springs, water, a raspberry) and **can't hear them**, so please tell me which are bad. The rest are existing clips at other pitches.
