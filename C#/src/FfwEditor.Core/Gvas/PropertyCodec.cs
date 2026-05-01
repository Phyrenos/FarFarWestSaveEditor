namespace FfwEditor.Core.Gvas;

using Dict = System.Collections.Generic.Dictionary<string, object?>;
using DictList = System.Collections.Generic.List<System.Collections.Generic.Dictionary<string, object?>>;

public static class PropertyCodec
{
    // ---- meta -----------------------------------------------------------
    public static Dict ReadTypeMeta(Reader r, string type)
    {
        var meta = new Dict { ["kind"] = r.I32() };
        switch (type)
        {
            case "StructProperty":
                meta["struct_type"] = r.FString();
                meta["struct_path_flag"] = r.I32();
                meta["struct_path"] = r.FString();
                meta["struct_unknown"] = r.I32();
                meta["struct_guid"] = r.FString();
                meta["struct_tail"] = r.I32();
                return meta;
            case "ByteProperty":
                meta["enum_type"] = r.FString();
                meta["enum_path_flag"] = r.I32();
                meta["enum_path"] = r.FString();
                meta["enum_tail"] = r.I32();
                return meta;
            case "ArrayProperty":
                meta["inner_type"] = r.FString();
                meta["inner_meta"] = ReadTypeMeta(r, (string)meta["inner_type"]!);
                return meta;
            case "MapProperty":
                meta["key_type"] = r.FString();
                meta["key_meta"] = ReadTypeMeta(r, (string)meta["key_type"]!);
                meta["value_type"] = r.FString();
                meta["value_meta"] = ReadTypeMeta(r, (string)meta["value_type"]!);
                return meta;
            case "SetProperty":
                meta["inner_type"] = r.FString();
                meta["inner_meta"] = ReadTypeMeta(r, (string)meta["inner_type"]!);
                return meta;
        }
        return meta;
    }

    // ---- properties -----------------------------------------------------
    public static Dict ReadProperty(Reader r, string name)
    {
        string type = r.FString();
        int metaStart = r.P;
        var meta = ReadTypeMeta(r, type);
        var metaRaw = new byte[r.P - metaStart];
        Buffer.BlockCopy(r.Buf, metaStart, metaRaw, 0, metaRaw.Length);

        int size = r.I32();
        byte terminator = r.U8();
        if (terminator != 0) throw new InvalidDataException($"expected 0 terminator for {name}, got {terminator}");

        int valueStart = r.P;
        int valueEnd = valueStart + size;
        if (valueEnd > r.Buf.Length)
            throw new EndOfStreamException($"property {name} value overruns file (need {size}, have {r.Buf.Length - r.P})");

        var p = new Dict
        {
            ["_name"] = name,
            ["_type"] = type,
            ["_format"] = "ffw",
            ["_size"] = size,
            ["_meta"] = meta,
            ["_meta_raw"] = Convert.ToBase64String(metaRaw),
        };
        FlattenMeta(p, meta);

        try
        {
            p["value"] = ReadValue(r, type, meta, size);
        }
        catch (Exception exc)
        {
            r.P = valueStart;
            p["_raw"] = Convert.ToBase64String(r.Read(size));
            p["_parse_error"] = exc.Message;
            return p;
        }

        if (r.P < valueEnd)
            p["_value_trailing"] = Convert.ToBase64String(r.Read(valueEnd - r.P));
        else if (r.P > valueEnd)
            throw new InvalidDataException($"property {name} consumed past declared size");
        return p;
    }

    private static void FlattenMeta(Dict p, Dict meta)
    {
        if (meta.ContainsKey("struct_type"))
        {
            p["struct_type"] = meta["struct_type"];
            p["struct_path"] = meta["struct_path"];
            p["struct_guid"] = meta["struct_guid"];
        }
        if (meta.ContainsKey("enum_type"))
        {
            p["enum"] = meta["enum_type"];
            p["enum_path"] = meta["enum_path"];
        }
        if (meta.ContainsKey("inner_type")) p["inner_type"] = meta["inner_type"];
        if (meta.ContainsKey("key_type"))
        {
            p["key_type"] = meta["key_type"];
            p["value_type"] = meta["value_type"];
        }
    }

    public static List<Dict> ReadProperties(Reader r)
    {
        var list = new List<Dict>();
        while (true)
        {
            string name = r.FString();
            if (name == "None") break;
            list.Add(ReadProperty(r, name));
        }
        return list;
    }

    // ---- value reads ----------------------------------------------------
    public static object? ReadValue(Reader r, string type, Dict meta, int size)
    {
        switch (type)
        {
            case "BoolProperty": return r.U8() != 0;
            case "ByteProperty": return size == 1 ? (object)r.U8() : r.FString();
            case "EnumProperty": return r.FString();
            case "StructProperty": return ReadStructValue(r, meta.TryGetValue("struct_type", out var st) ? (string)(st ?? "")! : "", size);
            case "ArrayProperty": return ReadArrayValue(r, (string)meta["inner_type"]!, (Dict)meta["inner_meta"]!);
            case "MapProperty": return ReadMapValue(r, (string)meta["key_type"]!, (Dict)meta["key_meta"]!, (string)meta["value_type"]!, (Dict)meta["value_meta"]!);
            case "SetProperty":
                {
                    int removed = r.I32();
                    int n = r.I32();
                    var items = new List<object?>(n);
                    for (int i = 0; i < n; i++) items.Add(ReadInlineValue(r, (string)meta["inner_type"]!, (Dict)meta["inner_meta"]!));
                    return new Dict { ["num_keys_to_remove"] = removed, ["items"] = items };
                }
            case "IntProperty": return r.I32();
            case "Int64Property": return r.I64();
            case "UInt32Property": return r.U32();
            case "UInt64Property": return r.U64();
            case "FloatProperty": return r.F32();
            case "DoubleProperty": return r.F64();
            case "StrProperty":
            case "NameProperty":
            case "ObjectProperty": return r.FString();
            case "SoftObjectProperty": return new Dict { ["asset"] = r.FString(), ["sub_path"] = r.FString() };
        }
        return new Dict { ["_raw"] = Convert.ToBase64String(r.Read(size)) };
    }

    public static object? ReadStructValue(Reader r, string structType, int size)
    {
        switch (structType)
        {
            case "Vector":
            case "Vector3f":
                return size == 12
                    ? new Dict { ["x"] = r.F32(), ["y"] = r.F32(), ["z"] = r.F32() }
                    : new Dict { ["x"] = r.F64(), ["y"] = r.F64(), ["z"] = r.F64() };
            case "Rotator":
            case "Rotator3f":
                return size == 12
                    ? new Dict { ["pitch"] = r.F32(), ["yaw"] = r.F32(), ["roll"] = r.F32() }
                    : new Dict { ["pitch"] = r.F64(), ["yaw"] = r.F64(), ["roll"] = r.F64() };
            case "Quat":
            case "Quat4f":
                return size == 16
                    ? new Dict { ["x"] = r.F32(), ["y"] = r.F32(), ["z"] = r.F32(), ["w"] = r.F32() }
                    : new Dict { ["x"] = r.F64(), ["y"] = r.F64(), ["z"] = r.F64(), ["w"] = r.F64() };
            case "Color":
                return new Dict { ["b"] = r.U8(), ["g"] = r.U8(), ["r"] = r.U8(), ["a"] = r.U8() };
            case "LinearColor":
                return new Dict { ["r"] = r.F32(), ["g"] = r.F32(), ["b"] = r.F32(), ["a"] = r.F32() };
            case "Guid": return r.Guid16();
            case "DateTime":
            case "Timespan": return r.I64();
            case "IntPoint": return new Dict { ["x"] = r.I32(), ["y"] = r.I32() };
        }
        return ReadProperties(r);
    }

    private static List<object?> ReadArrayValue(Reader r, string innerType, Dict innerMeta)
    {
        int n = r.I32();
        var list = new List<object?>(n);
        for (int i = 0; i < n; i++) list.Add(ReadInlineValue(r, innerType, innerMeta));
        return list;
    }

    private static Dict ReadMapValue(Reader r, string keyType, Dict keyMeta, string valueType, Dict valueMeta)
    {
        int removed = r.I32();
        int n = r.I32();
        var items = new List<object?>(n);
        for (int i = 0; i < n; i++)
        {
            items.Add(new Dict
            {
                ["key"] = ReadInlineValue(r, keyType, keyMeta),
                ["value"] = ReadInlineValue(r, valueType, valueMeta),
            });
        }
        return new Dict { ["num_keys_to_remove"] = removed, ["items"] = items };
    }

    public static object? ReadInlineValue(Reader r, string type, Dict meta)
    {
        switch (type)
        {
            case "BoolProperty": return r.U8() != 0;
            case "ByteProperty": return r.U8();
            case "IntProperty": return r.I32();
            case "Int64Property": return r.I64();
            case "UInt32Property": return r.U32();
            case "UInt64Property": return r.U64();
            case "FloatProperty": return r.F32();
            case "DoubleProperty": return r.F64();
            case "StrProperty":
            case "NameProperty":
            case "EnumProperty":
            case "ObjectProperty": return r.FString();
            case "SoftObjectProperty": return new Dict { ["asset"] = r.FString(), ["sub_path"] = r.FString() };
            case "StructProperty": return ReadStructValue(r, meta.TryGetValue("struct_type", out var st) ? (string)(st ?? "")! : "", 0);
        }
        throw new NotImplementedException($"inline read for {type}");
    }

    // ---- writers --------------------------------------------------------
    public static void WriteProperties(Writer w, List<Dict> props)
    {
        foreach (var p in props)
        {
            w.FString((string)p["_name"]!);
            WriteProperty(w, p);
        }
        w.FString("None");
    }

    public static void WriteProperty(Writer w, Dict p)
    {
        string type = (string)p["_type"]!;
        w.FString(type);
        var value = WriteValueBytes(p);
        w.Write(Convert.FromBase64String((string)p["_meta_raw"]!));
        w.I32(value.Length);
        w.U8(0);
        w.Write(value);
    }

    private static byte[] WriteValueBytes(Dict p)
    {
        if (p.ContainsKey("_raw")) return Convert.FromBase64String((string)p["_raw"]!);
        var w = new Writer();
        var meta = p.TryGetValue("_meta", out var m) && m is Dict md ? md : new Dict();
        WriteValue(w, (string)p["_type"]!, meta, p["value"]);
        if (p.ContainsKey("_value_trailing"))
            w.Write(Convert.FromBase64String((string)p["_value_trailing"]!));
        return w.GetValue();
    }

    public static void WriteValue(Writer w, string type, Dict meta, object? value)
    {
        switch (type)
        {
            case "BoolProperty": w.U8((value is bool b && b) ? (byte)1 : (byte)0); return;
            case "ByteProperty":
                if (value is byte by) w.U8(by);
                else if (value is int bi) w.U8((byte)bi);
                else if (value is long bl) w.U8((byte)bl);
                else w.FString((string)value!);
                return;
            case "EnumProperty": w.FString((string)value!); return;
            case "StructProperty":
                WriteStructValue(w, meta.TryGetValue("struct_type", out var st) ? (string)(st ?? "")! : "", value);
                return;
            case "ArrayProperty":
                {
                    var list = (System.Collections.IList)value!;
                    w.I32(list.Count);
                    foreach (var item in list)
                        WriteInlineValue(w, (string)meta["inner_type"]!, (Dict)meta["inner_meta"]!, item);
                    return;
                }
            case "MapProperty":
                {
                    var d = (Dict)value!;
                    w.I32(d.TryGetValue("num_keys_to_remove", out var rm) ? Convert.ToInt32(rm) : 0);
                    var items = (System.Collections.IList)d["items"]!;
                    w.I32(items.Count);
                    foreach (Dict item in items)
                    {
                        WriteInlineValue(w, (string)meta["key_type"]!, (Dict)meta["key_meta"]!, item["key"]);
                        WriteInlineValue(w, (string)meta["value_type"]!, (Dict)meta["value_meta"]!, item["value"]);
                    }
                    return;
                }
            case "SetProperty":
                {
                    var d = (Dict)value!;
                    w.I32(d.TryGetValue("num_keys_to_remove", out var rm) ? Convert.ToInt32(rm) : 0);
                    var items = (System.Collections.IList)d["items"]!;
                    w.I32(items.Count);
                    foreach (var item in items)
                        WriteInlineValue(w, (string)meta["inner_type"]!, (Dict)meta["inner_meta"]!, item);
                    return;
                }
            case "IntProperty": w.I32(Convert.ToInt32(value)); return;
            case "Int64Property": w.I64(Convert.ToInt64(value)); return;
            case "UInt32Property": w.U32(Convert.ToUInt32(value)); return;
            case "UInt64Property": w.U64(Convert.ToUInt64(value)); return;
            case "FloatProperty": w.F32(Convert.ToSingle(value)); return;
            case "DoubleProperty": w.F64(Convert.ToDouble(value)); return;
            case "StrProperty":
            case "NameProperty":
            case "ObjectProperty": w.FString((string)value!); return;
            case "SoftObjectProperty":
                {
                    var d = (Dict)value!;
                    w.FString((string)d["asset"]!);
                    w.FString(d.TryGetValue("sub_path", out var sp) ? (string)(sp ?? "")! : "");
                    return;
                }
        }
        if (value is Dict raw && raw.ContainsKey("_raw"))
        {
            w.Write(Convert.FromBase64String((string)raw["_raw"]!));
            return;
        }
        throw new NotImplementedException($"write {type}");
    }

    public static void WriteStructValue(Writer w, string structType, object? value)
    {
        switch (structType)
        {
            case "Vector":
            case "Vector3f":
                {
                    var d = (Dict)value!;
                    w.F32(Convert.ToSingle(d["x"])); w.F32(Convert.ToSingle(d["y"])); w.F32(Convert.ToSingle(d["z"]));
                    return;
                }
            case "Rotator":
            case "Rotator3f":
                {
                    var d = (Dict)value!;
                    w.F32(Convert.ToSingle(d["pitch"])); w.F32(Convert.ToSingle(d["yaw"])); w.F32(Convert.ToSingle(d["roll"]));
                    return;
                }
            case "Quat":
            case "Quat4f":
                {
                    var d = (Dict)value!;
                    w.F32(Convert.ToSingle(d["x"])); w.F32(Convert.ToSingle(d["y"])); w.F32(Convert.ToSingle(d["z"])); w.F32(Convert.ToSingle(d["w"]));
                    return;
                }
            case "Color":
                {
                    var d = (Dict)value!;
                    w.U8(Convert.ToByte(d["b"])); w.U8(Convert.ToByte(d["g"])); w.U8(Convert.ToByte(d["r"])); w.U8(Convert.ToByte(d["a"]));
                    return;
                }
            case "LinearColor":
                {
                    var d = (Dict)value!;
                    w.F32(Convert.ToSingle(d["r"])); w.F32(Convert.ToSingle(d["g"])); w.F32(Convert.ToSingle(d["b"])); w.F32(Convert.ToSingle(d["a"]));
                    return;
                }
            case "Guid": w.Guid32((string)value!); return;
            case "DateTime":
            case "Timespan": w.I64(Convert.ToInt64(value)); return;
            case "IntPoint":
                {
                    var d = (Dict)value!;
                    w.I32(Convert.ToInt32(d["x"])); w.I32(Convert.ToInt32(d["y"]));
                    return;
                }
        }
        WriteProperties(w, (List<Dict>)value!);
    }

    public static void WriteInlineValue(Writer w, string type, Dict meta, object? value)
    {
        switch (type)
        {
            case "BoolProperty": w.U8((value is bool b && b) ? (byte)1 : (byte)0); return;
            case "ByteProperty": w.U8(Convert.ToByte(value)); return;
            case "IntProperty": w.I32(Convert.ToInt32(value)); return;
            case "Int64Property": w.I64(Convert.ToInt64(value)); return;
            case "UInt32Property": w.U32(Convert.ToUInt32(value)); return;
            case "UInt64Property": w.U64(Convert.ToUInt64(value)); return;
            case "FloatProperty": w.F32(Convert.ToSingle(value)); return;
            case "DoubleProperty": w.F64(Convert.ToDouble(value)); return;
            case "StrProperty":
            case "NameProperty":
            case "EnumProperty":
            case "ObjectProperty": w.FString((string)value!); return;
            case "SoftObjectProperty":
                {
                    var d = (Dict)value!;
                    w.FString((string)d["asset"]!);
                    w.FString(d.TryGetValue("sub_path", out var sp) ? (string)(sp ?? "")! : "");
                    return;
                }
            case "StructProperty":
                WriteStructValue(w, meta.TryGetValue("struct_type", out var st) ? (string)(st ?? "")! : "", value);
                return;
        }
        throw new NotImplementedException($"inline write for {type}");
    }
}
