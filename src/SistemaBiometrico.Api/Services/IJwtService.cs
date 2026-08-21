using SistemaBiometrico.Api.DTOs;
using SistemaBiometrico.Api.Entities;

namespace SistemaBiometrico.Api.Services;

public interface IJwtService
{
    AuthResponse GenerateTokens(UsuariosSistema usuario, string rol);
    string GenerateAccessToken(UsuariosSistema usuario, string rol);
    string GenerateRefreshToken();
    bool ValidateRefreshToken(UsuariosSistema usuario, string refreshToken);
}