namespace Maroon1.Persistence.Tests;

public class MessageProtectorTests
{
    private readonly MessageProtector _protector = new();
    private readonly byte[] _key = Convert.FromBase64String(MessageProtectionKeyGenerator.CreateBase64());

    [Fact]
    public void Round_trip_produces_prefixed_cipher()
    {
        const string plain = "Hello, subscriber chat.";
        var stored = _protector.Protect(_key, plain);

        Assert.StartsWith(MessageProtector.Prefix, stored, StringComparison.Ordinal);
        Assert.True(_protector.TryUnprotect(_key, stored, out var restored));
        Assert.Equal(plain, restored);
    }

    [Fact]
    public void Legacy_plaintext_passes_through()
    {
        const string legacy = "plain old message";
        Assert.False(_protector.IsProtected(legacy));
        Assert.True(_protector.TryUnprotect(_key, legacy, out var text));
        Assert.Equal(legacy, text);
    }

    [Fact]
    public void Tampered_cipher_fails_unprotect()
    {
        var stored = _protector.Protect(_key, "secret");
        var broken = stored[..^2] + "xx";
        Assert.False(_protector.TryUnprotect(_key, broken, out _));
    }
}