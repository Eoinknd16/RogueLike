using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Roguelike.Campaign;
using UnityEditor;
using UnityEngine;

namespace Roguelike.EditorTools
{
    /// <summary>
    /// How hard the campaign's dens are, measured: something that plays like a person (sees late, aims a bit off, dodges
    /// most of what it sees coming, drinks when it's hurt) fights each species' den many times, at three points in the
    /// game. Writes docs/DIFFICULTY_REPORT.md. The numbers it's judging are in Threat.asset.
    /// </summary>
    public static class DifficultyReport
    {
        const string ReportPath = "docs/DIFFICULTY_REPORT.md";
        const float Step = 1f / 60f, Longest = 90f, LongestElder = 300f, StartsFrom = 21f;

        /// <summary>One sort of player.</summary>
        public struct Hands
        {
            public string name;
            /// <summary>Seconds late it sees things, degrees it aims off, and the share of springs it dodges.</summary>
            public float late, off, dodges;
        }

        public static readonly Hands Decent = new() { name = "decent", late = 0.22f, off = 2.6f, dodges = 0.6f };
        public static readonly Hands Shaky = new() { name = "shaky", late = 0.32f, off = 4.5f, dodges = 0.3f };
        public static readonly Hands Sharp = new() { name = "sharp", late = 0.17f, off = 1.5f, dodges = 0.85f };

        /// <summary>Where in the game it is.</summary>
        public sealed class Stage
        {
            public string name;
            public int level;
            public float far;   // metres from the start
            public BuildRecord build = new();
        }

        public struct Outcome
        {
            public bool died, cleared;
            public float lost, seconds;   // health lost, as a share of all of it, counting what the flask gave back
            public int swigs, springs, landed, left;
        }

        public static List<Stage> Stages(CampaignConfig c)
        {
            GraftConfig Weapon(string part) => c.grafts.FirstOrDefault(g => g != null && g.id == part);
            Stage Make(string name, int level, float far, string pattern, string frame, int rank, params string[] parts)
            {
                var s = new Stage { name = name, level = level, far = far };
                (s.build.pattern, s.build.frame) = (pattern, frame);
                // A part can say its own rank: "frog_tongue:3".
                foreach (var p in parts)
                {
                    var bits = p.Split(':');
                    if (Weapon(bits[0]) is { } g) s.build.Set(g.mount, g.id, Mathf.Min(bits.Length > 1 ? int.Parse(bits[1]) : rank, g.MaxRank));
                }
                return s;
            }
            var guns = c.patterns.ConvertAll(p => p.id);
            string first = guns[0], shotgun = guns.Find(g => g.Contains("shotgun")) ?? first;
            return new List<Stage>
            {
                Make("Just joined (level 3, bare gun)", 3, 60f, first, "", 0),
                Make("Settled (level 6, two parts at rank I)", 6, 300f, first, "", 1, "bomb_sacs", "frog_tendons"),
                Make("Late Basin (level 10, shotgun, rank II)", 10, 600f, shotgun, "scout", 2, "bomb_sacs", "frog_tendons", "crab_skin"),
                Make("The first playtest (level 6, tongue III, bombs II)", 6, 250f, first, "scout", 1, "frog_tongue:3", "bomb_sacs:2", "bomb_legs:2", "crab_skin:2"),
            };
        }

        [MenuItem("Roguelike/Difficulty Report")]
        static void FromMenu()
        {
            string report = Run(40);
            if (report != null) Debug.Log($"Written to {ReportPath}\n{report}");
        }

        public static string Run(int fights)
        {
            var game = AssetDatabase.LoadAssetAtPath<GameConfig>("Assets/Game/Data/GameConfig.asset");
            if (game == null || game.campaign == null || game.campaign.threat == null) return null;
            var text = new StringBuilder("# How hard the dens are\n\nMade by *Roguelike > Difficulty Report*. A bot that plays like a person fights each species' den, "
                + $"{fights} times. **Dies** is how often it's killed, with two swigs in the flask. **Costs** is how much of a full health bar the fight takes from it, on average.\n\n");
            foreach (var hands in new[] { Decent, Shaky })
            {
                text.Append($"## A {hands.name} player\n\n| Den |");
                var stages = Stages(game.campaign);
                foreach (var s in stages) text.Append($" {s.name} |");
                text.Append("\n|---|").Append(string.Concat(stages.Select(_ => "---|"))).Append('\n');
                var died = new float[stages.Count];
                foreach (var entry in game.territory.entries)
                {
                    text.Append($"| {entry.family.displayName} ({entry.residentsMin}-{entry.residentsMax}) |");
                    for (int s = 0; s < stages.Count; s++)
                    {
                        var all = Many(game, stages[s], hands, entry.family, entry.residentsMin, entry.residentsMax, fights);
                        died[s] += all.Average(o => o.died ? 1f : 0f);
                        text.Append($" dies {all.Average(o => o.died ? 1f : 0f):P0}, costs {all.Average(o => o.lost):P0}, {all.Average(o => o.seconds):F0} s |");
                    }
                    text.Append('\n');
                }
                int n = game.territory.entries.Count;
                text.Append("| **All of them** |").Append(string.Concat(died.Select(d => $" dies {d / n:P0} |"))).Append("\n| **Two dens at once** |");
                foreach (var s in stages)
                {
                    var both = Pairs(game, s, hands, fights * 3);
                    text.Append($" dies {both.Average(o => o.died ? 1f : 0f):P0}, costs {both.Average(o => o.lost):P0}, {both.Average(o => o.seconds):F0} s |");
                }
                text.Append("\n\n");
                text.Append("| Elder, alone |").Append(string.Concat(stages.Select(s => $" {s.name} |"))).Append("\n|---|").Append(string.Concat(stages.Select(_ => "---|"))).Append('\n');
                foreach (var def in game.territory.elders)
                {
                    text.Append($"| {def.displayName} |");
                    foreach (var s in stages)
                    {
                        var all = Elders(game, s, hands, def.family, Mathf.Max(4, fights / 4));
                        text.Append($" dies {all.Average(o => o.died ? 1f : 0f):P0}, costs {all.Average(o => o.lost):P0}, {all.Average(o => o.seconds):F0} s |");
                    }
                    text.Append('\n');
                }
                text.Append('\n');
                if (game.campaign.king == null || game.campaign.shepherd == null) continue;
                var outer = OuterStages(game.campaign);
                text.Append("| Boss outside the Basin |").Append(string.Concat(outer.Select(s => $" {s.name} |"))).Append("\n|---|").Append(string.Concat(outer.Select(_ => "---|"))).Append('\n');
                foreach (var (name, king, gifts) in new[] { (game.campaign.king.displayName, true, 0), (game.campaign.shepherd.displayName + ", one horn open", false, 1), (game.campaign.shepherd.displayName + ", all three open", false, 7) })
                {
                    text.Append($"| {name} |");
                    foreach (var s in outer)
                    {
                        var all = Bosses(game, s, hands, king, gifts, Mathf.Max(4, fights / 2));
                        text.Append($" wins {all.Average(o => o.cleared ? 1f : 0f):P0}, costs {all.Average(o => o.lost):P0}, {all.Average(o => o.seconds):F0} s |");
                    }
                    text.Append('\n');
                }
                text.Append('\n');
            }
            File.WriteAllText(ReportPath, text.ToString());
            return text.ToString();
        }

        public static List<Outcome> Many(GameConfig game, Stage stage, Hands hands, EnemyFamilyConfig family, int least, int most, int fights)
        {
            var all = new List<Outcome>();
            for (int i = 0; i < fights; i++) all.Add(Fight(game, stage, hands, family, Mathf.RoundToInt((least + i % (most - least + 1)) * game.campaign.threat.packs * FearOf(game, stage).packs), i * 7919 + 17));
            return all;
        }

        /// <summary>A species' elder, with nobody to help it.</summary>
        public static List<Outcome> Elders(GameConfig game, Stage stage, Hands hands, EnemyFamilyConfig family, int fights)
        {
            var all = new List<Outcome>();
            for (int i = 0; i < fights; i++) all.Add(Fight(game, stage, hands, family, 0, i * 7919 + 17, elder: true));
            return all;
        }

        /// <summary>Who the regions have: how the bot gets on with each, dressed as somebody might be by then.</summary>
        public static List<Stage> OuterStages(CampaignConfig c)
        {
            Stage Make(string name, int level, string frame, string pattern, params (string part, int rank)[] parts)
            {
                var s = new Stage { name = name, level = level, far = 650f };
                (s.build.pattern, s.build.frame) = (pattern, frame);
                foreach (var (part, rank) in parts) if (c.grafts.FirstOrDefault(g => g != null && g.id == part) is { } g) s.build.Set(g.mount, g.id, Mathf.Min(rank, g.MaxRank));
                return s;
            }
            string first = c.patterns[0].id, shotgun = c.patterns.ConvertAll(p => p.id).Find(g => g.Contains("shotgun")) ?? first;
            return new List<Stage>
            {
                Make("Too soon (level 5, two parts at rank I)", 5, "", first, ("bomb_sacs", 1), ("frog_tendons", 1)),
                Make("The Salt Flats' (level 11, rank II)", 11, "scout", shotgun, ("bomb_sacs", 2), ("frog_tendons", 2), ("crab_skin", 2)),
                Make("The Hollowroot's (level 15, rank II and III)", 15, "scout", first, ("bomb_sacs", 3), ("frog_tongue", 2), ("frog_tendons", 2), ("crab_skin", 2)),
            };
        }

        /// <summary>One of the regions' bosses, round the middle of the test arena.</summary>
        public static List<Outcome> Bosses(GameConfig game, Stage stage, Hands hands, bool king, int gifts, int fights)
        {
            var c = game.campaign;
            var all = new List<Outcome>();
            var his = UnityEngine.Object.Instantiate(c.king);
            for (int i = 0; i < his.route.Count; i++) his.route[i] -= c.king.court;
            his.court = Vector2.zero;
            var hers = UnityEngine.Object.Instantiate(c.shepherd);
            hers.glade = Vector2.zero;
            for (int i = 0; i < fights; i++)
                all.Add(Fight(game, stage, hands, null, 0, i * 7919 + 17, boss: sim =>
                {
                    if (king)
                    {
                        var k = new KingSim(his, sim.Horde, sim.Shots, game.families.IndexOf(his.family), called: true, seed: i + 5);
                        sim.AddBoss(4, k);
                        k.Pull();
                        return k;
                    }
                    var s = new ShepherdSim(hers, sim.Horde, sim.Shots, sim.Strikes, game.families.IndexOf(hers.family), i + 5);
                    sim.Gun.Fired += () => s.Hear(Vector3.zero);
                    s.Lend(gifts);
                    sim.AddBoss(5, s);
                    return s;
                }));
            UnityEngine.Object.DestroyImmediate(his);
            UnityEngine.Object.DestroyImmediate(hers);
            return all;
        }

        // What a person would be shooting at. -1: nothing worth it.
        static int Worth(Fight boss, HordeSim horde, Vector3 feet, System.Random rng)
        {
            int Body(System.Func<int, bool> is_) { for (int k = 0; k < horde.Count; k++) if (horde.Driven[horde.Live[k]] && is_(horde.Live[k])) return horde.Live[k]; return -1; }
            if (boss is KingSim king)
            {
                int best = -1;
                float near = float.MaxValue;
                foreach (var s in king.Segments) if (s.open && s.id >= 0 && (s.at - feet).magnitude < near) (best, near) = (s.id, (s.at - feet).magnitude);
                return best >= 0 ? best : Body(id => !king.Segments.Exists(s => s.id == id));   // the head's better than nothing
            }
            if (boss is not ShepherdSim she) return -1;
            int herself = Body(id => !she.Puppets.Exists(p => p.id == id));
            if (she.Open || she.Move is ShepherdMove.Swaying) return herself;
            foreach (var p in she.Puppets) if (p.id >= 0 && (p.at - feet).magnitude < 4f) return p.id;
            // It's seen which way the beat goes, once it's been going a bit.
            return she.MoveTime > 1.6f ? herself : -1;
        }

        static bool Beaten(Fight boss) => boss is KingSim { Move: KingMove.Dead } or ShepherdSim { Move: ShepherdMove.Dead };

        // ---------- one fight ----------

        // They're as frightened of the bot as they'd be of anybody dressed like that.
        static ThreatConfig.Fear FearOf(GameConfig game, Stage stage)
        {
            var t = game.campaign.threat;
            return t.fears.Count == 0 ? new ThreatConfig.Fear { atOnce = t.mostAtOnce } : t.fears[t.FearOf(Surgery.Worn(stage.build, game.campaign))];
        }

        /// <summary>Two dens that woke each other, a different pair each time.</summary>
        public static List<Outcome> Pairs(GameConfig game, Stage stage, Hands hands, int fights)
        {
            var all = new List<Outcome>();
            var dens = game.territory.entries;
            for (int i = 0; i < fights; i++)
            {
                var (a, b) = (dens[i % dens.Count], dens[(i * 5 + 1 + i / dens.Count) % dens.Count]);
                int Of(TerritoryEntry e) => Mathf.RoundToInt((e.residentsMin + e.residentsMax) * 0.5f * game.campaign.threat.packs * FearOf(game, stage).packs);
                all.Add(Fight(game, stage, hands, a.family, Of(a), i * 7919 + 17, b.family, Of(b)));
            }
            return all;
        }

        public static Outcome Fight(GameConfig game, Stage stage, Hands hands, EnemyFamilyConfig family, int many, int seed, EnemyFamilyConfig also = null, int alsoMany = 0, bool elder = false, System.Func<RunSim, Fight> boss = null)
        {
            var c = game.campaign;
            var body = c.player != null ? c.player : game.player;
            var rng = new System.Random(seed);
            float R() => (float)rng.NextDouble();
            var health = new PlayerHealth();
            var who = new CharacterRecord { level = stage.level };
            // Points spread about, as people do.
            if (c.levels != null)
                for (int i = 0, n = c.levels.pointsPerLevel * (stage.level - 1); i < n; i++)
                {
                    string id = c.levels.attributes[i % c.levels.attributes.Count].id;
                    var a = who.attributes.Find(x => x.id == id);
                    if (a == null) who.attributes.Add(a = new AttributeEntry { id = id });
                    a.points++;
                }
            var stats = CharacterStats.Of(who, c.levels);
            health.Init(body.maxHealth + stats.health);
            var sim = new RunSim(game, health, seed, null, territories: true, visiting: true) { Waves = false };
            sim.UseCampaignRules(false, c.threat, new Vector3(0f, 0f, -stage.far));
            Surgery.Apply(stage.build, sim, c);
            (sim.Horde.MostAtOnce, sim.Horde.Wary) = (FearOf(game, stage).atOnce, FearOf(game, stage).tougher);
            var gun = c.Pattern(stage.build.pattern)?.gun ?? game.gun;
            sim.Gun.Use(gun);
            sim.Frame.Use(c.Frame(stage.build.frame));
            sim.Stats = stats;
            var motor = new PlayerMotor(body);
            motor.SetStats(stats.stamina, stats.sprintSpeed, stats.dodgeCost);
            motor.AirJumps = sim.Body != null ? sim.Body.AirJumps : 0;
            sim.PlayerEvading = () => motor.Invulnerable;

            Vector3 feet = new(0f, 0f, -StartsFrom);
            for (int i = 0; i < many; i++)
            {
                float a = R() * Mathf.PI * 2f, r = Mathf.Sqrt(R()) * 6f;
                sim.Horde.SpawnResident(game.families.IndexOf(family), new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r), Vector3.zero, 6f);
            }

            for (int i = 0; i < alsoMany && also != null; i++)
            {
                float a = R() * Mathf.PI * 2f, r = Mathf.Sqrt(R()) * 6f;
                var den = new Vector3(seed % 2 == 0 ? 15f : -15f, 0f, -4f);
                sim.Horde.SpawnResident(game.families.IndexOf(also), den + new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r), den, 6f);
            }

            if (elder)
            {
                int kin = game.families.IndexOf(family), id = sim.Horde.SpawnElder(game.territory.elders.FindIndex(e => e.family == family), kin, Vector3.zero);
                sim.Horde.Health[id] = sim.Horde.SpawnHealth[id] = c.threat.elderTakes * family.damageTakenMultiplier;
                sim.Horde.Rouse(id);
            }
            if (boss != null) sim.Horde.Visiting = false;   // it's this world's own
            var big = boss?.Invoke(sim);
            float longest = elder || big != null ? LongestElder : Longest;

            var result = new Outcome();
            float full = health.Max, aimX = 0f, aimY = 0f, swig = 0f, turnIn = 0f, circle = R() < 0.5f ? 1f : -1f, dodgeIn = -1f, noDodge = 0f;
            Vector3 dodgeWay = Vector3.zero, facing = Vector3.forward;
            int target = -1, generation = 0;
            float finding = 0.4f;
            Vector3 was = Vector3.zero, going = Vector3.zero;
            var seen = new Dictionary<int, (float at, int generation)>();   // springs it's noticed, and when
            health.Damaged += d => { result.lost += d / full; result.landed++; };

            for (float t = 0f; t < longest; t += Step)
            {
                var horde = sim.Horde;
                // Who to shoot, and who's too close.
                int near = -1;
                float nearest = float.MaxValue;
                Vector3 push = Vector3.zero;
                for (int k = 0; k < horde.Count; k++)
                {
                    int id = horde.Live[k];
                    if (!horde.Hostile(id)) continue;
                    Vector3 off = feet - horde.Position[id];
                    off.y = 0f;
                    float d = Mathf.Max(0.3f, off.magnitude);
                    if (d < nearest) (near, nearest) = (id, d);
                    if (d < 7f) push += off / (d * d);
                    if (horde.AttackLeft[id] < 0f) { seen.Remove(id); continue; }
                    if (d > 7f || seen.TryGetValue(id, out var had) && had.generation == horde.Generation[id]) continue;
                    seen[id] = (t, horde.Generation[id]);
                    result.springs++;
                    // It sees it rear, and goes as it lets go. Or it doesn't see it.
                    if (dodgeIn < 0f && noDodge <= 0f && R() < hands.dodges)
                    {
                        dodgeIn = Mathf.Max(hands.late, horde.AttackLeft[id] - 0.05f + (R() - 0.5f) * 0.16f);
                        dodgeWay = Vector3.Cross(Vector3.up, off / d) * (R() < 0.5f ? 1f : -1f) + off / d * 0.4f;
                    }
                }
                if (horde.Count == 0 && big == null || big != null && Beaten(big)) { result.cleared = true; result.seconds = t; break; }
                if (big != null)
                {
                    near = Worth(big, horde, feet, rng);
                    nearest = near >= 0 ? (feet - horde.Position[near]).magnitude : 20f;
                    push = Vector3.zero;
                }

                // The nearest it can hurt, changed when it has to be.
                if (target < 0 || !horde.IsAlive(target) || horde.Generation[target] != generation || !horde.Hostile(target) || nearest < 3f && near != target)
                {
                    if (near != target) finding = hands.late + 0.12f + 0.2f * R();   // eyes first, then hands
                    (target, generation) = (near, near >= 0 ? horde.Generation[near] : 0);
                    if (near >= 0) was = horde.Center(near);
                }
                finding -= Step;

                // The hand wanders about the mark.
                aimX += (-aimX * 3f + (R() * 2f - 1f) * hands.off * 19f) * Step * 3f;
                aimY += (-aimY * 3f + (R() * 2f - 1f) * hands.off * 11f) * Step * 3f;
                Vector3 chest = feet + Vector3.up * 1.05f, muzzle = chest + facing * 0.5f;
                var gi = GunInput.None;
                if (target >= 0 && swig <= 0f)
                {
                    // It trails whatever it's following, and more the faster that goes.
                    Vector3 mark = horde.Center(target);
                    going = Vector3.Lerp(going, (mark - was) / Step, 0.15f);
                    was = mark;
                    Vector3 to = mark - going * (hands.late * 0.45f) - muzzle;
                    float far = to.magnitude;
                    gi.aimPoint = muzzle + Quaternion.AngleAxis(aimX, Vector3.up) * to + Vector3.up * (Mathf.Tan(aimY * Mathf.Deg2Rad) * far);
                    gi.aimEnemy = Mathf.Abs(aimX) < 3f ? target : -1;
                    // Held guns want letting go of now and then.
                    bool holds = gun.squeezeSeconds > 0f || gun.breath != null;
                    gi.trigger = finding <= 0f && far < gun.range * 0.95f && (!holds || Mathf.Repeat(t, Mathf.Max(0.3f, gun.fireInterval + 0.35f)) > 0.12f);
                }

                // Backs away from what's close, round what isn't, and never into a corner.
                var move = new MotorInput();
                turnIn -= Step;
                if (turnIn <= 0f) { turnIn = 1.2f + R() * 2.2f; if (R() < 0.45f) circle = -circle; }
                Vector3 from = target >= 0 ? feet - horde.Position[target] : feet;
                from.y = 0f;
                Vector3 away = from.sqrMagnitude > 0.01f ? from.normalized : Vector3.back, round = Vector3.Cross(Vector3.up, away) * circle;
                float like = Mathf.Min(gun.range * 0.6f, 9f), gap = from.magnitude;
                Vector3 wish = round * 0.8f + away * Mathf.Clamp((like - gap) * 0.45f, -1f, 1f) + push * 1.6f;
                // Out of the way of what's coming down, if it's seen it, and of what's flying at it.
                if (sim.Shots != null)
                {
                    foreach (var w in big == null ? sim.Shots.Warnings : sim.Shots.Warnings.Concat(big.Warnings))
                    {
                        if (w.length > 0f) continue;
                        Vector3 off = feet - w.at;
                        off.y = 0f;
                        if (off.magnitude < w.radius + 0.7f && w.t > hands.late * 1.4f) wish += (off.sqrMagnitude > 0.01f ? off.normalized : round) * (1.6f * hands.dodges + 0.4f);
                    }
                    foreach (var s in sim.Shots.Live)
                    {
                        if (s.gravity > 0f || dodgeIn >= 0f || noDodge > 0f) continue;
                        Vector3 to = feet - s.position;
                        to.y = 0f;
                        float d = to.magnitude;
                        if (d > 5f || Vector3.Angle(s.velocity, to) > 9f || R() > hands.dodges * 0.12f) continue;
                        dodgeIn = 0.02f;
                        dodgeWay = Vector3.Cross(Vector3.up, s.velocity.normalized) * (R() < 0.5f ? 1f : -1f);
                    }
                }
                // An elder rearing up right over it.
                if (elder && target >= 0 && horde.SlamWindup[target] >= 0f)
                {
                    var def = game.territory.elders[horde.Elder[target]];
                    if (gap < def.slamRadius + 0.8f && horde.SlamWindup[target] < def.slamWindup - hands.late)
                    {
                        wish = away * 3f;
                        if (dodgeIn < 0f && noDodge <= 0f && R() < hands.dodges * 0.1f) (dodgeIn, dodgeWay) = (0.02f, away);
                    }
                }
                // Round with the wall, near the middle, where it's slow.
                if (big is KingSim { Wall: true, Open: false } wall)
                {
                    Vector3 straight = Quaternion.Euler(0f, wall.WallAngle, 0f) * Vector3.forward, out_ = feet.sqrMagnitude > 0.01f ? feet.normalized : -straight;
                    float ahead = Vector3.SignedAngle(straight, out_, Vector3.up);
                    wish = Vector3.Cross(Vector3.up, out_) * (Mathf.Abs(ahead) < 150f ? Mathf.Sign(ahead) : 0f) + out_ * Mathf.Clamp(5f - feet.magnitude, -1f, 1f);
                }
                float rim = big != null ? 24f : 34f;
                if (feet.magnitude > rim) wish += -feet.normalized * ((feet.magnitude - rim) * 0.5f);
                bool swamped = nearest < 3.2f;
                move.wishDir = Vector3.ClampMagnitude(new Vector3(wish.x, 0f, wish.z), 1f);
                move.sprintHeld = swamped && motor.Stamina > 30f && !gi.trigger;
                if (dodgeIn >= 0f && (dodgeIn -= Step) < 0f)
                {
                    move.dashPressed = true;
                    move.wishDir = new Vector3(dodgeWay.x, 0f, dodgeWay.z).normalized;
                    noDodge = 0.5f;
                }
                noDodge -= Step;
                if (health.Current < full * 0.42f && result.swigs < c.flaskSwigs && nearest > 4.5f && swig <= 0f) { swig = c.flaskSeconds; result.swigs++; }
                if (swig > 0f && (swig -= Step) <= 0f) health.Heal(full * c.flaskHeals);
                motor.Pace = swig > 0f ? c.flaskPace : gi.trigger ? body.firingPace : 1f;

                motor.Tick(Step, move, feet.y <= 0.001f, facing);
                feet += motor.Velocity * Step;
                if (feet.y < 0f) feet.y = 0f;
                if (target >= 0 && gi.trigger) facing = Vector3.Slerp(facing, -away, 0.3f).normalized;
                else if (motor.Planar.sqrMagnitude > 1f) facing = motor.Planar.normalized;
                sim.Sprinting = motor.Sprinting;
                if (sim.Body != null) sim.Body.State = new BodyState { facing = facing, speed = motor.Speed, airborne = motor.Airborne, firing = gi.trigger };
                sim.Tick(Step, feet, muzzle, null, gi);
                if (sim.Knockback != Vector3.zero) motor.Push(sim.Knockback);
                if (!health.IsDead) continue;
                result.died = true;
                result.seconds = t;
                break;
            }
            if (!result.died && !result.cleared) result.seconds = longest;
            result.left = big != null ? result.cleared ? 0 : Mathf.CeilToInt(big.Health01 * 100f) : sim.Horde.Count;
            return result;
        }
    }
}
