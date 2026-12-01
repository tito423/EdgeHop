using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;

namespace EdgeHop.Core;

public static class KeyDerivation
{
    public const int Iterations = 100_000;
    private const string Alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789"; // no 0/O/1/I

    /// <summary>Upper-case and keep only A-Z / 0-9, so "k7q4-m2xp" == "K7Q4M2XP".</summary>
    public static string Normalize(string code)
    {
        var sb = new StringBuilder(code.Length);
        foreach (var c in code)
        {
            if (c is >= 'a' and <= 'z') sb.Append((char)(c - 32));
            else if (c is >= 'A' and <= 'Z' or >= '0' and <= '9') sb.Append(c);
        }
        return sb.ToString();
    }

    public static byte[] Master(string code) =>
        Rfc2898DeriveBytes.Pbkdf2(Encoding.UTF8.GetBytes(Normalize(code)), Encoding.ASCII.GetBytes("EdgeHop.v1"),
            Iterations, HashAlgorithmName.SHA256, 32);

    public static string Fingerprint(byte[] master) =>
        Convert.ToHexString(HMACSHA256.HashData(master, Encoding.ASCII.GetBytes("EdgeHop/fp")), 0, 4);

    public static byte[] SessionKey(byte[] master, string label, byte[] nonceI, byte[] nonceR)
    {
        var l = Encoding.ASCII.GetBytes(label);
        var data = new byte[l.Length + nonceI.Length + nonceR.Length];
        l.CopyTo(data, 0);
        nonceI.CopyTo(data, l.Length);
        nonceR.CopyTo(data, l.Length + nonceI.Length);
        return HMACSHA256.HashData(master, data);
    }

    /// <summary>New random pairing code like "K7Q4-M2XP-9WRT" (60 bits).</summary>
    public static string NewCode()
    {
        Span<char> c = stackalloc char[14];
        for (int i = 0; i < 14; i++)
        {
            if (i is 4 or 9) { c[i] = '-'; continue; }
            c[i] = Alphabet[RandomNumberGenerator.GetInt32(Alphabet.Length)];
        }
        return new string(c);
    }
}

/// <summary>AES-256-GCM with an implicit 96-bit counter nonce (one instance per direction).</summary>
public sealed class FrameCipher(byte[] key) : IDisposable
{
    public const int TagSize = 16;
    private readonly AesGcm _gcm = new(key, TagSize);
    private readonly byte[] _nonce = new byte[12];
    private ulong _counter;

    private void NextNonce() => BinaryPrimitives.WriteUInt64BigEndian(_nonce.AsSpan(4), _counter++);

    /// <summary>Writes ciphertext||tag into <paramref name="dest"/> (plain.Length + 16 bytes).</summary>
    public void Seal(ReadOnlySpan<byte> plain, Span<byte> dest)
    {
        NextNonce();
        _gcm.Encrypt(_nonce, plain, dest[..plain.Length], dest.Slice(plain.Length, TagSize));
    }

    public byte[]? Open(ReadOnlySpan<byte> sealedData)
    {
        if (sealedData.Length < TagSize) return null;
        var plain = new byte[sealedData.Length - TagSize];
        NextNonce();
        try
        {
            _gcm.Decrypt(_nonce, sealedData[..^TagSize], sealedData[^TagSize..], plain);
            return plain;
        }
        catch (AuthenticationTagMismatchException)
        {
            return null;
        }
    }

    public void Dispose() => _gcm.Dispose();
}
