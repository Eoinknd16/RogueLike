using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEngine;

namespace Roguelike.Net
{
    /// <summary>
    /// Copies a fight from one machine to another, whatever fight it is, by going through what it's made of. It works
    /// from the fields themselves, so a new one's sent without anybody remembering to. What's marked Own stays put, and
    /// a kind of thing it can't copy is an error rather than a surprise.
    /// </summary>
    public static class SimState
    {
        const int MostInList = 250, MostText = 60;

        enum Sort { Bool, Small, Int, Float, Vector, Text, Dice, List, Pick, Numbers }

        sealed class Part
        {
            public FieldInfo field;
            public Sort sort;
            public Shape of;           // what a list's things are made of
            public Type thing;
            public FieldInfo from;     // the list a Pick is one of
            public bool atStart;
        }

        sealed class Shape
        {
            public readonly List<Part> parts = new();
            public readonly List<FieldInfo> bodies = new();   // of the thing itself
        }

        static readonly Dictionary<Type, Shape> shapes = new();
        static readonly FieldInfo DiceState = typeof(Dice).GetField("state", BindingFlags.NonPublic | BindingFlags.Instance);

        static Shape Of(Type type)
        {
            if (shapes.TryGetValue(type, out var shape)) return shape;
            shapes[type] = shape = new Shape();
            var fields = new List<FieldInfo>();
            for (var t = type; t != null && t != typeof(object); t = t.BaseType)
                fields.InsertRange(0, t.GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.DeclaredOnly).OrderBy(f => f.MetadataToken));
            foreach (var f in fields)
            {
                int had = shape.parts.Count;
                if (f.IsDefined(typeof(BodyAttribute), false)) { shape.bodies.Add(f); continue; }
                if (Marked<OwnAttribute>(f) || typeof(Delegate).IsAssignableFrom(f.FieldType) || typeof(UnityEngine.Object).IsAssignableFrom(f.FieldType)) continue;
                var kind = f.FieldType;
                bool list = kind.IsArray || kind.IsGenericType && kind.GetGenericTypeDefinition() == typeof(List<>);
                var thing = !list ? null : kind.IsArray ? kind.GetElementType() : kind.GetGenericArguments()[0];
                if (thing == typeof(GroundWarning)) continue;   // worked out again every step
                // What's set once and for all is the same on both already.
                if (f.IsInitOnly && !list && kind != typeof(Dice)) continue;
                if (kind == typeof(bool)) Add(shape, f, Sort.Bool);
                else if (kind.IsEnum || kind == typeof(byte)) Add(shape, f, Sort.Small);
                else if (kind == typeof(int)) Add(shape, f, Sort.Int);
                else if (kind == typeof(float)) Add(shape, f, Sort.Float);
                else if (kind == typeof(Vector3)) Add(shape, f, Sort.Vector);
                else if (kind == typeof(string)) Add(shape, f, Sort.Text);
                else if (kind == typeof(Dice)) Add(shape, f, Sort.Dice);
                else if (thing == typeof(int) || thing == typeof(float) || thing == typeof(bool)) shape.parts.Add(new Part { field = f, sort = Sort.Numbers, thing = thing });
                else if (list && !thing.IsPrimitive) shape.parts.Add(new Part { field = f, sort = Sort.List, thing = thing, of = Of(thing) });
                else if (fields.Find(l => l.FieldType == typeof(List<>).MakeGenericType(kind)) is { } from) shape.parts.Add(new Part { field = f, sort = Sort.Pick, from = from });
                else throw new NotSupportedException($"{type.Name}.{f.Name} is a {kind.Name}, which can't be shared. Mark it [Own] if it needn't be.");
                for (int i = had; i < shape.parts.Count; i++) shape.parts[i].atStart = Marked<AtStartAttribute>(f);
            }
            return shape;
        }

        static void Add(Shape s, FieldInfo f, Sort sort) => s.parts.Add(new Part { field = f, sort = sort });

        // The mark's on the property, for one that keeps its own field.
        static bool Marked<T>(FieldInfo f) where T : Attribute
        {
            if (f.IsDefined(typeof(T), false)) return true;
            if (!f.Name.StartsWith("<")) return false;
            string name = f.Name.Substring(1, f.Name.IndexOf('>') - 1);
            var p = f.DeclaringType.GetProperty(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.DeclaredOnly);
            return p != null && p.IsDefined(typeof(T), false);
        }

        /// <summary>Throws if there's anything in it that can't be copied.</summary>
        public static void Check(Type type) => Of(type);

        public static void Write(Packer p, object sim) => Write(p, sim, Of(sim.GetType()));

        static void Write(Packer p, object it, Shape shape)
        {
            foreach (var part in shape.parts)
            {
                object v = part.field.GetValue(it);
                switch (part.sort)
                {
                    case Sort.Bool: p.Bool((bool)v); break;
                    case Sort.Small: p.Byte(Convert.ToInt32(v)); break;
                    case Sort.Int: p.Int((int)v); break;
                    case Sort.Float: p.Float(float.IsFinite((float)v) ? (float)v : 1e9f); break;
                    case Sort.Vector: p.Vector((Vector3)v); break;
                    case Sort.Text: p.Bool(v != null).Text((string)v, MostText); break;
                    case Sort.Dice: p.UInt((uint)DiceState.GetValue(v)); break;
                    case Sort.Numbers:
                        var numbers = (IList)v;
                        int many = Mathf.Min(MostInList, numbers.Count);
                        p.Byte(many);
                        for (int i = 0; i < many; i++) p.Float(Convert.ToSingle(numbers[i]));
                        break;
                    case Sort.Pick: p.Byte(v == null ? 255 : ((IList)part.from.GetValue(it)).IndexOf(v)); break;
                    case Sort.List:
                        var list = (IList)v;
                        int n = Mathf.Min(MostInList, list.Count);
                        p.Byte(n);
                        for (int i = 0; i < n; i++) Write(p, list[i], part.of);
                        break;
                }
            }
        }

        /// <param name="fresh">A move's begun: all of it. Otherwise only what's been decided, and what counts and moves is left to this machine.</param>
        public static void Read(Unpacker u, object sim, bool fresh) => Read(u, sim, Of(sim.GetType()), fresh);

        static void Read(Unpacker u, object it, Shape shape, bool fresh)
        {
            foreach (var part in shape.parts)
            {
                var f = part.field;
                bool take = fresh || !part.atStart;
                switch (part.sort)
                {
                    case Sort.Bool: bool yes = u.Bool(); if (take) f.SetValue(it, yes); break;
                    case Sort.Small: byte small = u.Byte(); if (take) f.SetValue(it, f.FieldType.IsEnum ? Enum.ToObject(f.FieldType, small) : small); break;
                    case Sort.Int: int whole = u.Int(); if (take) f.SetValue(it, whole); break;
                    case Sort.Float: float number = u.Float(); if (fresh) f.SetValue(it, number); break;
                    case Sort.Vector: Vector3 place = u.Vector(); if (fresh) f.SetValue(it, place); break;
                    case Sort.Text: bool any = u.Bool(); string s = u.Text(MostText); if (take) f.SetValue(it, any ? s : null); break;
                    case Sort.Dice: uint state = u.UInt(); if (fresh) DiceState.SetValue(f.GetValue(it), state); break;
                    case Sort.Pick:
                        int which = u.Byte();
                        var all = (IList)part.from.GetValue(it);
                        f.SetValue(it, which < all.Count ? all[which] : null);
                        break;
                    case Sort.Numbers:
                        var numbers = (IList)f.GetValue(it);
                        int many = u.Byte();
                        bool lay = part.thing == typeof(float) ? fresh : take;
                        if (lay) Fit(numbers, many, part.thing);
                        for (int i = 0; i < many; i++)
                        {
                            float each = u.Float();
                            if (lay) numbers[i] = Convert.ChangeType(each, part.thing);
                        }
                        break;
                    case Sort.List:
                        var list = (IList)f.GetValue(it);
                        int n = u.Byte();
                        if (list.IsFixedSize) Fit(list, n, part.thing);
                        while (list.Count > n) list.RemoveAt(list.Count - 1);
                        for (int i = 0; i < n; i++)
                        {
                            object thing = i < list.Count ? list[i] : Activator.CreateInstance(part.thing, nonPublic: true);
                            Read(u, thing, part.of, true);
                            if (i < list.Count) list[i] = thing;   // a struct's a copy
                            else list.Add(thing);
                        }
                        break;
                }
            }
        }

        // As many as the host has. An array can't change, so it had better be the same.
        static void Fit(IList list, int many, Type of)
        {
            if (list.Count == many) return;
            if (list.IsFixedSize) throw new BadMessage("a different number of something");
            while (list.Count > many) list.RemoveAt(list.Count - 1);
            while (list.Count < many) list.Add(Activator.CreateInstance(of));
        }

        /// <summary>The numbers of the creatures in it, on this machine, always in the same order.</summary>
        public static void Bodies(object sim, List<int> into)
        {
            into.Clear();
            Bodies(sim, Of(sim.GetType()), into);
        }

        static void Bodies(object it, Shape shape, List<int> into)
        {
            foreach (var f in shape.bodies) into.Add((int)f.GetValue(it));
            foreach (var part in shape.parts)
                if (part.sort == Sort.List && Any(part.of)) foreach (var thing in (IList)part.field.GetValue(it)) Bodies(thing, part.of, into);
        }

        static bool Any(Shape s) => s.bodies.Count > 0 || s.parts.Exists(p => p.sort == Sort.List && Any(p.of));

        /// <summary>A number that changes when anything's decided in it, but not as things merely move and count down.</summary>
        public static int Decided(object sim) => Decided(sim, Of(sim.GetType()), 17);

        static int Decided(object it, Shape shape, int sum)
        {
            unchecked
            {
                foreach (var part in shape.parts)
                    switch (part.sort)
                    {
                        case Sort.Bool: sum = sum * 31 + ((bool)part.field.GetValue(it) ? 1 : 2); break;
                        case Sort.Small: sum = sum * 31 + Convert.ToInt32(part.field.GetValue(it)); break;
                        case Sort.Int: sum = sum * 31 + (int)part.field.GetValue(it); break;
                        case Sort.Text: sum = sum * 31 + (part.field.GetValue(it) is string s ? s.Length + 7 : 0); break;
                        case Sort.Numbers:
                            var numbers = (IList)part.field.GetValue(it);
                            sum = sum * 31 + numbers.Count;
                            if (part.thing != typeof(float)) foreach (var each in numbers) sum = sum * 31 + Convert.ToInt32(each);
                            break;
                        case Sort.List:
                            var list = (IList)part.field.GetValue(it);
                            sum = sum * 31 + list.Count;
                            foreach (var thing in list) sum = Decided(thing, part.of, sum);
                            break;
                    }
                return sum;
            }
        }
    }
}
