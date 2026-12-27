using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using CallCenter.Application.Auth;
using CallCenter.Domain.Users;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace CallCenter.Api.Security;

public sealed class JwtTokenIssuer(IOptions<JwtSettings> settings) : IUserTokenIssuer
{
    public (string AccessToken, DateTime ExpiresAtUtc) Issue(UserAccount user)
    {
        var options = settings.Value;
        var now = DateTime.UtcNow;
        var expiresAtUtc = now.AddMinutes(options.ExpirationMinutes);
        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new Claim(ClaimTypes.Name, user.UserName),
            new Claim(ClaimTypes.Role, user.Role.ToString())
        };
        var signingKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(options.SigningKey));
        var credentials = new SigningCredentials(signingKey, SecurityAlgorithms.HmacSha256);
        var token = new JwtSecurityToken(
            options.Issuer,
            options.Audience,
            claims,
            now,
            expiresAtUtc,
            credentials);

        return (new JwtSecurityTokenHandler().WriteToken(token), expiresAtUtc);
    }
}