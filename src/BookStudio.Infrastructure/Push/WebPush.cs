using System.Buffers.Binary;
using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace BookStudio.Infrastructure.Push;

/// <summary>The two standards behind web notifications: the message is encrypted for one browser (RFC 8291), and the
/// server signs a short pass that says who sends it (RFC 8292, "VAPID"). Only .NET's own cryptography is used.</summary>
public static class WebPush
{
    /// <summary>Room for the text after the encryption's own bytes; push services take 4096 bytes in all.</summary>
    public const int MaxText = 3000;

    /// <summary>The companies behind the browsers. The server never calls any other address a browser hands in.</summary>
    private static readonly string[] Services =
        ["fcm.googleapis.com", "jmt17.google.com", ".push.services.mozilla.com", ".push.apple.com", ".notify.windows.com"];

    public static bool IsPushService(string? address) =>
        Uri.TryCreate(address, UriKind.Absolute, out var uri) && uri is { Scheme: "https", IsDefaultPort: true, UserInfo: "" }
        && Array.Exists(Services, s => s[0] == '.' ? uri.Host.EndsWith(s, StringComparison.OrdinalIgnoreCase) : uri.Host.Equals(s, StringComparison.OrdinalIgnoreCase));

    /// <summary>Whether a browser's two keys can be used: a point on the curve P-256 and 16 secret bytes.</summary>
    public static bool AreKeys(string? publicKey, string? authSecret)
    {
        try
        {
            using var key = ECDiffieHellman.Create(Point(Decode(publicKey ?? "")));
            return Decode(authSecret ?? "").Length == 16;
        }
        catch (Exception ex) when (ex is CryptographicException or FormatException or PlatformNotSupportedException)
        {
            return false;
        }
    }

    public static byte[] Encrypt(string text, string publicKey, string authSecret)
    {
        using var once = ECDiffieHellman.Create(ECCurve.NamedCurves.nistP256);
        return Encrypt(Encoding.UTF8.GetBytes(text), Decode(publicKey), Decode(authSecret), once, RandomNumberGenerator.GetBytes(16));
    }

    /// <summary>One record of "aes128gcm": salt, record size, the sender's key made for this message, then the text.</summary>
    internal static byte[] Encrypt(byte[] text, byte[] receiver, byte[] auth, ECDiffieHellman once, byte[] salt)
    {
        var sender = Bytes(once.ExportParameters(false).Q);
        using var other = ECDiffieHellman.Create(Point(receiver));
        var shared = once.DeriveRawSecretAgreement(other.PublicKey);
        var input = HKDF.DeriveKey(HashAlgorithmName.SHA256, shared, 32, auth, [.. "WebPush: info\0"u8, .. receiver, .. sender]);
        var key = HKDF.DeriveKey(HashAlgorithmName.SHA256, input, 16, salt, "Content-Encoding: aes128gcm\0"u8.ToArray());
        var nonce = HKDF.DeriveKey(HashAlgorithmName.SHA256, input, 12, salt, "Content-Encoding: nonce\0"u8.ToArray());

        byte[] plain = [.. text, 2]; // 2 marks the last record.
        var hidden = new byte[plain.Length];
        var tag = new byte[16];
        using var aes = new AesGcm(key, tag.Length);
        aes.Encrypt(nonce, plain, hidden, tag);
        var size = new byte[4];
        BinaryPrimitives.WriteUInt32BigEndian(size, 4096);
        return [.. salt, .. size, (byte)sender.Length, .. sender, .. hidden, .. tag];
    }

    /// <summary>The Authorization header: valid for one push company and twelve hours.</summary>
    public static string Pass(ECDsa key, Uri endpoint, string contact, DateTimeOffset now)
    {
        var body = $"{Encode("""{"typ":"JWT","alg":"ES256"}"""u8)}.{Encode(JsonSerializer.SerializeToUtf8Bytes(new { aud = endpoint.GetLeftPart(UriPartial.Authority), exp = now.AddHours(12).ToUnixTimeSeconds(), sub = contact }))}";
        return $"vapid t={body}.{Encode(key.SignData(Encoding.ASCII.GetBytes(body), HashAlgorithmName.SHA256))}, k={PublicKey(key)}";
    }

    /// <summary>The server's public key, as browsers want it.</summary>
    public static string PublicKey(ECDsa key) => Encode(Bytes(key.ExportParameters(false).Q));

    public static byte[] Decode(string text) => Base64Url.DecodeFromChars(text);

    private static string Encode(ReadOnlySpan<byte> bytes) => Base64Url.EncodeToString(bytes);

    private static byte[] Bytes(ECPoint q) => [4, .. q.X!, .. q.Y!];

    private static ECParameters Point(byte[] bytes) => bytes.Length == 65 && bytes[0] == 4
        ? new() { Curve = ECCurve.NamedCurves.nistP256, Q = new() { X = bytes[1..33], Y = bytes[33..] } }
        : throw new CryptographicException("Not an uncompressed P-256 point.");
}
