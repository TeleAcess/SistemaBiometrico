using SistemaBiometrico.Api.DTOs;

namespace SistemaBiometrico.Api.Services;

public interface IAccessAuditService
{
    /// <summary>
    /// Procesa un evento biométrico consolidado aplicando deduplicación y cooldown.
    /// Retorna true si fue persistido, false si fue ignorado por cooldown/duplicado.
    /// </summary>
    Task<bool> ProcessEventAsync(BiometricEventDto eventDto, CancellationToken ct = default);

    /// <summary>
    /// Resuelve el Id de UsuariosModeloIA a partir del identity key de la Flask API.
    /// Retorna 1 (Desconocido) si no encuentra match.
    /// </summary>
    Task<int> ResolveUserIdAsync(string? identityKey, CancellationToken ct = default);
}