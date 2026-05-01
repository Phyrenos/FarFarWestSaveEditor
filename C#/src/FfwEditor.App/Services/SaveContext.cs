using System.Text.RegularExpressions;
using FfwEditor.Core;
using FfwEditor.Core.Gvas;

namespace FfwEditor.App.Services;

using Dict = System.Collections.Generic.Dictionary<string, object?>;
using DictList = System.Collections.Generic.List<System.Collections.Generic.Dictionary<string, object?>>;

public sealed class SaveContext
{
    private const string PartySuffix = "NicoArnoEvilRaptorFireshineRobbo";

    public event EventHandler? Changed;
    public event EventHandler? SaveIdentityChanged;

    public byte[]? Key { get; private set; }
    public string? SavePath { get; private set; }
    public GvasFile? Gvas { get; private set; }

    public string SaveDirectory { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "FarFarWest",
        "Saved",
        "SaveGames");

    public string FileName => SavePath is null ? "No save loaded" : Path.GetFileName(SavePath);

    public string? FindDefaultSave()
    {
        if (!Directory.Exists(SaveDirectory)) return null;
        return Directory.EnumerateFiles(SaveDirectory, "*.save")
            .Where(path => Regex.IsMatch(Path.GetFileNameWithoutExtension(path), @"^\d+$"))
            .OrderByDescending(File.GetLastWriteTimeUtc)
            .FirstOrDefault();
    }

    public void Load(string path)
    {
        Key = Crypto.DeriveKey(SeedForSave(path));
        var plaintext = Crypto.Decrypt(File.ReadAllBytes(path), Key);
        Gvas = GvasFile.Parse(plaintext);
        SavePath = path;
        SaveIdentityChanged?.Invoke(this, EventArgs.Empty);
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void SaveCurrent()
    {
        if (SavePath is null) throw new InvalidOperationException("No save path is loaded.");
        SaveTo(SavePath, makeBackup: true);
    }

    public void SaveTo(string path, bool makeBackup)
    {
        if (Gvas is null) throw new InvalidOperationException("Open a save file first.");
        if (Key is null) Key = Crypto.DeriveKey(SeedForSave(path));

        var encrypted = Crypto.Encrypt(Gvas.Serialize(), Key);
        if (makeBackup && File.Exists(path))
        {
            var stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
            var backup = Path.Combine(
                Path.GetDirectoryName(path) ?? "",
                $"{Path.GetFileNameWithoutExtension(path)}.backup_gui_{stamp}{Path.GetExtension(path)}");
            File.Copy(path, backup, overwrite: false);
        }

        var tmp = path + ".tmp";
        File.WriteAllBytes(tmp, encrypted);
        File.Move(tmp, path, overwrite: true);
        SavePath = path;
        SaveIdentityChanged?.Invoke(this, EventArgs.Empty);
    }

    public void NotifyChanged() => Changed?.Invoke(this, EventArgs.Empty);

    public DictList PlayerProps()
    {
        if (Gvas is null) return [];
        var player = Gvas.Properties.FirstOrDefault(p =>
            p.TryGetValue("_name", out var name) && Convert.ToString(name) == "playerProgress");
        return player?["value"] as DictList ?? [];
    }

    public Dict? FindPlayerProp(string prefix)
        => PlayerProps().FirstOrDefault(p =>
            p.TryGetValue("_name", out var name) &&
            (Convert.ToString(name) ?? "").StartsWith(prefix, StringComparison.Ordinal));

    private static string SeedForSave(string savePath)
    {
        var match = Regex.Match(Path.GetFileNameWithoutExtension(savePath), @"^(\d+)");
        if (!match.Success)
            throw new InvalidOperationException($"Save filename must start with a SteamID: {Path.GetFileName(savePath)}");
        return match.Groups[1].Value + PartySuffix;
    }
}
