using System.Collections.Generic;
using UnityEngine;

namespace Roguelike
{
    /// <summary>The campaign's way of attacking: rear up, pick a line, spring along it. Off without a ThreatConfig.</summary>
    public sealed partial class HordeSim
    {
        const int MostTargets = 16;

        ThreatConfig threat;
        ThreatConfig.Spring[] springOf;
        float[] quick, lungeLeft, lungeFar, breath, struckAgo, bite, spitRest;
        bool[] landed, spitting;
        Vector3[] lungeWay;
        // For each player: how many are at them now, and how they've been moving.
        readonly int[] atThem = new int[MostTargets], atThemNow = new int[MostTargets];
        readonly Vector3[] preyWas = new Vector3[MostTargets], preyGoing = new Vector3[MostTargets];
        readonly bool[] preySeen = new bool[MostTargets];

        /// <summary>Something one of them's shot at somebody.</summary>
        public struct Spit
        {
            public Vector3 from, velocity;
            /// <summary>Where it comes down, and how long that takes, for one that's lobbed (it bursts).</summary>
            public Vector3 at;
            public float seconds, damage, size, burst;
            public Color colour;
        }
        public event System.Action<Spit> Spat;

        /// <summary>Set before anything's spawned. Null: they walk up and bite (Survival).</summary>
        public ThreatConfig Threat
        {
            get => threat;
            set
            {
                threat = value;
                springOf = new ThreatConfig.Spring[families.Length];
                if (value == null) return;
                foreach (var s in value.springs)
                    for (int f = 0; f < families.Length; f++) if (families[f] == s.family) springOf[f] = s;
            }
        }
        /// <summary>Where the campaign starts: they're tougher the further from it.</summary>
        public Vector3 ThreatFrom { get; set; }
        /// <summary>How many may be at one player at once. 0: as many as the threat says.</summary>
        public int MostAtOnce { get; set; }
        int AtOnce => MostAtOnce > 0 ? MostAtOnce : threat.mostAtOnce;
        /// <summary>Times the damage the ones that turn up from now on do (party games). Survival has no threat, so it's nothing to it.</summary>
        public float Bites { get; set; } = 1f;

        /// <summary>Host: something comes down out of the sky and bursts, with a ring where it'll land first. Friends see it too.</summary>
        public void Rain(Vector3 at, float seconds, float damage, float wide, Color colour)
        {
            at.y = GroundHeight(at);
            Spat?.Invoke(new Spit { from = at + Vector3.up * 16f, at = at, seconds = seconds, damage = damage, size = 0.34f, burst = wide, colour = colour });
        }
        float[] stunOk;

        ThreatConfig.Spring SpringOf(int id) => threat == null || Elder[id] >= 0 || Driven[id] ? null : springOf[Family[id]];

        ThreatConfig.Spring QuickAs(int id) => threat == null || Driven[id] ? null : springOf[Family[id]];

        /// <summary>Seconds one rears up for before it strikes, for posing it.</summary>
        public float WindupOf(int id) => Elder[id] >= 0 && minds.TryGetValue(id, out var m) && m.move != null && m.generation == Generation[id] ? m.move.windup : SpringOf(id) is { damage: > 0f } s ? spitting[id] ? s.spitWindup : s.windup : BiteWindup(id, families[Family[id]]);

        float BiteWindup(int id, EnemyFamilyConfig fam) => Elder[id] >= 0 && threat != null ? Mathf.Max(fam.attackWindup, threat.elderBiteWindup) : fam.attackWindup;
        /// <summary>Seconds since it last struck out at anybody. Large: not lately.</summary>
        public float StruckAgo(int id) => struckAgo[id];
        /// <summary>It's in the air, on its way to somebody.</summary>
        public bool Springing(int id) => lungeLeft[id] > 0f;

        void MakeSpring(int n)
        {
            (lungeLeft, breath, struckAgo, bite, landed, lungeWay) = (new float[n], new float[n], new float[n], new float[n], new bool[n], new Vector3[n]);
            (spitRest, spitting, lungeFar, quick) = (new float[n], new bool[n], new float[n], new float[n]);
            stunOk = new float[n];
            springOf = new ThreatConfig.Spring[families.Length];
        }

        void ResetSpring(int id)
        {
            (lungeLeft[id], breath[id], landed[id], spitting[id]) = (0f, 0f, false, false);
            spitRest[id] = 1f + 2.5f * Mathf.Repeat(id * 0.618f, 1f);   // not all of them at once
            struckAgo[id] = 1000f;
            bite[id] = quick[id] = 1f;
        }

        // Tougher than its family says, by the campaign's book and by how far out it lives. Gives its share of health.
        float Toughen(int id, Vector3 at)
        {
            if (threat == null) return 1f;
            float far = Mathf.Clamp01(Mathf.Sqrt(Flat(at - ThreatFrom)) / threat.farMetres);
            bite[id] = Mathf.Lerp(threat.nearDamage, threat.farDamage, far) * Bites;
            quick[id] = Mathf.Lerp(1f, threat.farSpeed, far);
            return (springOf[Family[id]]?.health ?? 1f) * Mathf.Lerp(threat.nearHealth, threat.farHealth, far);
        }

        // Which way everybody's going, and how many had it in for each of them last time.
        void WatchPrey(float dt, in PlayerTarget me)
        {
            if (threat == null) return;
            for (int i = 0; i < MostTargets; i++) (atThem[i], atThemNow[i]) = (atThemNow[i], 0);
            Watch(0, me.position, dt);
            foreach (var q in Quarries) if (q.slot > 0 && q.slot < MostTargets) Watch(q.slot, q.target.position, dt);
        }

        void Watch(int slot, Vector3 at, float dt)
        {
            Vector3 step = at - preyWas[slot];
            // A door or a table isn't a run.
            if (preySeen[slot] && dt > 1e-4f && step.sqrMagnitude < 9f) preyGoing[slot] = Vector3.Lerp(preyGoing[slot], step / dt, 1f - Mathf.Exp(-9f * dt));
            else preyGoing[slot] = Vector3.zero;
            (preyWas[slot], preySeen[slot]) = (at, true);
        }

        void DropSpring(int id)
        {
            spitting[id] = false;
            AttackLeft[id] = -1f;
            lungeLeft[id] = 0f;
        }

        // Before it steers. Gives the share of its speed it has, and in dir where a spring's taking it.
        float ReadySpring(int id, ThreatConfig.Spring s, float dt, ref Vector3 dir, Vector3 p, in PlayerTarget player, int whose)
        {
            struckAgo[id] += dt;
            spitRest[id] -= dt;
            if (lungeLeft[id] > 0f)
            {
                atThemNow[whose]++;
                HopTime[id] = -1f;
                dir = Vector3.zero;   // it's the spring that moves it
                Vector3 on = player.position - p;
                on.y = 0f;
                if (!landed[id] && on.sqrMagnitude > 1f && Vector3.Dot(on, lungeWay[id]) > 0f)
                    Facing[id] = lungeWay[id] = Vector3.RotateTowards(lungeWay[id], on.normalized, threat.curves * Mathf.Deg2Rad * dt, 0f).normalized;
                return 0f;
            }
            if (AttackLeft[id] >= 0f)
            {
                atThemNow[whose]++;
                HopTime[id] = -1f;
                dir = Vector3.zero;
                // It has them in its sights until the line's set.
                if (AttackLeft[id] > (spitting[id] ? s.spitWindup : s.windup) * (1f - threat.follows))
                {
                    float gone = AttackLeft[id] + (player.position - p).magnitude / Mathf.Max(1f, spitting[id] ? s.spitSpeed : s.lungeSpeed);
                    // Straight back is no way out: it jumps that much further. Sideways, it only half keeps up.
                    Vector3 line = player.position - p, going = preyGoing[whose];
                    line.y = going.y = 0f;
                    Vector3 back = line.sqrMagnitude > 1e-3f ? Vector3.Project(going, line) : Vector3.zero;
                    Vector3 to = line + (back + (going - back) * threat.leads) * gone;
                    if (to.sqrMagnitude > 1e-3f) Facing[id] = to.normalized;
                    // A bit past the mark, so it lands on them and not at their feet.
                    lungeFar[id] = Mathf.Clamp(to.magnitude + 0.6f, s.lungeMetres * 0.35f, s.lungeMetres);
                }
                return 0f;
            }
            Vector3 off = p - player.position;
            off.y = 0f;
            float gap = off.magnitude - Radius(id) - player.radius;
            if (breath[id] > 0f)
            {
                // Off them again, to get its breath back.
                breath[id] -= dt;
                if (gap < threat.keepsOff && off.sqrMagnitude > 1e-3f) dir = off.normalized;
                return threat.restPace;
            }
            if (Awake[id] && gap < threat.keepsOff + 1f && off.sqrMagnitude > 1e-3f)
            {
                Vector3 away = off.normalized, round = Vector3.Cross(Vector3.up, away) * (id % 2 == 0 ? 1f : -1f);
                dir = (round + away * Mathf.Clamp(threat.keepsOff - gap, -0.6f, 1.2f)).normalized;
                return 0.55f;
            }
            // Not one behind another: some come round one side and some the other.
            float far = (player.position - p).magnitude, out01 = Mathf.InverseLerp(threat.spreadBetween.x, threat.spreadBetween.y, far);
            float run = !Awake[id] ? 1f : quick[id] * (far > threat.rushBeyond ? Mathf.Lerp(1f, threat.rush, (far - threat.rushBeyond) / 4f) : 1f);
            if (Awake[id] && out01 > 0f && dir != Vector3.zero) dir = Quaternion.Euler(0f, (Mathf.Repeat(id * 0.618f, 1f) * 2f - 1f) * threat.spreads * Mathf.SmoothStep(0f, 1f, out01), 0f) * dir;
            return run;
        }

        void SpitAt(int id, ThreatConfig.Spring s, Vector3 p, in PlayerTarget player, int whose)
        {
            Vector3 mouth = p + Vector3.up * (Radius(id) * 1.1f) + Facing[id] * Radius(id);
            for (int i = 0; i < s.spits; i++)
            {
                float off = s.spits == 1 ? 0f : s.spitFan * ((float)i / (s.spits - 1) - 0.5f);
                Vector3 way = Quaternion.Euler(0f, off, 0f) * Facing[id];
                var spit = new Spit { from = mouth, damage = s.spitDamage * bite[id], size = s.spitSize, burst = s.spitBurst, colour = s.spitColour };
                if (s.spitBurst > 0f)
                {
                    float far = Mathf.Min((player.position - p).magnitude, s.spitRange.y);
                    spit.seconds = Mathf.Clamp(far / s.spitSpeed, 0.75f, 1.6f);
                    spit.at = i == 0 ? player.position + preyGoing[whose] * (spit.seconds * threat.leads) : p + way * far;
                    spit.at.y = GroundHeight(spit.at);
                }
                else
                {
                    // Level, but not over the head of somebody downhill.
                    Vector3 to = player.position + Vector3.up * (player.height * 0.5f) - mouth;
                    float flat = Mathf.Max(1f, new Vector2(to.x, to.z).magnitude);
                    spit.velocity = (way + Vector3.up * Mathf.Clamp(to.y / flat, -0.5f, 0.5f)).normalized * s.spitSpeed;
                }
                Spat?.Invoke(spit);
            }
        }

        // Where the spring's got to.
        Vector3 Leap(int id, ThreatConfig.Spring s, float dt) => lungeLeft[id] > 0f ? lungeWay[id] * (s.lungeSpeed * Mathf.Min(1f, lungeLeft[id] / Mathf.Max(1e-4f, dt))) : Vector3.zero;

        float LeapHeight(int id, ThreatConfig.Spring s)
        {
            if (lungeLeft[id] <= 0f || s.lungeMetres <= 0f) return 0f;
            float whole = lungeFar[id] / Mathf.Max(0.1f, s.lungeSpeed);
            return Mathf.Sin(Mathf.PI * Mathf.Clamp01(1f - lungeLeft[id] / whole)) * threat.rise;
        }

        // Once it's moved: starts rearing, lets go, or hits what it's landed on. Gives what that cost the player here.
        float TickSpring(int id, ThreatConfig.Spring s, float dt, Vector3 p, float away, float touch, bool over, in PlayerTarget player, int whose)
        {
            if (lungeLeft[id] > 0f)
            {
                float hurt = 0f;
                if (!landed[id] && !over && away <= touch + cfg.contactReach + threat.swipe)
                {
                    landed[id] = true;
                    hurt = Bite(whose, id, p, s.damage * bite[id]);
                }
                if ((lungeLeft[id] -= dt) <= 0f) (lungeLeft[id], breath[id]) = (0f, s.rest * (landed[id] ? 1.25f : 1f));
                return hurt;
            }
            if (AttackLeft[id] >= 0f)
            {
                if ((AttackLeft[id] -= dt) >= 0f) return 0f;
                AttackLeft[id] = -1f;
                if (spitting[id])
                {
                    SpitAt(id, s, p, player, whose);
                    (spitting[id], struckAgo[id], breath[id], spitRest[id]) = (false, 0f, 0.5f, s.spitEvery * (0.85f + 0.3f * NextRandom()));
                    return 0f;
                }
                (lungeLeft[id], lungeWay[id], landed[id], struckAgo[id]) = (lungeFar[id] / Mathf.Max(0.1f, s.lungeSpeed), Facing[id], false, 0f);
                return 0f;
            }
            if (Peaceful || !Awake[id] || breath[id] > 0f || HopTime[id] >= 0f || Burrow[id] >= 0.5f) return 0f;
            bool near = !over && away <= touch + s.range, shoots = !near && s.spits > 0 && spitRest[id] <= 0f && away >= s.spitRange.x && away <= s.spitRange.y;
            if (!near && !shoots) return 0f;
            if (atThem[whose] >= AtOnce || atThemNow[whose] >= AtOnce) return 0f;
            if (Ground != null && !Ground.LineClear(p + Vector3.up * 0.6f, player.position + Vector3.up * 0.9f)) return 0f;
            spitting[id] = shoots;
            AttackLeft[id] = shoots ? s.spitWindup : s.windup;
            atThemNow[whose]++;
            return 0f;
        }
    }
}
