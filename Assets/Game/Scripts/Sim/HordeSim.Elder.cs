using System;
using System.Collections.Generic;
using UnityEngine;

namespace Roguelike
{
    /// <summary>
    /// What an elder does about somebody who keeps their distance: throws, shoots, or lands on them. By its species, from
    /// the ThreatConfig. At half its health it calls for help, once. Off without a ThreatConfig (Survival).
    /// </summary>
    public sealed partial class HordeSim
    {
        sealed class ElderMind
        {
            public int generation;
            public float restsFor = 2.5f, left, whole;
            public ThreatConfig.ElderMove move;   // what it's in the middle of
            public bool leaping, called;
            public Vector3 from, to;
        }

        readonly Dictionary<int, ElderMind> minds = new();
        readonly List<int> pendingCalls = new();

        /// <summary>An elder's called for help: which, and how many came.</summary>
        public event Action<int, int> ElderCalled;

        /// <summary>It's in the air, on its way to somebody.</summary>
        public bool ElderLeaping(int id) => Elder[id] >= 0 && minds.TryGetValue(id, out var m) && m.generation == Generation[id] && m.leaping;

        ElderMind MindOf(int id)
        {
            if (!minds.TryGetValue(id, out var m) || m.generation != Generation[id]) minds[id] = m = new ElderMind { generation = Generation[id] };
            return m;
        }

        // True: it's busy with one of these, and does nothing else.
        bool ElderActs(int id, float dt, in PlayerTarget player, int whose, float dist)
        {
            if (threat == null) return false;
            var m = MindOf(id);
            if (!m.called && threat.elderCallsAt > 0f && Health[id] < SpawnHealth[id] * threat.elderCallsAt)
            {
                m.called = true;
                pendingCalls.Add(id);
            }
            if (m.move != null) { Act(id, m, dt, player, whose); return true; }
            if (!Awake[id] || Peaceful || Lurking[id]) return false;
            m.restsFor -= dt * (m.called ? threat.elderHurries : 1f);
            if (m.restsFor > 0f || Burrow[id] >= 0.5f || AttackLeft[id] >= 0f || HopTime[id] >= 0f) return false;
            float gap = dist - Radius(id) - player.radius;
            ThreatConfig.ElderMove pick = null;
            int found = 0;
            foreach (var move in threat.elderMoves)
                if (move.family == families[Family[id]] && gap >= move.between.x && gap <= move.between.y && NextRandom() * ++found < 1f) pick = move;
            if (pick == null || pick.act == ElderAct.Fires && !Clear(id, player)) { m.restsFor = 0.4f; return false; }
            (m.move, m.left, m.whole, m.leaping) = (pick, pick.windup, pick.windup, false);
            SlamStarted?.Invoke(id, pick.wide, pick.windup);
            return true;
        }

        bool Clear(int id, in PlayerTarget player) =>
            Ground == null || Ground.LineClear(Position[id] + Vector3.up * 0.9f, player.position + Vector3.up * 0.9f);

        void Act(int id, ElderMind m, float dt, in PlayerTarget player, int whose)
        {
            var fam = families[Family[id]];
            HopTime[id] = -1f;
            m.left -= dt;
            struckAgo[id] += dt;
            if (m.leaping)
            {
                float t = 1f - Mathf.Clamp01(m.left / m.whole);
                Position[id] = Vector3.Lerp(m.from, m.to, t) + Vector3.up * (4f * m.move.height * t * (1f - t));
                if (m.left > 0f) return;
                Position[id] = m.to;
                slamCooldown[id] = Mathf.Max(slamCooldown[id], 1.2f);   // not one on top of the other
                Done(m);
                return;
            }
            Vector3 to = player.position - Position[id];
            to.y = 0f;
            if (to.sqrMagnitude > 1e-3f) Facing[id] = to.normalized;
            Position[id].y = Stands(id, fam, Position[id]);
            AttackLeft[id] = Mathf.Max(0f, m.left);
            if (m.left > 0f) return;
            (AttackLeft[id], struckAgo[id]) = (-1f, 0f);
            var move = m.move;
            switch (move.act)
            {
                case ElderAct.Throws: Throws(id, move, player, whose); break;
                case ElderAct.Fires: Fires(id, move, player); break;
                case ElderAct.Leaps:
                    Vector3 lands = Lead(move, player, whose);
                    // Not on the far side of a wall, or as far as they'd like it to go.
                    Vector3 way = lands - Position[id];
                    way.y = 0f;
                    lands = Position[id] + Vector3.ClampMagnitude(way, move.between.y + Radius(id));
                    if (Ground != null && !Ground.Walkable(lands)) lands = Ground.TryNearestWalkable(lands, 12, out Vector3 near) ? near : Position[id];
                    lands = ClampToArena(lands, Radius(id));
                    (m.from, m.to) = (Position[id], new Vector3(lands.x, Stands(id, fam, lands), lands.z));
                    // The ring, the time it takes and what it costs go to everybody as something thrown. This is what's thrown.
                    lands.y = GroundHeight(lands);
                    Spat?.Invoke(new Spit { from = Position[id], at = lands, seconds = move.seconds, damage = move.damage * Bites, size = 0.05f, burst = move.wide, colour = move.colour });
                    (m.leaping, m.left, m.whole) = (true, move.seconds, move.seconds);
                    return;
            }
            Done(m);
        }

        static void Done(ElderMind m) => (m.restsFor, m.move, m.leaping) = (m.move.rests, null, false);

        float Stands(int id, EnemyFamilyConfig fam, Vector3 at) => GroundHeight(at) + (fam.movement == EnemyMovement.Float ? hover[id] * Scale[id] : 0f);

        Vector3 Lead(ThreatConfig.ElderMove move, in PlayerTarget player, int whose) =>
            player.position + (whose >= 0 && whose < MostTargets ? preyGoing[whose] : Vector3.zero) * (move.seconds * threat.leads);

        void Throws(int id, ThreatConfig.ElderMove move, in PlayerTarget player, int whose)
        {
            Vector3 mouth = Position[id] + Vector3.up * (Radius(id) * 1.6f), mark = Lead(move, player, whose);
            float turn = NextRandom() * 360f;
            for (int i = 0; i < move.many; i++)
            {
                // The first is for them. The rest are for where they'd go.
                Vector3 at = i == 0 ? mark : mark + Quaternion.Euler(0f, turn + 360f * i / Mathf.Max(1, move.many - 1), 0f) * Vector3.forward * (move.spread * (0.75f + 0.5f * NextRandom()));
                at.y = GroundHeight(at);
                Spat?.Invoke(new Spit { from = mouth, at = at, seconds = move.seconds * (1f + 0.12f * i), damage = move.damage * Bites, size = move.size, burst = move.wide, colour = move.colour });
            }
        }

        void Fires(int id, ThreatConfig.ElderMove move, in PlayerTarget player)
        {
            // At chest height, whatever size it is: over their heads would be no use.
            Vector3 from = Position[id] + Vector3.up * Mathf.Min(1.1f, Radius(id)) + Facing[id] * Radius(id) * 0.8f;
            Vector3 to = player.position + Vector3.up * (player.height * 0.5f) - from;
            float rise = Mathf.Clamp(to.y / Mathf.Max(1f, new Vector2(to.x, to.z).magnitude), -0.5f, 0.5f);
            bool round = move.spread >= 359f;
            for (int i = 0; i < move.many; i++)
            {
                float off = move.many == 1 ? 0f : round ? 360f * i / move.many : move.spread * ((float)i / (move.many - 1) - 0.5f);
                Vector3 way = Quaternion.Euler(0f, off, 0f) * Facing[id];
                Spat?.Invoke(new Spit { from = from, velocity = (way + Vector3.up * rise).normalized * move.speed, damage = move.damage * Bites, size = move.size, colour = move.colour });
            }
        }

        // After everybody's moved: they can't join in the middle of the count.
        void AnswerCalls()
        {
            foreach (int id in pendingCalls)
            {
                if (!pool.IsLive(id) || Elder[id] < 0) continue;
                int came = 0;
                float turn = NextRandom() * 360f;
                for (int i = 0; i < threat.elderCalls; i++)
                {
                    Vector3 at = Position[id] + Quaternion.Euler(0f, turn + i * 137.5f, 0f) * Vector3.forward * (Radius(id) + 5f + 3f * NextRandom());
                    if (Ground != null && !Ground.Walkable(at)) continue;
                    int kin = SpawnResident(Family[id], at, HomeRadius[id] > 0f ? Home[id] : at, Mathf.Max(8f, HomeRadius[id]));
                    if (kin < 0) break;
                    if (HomeRadius[id] <= 0f) HomeRadius[kin] = 0f;   // it's come a long way for them, and so have these
                    Rouse(kin);
                    came++;
                }
                ElderCalled?.Invoke(id, came);
            }
            pendingCalls.Clear();
        }
    }
}
