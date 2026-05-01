using System.Buffers.Binary;
using System.Text;

namespace FfwEditor.Core.Gvas;

public sealed class Writer
{
    private readonly MemoryStream _ms = new();

    public byte[] GetValue() => _ms.ToArray();

    public void Write(byte[] b) => _ms.Write(b, 0, b.Length);
    public void Write(ReadOnlySpan<byte> b) => _ms.Write(b);

    public void I8(sbyte v) => _ms.WriteByte((byte)v);
    public void U8(byte v) => _ms.WriteByte(v);

    public void I16(short v) { Span<byte> b = stackalloc byte[2]; BinaryPrimitives.WriteInt16LittleEndian(b, v); _ms.Write(b); }
    public void U16(ushort v) { Span<byte> b = stackalloc byte[2]; BinaryPrimitives.WriteUInt16LittleEndian(b, v); _ms.Write(b); }
    public void I32(int v) { Span<byte> b = stackalloc byte[4]; BinaryPrimitives.WriteInt32LittleEndian(b, v); _ms.Write(b); }
    public void U32(uint v) { Span<byte> b = stackalloc byte[4]; BinaryPrimitives.WriteUInt32LittleEndian(b, v); _ms.Write(b); }
    public void I64(long v) { Span<byte> b = stackalloc byte[8]; BinaryPrimitives.WriteInt64LittleEndian(b, v); _ms.Write(b); }
    public void U64(ulong v) { Span<byte> b = stackalloc byte[8]; BinaryPrimitives.WriteUInt64LittleEndian(b, v); _ms.Write(b); }
    public void F32(float v) { Span<byte> b = stackalloc byte[4]; BinaryPrimitives.WriteSingleLittleEndian(b, v); _ms.Write(b); }
    public void F64(double v) { Span<byte> b = stackalloc byte[8]; BinaryPrimitives.WriteDoubleLittleEndian(b, v); _ms.Write(b); }

    public void Guid32(string hex32)
    {
        if (hex32.Length != 32) throw new ArgumentException("guid must be 32 hex chars");
        Write(Convert.FromHexString(hex32));
    }

    public void FString(string s)
    {
        if (s.Length == 0) { I32(0); return; }
        bool ascii = true;
        for (int i = 0; i < s.Length; i++) { if (s[i] > 0x7F) { ascii = false; break; } }
        if (ascii)
        {
            var data = new byte[s.Length + 1];
            Encoding.ASCII.GetBytes(s, 0, s.Length, data, 0);
            data[s.Length] = 0;
            I32(data.Length);
            Write(data);
        }
        else
        {
            var enc = Encoding.Unicode.GetBytes(s);
            var data = new byte[enc.Length + 2];
            Buffer.BlockCopy(enc, 0, data, 0, enc.Length);
            I32(-(data.Length / 2));
            Write(data);
        }
    }
}
