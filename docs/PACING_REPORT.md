# Pacing report

Generated 2026-12-21 22:22 by the pacing bot (Roguelike > Run Pacing Bot). 35 runs of up to 10 min at 30 steps/s, simulated in 193.2 s.

No bot aims: the gun aims and fires itself (the auto-aim and auto-fire upgrades), so every bot is stronger than a player aiming by hand.
Times are medians across runs, as m:ss. "never" means fewer than half the runs got there.

# Arena (everything hunts the player)

Styles: **Idle** stands still in the middle (worst case). **Casual** wanders, only notices enemies within a few metres, reacts slowly and dashes late, roughly a new player. **Kite** runs from every nearby enemy, circles and dashes, roughly a careful player.

## Idle

- Survived: median **0:40** (min 0:26, max 0:47); died in 7 of 7 runs.
- Kills: median 25, peak enemies alive: median 23, damage taken: median 100.

| Mutation | Lv 1 | Lv 2 | Lv 3 |
|---|---|---|---|
| Tongue | never | never | never |
| Bomb Sacs | never | never | never |
| Crab Plates | never | never | never |
| Puffer Spikes | never | never | never |
| Shock Tentacle | never | never | never |
| Spore Cap | never | never | never |
| Venom Sacs | never | never | never |

Eaten at the end (median): Frog 3, Bomb 0, Crab 1, Pufferbeast 0, Shock Jellyfish 0, Mushroom Crawler 0, Acid Beetle 1.

Most runs ended before the first minute.

## Casual

- Survived: median **7:27** (min 1:55, max 8:32); died in 7 of 7 runs.
- Kills: median 1832, peak enemies alive: median 94, damage taken: median 100.

| Mutation | Lv 1 | Lv 2 | Lv 3 |
|---|---|---|---|
| Tongue | 0:53 | 1:34 | 2:57 |
| Bomb Sacs | 1:09 | 2:04 | 3:36 |
| Crab Plates | 1:33 | 2:26 | 4:22 |
| Puffer Spikes | 2:10 | 3:28 | 5:24 |
| Shock Tentacle | 1:50 | 3:03 | 5:06 |
| Spore Cap | 2:03 | 3:13 | 5:17 |
| Venom Sacs | 1:48 | 3:12 | 5:14 |

Eaten at the end (median): Frog 625, Bomb 323, Crab 228, Pufferbeast 158, Shock Jellyfish 181, Mushroom Crawler 152, Acid Beetle 167.

| Minute | Enemies alive | Health | Mutation levels |
|---|---|---|---|
| 1 | 36 | 58 | 1 |
| 2 | 29 | 37 | 7 |
| 3 | 42 | 40 | 11 |
| 4 | 46 | 40 | 16 |
| 5 | 55 | 35 | 18 |
| 6 | 69 | 30 | 21 |
| 7 | 77 | 25 | 21 |

## Kite

- Survived: median **2:11** (min 1:14, max 3:17); died in 7 of 7 runs.
- Kills: median 133, peak enemies alive: median 132, damage taken: median 100.

| Mutation | Lv 1 | Lv 2 | Lv 3 |
|---|---|---|---|
| Tongue | never | never | never |
| Bomb Sacs | never | never | never |
| Crab Plates | never | never | never |
| Puffer Spikes | never | never | never |
| Shock Tentacle | never | never | never |
| Spore Cap | never | never | never |
| Venom Sacs | never | never | never |

Eaten at the end (median): Frog 12, Bomb 7, Crab 0, Pufferbeast 2, Shock Jellyfish 3, Mushroom Crawler 2, Acid Beetle 3.

| Minute | Enemies alive | Health | Mutation levels |
|---|---|---|---|
| 1 | 38 | 100 | 0 |
| 2 | 120 | 84 | 0 |

# Main mode on SunfallMap

Territories, dens and elders, plus hunters from out of view. The bot starts at the map's start. **Kite** stays near the start and only fights what comes to it. **Explore** heads for the nearest den it hasn't seen, kiting away whenever creatures get close, then moves on: roughly a player hunting for food.

## Kite

- Survived: median **10:00** (min 5:14, max 10:00); died in 3 of 7 runs.
- Kills: median 473, peak enemies alive: median 288, damage taken: median 53.
- Dens reached: median 0. Elders slain: median 0, first elder never.

| Mutation | Lv 1 | Lv 2 | Lv 3 |
|---|---|---|---|
| Tongue | 3:44 | 7:08 | never |
| Bomb Sacs | 4:30 | 6:58 | never |
| Crab Plates | 4:14 | 7:04 | never |
| Puffer Spikes | 6:00 | 9:12 | never |
| Shock Tentacle | 6:45 | 9:40 | never |
| Spore Cap | 6:25 | never | never |
| Venom Sacs | 6:19 | 9:13 | never |

Eaten at the end (median): Frog 94, Bomb 55, Crab 46, Pufferbeast 32, Shock Jellyfish 30, Mushroom Crawler 28, Acid Beetle 33.

| Minute | Enemies alive | Health | Mutation levels |
|---|---|---|---|
| 1 | 258 | 100 | 0 |
| 2 | 261 | 100 | 0 |
| 3 | 268 | 100 | 0 |
| 4 | 271 | 100 | 1 |
| 5 | 273 | 88 | 2 |
| 6 | 267 | 84 | 4 |
| 7 | 269 | 92 | 9 |
| 8 | 281 | 89 | 10 |
| 9 | 274 | 71 | 11 |
| 10 | 273 | 55 | 14 |

## Explore

- Survived: median **10:00** (min 3:46, max 10:00); died in 3 of 7 runs.
- Kills: median 546, peak enemies alive: median 329, damage taken: median 88.
- Dens reached: median 17. Elders slain: median 1, first elder 5:49.

| Mutation | Lv 1 | Lv 2 | Lv 3 |
|---|---|---|---|
| Tongue | 2:27 | 4:48 | never |
| Bomb Sacs | 3:38 | 5:59 | never |
| Crab Plates | 4:19 | 6:41 | never |
| Puffer Spikes | 4:14 | 7:55 | never |
| Shock Tentacle | 5:21 | 7:11 | never |
| Spore Cap | 3:11 | 7:42 | never |
| Venom Sacs | 2:25 | 6:38 | never |

Eaten at the end (median): Frog 113, Bomb 52, Crab 53, Pufferbeast 34, Shock Jellyfish 41, Mushroom Crawler 43, Acid Beetle 49.

| Minute | Enemies alive | Health | Mutation levels |
|---|---|---|---|
| 1 | 258 | 100 | 0 |
| 2 | 261 | 100 | 1 |
| 3 | 269 | 100 | 2 |
| 4 | 273 | 100 | 4 |
| 5 | 273 | 94 | 7 |
| 6 | 279 | 84 | 9 |
| 7 | 291 | 80 | 11 |
| 8 | 320 | 84 | 13 |
| 9 | 329 | 84 | 14 |
| 10 | 344 | 58 | 15 |

