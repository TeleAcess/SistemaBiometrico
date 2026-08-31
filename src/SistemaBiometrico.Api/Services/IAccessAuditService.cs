using SistemaBiometrico.Api.DTOs;

namespace SistemaBiometrico.Api.Services;

public interface IAccessAuditService
{
    /// <summary>
    /// Procesa y persiste un evento biométrico consolidado.
    ///
    /// Aplica deduplicación temporal mediante cooldown.
    /// Retorna true únicamente cuando el evento fue
    /// persistido correctamente.
    /// </summary>
    Task<bool> ProcessEventAsync(
        BiometricEventDto eventDto,
        CancellationToken ct = default);

    /// <summary>
    /// Resuelve el Id de UsuariosModeloIA utilizando
    /// exclusivamente BiometricUserKey.
    ///
    /// Si identityKey es nulo, vacío o no existe un vínculo,
    /// retorna el usuario biométrico reservado Id=1
    /// (Usuario Desconocido).
    /// </summary>
    Task<int> ResolveUserIdAsync(
        string? identityKey,
        CancellationToken ct = default);
}
