using System;
using System.Collections.Generic;
using UnityEngine;

namespace Roguelike
{
    public enum EliteKind { Catcher, Bracer }

    /// <summary>
    /// Creatures with one new trick each, with no GameObjects. They're ordinary the rest of the time: this only takes
    /// the reins while they do it. The Catcher swallows shots and fires them back down a line. The Doorman stands in
    /// front of somebody else, and there's nothing behind him.
    /// </summary>
    public sealed class EliteSim
    {
        public enum Doing { Nothing, Gaping, Aiming, Bracing }

        public sealed class Elite
        {
            public EliteKind kind;
            public int id = -1, generation, family;
            public Doing doing;
            public float time, length, rests;
            public Vector3 facing = Vector3.forward, at;
            /// <summary>Shots in its mouth.</summary>
            public int held;
            /// <summary>Who he's covering, or -1.</summary>
            public int ward = -1, wardGeneration;
            public float T => length > 0f ? Mathf.Clamp01(time / length) : 0f;
        }

        readonly EliteConfig cfg;
        readonly HordeSim horde;
        readonly HostileShots shots;
        readonly IList<EnemyFamilyConfig> families;
        readonly TerritorySim territory;
        readonly System.Random rng;
        bool built;

        public readonly List<Elite> All = new();
        public readonly List<GroundWarning> Warnings = new();
        /// <summary>One's dead: which, and where.</summary>
        public event Action<Elite> Died;
        /// <summary>One went off with its mouth full.</summary>
        public event Action<Vector3> Popped;
        public event Action<Elite> Caught, Spat;
        public event Action<SoundSet, Vector3, float> Sounded;

        public EliteSim(EliteConfig config, HordeSim hordeSim, TerritorySim territorySim, HostileShots hostile, BulletSim bullets, IList<EnemyFamilyConfig> familyList, int seed = 21)
        {
            cfg = config;
            horde = hordeSim;
            shots = hostile;
            families = familyList;
            territory = territorySim;
            rng = new System.Random(seed);
            bullets.Hit += OnHit;
        }

        public bool Alive(Elite e) => e.id >= 0 && horde.IsAlive(e.id) && horde.Generation[e.id] == e.generation;
        public bool HasWard(Elite e) => e.ward >= 0 && horde.IsAlive(e.ward) && horde.Generation[e.ward] == e.wardGeneration;

        // One to a den, spread out, once the dens are there.
        void Build(Vector3 start)
        {
            built = true;
            if (territory == null) return;
            var dens = new List<TerritorySim.Den>(territory.Dens);
            dens.RemoveAll(d => Flat(d.center - start) < cfg.awayFromStart);
            for (int i = dens.Count - 1; i > 0; i--) { int j = rng.Next(i + 1); (dens[i], dens[j]) = (dens[j], dens[i]); }
            int catcher = families.IndexOf(cfg.catcher), bracer = families.IndexOf(cfg.bracer), c = 0, b = 0;
            foreach (var d in dens)
            {
                if (d.family == catcher && c < cfg.catchers) { if (Add(EliteKind.Catcher, d.center, d.radius) != null) c++; }
                else if (b < cfg.bracers && cfg.bracesFor.Contains(families[d.family]) && Add(EliteKind.Bracer, d.center, d.radius) != null) b++;
            }
        }

        /// <summary>Puts one somewhere. Null if there's no room.</summary>
        public Elite Add(EliteKind kind, Vector3 at, float roam)
        {
            int family = families.IndexOf(kind == EliteKind.Catcher ? cfg.catcher : cfg.bracer);
            if (family < 0) return null;
            if (horde.Ground != null && !horde.Ground.Walkable(at) && horde.Ground.TryNearestWalkable(at, 12, out var near)) at = near;
            int id = horde.SpawnResident(family, at, at, roam, cfg.health);
            if (id < 0) return null;
            horde.Grow(id, cfg.scale);
            var e = new Elite { kind = kind, id = id, generation = horde.Generation[id], family = family, at = horde.Position[id], rests = 1f };
            All.Add(e);
            return e;
        }

        /// <summary>One step. Returns the damage it did to the player, which is also in the horde's list of hits.</summary>
        public float Tick(float dt, in PlayerTarget player, bool playerAlive)
        {
            Warnings.Clear();
            if (!built) Build(player.position);
            float hurt = 0f;
            for (int i = All.Count - 1; i >= 0; i--)
            {
                var e = All[i];
                if (!Alive(e))
                {
                    Forget(e);
                    All.RemoveAt(i);
                    if (e.kind == EliteKind.Catcher && e.held > 0)
                    {
                        float hit = horde.Explode(e.at, cfg.popRadius, cfg.popDamage, cfg.popHurts, byPlayer: true, player);
                        if (hit > 0f) hurt += horde.HurtPlayer(-1, e.at, hit, blast: true);
                        Sounded?.Invoke(cfg.pop, e.at, 1f);
                        Popped?.Invoke(e.at);
                    }
                    Died?.Invoke(e);
                    continue;
                }
                e.at = horde.Position[e.id];
                e.time += dt;
                e.rests -= dt;
                // Something else has hold of it.
                if (horde.Grabbed[e.id] || horde.Flying[e.id] || horde.StunLeft[e.id] > 0f || horde.CharmLeft[e.id] > 0f || !playerAlive || horde.Peaceful) { Stop(e); continue; }
                if (!horde.Awake[e.id] && e.doing == Doing.Nothing) continue;
                if (e.kind == EliteKind.Catcher) hurt += Catch(e, dt, player);
                else Brace(e, dt, player);
            }
            return hurt;
        }

        void Take(Elite e, Doing what, float seconds)
        {
            if (e.doing == Doing.Nothing) e.facing = Way(horde.Facing[e.id], Vector3.forward);
            (e.doing, e.time, e.length) = (what, 0f, seconds);
            horde.Led[e.id] = true;
        }

        // Back to being an ordinary one.
        void Stop(Elite e)
        {
            Forget(e);
            if (e.doing == Doing.Nothing) return;
            e.held = 0;
            e.doing = Doing.Nothing;
            horde.Grow(e.id, cfg.scale);
            horde.AttackLeft[e.id] = -1f;
            horde.Led[e.id] = false;
            horde.Softness[e.id] = horde.BlastShare[e.id] = 1f;
        }

        void Forget(Elite e)
        {
            if (HasWard(e)) horde.Softness[e.ward] = 1f;
            e.ward = -1;
        }

        bool Ahead(Elite e, Vector3 of, float within) => Vector3.Angle(e.facing, Way(of - e.at, e.facing)) < within;

        // ---------- the one that catches shots ----------

        void OnHit(Vector3 at, int id, bool secondary)
        {
            foreach (var e in All)
            {
                if (e.id != id || e.kind != EliteKind.Catcher || e.doing != Doing.Gaping || !Alive(e) || !Ahead(e, lastPlayer, cfg.mouthful)) continue;
                if (e.held < cfg.holds) e.held++;
                horde.Grow(e.id, cfg.scale * (1f + 0.08f * e.held));
                Sounded?.Invoke(cfg.gulp, e.at, 0.9f + 0.09f * e.held);
                Caught?.Invoke(e);
            }
        }
        Vector3 lastPlayer;

        float Catch(Elite e, float dt, in PlayerTarget player)
        {
            lastPlayer = player.position;
            Vector3 to = Flatten(player.position - e.at);
            float dist = to.magnitude;
            switch (e.doing)
            {
                case Doing.Nothing:
                    if (e.rests > 0f || dist < cfg.gapeRange.x || dist > cfg.gapeRange.y || horde.HopTime[e.id] >= 0f || horde.AttackLeft[e.id] >= 0f) return 0f;
                    Take(e, Doing.Gaping, cfg.gapeSeconds);
                    horde.AttackLeft[e.id] = 0.01f;   // mouth as wide as it goes
                    Sounded?.Invoke(cfg.swell, e.at, 1.3f);
                    break;
                case Doing.Gaping:
                    Turn(e, to, 200f, dt);
                    // In front it's all mouth. Anywhere else it's a frog.
                    horde.Softness[e.id] = Ahead(e, player.position, cfg.mouthful) ? 0f : 1.5f;
                    if (e.held >= cfg.holds || e.time >= e.length)
                    {
                        if (e.held > 0) { Take(e, Doing.Aiming, cfg.aimSeconds); Sounded?.Invoke(cfg.swell, e.at, 0.9f); }
                        else { e.rests = cfg.gapeRests; Stop(e); return 0f; }
                    }
                    break;
                case Doing.Aiming:
                    if (e.T < cfg.aimFollows) Turn(e, to, 160f, dt);
                    horde.Softness[e.id] = 1.6f;   // full to bursting
                    Warnings.Add(new GroundWarning { at = e.at, along = e.facing, radius = cfg.spitRadius + 0.35f, length = cfg.spitLength, t = e.T });
                    if (e.T < 1f) break;
                    float r = horde.Radius(e.id);
                    shots.Fire(e.at + e.facing * r + Vector3.up * Mathf.Min(1.1f, r), e.facing * cfg.spitSpeed, Mathf.Min(cfg.spitMost, cfg.spitHurts + cfg.spitPerShot * e.held), cfg.spitRadius, cfg.spit, 0f, cfg.spitLength / Mathf.Max(1f, cfg.spitSpeed));
                    Sounded?.Invoke(cfg.spitSound, e.at, 1f);
                    Spat?.Invoke(e);
                    e.rests = cfg.gapeRests;
                    Stop(e);
                    return 0f;
            }
            horde.Lead(e.id, Ground(e.at), e.facing);
            return 0f;
        }

        // ---------- the one that covers somebody else ----------

        void Brace(Elite e, float dt, in PlayerTarget player)
        {
            if (!HasWard(e) || !Needs(e.ward, e, player.position) || Flat(horde.Position[e.ward] - e.at) > cfg.braceRange * 1.5f)
            {
                Forget(e);
                int near = -1;
                float best = cfg.braceRange;
                for (int k = 0; k < horde.Count; k++)
                {
                    int id = horde.Live[k];
                    float d = Flat(horde.Position[id] - e.at);
                    if (d < best && Needs(id, e, player.position)) (near, best) = (id, d);
                }
                if (near < 0) { if (e.doing != Doing.Nothing) Stop(e); Guard(e, player.position); return; }
                (e.ward, e.wardGeneration) = (near, horde.Generation[near]);
                if (e.doing == Doing.Nothing) Take(e, Doing.Bracing, 0f);
            }
            Vector3 them = horde.Position[e.ward], way = Way(player.position - them, e.facing);
            Vector3 post = them + way * (horde.Radius(e.ward) + cfg.braceAhead), step = Flatten(post - e.at);
            Vector3 next = e.at + Vector3.ClampMagnitude(step, cfg.braceSpeed * dt);
            if (horde.Ground != null) next = horde.Ground.Move(e.at, next);
            Turn(e, player.position - e.at, cfg.braceTurns, dt);
            horde.Lead(e.id, Ground(next), e.facing);
            Guard(e, player.position);
            horde.Softness[e.ward] = Flat(them - next) < cfg.braceNear + horde.Radius(e.ward) ? cfg.braceWard : 1f;
        }

        // Awake, not already being looked after, and not one of these itself.
        bool Needs(int id, Elite e, Vector3 player)
        {
            if (id == e.id || !horde.IsAlive(id) || !horde.Awake[id] || !horde.Hostile(id) || horde.IsElder(id) || horde.Led[id] || Flat(horde.Position[id] - player) > 32f) return false;
            foreach (var o in All) if (o.id == id || o != e && o.ward == id && HasWard(o)) return false;
            return true;
        }

        void Guard(Elite e, Vector3 player)
        {
            if (e.doing == Doing.Nothing) e.facing = Way(horde.Facing[e.id], e.facing);
            float soft = Ahead(e, player, cfg.braceCovers) ? cfg.braceFront : cfg.braceBack;
            horde.Softness[e.id] = soft / Mathf.Max(0.05f, cfg.bracer.damageTakenMultiplier);
            horde.BlastShare[e.id] = Mathf.Max(1f, 0.8f / Mathf.Max(0.01f, soft));   // round the shield
        }

        // ---------- ----------

        void Turn(Elite e, Vector3 to, float degrees, float dt) => e.facing = Vector3.RotateTowards(e.facing, Way(to, e.facing), degrees * Mathf.Deg2Rad * dt, 0f).normalized;

        Vector3 Ground(Vector3 p)
        {
            p.y = horde.Ground != null ? horde.Ground.Height(p) : 0f;
            return p;
        }

        static Vector3 Flatten(Vector3 v) { v.y = 0f; return v; }
        static Vector3 Way(Vector3 v, Vector3 otherwise) { v.y = 0f; return v.sqrMagnitude > 1e-4f ? v.normalized : otherwise; }
        static float Flat(Vector3 v) => new Vector2(v.x, v.z).magnitude;
    }
}
