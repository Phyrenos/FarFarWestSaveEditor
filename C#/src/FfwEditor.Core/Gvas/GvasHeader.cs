namespace FfwEditor.Core.Gvas;

public sealed class CustomVersion
{
    public string Guid { get; set; } = "";
    public int Version { get; set; }
}

public sealed class GvasHeader
{
    public int SaveGameFileVersion;
    public int PackageFileUe4Version;
    public int? PackageFileUe5Version;
    public short EngineVersionMajor;
    public short EngineVersionMinor;
    public short EngineVersionPatch;
    public int EngineVersionChangelist;
    public string EngineVersionBranch = "";
    public int CustomVersionsFormat;
    public List<CustomVersion> CustomVersions = new();
    public string SaveGameClassName = "";

    public static GvasHeader Read(Reader r)
    {
        var magic = r.Read(4);
        if (!(magic[0] == 'G' && magic[1] == 'V' && magic[2] == 'A' && magic[3] == 'S'))
            throw new InvalidDataException($"bad magic {Convert.ToHexString(magic)}");

        var h = new GvasHeader();
        h.SaveGameFileVersion = r.I32();
        h.PackageFileUe4Version = r.I32();
        h.PackageFileUe5Version = h.SaveGameFileVersion >= 3 ? r.I32() : (int?)null;
        h.EngineVersionMajor = r.I16();
        h.EngineVersionMinor = r.I16();
        h.EngineVersionPatch = r.I16();
        h.EngineVersionChangelist = r.I32();
        h.EngineVersionBranch = r.FString();
        h.CustomVersionsFormat = r.I32();
        int n = r.I32();
        for (int i = 0; i < n; i++)
            h.CustomVersions.Add(new CustomVersion { Guid = r.Guid16(), Version = r.I32() });
        h.SaveGameClassName = r.FString();
        return h;
    }

    public void Write(Writer w)
    {
        w.Write(new byte[] { (byte)'G', (byte)'V', (byte)'A', (byte)'S' });
        w.I32(SaveGameFileVersion);
        w.I32(PackageFileUe4Version);
        if (SaveGameFileVersion >= 3) w.I32(PackageFileUe5Version ?? 0);
        w.I16(EngineVersionMajor);
        w.I16(EngineVersionMinor);
        w.I16(EngineVersionPatch);
        w.I32(EngineVersionChangelist);
        w.FString(EngineVersionBranch);
        w.I32(CustomVersionsFormat);
        w.I32(CustomVersions.Count);
        foreach (var cv in CustomVersions) { w.Guid32(cv.Guid); w.I32(cv.Version); }
        w.FString(SaveGameClassName);
    }
}
