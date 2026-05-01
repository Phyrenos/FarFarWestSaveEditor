using System.Buffers.Binary;
using System.Text;

namespace FfwEditor.Core.Gvas;

public sealed class Reader
{
    public readonly byte[] Buf;
    public int P;

    public Reader(byte[] buf) { Buf = buf; P = 0; }

    public byte[] Read(int n)
    {
        if (n < 0) throw new ArgumentException($"negative read length {n}");
        if (P + n > Buf.Length)
            throw new EndOfStreamException($"read past end (need {n}, have {Buf.Length - P})");
        var slice = new byte[n];
        Buffer.BlockCopy(Buf, P, slice, 0, n);
        P += n;
        return slice;
    }

    public sbyte I8() => (sbyte)Read(1)[0];
    public byte U8() => Read(1)[0];
    public short I16() { var b = Read(2); return BinaryPrimitives.ReadInt16LittleEndian(b); }
    public ushort U16() { var b = Read(2); return BinaryPrimitives.ReadUInt16LittleEndian(b); }
    public int I32() { var b = Read(4); return BinaryPrimitives.ReadInt32LittleEndian(b); }
    public uint U32() { var b = Read(4); return BinaryPrimitives.ReadUInt32LittleEndian(b); }
    public long I64() { var b = Read(8); return BinaryPrimitives.ReadInt64LittleEndian(b); }
    public ulong U64() { var b = Read(8); return BinaryPrimitives.ReadUInt64LittleEndian(b); }
    public float F32() { var b = Read(4); return BinaryPrimitives.ReadSingleLittleEndian(b); }
    public double F64() { var b = Read(8); return BinaryPrimitives.ReadDoubleLittleEndian(b); }

    public string Guid16()
    {
        var b = Read(16);
        return Convert.ToHexString(b).ToLowerInvariant();
    }

    public string FString()
    {
        int n = I32();
        if (n == 0) return "";
        if (n > 0)
        {
            var data = Read(n);
            int len = data.Length;
            if (len > 0 && data[len - 1] == 0) len -= 1;
            return Encoding.UTF8.GetString(data, 0, len);
        }
        n = -n;
        var data2 = Read(n * 2);
        int len2 = data2.Length;
        if (len2 >= 2 && data2[len2 - 1] == 0 && data2[len2 - 2] == 0) len2 -= 2;
        return Encoding.Unicode.GetString(data2, 0, len2);
    }

    public bool PlausibleFStringAt(int pos)
    {
        if (pos < 0 || pos + 4 > Buf.Length) return false;
        if (Buf[pos] == 0) return false;
        int n = BinaryPrimitives.ReadInt32LittleEndian(Buf.AsSpan(pos, 4));
        if (n == 0) return true;
        if (n > 0)
        {
            if (n > 4096 || pos + 4 + n > Buf.Length) return false;
            return Buf[pos + 4 + n - 1] == 0;
        }
        n = -n;
        return n <= 4096 && pos + 4 + n * 2 <= Buf.Length;
    }
}
