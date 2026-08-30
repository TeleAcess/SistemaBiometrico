namespace SistemaBiometrico.Api.DTOs;

/// <summary>
/// Evento biométrico consolidado listo para persistencia con deduplicación.
/// </summary>
public record BiometricEventDto(
    string EventType,           // access_granted | unknown_user | spoof_detected | access_denied
    string? Identity,
    bool Granted,
    string? Reason,
    float Confidence,
    bool IsLive,
    string? IdentityState,
    DateTime Timestamp
);