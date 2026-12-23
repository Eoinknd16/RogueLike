using System;
using System.Text;
using UnityEngine;

namespace Roguelike.Net
{
    /// <summary>A message that doesn't make sense: cut short, too long, or not a number. Whoever sent it is ignored.</summary>
    public sealed class BadMessage : Exception
    {
        public BadMessage(string why) : base(why) { }
    }

    /// <summary>Writes one message. Kept and used again, so sending makes no garbage.</summary>
    public sealed class Packer
    {
        byte[] buffer = new byte[512];
        int length;

        public ArraySegment<byte> Message => new(buffer, 0, length);

        public Packer Start(byte kind)
        {
            length = 0;
            return Byte(kind);
        }

        void Room(int more)
        {
            if (length + more > buffer.Length) Array.Resize(ref buffer, Mathf.Max(buffer.Length * 2, length + more));
        }

        public Packer Byte(int v)
        {
            Room(1);
            buffer[length++] = (byte)v;
            return this;
        }

        public Packer Bool(bool v) => Byte(v ? 1 : 0);
        public Packer UShort(int v) => Byte(v).Byte(v >> 8);
        public Packer Short(float v) => UShort((ushort)(short)Mathf.Clamp(Mathf.RoundToInt(v), short.MinValue, short.MaxValue));
        public Packer Int(int v) => UShort(v).UShort(v >> 16);
        public Packer UInt(uint v) => Int(unchecked((int)v));
        public Packer Float(float v) => Int(BitConverter.SingleToInt32Bits(v));
        public Packer Vector(Vector3 v) => Float(v.x).Float(v.y).Float(v.z);
        /// <summary>Any number of degrees, to about a two-hundredth of one.</summary>
        public Packer Angle(float degrees) => UShort(Mathf.RoundToInt(Mathf.Repeat(degrees, 360f) / 360f * 65536f));
        /// <summary>0 to 1.</summary>
        public Packer Share(float v) => Byte(Mathf.RoundToInt(Mathf.Clamp01(v) * 255f));

        /// <param name="most">Bytes. Anything longer is cut.</param>
        public Packer Text(string v, int most = 64)
        {
            v ??= "";
            while (Encoding.UTF8.GetByteCount(v) > most) v = v.Substring(0, v.Length - 1);
            int n = Encoding.UTF8.GetByteCount(v);
            UShort(n);
            Room(n);
            length += Encoding.UTF8.GetBytes(v, 0, v.Length, buffer, length);
            return this;
        }
    }

    /// <summary>Reads one message. It came from somebody else's machine, so every read checks there's something there.</summary>
    public sealed class Unpacker
    {
        ArraySegment<byte> message;
        int at;

        public Unpacker Open(ArraySegment<byte> from)
        {
            message = from;
            at = 0;
            return this;
        }

        public int Left => message.Count - at;

        /// <summary>A copy of what's left, for reading later.</summary>
        public ArraySegment<byte> Rest()
        {
            var copy = new byte[Left];
            Array.Copy(message.Array, message.Offset + at, copy, 0, copy.Length);
            at = message.Count;
            return new ArraySegment<byte>(copy);
        }

        public byte Byte()
        {
            if (at >= message.Count) throw new BadMessage("cut short");
            return message.Array[message.Offset + at++];
        }

        public bool Bool() => Byte() != 0;

        public int UShort()
        {
            int low = Byte();
            return low | Byte() << 8;
        }

        public int Short() => (short)UShort();

        public int Int()
        {
            int low = UShort();
            return low | UShort() << 16;
        }

        public uint UInt() => unchecked((uint)Int());

        public float Float()
        {
            float v = BitConverter.Int32BitsToSingle(Int());
            if (float.IsNaN(v) || float.IsInfinity(v)) throw new BadMessage("not a number");
            return v;
        }

        /// <summary>A place. No map is anywhere near this big.</summary>
        public Vector3 Vector()
        {
            var v = new Vector3(Float(), Float(), Float());
            if (Mathf.Abs(v.x) > 1e5f || Mathf.Abs(v.y) > 1e5f || Mathf.Abs(v.z) > 1e5f) throw new BadMessage("off the map");
            return v;
        }

        public float Angle() => UShort() / 65536f * 360f;
        public float Share() => Byte() / 255f;

        /// <param name="most">Bytes. Longer than this isn't honest.</param>
        public string Text(int most = 64)
        {
            int n = UShort();
            if (n > most || n > Left) throw new BadMessage("too much text");
            string s = Encoding.UTF8.GetString(message.Array, message.Offset + at, n);
            at += n;
            return s;
        }
    }
}
