using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.IdentityModel.Tokens;
using Task_Management_API.Models;
using Task_Management_API.Services.Interfaces;

namespace Task_Management_API.Services
{
    public class JwtService : IJwtService
    {
        private readonly IConfiguration _configuration;
        private DateTime _lastAccessTokenExpiration;
        public JwtService(IConfiguration configuration)
        {
            _configuration = configuration;
        }

        public string GenerateAccessToken(User user)
        {

            var jwtSettings = _configuration.GetSection("Jwt");


            var key = jwtSettings["Key"]
                ?? throw new InvalidOperationException(
                    "JWT Key is not configured.");

            var issuer = jwtSettings["Issuer"]
                ?? throw new InvalidOperationException(
                    "JWT Issuer is not configured.");

            var audience = jwtSettings["Audience"]
                ?? throw new InvalidOperationException(
                    "JWT Audience is not configured.");

            if (!int.TryParse(
                    jwtSettings["DurationInMinutes"],
                    out var duration))
            {
                duration = 15;
            }

            var claims = new List<Claim>
            {
                new(
                    ClaimTypes.NameIdentifier,
                    user.Id.ToString()
                ),

                new(
                    ClaimTypes.Name,
                    user.Name
                ),

                new(
                    ClaimTypes.Email,
                    user.Email
                ),

                new(
                    ClaimTypes.Role,
                    user.Role
                ),

                new(
                    "TokenVersion",
                    user.TokenVersion.ToString()
                )
            };

            var securityKey = new SymmetricSecurityKey(
                Encoding.UTF8.GetBytes(key)
            );

            var credentials = new SigningCredentials(
                securityKey,
                SecurityAlgorithms.HmacSha256
            );

            var token = new JwtSecurityToken(
                issuer: issuer,
                audience: audience,
                claims: claims,
                expires: DateTime.UtcNow.AddMinutes(duration),
                signingCredentials: credentials
            );

            _lastAccessTokenExpiration = token.ValidTo;

            return new JwtSecurityTokenHandler()
                .WriteToken(token);
        }

        public DateTime GetAccessTokenExpiration()
        {
            return _lastAccessTokenExpiration;
        }
    }
}