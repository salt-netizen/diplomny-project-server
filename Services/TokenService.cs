using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;

using DiplomnyProject.Server.Models;

using Microsoft.IdentityModel.Tokens;

namespace DiplomnyProject.Server.Services;

public class TokenService
{
    private readonly IConfiguration _config;

    public TokenService(IConfiguration config)
    {
        _config = config;
    }

    public string CreateToken(User user)
    {
        var keyValue = _config["Jwt:Key"];

        if (string.IsNullOrWhiteSpace(keyValue))
        {
            throw new InvalidOperationException(
                "JWT Key is not configured.");
        }

        var issuer = _config["Jwt:Issuer"];
        var audience = _config["Jwt:Audience"];

        if (string.IsNullOrWhiteSpace(issuer) ||
            string.IsNullOrWhiteSpace(audience))
        {
            throw new InvalidOperationException(
                "JWT Issuer or Audience is not configured.");
        }

        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
            new(JwtRegisteredClaimNames.Email, user.Email)
        };

        // Адміністратор і менеджер зберігають свої системні ролі.
        if (user.Role is UserRole.Admin or UserRole.TouristCompanyManager)
        {
            claims.Add(new Claim("role", user.Role.ToString()));
        }
        else
        {
            // Комбінований акаунт отримує обидва права.
            if (user.IsClient)
            {
                claims.Add(new Claim(
                    "role",
                    UserRole.Client.ToString()));
            }

            if (user.IsOwner)
            {
                claims.Add(new Claim(
                    "role",
                    UserRole.Owner.ToString()));
            }

            // Сумісність зі старими записами до заповнення прапорців.
            if (!user.IsClient && !user.IsOwner)
            {
                claims.Add(new Claim(
                    "role",
                    user.Role.ToString()));
            }
        }

        var key = new SymmetricSecurityKey(
            Encoding.UTF8.GetBytes(keyValue));

        var credentials = new SigningCredentials(
            key,
            SecurityAlgorithms.HmacSha256);

        var token = new JwtSecurityToken(
            issuer: issuer,
            audience: audience,
            claims: claims,
            expires: DateTime.UtcNow.AddHours(2),
            signingCredentials: credentials);

        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}