using System.Security.Cryptography;
using System.Text;

namespace FfwEditor.Core;

public static class Crypto
{
    public static byte[] DeriveKey(string seed) => DeriveKey(Encoding.UTF8.GetBytes(seed));

    public static byte[] DeriveKey(byte[] seed) => SHA256.HashData(seed);

    public static byte[] Decrypt(byte[] data, byte[] key)
    {
        if (data.Length < 32 || (data.Length - 16) % 16 != 0)
            throw new InvalidDataException($"bad save size {data.Length}");

        var iv = data.AsSpan(0, 16).ToArray();
        var ct = data.AsSpan(16).ToArray();

        using var aes = Aes.Create();
        aes.Key = key;
        aes.IV = iv;
        aes.Mode = CipherMode.CBC;
        aes.Padding = PaddingMode.None;

        using var dec = aes.CreateDecryptor();
        var pt = dec.TransformFinalBlock(ct, 0, ct.Length);

        if (pt.Length < 4 || pt[0] != (byte)'G' || pt[1] != (byte)'V' || pt[2] != (byte)'A' || pt[3] != (byte)'S')
        {
            var head = Convert.ToHexString(pt.AsSpan(0, Math.Min(8, pt.Length)));
            throw new InvalidDataException($"decrypt produced non-GVAS magic: {head.ToLowerInvariant()}");
        }
        return pt;
    }

    public static byte[] Encrypt(byte[] plaintext, byte[] key, byte[]? iv = null)
    {
        if (plaintext.Length < 4 || plaintext[0] != (byte)'G' || plaintext[1] != (byte)'V' ||
            plaintext[2] != (byte)'A' || plaintext[3] != (byte)'S')
            throw new InvalidDataException("plaintext must start with GVAS");

        if (plaintext.Length % 16 != 0)
        {
            var pad = 16 - (plaintext.Length % 16);
            var padded = new byte[plaintext.Length + pad];
            Buffer.BlockCopy(plaintext, 0, padded, 0, plaintext.Length);
            plaintext = padded;
        }

        if (iv is null)
        {
            iv = new byte[16];
            RandomNumberGenerator.Fill(iv);
        }
        if (iv.Length != 16) throw new ArgumentException("iv must be 16 bytes");

        using var aes = Aes.Create();
        aes.Key = key;
        aes.IV = iv;
        aes.Mode = CipherMode.CBC;
        aes.Padding = PaddingMode.None;

        using var enc = aes.CreateEncryptor();
        var ct = enc.TransformFinalBlock(plaintext, 0, plaintext.Length);

        var result = new byte[16 + ct.Length];
        Buffer.BlockCopy(iv, 0, result, 0, 16);
        Buffer.BlockCopy(ct, 0, result, 16, ct.Length);
        return result;
    }

    public static byte[] DecryptFile(string path, byte[] key) => Decrypt(File.ReadAllBytes(path), key);

    public static void EncryptFile(byte[] plaintext, string path, byte[] key)
        => File.WriteAllBytes(path, Encrypt(plaintext, key));
}
