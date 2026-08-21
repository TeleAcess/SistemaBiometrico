using Microsoft.IdentityModel.Tokens;
using SistemaBiometrico.Api.DTOs;
using SistemaBiometrico.Api.Entities;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;

namespace SistemaBiometrico.Api.Services;

public class JwtService(IConfiguration configuration) : IJwtService
{
    public AuthResponse GenerateTokens(UsuariosSistema usuario, string rol)
    {
        var accessToken = GenerateAccessToken(usuario, rol);
        var refreshToken = GenerateRefreshToken();

        var accessTokenExpirationMinutes = configuration.GetValue<int>("Jwt:AccessTokenExpirationMinutes", 15);

        return new AuthResponse(
            accessToken,
            refreshToken,
            DateTime.UtcNow.AddMinutes(accessTokenExpirationMinutes),
            usuario.Usuario,
            rol
        );
    }

    public string GenerateAccessToken(UsuariosSistema usuario, string rol)
    {
        var secretKey = configuration["Jwt:SecretKey"]
            ?? throw new InvalidOperationException("JWT SecretKey no configurada");
        var issuer = configuration["Jwt:Issuer"] ?? "SistemaBiometrico.Api";
        var audience = configuration["Jwt:Audience"] ?? "SistemaBiometrico.Client";
        var expirationMinutes = configuration.GetValue<int>("Jwt:AccessTokenExpirationMinutes", 15);

        var securityKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(secretKey));
        var credentials = new SigningCredentials(securityKey, SecurityAlgorithms.HmacSha256);

        var claims = new[]
        {
            new Claim(JwtRegisteredClaimNames.Sub, usuario.Id.ToString()),
            new Claim(JwtRegisteredClaimNames.UniqueName, usuario.Usuario),
            new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
            new Claim(ClaimTypes.Role, rol),
            new Claim("EstaActivo", usuario.EstaActivo.ToString())
        };

        var token = new JwtSecurityToken(
            issuer: issuer,
            audience: audience,
            claims: claims,
            expires: DateTime.UtcNow.AddMinutes(expirationMinutes),
            signingCredentials: credentials
        );

        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    public string GenerateRefreshToken()
    {
        var randomBytes = new byte[64];
        using var rng = RandomNumberGenerator.Create();
        rng.GetBytes(randomBytes);
        return Convert.ToBase64String(randomBytes);
    }

    public bool ValidateRefreshToken(UsuariosSistema usuario, string refreshToken)
    {
        if (usuario.RefreshToken == null || usuario.RefreshTokenExpire == null)
            return false;

        //---Comparación constant-time para prevenir timing attacks---
        return CryptographicOperations.FixedTimeEquals(
            Encoding.UTF8.GetBytes(usuario.RefreshToken),
            Encoding.UTF8.GetBytes(refreshToken)
        ) && usuario.RefreshTokenExpire > DateTime.UtcNow;
    }
}