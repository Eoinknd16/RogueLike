using System.Collections.Generic;
using UnityEngine;

namespace Roguelike
{
    /// <summary>What the scavenger is doing this frame, for the body grafts that care.</summary>
    public struct BodyState
    {
        /// <summary>The way they face, flat.</summary>
        public Vector3 facing;
        /// <summary>Ground speed, m/s.</summary>
        public float speed;
        public bool airborne;
        public bool firing;
    }

    /// <summary>
    /// The scavenger's own grafts (campaign only; survival never makes one). Plain C# like the gun's
    /// mutations. Any number can be fitted at once, one per <see cref="BodyTrait"/>, and each works on its own.
    /// </summary>
    public sealed class BodyGraftSim
    {
        public struct Mine
        {
            public Vector3 at;
            public float age;
        }

        readonly HordeSim horde;
        readonly PlayerHealth health;
        readonly Dictionary<BodyTrait, (GraftConfig graft, int rank)> fitted = new();
        readonly List<Mine> mines = new();
        readonly List<int> near = new();
        readonly List<PlayerHit> shoveless = new();
        float braceLeft, quillLeft, sinceHurt, stillFor;

        public IReadOnlyList<Mine> Mines => mines;
        public BodyState State { get; set; } = new() { facing = Vector3.forward };

        // What happened this tick, for the visuals.
        /// <summary>A hit was braced, and (firm) shouldn't shove the player either.</summary>
        public bool BracedThisTick { get; private set; }
        public bool FirmThisTick { get; private set; }
        /// <summary>Part of a hit was stopped by the shell on the scavenger's back.</summary>
        public bool GuardedThisTick { get; private set; }
        /// <summary>Radius of the quills that burst out this tick, or 0.</summary>
        public float QuillsThisTick { get; private set; }
        /// <summary>Getting health back right now.</summary>
        public bool Mending { get; private set; }
        /// <summary>Standing still long enough to pass for a rock.</summary>
        public bool Hidden { get; private set; }

        public BodyGraftSim(HordeSim hordeSim, PlayerHealth playerHealth = null)
        {
            horde = hordeSim;
            health = playerHealth;
        }

        public bool Has(BodyTrait trait) => fitted.ContainsKey(trait);
        /// <summary>Everything sewn on, and its rank.</summary>
        public IEnumerable<(GraftConfig graft, int rank)> All => fitted.Values;
        public GraftConfig Graft(BodyTrait trait) => fitted.TryGetValue(trait, out var f) ? f.graft : null;
        public int Rank(BodyTrait trait) => fitted.TryGetValue(trait, out var f) ? f.rank : 0;
        float Value(BodyTrait trait, float[] perRank) => MutationConfig.PerLevel(perRank, Rank(trait));

        /// <summary>The effect colour of a fitted graft, through whatever turns colours into indices.</summary>
        public int FxColor(BodyTrait trait, System.Func<Color, int> index) => Graft(trait) is { } g ? index(g.graftColor) : 0;

        public int AirJumps => Has(BodyTrait.SecondJump) ? GraftConfig.PerRank(Graft(BodyTrait.SecondJump).airJumps, Rank(BodyTrait.SecondJump)) : 0;
        public float AirJumpHeight => Has(BodyTrait.SecondJump) ? Value(BodyTrait.SecondJump, Graft(BodyTrait.SecondJump).airJumpHeight) : 0f;
        /// <summary>0 when ready to brace, else the share of the wait left.</summary>
        public float BraceWait01 => Has(BodyTrait.Brace) ? Mathf.Clamp01(braceLeft / Mathf.Max(0.01f, Value(BodyTrait.Brace, Graft(BodyTrait.Brace).braceCooldown))) : 0f;

        /// <summary>Degrees a shot bends towards prey near the crosshair.</summary>
        public float AimAssist => Has(BodyTrait.PreyEyes) ? Value(BodyTrait.PreyEyes, Graft(BodyTrait.PreyEyes).assistAngle) : 0f;
        /// <summary>Multiplier on Pip's shots: more while the scavenger is in the air.</summary>
        public float ShotDamage => Has(BodyTrait.PreyEyes) && State.airborne ? 1f + Value(BodyTrait.PreyEyes, Graft(BodyTrait.PreyEyes).airborneDamage) : 1f;
        /// <summary>Creatures within this distance can be felt through walls and sand.</summary>
        public float SenseRange => Has(BodyTrait.Tremors) ? Value(BodyTrait.Tremors, Graft(BodyTrait.Tremors).senseRange) : 0f;

        /// <summary>Fits exactly these grafts. Ones without a body trait or a rank are ignored.</summary>
        public void Set(IEnumerable<(GraftConfig graft, int rank)> grafts)
        {
            var next = new Dictionary<BodyTrait, (GraftConfig, int)>();
            foreach (var (graft, rank) in grafts)
                if (graft != null && rank > 0 && graft.trait != BodyTrait.None) next[graft.trait] = (graft, rank);
            bool same = next.Count == fitted.Count;
            foreach (var f in next) same &= fitted.TryGetValue(f.Key, out var now) && now.Equals(f.Value);
            if (same) return;
            fitted.Clear();
            foreach (var f in next) fitted[f.Key] = f.Value;
            mines.Clear();
            braceLeft = quillLeft = sinceHurt = stillFor = 0f;
            Hidden = Mending = false;
            horde.PlayerSight = 1f;
            horde.PlayerForgetSeconds = 0f;
            horde.SurpriseMultiplier = Has(BodyTrait.Tremors) ? Mathf.Max(1f, Value(BodyTrait.Tremors, Graft(BodyTrait.Tremors).surpriseMultiplier)) : 1f;
        }

        /// <summary>Fits one graft, or none (null or rank 0).</summary>
        public void Set(GraftConfig graft, int rank) => Set(new[] { (graft, rank) });

        // ---------- being hit ----------

        /// <summary>This tick's damage after the shell on the back and the bracing skin.</summary>
        public float Defend(float dt, float damage, List<PlayerHit> hits, Vector3 feet) => Brace(dt, Guard(damage, hits, feet));

        // The share of the damage that came from behind is cut down.
        float Guard(float damage, List<PlayerHit> hits, Vector3 feet)
        {
            GuardedThisTick = false;
            shoveless.Clear();
            if (damage <= 0f || !Has(BodyTrait.RearGuard)) return damage;
            var g = Graft(BodyTrait.RearGuard);
            float total = 0f, behind = 0f;
            for (int i = hits.Count - 1; i >= 0; i--)
            {
                var hit = hits[i];
                total += hit.damage;
                Vector3 to = hit.from - feet;
                to.y = 0f;
                if (to.sqrMagnitude < 1e-4f || Vector3.Angle(-State.facing, to) > g.guardAngle * 0.5f) continue;
                behind += hit.damage;
                GuardedThisTick = true;
                if (Rank(BodyTrait.RearGuard) < g.guardFirmRank || g.guardFirmRank <= 0) continue;
                // Firm: no shove (see Settle), and whatever bit it is stunned.
                if (hit.id >= 0) horde.Stun(hit.id, g.guardStun);
                shoveless.Add(hit);
            }
            return total <= 0f ? damage : damage * (1f - behind / total * Mathf.Clamp01(Value(BodyTrait.RearGuard, g.guardReduction)));
        }

        /// <summary>Cuts this tick's damage when a brace is ready.</summary>
        public float Brace(float dt, float damage)
        {
            BracedThisTick = FirmThisTick = false;
            braceLeft = Mathf.Max(0f, braceLeft - dt);
            if (damage <= 0f || braceLeft > 0f || !Has(BodyTrait.Brace)) return damage;
            var g = Graft(BodyTrait.Brace);
            BracedThisTick = true;
            FirmThisTick = g.braceFirmRank > 0 && Rank(BodyTrait.Brace) >= g.braceFirmRank;
            braceLeft = Value(BodyTrait.Brace, g.braceCooldown);
            return damage * (1f - Mathf.Clamp01(Value(BodyTrait.Brace, g.braceReduction)));
        }

        /// <summary>A hit got through: quills burst out, and whatever bit the scavenger tastes acid.</summary>
        public void Hurt(List<PlayerHit> hits, Vector3 feet)
        {
            sinceHurt = 0f;
            if (Graft(BodyTrait.AcidBlood) is { } acid)
                foreach (var hit in hits)
                    if (hit.id >= 0) horde.Poison(hit.id, Value(BodyTrait.AcidBlood, acid.bloodPoison), acid.bloodPoisonSeconds);
            if (Graft(BodyTrait.Quills) is { } quills && quillLeft <= 0f)
            {
                quillLeft = Value(BodyTrait.Quills, quills.quillCooldown);
                QuillsThisTick = Value(BodyTrait.Quills, quills.quillRadius);
                HurtAround(feet, QuillsThisTick, Value(BodyTrait.Quills, quills.quillDamage));
            }
        }

        /// <summary>After the hits have done their work: drops the ones that shouldn't shove the scavenger.</summary>
        public void Settle(List<PlayerHit> hits)
        {
            if (FirmThisTick) hits.Clear();
            else if (shoveless.Count > 0) hits.RemoveAll(shoveless.Contains);
        }

        // ---------- moving ----------

        /// <summary>The scavenger dodged from here. Returns the radius of the jolt it left, or 0.</summary>
        public float Dodged(Vector3 feet)
        {
            if (Graft(BodyTrait.DodgeMine) is { } legs)
            {
                int max = Mathf.Max(1, GraftConfig.PerRank(legs.mineCount, Rank(BodyTrait.DodgeMine)));
                while (mines.Count >= max) mines.RemoveAt(0);
                mines.Add(new Mine { at = feet });
            }
            if (Graft(BodyTrait.DodgeStun) is not { } skin) return 0f;
            float radius = Value(BodyTrait.DodgeStun, skin.joltRadius);
            horde.QueryRadius(feet, radius, near);
            // Calm creatures nearby aren't worth a fight, so the jolt leaves them be.
            foreach (int id in near) if (horde.Awake[id] && horde.Hostile(id)) horde.Stun(id, Value(BodyTrait.DodgeStun, skin.joltStun));
            float hurt = Value(BodyTrait.DodgeStun, skin.joltDamage);
            if (hurt > 0f) foreach (int id in near.ToArray()) if (horde.IsAlive(id) && horde.Awake[id] && horde.Hostile(id)) horde.Damage(id, hurt, byPlayer: true);
            return radius;
        }

        /// <summary>How much higher a jump goes off ground this steep. 1: no change.</summary>
        public float JumpScale(float slopeDegrees) =>
            Graft(BodyTrait.SlopeSpring) is { } legs && slopeDegrees >= legs.springMinSlope ? Mathf.Max(1f, Value(BodyTrait.SlopeSpring, legs.springHeight)) : 1f;

        /// <summary>Sprang off a slope. Returns the radius of the spines it threw, or 0.</summary>
        public float Sprang(Vector3 feet)
        {
            if (Graft(BodyTrait.SlopeSpring) is not { } legs) return 0f;
            float radius = Value(BodyTrait.SlopeSpring, legs.springRadius);
            if (radius > 0f) HurtAround(feet, radius, legs.springDamage);
            return radius;
        }

        /// <summary>Touched down. True when it staggered the ground around.</summary>
        public bool Landed(Vector3 feet, float fallSpeed, out float radius)
        {
            var legs = Graft(BodyTrait.SecondJump);
            radius = legs != null ? Value(BodyTrait.SecondJump, legs.stompRadius) : 0f;
            if (radius <= 0f || fallSpeed < legs.stompMinFall) return false;
            horde.QueryRadius(feet, radius, near);
            foreach (int id in near) horde.Stun(id, legs.stompStun);
            return true;
        }

        // ---------- every tick ----------

        /// <summary>Start of a tick, before any hits: clears what the last one reported.</summary>
        public void BeginTick()
        {
            QuillsThisTick = 0f;
            BracedThisTick = FirmThisTick = GuardedThisTick = false;
        }

        /// <summary>The scavenger or Pip killed something.</summary>
        public void Killed(bool poisoned)
        {
            if (poisoned && Graft(BodyTrait.AcidBlood) is { } acid) health?.Heal(Value(BodyTrait.AcidBlood, acid.poisonedKillHeal));
        }

        public void Tick(float dt, in PlayerTarget player)
        {
            quillLeft = Mathf.Max(0f, quillLeft - dt);
            Mend(dt);
            Hide(dt);
            TickMines(dt, player);
        }

        // The mushroom heart: left alone for a while, wounds close, up to a share of full health.
        void Mend(float dt)
        {
            sinceHurt += dt;
            Mending = false;
            if (health == null || health.IsDead || Graft(BodyTrait.Mend) is not { } heart) return;
            if (sinceHurt < Value(BodyTrait.Mend, heart.mendDelay)) return;
            float cap = health.Max * Mathf.Clamp01(Value(BodyTrait.Mend, heart.mendUpTo));
            if (health.Current >= cap) return;
            Mending = true;
            health.Heal(Mathf.Min(Value(BodyTrait.Mend, heart.mendPerSecond) * dt, cap - health.Current));
        }

        // The stone skin: stand still without firing and creatures stop seeing the scavenger.
        void Hide(float dt)
        {
            var skin = Graft(BodyTrait.Stillness);
            if (skin == null) return;
            bool still = State.speed <= skin.stillSpeed && !State.airborne && !State.firing;
            stillFor = still ? stillFor + dt : 0f;
            Hidden = still && stillFor >= Value(BodyTrait.Stillness, skin.stillSeconds);
            horde.PlayerSight = Hidden ? Mathf.Clamp01(skin.hiddenSight) : 1f;
            horde.PlayerForgetSeconds = Hidden ? Value(BodyTrait.Stillness, skin.forgetSeconds) : 0f;
        }

        void TickMines(float dt, in PlayerTarget player)
        {
            var legs = Graft(BodyTrait.DodgeMine);
            if (legs == null) return;
            for (int i = mines.Count - 1; i >= 0; i--)
            {
                var m = mines[i];
                m.age += dt;
                mines[i] = m;
                if (m.age >= legs.mineLife) { mines.RemoveAt(i); continue; }
                if (m.age < legs.mineArmTime || !Triggered(m.at, legs.mineTrigger)) continue;
                mines.RemoveAt(i);
                horde.Explode(m.at, Value(BodyTrait.DodgeMine, legs.mineRadius), Value(BodyTrait.DodgeMine, legs.mineDamage), 0f, true, player);
            }
        }

        bool Triggered(Vector3 at, float reach)
        {
            horde.QueryRadius(at, reach, near);
            foreach (int id in near)
                // Calm creatures wandering home don't waste it, and neither do ones it can't hurt.
                if (horde.Awake[id] && horde.Hostile(id)) return true;
            return false;
        }

        void HurtAround(Vector3 at, float radius, float damage)
        {
            if (radius <= 0f || damage <= 0f) return;
            horde.QueryRadius(at, radius, near);
            // A copy: a kill can set off other queries.
            foreach (int id in near.ToArray())
                if (horde.IsAlive(id) && horde.Hostile(id)) horde.Damage(id, damage, byPlayer: true);
        }
    }
}
