using UnityEngine;

namespace Roguelike.Net
{
    /// <summary>What somebody in a party game asks the host for.</summary>
    public enum PartyWant : byte { Grab = 1, Fell, Rip, Pick, Hit, Dive, Drop }

    /// <summary>How party games' messages are written and read, for players and robots alike.</summary>
    public static class PartyTalk
    {
        public struct Want
        {
            public PartyWant what;
            /// <summary>Whom it's about (or which card), or -1.</summary>
            public int whom;
            /// <summary>Which of their lives it was, for dying: one they've had since isn't over.</summary>
            public int life;
            public float damage;
            /// <summary>Where they are, where a shot came from, or which way they dived.</summary>
            public Vector3 v;
        }

        public static void Write(Packer p, in Want w) => p.Byte((int)w.what).Byte(w.whom + 1).UShort(w.life).Float(w.damage).Vector(w.v);

        public static Want ReadWant(Unpacker u) => new()
        {
            what = (PartyWant)u.Byte(), whom = u.Byte() - 1, life = u.UShort(), damage = Mathf.Clamp(u.Float(), 0f, 500f), v = u.Vector(),
        };

        /// <summary>Host: somebody's been hit or dived on, by somebody.</summary>
        public static void WriteHurt(Packer p, int by, in Want w) => Write(p.Byte(by), w);

        public static void Write(Packer p, in PartyNews n) => p.Byte((int)n.word).Byte(n.who + 1).Byte(n.other + 1).Byte(n.what + 1);

        public static PartyNews ReadNews(Unpacker u) => new() { word = (PartyWord)u.Byte(), who = u.Byte() - 1, other = u.Byte() - 1, what = u.Byte() - 1 };
    }
}
