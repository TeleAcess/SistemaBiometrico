namespace SistemaBiometrico.Api.DTOs;

public sealed record TunnelInfoDto(
    bool Available,
    string? Url,
    string? LoginUrl,
    DateTimeOffset? UpdatedAtUtc,
    string? Message);
