using System.Security.Cryptography;
using System.Text;

namespace Maroon1.Persistence;

public interface IMessageProtector
{
    bool IsProtected(string? text);

    string Protect(byte[] key, string? plaintext);

    bool TryUnprotect(byte[] key, string? stored, out string plaintext);
}

public interface ISubscriberMessageKeyProvider
{
    Task<byte[]?> GetKeyAsync(Guid subscriberId, CancellationToken cancellationToken = default);
}

public sealed class SubscriberMessageKeyProvider(ISubscriberRepository subscribers) : ISubscriberMessageKeyProvider
{
    public async Task<byte[]?> GetKeyAsync(Guid subscriberId, CancellationToken cancellationToken = default)
    {
        var row = await subscribers.GetByIdAsync(subscriberId, cancellationToken);
        return MessageProtectionKeyGenerator.TryParseBase64(row?.MessageProtectionKey);
    }
}

public sealed class MessageProtector : IMessageProtector
{
    public const string Prefix = "mrn1:v1:";
    private const int NonceLength = 12;
    private const int TagLength = 16;

    public bool IsProtected(string? text) =>
        !string.IsNullOrEmpty(text)
        && text.StartsWith(Prefix, StringComparison.Ordinal);

    public string Protect(byte[] key, string? plaintext)
    {
        if (string.IsNullOrEmpty(plaintext))
        {
            return plaintext ?? "";
        }

        if (key.Length != MessageProtectionKeyGenerator.KeyLengthBytes)
        {
            throw new ArgumentException("Invalid message protection key length.", nameof(key));
        }

        var nonce = RandomNumberGenerator.GetBytes(NonceLength);
        var plainBytes = Encoding.UTF8.GetBytes(plaintext);
        var cipher = new byte[plainBytes.Length];
        var tag = new byte[TagLength];
        using var aes = new AesGcm(key, TagLength);
        aes.Encrypt(nonce, plainBytes, cipher, tag);

        var payload = new byte[NonceLength + cipher.Length + TagLength];
        Buffer.BlockCopy(nonce, 0, payload, 0, NonceLength);
        Buffer.BlockCopy(cipher, 0, payload, NonceLength, cipher.Length);
        Buffer.BlockCopy(tag, 0, payload, NonceLength + cipher.Length, TagLength);
        return Prefix + Convert.ToBase64String(payload);
    }

    public bool TryUnprotect(byte[] key, string? stored, out string plaintext)
    {
        plaintext = stored ?? "";
        if (string.IsNullOrEmpty(stored) || !IsProtected(stored))
        {
            plaintext = stored ?? "";
            return true;
        }

        if (key.Length != MessageProtectionKeyGenerator.KeyLengthBytes)
        {
            return false;
        }

        try
        {
            var payload = Convert.FromBase64String(stored[Prefix.Length..]);
            if (payload.Length < NonceLength + TagLength)
            {
                return false;
            }

            var nonce = payload.AsSpan(0, NonceLength);
            var tagStart = payload.Length - TagLength;
            var cipherLength = tagStart - NonceLength;
            if (cipherLength < 0)
            {
                return false;
            }

            var cipher = payload.AsSpan(NonceLength, cipherLength);
            var tag = payload.AsSpan(tagStart, TagLength);
            var plain = new byte[cipherLength];
            using var aes = new AesGcm(key, TagLength);
            aes.Decrypt(nonce, cipher, tag, plain);
            plaintext = Encoding.UTF8.GetString(plain);
            return true;
        }
        catch (CryptographicException)
        {
            return false;
        }
        catch (FormatException)
        {
            return false;
        }
    }
}