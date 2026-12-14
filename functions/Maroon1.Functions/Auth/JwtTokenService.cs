using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Maroon1.Persistence;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace Maroon1.Functions.Auth;

public sealed class JwtTokenService(IOptions<AuthOptions> options)
{
    private readonly AuthOptions _options = options.Value;

    public bool IsConfigured => _options.IsConfigured;

    public string CreateToken(Subscriber subscriber)
    {
        if (!IsConfigured)
        {
            throw new InvalidOperationException("Auth:JwtSigningKey is not configured (replace TBD; at least 32 characters).");
        }

        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_options.JwtSigningKey));
        var credentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);
        var expires = DateTime.UtcNow.AddMinutes(_options.JwtExpiryMinutes);

        var token = new JwtSecurityToken(
            issuer: _options.JwtIssuer,
            audience: _options.JwtAudience,
            claims:
            [
                new Claim(JwtRegisteredClaimNames.Sub, subscriber.Id.ToString()),
                new Claim("phone", subscriber.PhoneNumber),
            ],
            expires: expires,
            signingCredentials: credentials);

        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}
