namespace FfwEditor.Core.Gvas;

using Dict = System.Collections.Generic.Dictionary<string, object?>;

public sealed class GvasFile
{
    public GvasHeader Header { get; set; } = new();
    public List<Dict> Properties { get; set; } = new();
    public byte[] PreProperties { get; set; } = Array.Empty<byte>();
    public byte[] Trailing { get; set; } = Array.Empty<byte>();

    public static GvasFile Parse(byte[] data)
    {
        var r = new Reader(data);
        var header = GvasHeader.Read(r);

        var pre = Array.Empty<byte>();
        if (!r.PlausibleFStringAt(r.P) && r.P < r.Buf.Length && r.Buf[r.P] == 0 && r.PlausibleFStringAt(r.P + 1))
            pre = r.Read(1);

        var props = PropertyCodec.ReadProperties(r);
        var trailing = new byte[r.Buf.Length - r.P];
        Buffer.BlockCopy(r.Buf, r.P, trailing, 0, trailing.Length);

        return new GvasFile { Header = header, Properties = props, PreProperties = pre, Trailing = trailing };
    }

    public byte[] Serialize()
    {
        var w = new Writer();
        Header.Write(w);
        w.Write(PreProperties);
        PropertyCodec.WriteProperties(w, Properties);
        w.Write(Trailing);
        return w.GetValue();
    }
}
