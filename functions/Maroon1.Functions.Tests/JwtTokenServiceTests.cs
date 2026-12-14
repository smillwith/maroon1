using Maroon1.Functions.Auth;
using Maroon1.Persistence;
using Microsoft.Extensions.Options;

namespace Maroon1.Functions.Tests;

public class JwtTokenServiceTests
{
    [Fact]
    public void TryReadSubscriberId_round_trips_created_token()
    {
        var options = Options.Create(new AuthOptions
        {
            JwtSigningKey = new string('k', 32),
            JwtIssuer = "maroon1",
            JwtAudience = "maroon1-web",
        });
        var service = new JwtTokenService(options);
        var subscriber = new Subscriber { Id = Guid.NewGuid(), PhoneNumber = "+15555550100" };
        var token = service.CreateToken(subscriber);

        Assert.True(service.TryReadSubscriberId($"Bearer {token}", out var id));
        Assert.Equal(subscriber.Id, id);
        Assert.False(service.TryReadSubscriberId("Bearer nope", out _));
    }
}
