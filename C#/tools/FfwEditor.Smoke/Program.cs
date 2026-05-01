using System.Text.RegularExpressions;
using FfwEditor.Core;
using FfwEditor.Core.Gvas;

if (args.Length != 1)
{
    Console.Error.WriteLine("Usage: FfwEditor.Smoke <path-to-save>");
    return 2;
}

var savePath = Path.GetFullPath(args[0]);
var match = Regex.Match(Path.GetFileNameWithoutExtension(savePath), @"^(\d+)");
if (!match.Success)
{
    Console.Error.WriteLine("Save filename must start with a SteamID.");
    return 2;
}

var key = Crypto.DeriveKey(match.Groups[1].Value + "NicoArnoEvilRaptorFireshineRobbo");
var plaintext = Crypto.Decrypt(File.ReadAllBytes(savePath), key);
var gvas = GvasFile.Parse(plaintext);
var roundtrip = gvas.Serialize();

if (!plaintext.SequenceEqual(roundtrip))
{
    var firstDiff = plaintext.Zip(roundtrip, (a, b) => a == b).TakeWhile(equal => equal).Count();
    Console.Error.WriteLine($"Round-trip mismatch at offset {firstDiff}. Original={plaintext.Length}, roundtrip={roundtrip.Length}");
    return 1;
}

Console.WriteLine($"Round-trip OK: {gvas.Properties.Count} top-level properties, {plaintext.Length} bytes.");
return 0;
